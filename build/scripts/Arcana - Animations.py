"""Load finalized TS3 CLIP and JAZZ resources. No animation conversion is done here."""
import hashlib
import json
import struct
from pathlib import Path
from arcana_packaging import Key, fnv64

ASSETS = Path(__file__).resolve().parents[2] / 'assets' / 'Animations'
CLIP_TYPE, JAZZ_TYPE, GROUP = 0x6B20C4F3, 0x02D5DF13, 0x70000000
FAIRY_KEYS = {Key(CLIP_TYPE, GROUP, n) for n in (0x206995B1BF0CFF0C, 0xA36995B1BF0CFF0C)}
FAIRY_KEYS.update(Key(CLIP_TYPE, GROUP, fnv64(n) & 0x7FFFFFFFFFFFFFFF) for n in (
    'a_arcana_fairy_elfshot_cast_x', 'a_arcana_fairy_manifestSeed_x'))
FAIRY_KEYS.update(Key(JAZZ_TYPE, 0, n) for n in (0xAB2DD65E6F744A8D, 0x296E37C6CEC39D82, 0x856ED2FD92260E45))
# Ghostly Glamour retains its original internal CLIP name and resource key.
ENCHANTMENT_KEYS = {
    Key(CLIP_TYPE, GROUP, fnv64('a_arcana_enchant_cast_x') & 0x7FFFFFFFFFFFFFFF),
    Key(JAZZ_TYPE, 0, 0xD3789FED73A650A4),
    Key(CLIP_TYPE, 0, fnv64('a_arcana_lookingLively_x') & 0x7FFFFFFFFFFFFFFF),
}
GRIMOIRE_ACTIONS = ('examine', 'study_start', 'study_loop01', 'study_loop01b', 'study_loop01c',
    'study_loop02', 'study_loop02b', 'study_loop02c', 'study_return02a', 'study_return02b', 'study_stop', 'study_read')
GRIMOIRE_KEYS = {Key(CLIP_TYPE, GROUP, fnv64('a2o_arcanaGrimoire_%s_%s' % (action, actor)) & 0x7FFFFFFFFFFFFFFF)
    for action in GRIMOIRE_ACTIONS for actor in ('x', 'arcanaGrimoire')}
GRIMOIRE_KEYS.add(Key(JAZZ_TYPE, 0, fnv64('arcana_grandiosegrimoire')))


CLOWN_KEYS = {Key(CLIP_TYPE, GROUP, fnv64('a_arcana_tragicClown_%s_x' % name) & 0x7FFFFFFFFFFFFFFF)
    for name in ('cry', 'cryShort', 'weep', 'sigh', 'spellFadeIn', 'spellFadeOut')}


# The tarot reading: x turns the cards, y is read for, and the card in x's hand has a clip beside each of x's.
TAROT_PARTS = ('shuffle', 'reveal', 'revealBad', 'putAway', 'putAwayBad', 'shuffleSelf', 'study', 'studyBad', 'putAwaySelf', 'putAwaySelfBad')
TAROT_CLIPS = ['a_arcana_tarot_%s_x' % part for part in TAROT_PARTS] + ['a2o_arcana_tarot_%s_arcanaTarotCard' % part for part in TAROT_PARTS]
TAROT_CLIPS += ['a_arcana_tarot_%s_y' % part for part in ('watch', 'see', 'seeBad', 'back', 'backBad')]
MYSTIC_KEYS = {Key(CLIP_TYPE, GROUP, fnv64(name) & 0x7FFFFFFFFFFFFFFF) for name in TAROT_CLIPS}
MYSTIC_KEYS.add(Key(JAZZ_TYPE, 0, fnv64('arcana_tarot_reading')))


def load_resources(folder, expected_keys):
    rows = json.loads((folder / 'manifest.json').read_text(encoding='utf-8'))
    names = {row['file'] for row in rows}
    actual = {path.name for path in folder.iterdir() if path.is_file() and path.name != 'manifest.json'}
    if len(rows) != len(names) or actual != names:
        raise ValueError('Missing, duplicate or unmanaged animation files: ' + str(folder))
    result = []
    for row in rows:
        name = row['file']
        if Path(name).name != name:
            raise ValueError('Invalid animation filename: ' + name)
        key = Key(row['type'], row['group'], int(row['instance'], 16))
        data = (folder / name).read_bytes()
        if hashlib.sha256(data).hexdigest() != row['sha256']:
            raise ValueError('Animation asset hash mismatch: ' + name)
        result.append((key, data))
    if {key for key, _ in result} != expected_keys or len(result) != len(expected_keys):
        raise ValueError('Animation resource keys changed: ' + str(folder))
    return result


def fairy_resources():
    return load_resources(ASSETS / 'Fairy', FAIRY_KEYS)


def enchantment_resources():
    return (load_resources(ASSETS / 'Enchantments', ENCHANTMENT_KEYS)
            + load_resources(ASSETS / 'TragicClown', CLOWN_KEYS))


def grimoire_animation_resources():
    return load_resources(ASSETS / 'Grimoire', GRIMOIRE_KEYS)


def mystic_animation_resources():
    resources = load_resources(ASSETS / 'Mystic', MYSTIC_KEYS)
    graph = next(data for key, data in resources if key.type == JAZZ_TYPE)
    # Every clip is played by the graph, by the key it is packaged under.
    for key, _ in resources:
        if key.type == CLIP_TYPE and graph.count(struct.pack('<QII', key.instance, key.type, key.group)) != 1:
            raise ValueError('Tarot graph does not play clip ' + str(key))
    return resources


def check_no_overrides(resources):
    allowed = FAIRY_KEYS | ENCHANTMENT_KEYS | CLOWN_KEYS | GRIMOIRE_KEYS | MYSTIC_KEYS
    extra = [key for key, _ in resources if key.type == CLIP_TYPE and key not in allowed]
    if extra:
        raise ValueError('Package would override EA animation clips: ' + ', '.join(map(str, extra)))
