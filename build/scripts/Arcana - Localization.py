"""Arcana build: string catalogs and the game's string tables."""
import json
import re
import struct
from itertools import product
from arcana_packaging import Key, STBL, fnv64
from arcana_resources import FORTUNES, ROOT, TREES, class_text, file_text

CATALOGS = ROOT / "src" / "Localization"
NATIVE = CATALOGS / "native.json"
CLASSIC = CATALOGS / "MCM_ClassicMagicLOC.json"
ENGLISH = "en-US"
ENGLISH_FILE = "en_stringsLOC.json"
# The game's own language order. The position is the top byte of a table's instance.
LOCALES = ("en-US", "zh-CN", "zh-TW", "cs-CZ", "da-DK", "nl-NL", "fi-FI", "fr-FR", "de-DE", "el-GR", "hu-HU", "it-IT",
           "ja-JP", "ko-KR", "no-NO", "pl-PL", "pt-PT", "pt-BR", "ru-RU", "es-ES", "es-MX", "sv-SE", "th-TH")
# The game reads a second language for these five only: es-ES after es-MX, and English after the others.
GAME_FALLBACK = ("zh-CN", "zh-TW", "ja-JP", "ko-KR", "es-MX")
TABLE_FAMILY = fnv64("Arcana.Localization.Strings") & 0x00FFFFFFFFFFFFFF

# Keys the source builds from an ID: the type listing the IDs, how one appears there, and its keys.
FAMILIES = (
    ("SpellCatalog", r'Add\(entries, "([a-z_]+)"', "Arcana.Spell.*.{Name,Description}"),
    ("IngredientCatalog", r'new IngredientRule\("([a-z_]+)"', "Arcana.Ingredient.*.Name"),
    ("EnchantmentCatalog", r'new EnchantmentRecipe\("([a-z_]+)"', "Arcana.Enchantment.*.{Name,Description,Effect}"),
    ("FairyAbilityCatalog", r'new FairyAbility\("([a-z_]+)"', "Arcana.Fairy.Ability.*.{Name,Description,Effect}"),
    ("GenieAbilities", r'new GenieAbility\("([a-z_]+)"', "Arcana.Ability.*.{Name,Description,Effect}"),
)
FIXED = (
    "Arcana.Spell.{charm,curse}_{bladder,hunger,energy,hygiene,fun,social}.{Name,Description}",
    "Arcana.Ability.genie_lamp.Effect", "Arcana.Ability.{ConjureApple,ConjurePoisonedApple}.{Name,Description}",
    "Arcana.Ability.Duration.{Instant,Active,Resting,Triggered,Meal,Released,Blessing,Permanent}",
    "Arcana.Journal.Grimoire.Enchantment.Duration.{Novice,Apprentice,Adept,Master,Legendary}",
    "Arcana.Journal.Grimoire.Type.{Household,Inventory}",
    "Arcana.Genie.Blessing.{Fortune,Vitality,Inspiration,Harmony,Protection}.{Name,Description,Effect,Granted}",
    "Arcana.Genie.HeartsDesire.{Fortune,Vitality,Inspiration,Harmony,Protection}.{1,2,3,4}",
    "Arcana.LifeState.{Name,Description}.{" + ",".join(tree.occult for tree in TREES) + "}",
    "Arcana.Witch.Rank.{Full,Description}.Uninitiated",
    "Arcana.Genie.Rank.{Full,Description}.Dormant",
    "Arcana.Fairy.Rank.{Full,Description}.Budding",
    f"Arcana.Mystic.Fortune.{{{','.join(FORTUNES)}}}.{{1,2,3}}",
)
# Text the game looks up itself. Moodlets get this prefix; catalog objects name their own keys.
MOODLET_PREFIX = "Gameplay/Excel/buffs/BuffList:"
MOODLETS = (
    ("GenieOutcomeBuffs", r'Outcome\("(\w+)"', "Arcana.Genie.WishBuff.*.{Name,Description}"),
    ("FairyMoodlets", r'Moodlet\("(\w+)"', "Arcana.Fairy.Moodlet.*.{Name,Description}"),
)
FIXED_MOODLETS = (
    "Arcana.Witch.Fizzle.{Name,Description}", "Arcana.{Fairy,Genie}.Fizzle.Description", "Arcana.Genie.Exhaustion.{Name,Description}", "Arcana.Ability.genie_lamp.{Name,Description}",
    "Arcana.Genie.WishBuff.{Beauty,Career,Joy,Love,GoneWrong}.{Name,Description}", "Arcana.Mystic.Irresistible.{Name,Description}",
    f"Arcana.Mystic.Fortune.{{{','.join(FORTUNES)}}}.{{Name,Description}}", "Arcana.SlowNeeds.{Name,Description}",
)
OBJECT_KEYS = {"CatalogObjects/Name:arcanaGrandioseGrimoire": "Arcana.Grimoire.Catalog.Name",
               "CatalogObjects/Description:arcanaGrandioseGrimoire": "Arcana.Grimoire.Catalog.Description",
               "CatalogObjects/Name:arcanaTarotDeck": "Arcana.Tarot.Name",
               "CatalogObjects/Description:arcanaTarotDeck": "Arcana.Tarot.Description",
               "Gameplay/Excel/AlchemyRecipes/AlchemyRecipes:ArcanaLovePotion": "Arcana.Mystic.LovePotion.Name",
               "Gameplay/Excel/AlchemyRecipes/AlchemyRecipes:ArcanaLovePotionDesc": "Arcana.Mystic.LovePotion.Description"}
STATION_KEYS = ("Arcana.Station.Name", "Arcana.Station.Description")

KEY = re.compile(r"Arcana(?:\.[A-Za-z0-9_]+)+")
# Spells and enchantments, and nothing else, have a classic name. A sentence names magic as [text to show|key of the name].
CLASSIC_NAME = re.compile(r"Arcana\.(?:Spell|Enchantment)\.\w+\.Name")
MENTION = re.compile(r"\[([^\[\]|]+)\|(" + KEY.pattern + r")\]")
CLASSIC_SUFFIX = ".Classic"
TOKEN = re.compile(r"\{(0|[1-9][0-9]*|name|Name)\}")
HEADER = struct.Struct("<4sB2xI6x")
ENTRY = struct.Struct("<QI")


def expand(pattern):
    return {"".join(parts) for parts in product(*(part.split(",") for part in re.split(r"[{}]", pattern)))}


def family_keys(families, fixed):
    keys = set().union(*(expand(pattern) for pattern in fixed))
    for source, id_pattern, pattern in families:
        for name in re.findall(id_pattern, file_text(ROOT, source)):
            keys |= expand(pattern.replace("*", name))
    return keys


def moodlet_keys():
    return family_keys(MOODLETS, FIXED_MOODLETS)


def perk_keys():
    keys = set()
    for tree in TREES:
        costs = re.findall(r'Power\("(\w+)",.*\.Name"\),\s*([\d,\s]+)\)', class_text(ROOT, tree.source))
        if [perk for perk, _ in costs] != tree.catalog():
            raise ValueError(f"{tree.source}: every perk needs a name and its rank costs on one line")
        for perk, ranks in costs:
            keys.add(tree.text_prefix + perk + ".Tagline")
            keys.update(f"{tree.text_prefix}{perk}.Description.{rank + 1}" for rank in range(ranks.count(",") + 1))
    for perk, count in re.findall(r'Benefits\(lines, "(\w+)", (\d+)\)', file_text(ROOT, "FairyPerkBenefits")):
        keys.update(f"Arcana.Fairy.Benefit.{perk}.{line + 1}" for line in range(int(count)))
    return keys


def format_argument_count(source, start):
    depth = count = 0
    for token in re.finditer(r'"(?:\\.|[^"\\])*"|[()[\]{},]', source[start:]):
        symbol = token.group()
        if symbol in "([{":
            depth += 1
        elif symbol in ")]}":
            if depth == 0:
                return count
            depth -= 1
        elif symbol == "," and depth == 0:
            count += 1
    raise ValueError("Unclosed JournalText.Format call")


def source_keys():
    keys = family_keys(FAMILIES, FIXED) | moodlet_keys() | perk_keys() | set(OBJECT_KEYS.values()) | set(STATION_KEYS)
    for page in (ROOT / "assets" / "MCM").glob("*.mcm.xml"):
        keys.update(re.findall(r'(?:Name|Description)Key="([^"]+)"', page.read_text(encoding="utf-8")))
    formatted = {}
    for path in (ROOT / "src").rglob("*.cs"):
        source = path.read_text(encoding="utf-8")
        keys.update(re.findall(r'"(' + KEY.pattern + r')"', source))
        for match in re.finditer(r'JournalText\.Format\("(' + KEY.pattern + r')"', source):
            formatted.setdefault(match.group(1), set()).add(format_argument_count(source, match.end()))
    return keys, formatted


def placeholders(text):
    found = set(TOKEN.findall(text))
    if set("{}") & set(TOKEN.sub("", text)):
        raise ValueError("unsupported placeholder or literal brace")
    numbers = sorted(int(token) for token in found if token.isdigit())
    if numbers and (len(numbers) != len(found) or numbers != list(range(len(numbers)))):
        raise ValueError("numbered placeholders must start at {0}, be consecutive, and stand alone")
    return found


def mentions(text):
    if "|Arcana." in MENTION.sub("", text):
        raise ValueError("a mentioned name must look like [text to show|key]")
    return sorted(key for _, key in MENTION.findall(text))


def unique_pairs(pairs):
    result = dict(pairs)
    if len(result) != len(pairs):
        raise ValueError("duplicate key")
    return result


def english_entries(sections):
    # Headings are editor-only. Leaf keys are always full, stable STBL names.
    if not isinstance(sections, dict) or not sections:
        raise ValueError("expected a nonempty section")
    for name, value in sections.items():
        if name.startswith("##") and name[2:].strip():
            yield from english_entries(value)
        else:
            yield name, value


def read_catalog(path):
    try:
        catalog = json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique_pairs)
        if not isinstance(catalog, dict):
            raise ValueError("expected a JSON object")
        if path.name == ENGLISH_FILE:
            catalog = unique_pairs(list(english_entries(catalog)))
        for key, text in catalog.items():
            if not KEY.fullmatch(key) or not isinstance(text, str) or not text.strip() or "\0" in text or text.startswith("@"):
                raise ValueError(f"{key}: expected an Arcana key with text that does not start with @")
            text.encode("utf-16le")
            placeholders(text)
            mentions(text)
        if len({fnv64(key) for key in catalog}) != len(catalog):
            raise ValueError("two keys share one string ID")
        return catalog
    except (OSError, ValueError) as error:
        raise ValueError(f"{path}: {error}") from error


def catalogs(directory=CATALOGS):
    english = read_catalog(directory / ENGLISH / ENGLISH_FILE)
    required, formatted = source_keys()
    if required != english.keys():
        raise ValueError(f"{ENGLISH}: missing {sorted(required - english.keys())}, unused {sorted(english.keys() - required)}")
    for key, counts in formatted.items():
        if counts != {len(placeholders(english[key]))}:
            raise ValueError(f"{ENGLISH}: {key} does not match the values the source formats into it")
    result = {ENGLISH: english}
    for path in sorted(directory.glob("*/strings.json")):
        locale = path.parent.name
        if locale not in LOCALES:
            raise ValueError(f"{path}: unknown Sims 3 language {locale}")
        if locale == ENGLISH:
            raise ValueError(f"{path}: move English entries to {ENGLISH_FILE}")
        catalog = read_catalog(path)
        for key, text in catalog.items():
            if key not in english or placeholders(text) != placeholders(english[key]):
                raise ValueError(f"{path}: {key} is not an English key or its placeholders differ")
            if mentions(text) != mentions(english[key]):
                raise ValueError(f"{path}: {key} must mention the same names as the English line")
        result[locale] = catalog
    return result


def classic_names(english, path=CLASSIC):
    names = read_catalog(path)
    needed = {key for key in english if CLASSIC_NAME.fullmatch(key)}
    if needed != names.keys():
        raise ValueError(f"{path}: missing {sorted(needed - names.keys())}, not a spell or enchantment {sorted(names.keys() - needed)}")
    if len(set(names.values())) != len(names):
        raise ValueError(f"{path}: two spells or enchantments share one classic name")
    return names


def native_texts(english, path=NATIVE):
    """Arcana text the game already translates, stored as @ + the game's string ID + English."""
    moodlets = moodlet_keys()
    result = {}
    for key, native in json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique_pairs).items():
        if key not in english or key in moodlets or placeholders(english[key]) or mentions(english[key]):
            raise ValueError(f"{path}: {key} cannot use game text")
        string_id = int(native, 16) if native.startswith("0x") else fnv64(native)
        result[key] = f"@{string_id:016X}{english[key]}"
    return result


def table_texts(locale, localized, native, classic):
    english = localized[ENGLISH]
    translated = localized.get(locale, {})
    texts = {} if locale in GAME_FALLBACK else dict(english)
    if locale != ENGLISH:
        texts.update(native)
    texts.update(translated)
    # Classic Names: the same names in every language, stored beside the normal lines that show them.
    renamed = {} if locale in GAME_FALLBACK else dict(classic)
    renamed.update((key, MENTION.sub(lambda name: classic.get(name[2], name[1]), text))
                   for key, text in texts.items() if classic.keys() & mentions(text))
    texts = {key: MENTION.sub(r"\1", text) for key, text in texts.items()}
    texts.update((key + CLASSIC_SUFFIX, text) for key, text in renamed.items())
    aliases = {MOODLET_PREFIX + key + suffix: key + suffix for key in moodlet_keys() for suffix in ("", CLASSIC_SUFFIX)}
    aliases.update(OBJECT_KEYS)
    texts.update((alias, texts[key]) for alias, key in aliases.items() if key in texts)
    return texts


def table_key(locale):
    return Key(STBL, 0, (LOCALES.index(locale) << 56) | TABLE_FAMILY)


def encode_table(texts):
    output = bytearray(HEADER.pack(b"STBL", 2, len(texts)))
    for string_id, text in sorted((fnv64(key), text) for key, text in texts.items()):
        data = text.encode("utf-16le")
        output += ENTRY.pack(string_id, len(data) // 2) + data
    return bytes(output)


def read_table(data):
    if len(data) < HEADER.size:
        raise ValueError("Truncated STBL header")
    magic, version, count = HEADER.unpack_from(data)
    if (magic, version) != (b"STBL", 2):
        raise ValueError("Expected a Sims 3 version 2 STBL")
    offset = HEADER.size
    result = {}
    for _ in range(count):
        if offset + ENTRY.size > len(data):
            raise ValueError("Truncated STBL entry")
        string_id, length = ENTRY.unpack_from(data, offset)
        offset += ENTRY.size
        end = offset + length * 2
        if end > len(data) or string_id in result:
            raise ValueError("Truncated or duplicate STBL string")
        result[string_id] = data[offset:end].decode("utf-16le")
        offset = end
    if offset != len(data):
        raise ValueError("Extra bytes after the last STBL string")
    return result


def locale_resources(directory=CATALOGS):
    localized = catalogs(directory)
    native = native_texts(localized[ENGLISH])
    classic = classic_names(localized[ENGLISH])
    return [(table_key(locale), encode_table(table_texts(locale, localized, native, classic))) for locale in LOCALES]
