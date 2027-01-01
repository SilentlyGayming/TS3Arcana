"""Arcana build: objects responsibilities."""
import json
import re
from hashlib import sha256
import struct
from arcana_packaging import Key, STBL, fnv64, index, read
from arcana_localization import STATION_KEYS
from arcana_resources import FORTUNES, ROOT, file_text

# Magic Table catalog
CATALOG_KEY = Key(0x319E4F1D, 0x70000000, 0x000000000098D726)
VPXY = 0x736884F1
CATALOG = ROOT / "assets" / "Objects" / "AlchemyStation" / "AlchemyStation.catalog"


def station_resources():
    data = CATALOG.read_bytes()
    for key in STATION_KEYS:
        if data.count(struct.pack("<Q", fnv64(key))) != 1:
            raise ValueError(f"{CATALOG}: expected the {key} hash exactly once")
    return [(CATALOG_KEY, data)]


# Finalized objects, each one package with its models, textures and catalog entry

def check_proxy(key, data):
    """Bit 0 after a proxy's bounds has the game draw the object as one of many copies, which follow a hand's position but not its rotation."""
    at = data.index(b'VPXY') + 17
    for _ in range(data[at - 1]):
        at += 3 + 4 * data[at + 2] if data[at] == 0 else 5
    low, high, options = (struct.unpack_from(kind, data, at + offset) for kind, offset in (('<3f', 1), ('<3f', 13), ('<I', 25)))
    if data[at] != 2 or options[0] & 1 or not all(-10 < a < b < 10 for a, b in zip(low, high)):
        raise ValueError(f'Invalid object proxy {key}')


def object_resources(name, package):
    folder = ROOT / 'assets' / 'Objects' / name
    rows = json.loads((folder / 'manifest.json').read_text(encoding='utf-8'))
    if len(rows) != 1 or rows[0]['file'] != package:
        raise ValueError(f'Invalid {name} object manifest')
    path = folder / package
    if sha256(path.read_bytes()).hexdigest() != rows[0]['sha256']:
        raise ValueError(f'{name} object asset hash mismatch')
    result = [(entry.key, read(path, entry)) for entry in index(path)]
    keys = {key for key, _ in result}
    if len(keys) != len(result) or any(key.type == STBL for key in keys):
        raise ValueError(f'Invalid finalized {name} object resource set')
    for key, data in result:
        if key.type == VPXY:
            check_proxy(key, data)
    return result


def grimoire_object_resources():
    return object_resources('Grimoire', 'ArcanaGrandioseGrimoire.final.dbpf.bin')


def tarot_object_resources():
    result = object_resources('TarotDeck', 'ArcanaTarotDeck.final.dbpf.bin')
    catalog = {key for key, _ in result if key.type == CATALOG_KEY.type}
    decks = [int(instance, 16) for instance in re.findall(r'Key = new ResourceKey\(0x([0-9A-F]+)UL', file_text(ROOT, 'TarotDeck'))]
    # The deck, the deck in the reader's hand, and a card for each fortune.
    if catalog != {Key(CATALOG_KEY.type, CATALOG_KEY.group, instance) for instance in decks + [fnv64('Arcana.Object.TarotCard.' + face) for face in FORTUNES]}:
        raise ValueError('The deck does not have a card for every fortune')
    return result
