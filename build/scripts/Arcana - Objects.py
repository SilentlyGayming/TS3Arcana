"""Arcana build: objects responsibilities."""
import json
from hashlib import sha256
import struct
from arcana_packaging import Key, STBL, fnv64, index, read
from arcana_localization import STATION_KEYS
from arcana_resources import ROOT

# Magic Table catalog
CATALOG_KEY = Key(0x319E4F1D, 0x70000000, 0x000000000098D726)
CATALOG = ROOT / "assets" / "Objects" / "AlchemyStation" / "AlchemyStation.catalog"


def station_resources():
    data = CATALOG.read_bytes()
    for key in STATION_KEYS:
        if data.count(struct.pack("<Q", fnv64(key))) != 1:
            raise ValueError(f"{CATALOG}: expected the {key} hash exactly once")
    return [(CATALOG_KEY, data)]


# Finalized Grimoire object resources

def grimoire_object_resources():
    folder = ROOT / 'assets' / 'Objects' / 'Grimoire'
    rows = json.loads((folder / 'manifest.json').read_text(encoding='utf-8'))
    if len(rows) != 1 or rows[0]['file'] != 'ArcanaGrandioseGrimoire.final.dbpf.bin':
        raise ValueError('Invalid Grimoire object manifest')
    path = folder / rows[0]['file']
    if sha256(path.read_bytes()).hexdigest() != rows[0]['sha256']:
        raise ValueError('Grimoire object asset hash mismatch')
    result = [(entry.key, read(path, entry)) for entry in index(path)]
    keys = {key for key, _ in result}
    if len(keys) != len(result) or any(key.type == STBL for key in keys):
        raise ValueError('Invalid finalized Grimoire object resource set')
    return result
