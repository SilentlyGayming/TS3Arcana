"""Arcana build: the Mystic's CAS parts, tuning and potion table."""
import hashlib
import json
import re
import struct
import xml.etree.ElementTree as ET
from pathlib import Path
from arcana_packaging import Key, XML, fnv64, index, read

PROJECT = Path(__file__).resolve().parents[2]
CAS = PROJECT / 'assets' / 'CAS' / 'Mystic'
SOURCE = PROJECT / 'src' / 'Mystic'
CASP, GEOM, VPXY, TXTC, IMAGE, BLEND, BLEND_GEOMETRY, SKIN = (
    0x034AEECB, 0x015A1849, 0x736884F1, 0x033A1435, 0x00B2D882, 0x062C8204, 0x067CAA11, 0x00AE6C67)
CAS_TYPES = {CASP, GEOM, VPXY, TXTC, IMAGE, BLEND, BLEND_GEOMETRY, SKIN, XML}
ADULT, FEMALE = 0x20, 0x2000
SLOTS = {'Hair': 1, 'Dress': 4, 'Shoes': 7, 'Jewelry': 9}
TUNING_CLASS = 'Arcana.MysticTuning'
POTION_TABLE = 'ArcanaMysticPotions'


def cas_header(data):
    """The name, body slot and age and gender flags at the front of a CAS part."""
    version, _, presets = struct.unpack_from('<III', data)
    if version != 18:
        raise ValueError(f'unsupported CAS part version {version}')
    cursor = 12
    for _ in range(presets):
        length, = struct.unpack_from('<i', data, cursor)
        cursor += 8 + 2 * length
    length = data[cursor]
    name = data[cursor + 1:cursor + 1 + length].decode('utf-16be')
    slot, _, ages = struct.unpack_from('<III', data, cursor + 1 + length + 5)
    return name, slot, ages


def reachable(resources, roots):
    """Every resource a CAS part leads to. IDs are stored as numbers in either word order, or as text in material presets."""
    spellings = {}
    for key in resources:
        high, low = key.instance >> 32, key.instance & 0xFFFFFFFF
        for text in (struct.pack('<II', low, high), struct.pack('<II', high, low), b'%016X' % key.instance):
            spellings.setdefault(text, set()).add(key)
    found, waiting = set(), list(roots)
    while waiting:
        key = waiting.pop()
        if key in found:
            continue
        found.add(key)
        data = resources[key]
        # A part, its material preset and its slider tables share one ID, which a search for other IDs would miss.
        waiting.extend(other for other in resources if other.instance == key.instance and other not in found)
        if key.type in (IMAGE, SKIN, BLEND_GEOMETRY):
            continue
        plain = data.replace(b'\0', b'').upper()
        for text, targets in spellings.items():
            if not targets <= found and text in (plain if len(text) == 16 else data):
                waiting.extend(targets - found)
    return found


def cas_resources():
    manifest = json.loads((CAS / 'manifest.json').read_text(encoding='utf-8'))
    names = {row['file'] for row in manifest}
    actual = {path.name for path in CAS.iterdir() if path.is_file() and path.name != 'manifest.json'}
    if len(names) != len(manifest) or names != actual or {row['part'] for row in manifest} != SLOTS.keys():
        raise ValueError(f'Missing, duplicate or unmanaged Mystic CAS files: {CAS}')
    code = (SOURCE / 'ARCMysticService.cs').read_text(encoding='utf-8')
    worn = {int(value, 16) for value in re.findall(r'new ResourceKey\(0x([0-9A-F]{16}), CasPart', code)}
    result, adult = {}, set()
    for row in manifest:
        path = CAS / row['file']
        if hashlib.sha256(path.read_bytes()).hexdigest() != row['sha256']:
            raise ValueError(f'{path.name} changed. Check the new part, then update its hash in manifest.json.')
        resources = {}
        for entry in index(path):
            if entry.key.type not in CAS_TYPES:
                raise ValueError(f'{path.name}: unexpected resource {entry.key}')
            if entry.key in resources or entry.key in result:
                raise ValueError(f'{path.name}: {entry.key} is used twice by the Mystic parts')
            resources[entry.key] = read(path, entry)
        parts = [key for key in resources if key.type == CASP]
        for key in parts:
            name, slot, ages = cas_header(resources[key])
            if slot != SLOTS[row['part']] or not ages & FEMALE:
                raise ValueError(f'{path.name}: {name} is not a female {row["part"]} part')
            if key.instance == int(row['adult'], 16):
                if not ages & ADULT:
                    raise ValueError(f'{path.name}: {name} does not fit an Adult')
                adult.add(key.instance)
        unused = resources.keys() - reachable(resources, parts)
        if unused:
            raise ValueError(f'{path.name}: no CAS part uses ' + ', '.join(sorted(map(str, unused))))
        result.update(resources)
    if adult != worn or len(adult) != len(SLOTS):
        raise ValueError('The Mystic does not wear exactly the adult parts in assets/CAS/Mystic')
    return list(result.items())


def checked_tuning():
    data = (SOURCE / 'ARCMysticTuning.xml').read_bytes()
    code = (SOURCE / 'ARCMysticService.cs').read_text(encoding='utf-8')
    declared = set(re.findall(r'\[Tunable\] public static \S+ (k\w+)', code))
    listed = [element.tag for element in ET.fromstring(data).find('Current_Tuning')]
    if not data.startswith(b'<') or len(listed) != len(set(listed)) or set(listed) != declared:
        raise ValueError('ARCMysticTuning.xml must list every Mystic tunable once')
    return data


def checked_potions():
    data = (SOURCE / 'ARCMysticPotions.xml').read_bytes()
    rows = ET.fromstring(data).findall('AlchemyRecipes')
    code = (SOURCE / 'ARCMysticShop.cs').read_text(encoding='utf-8')
    if [row.findtext('Key') or '' for row in rows] != ['', re.search(r'const string Key = "(\w+)"', code)[1]]:
        raise ValueError('ARCMysticPotions.xml must hold the default row, then the love potion')
    return data


def mystic_resources():
    return [(Key(XML, 0, fnv64(TUNING_CLASS)), checked_tuning()),
            (Key(XML, 0, fnv64(POTION_TABLE)), checked_potions())] + cas_resources()
