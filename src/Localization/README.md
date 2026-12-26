# Translating Arcana

`en-US/strings.json` holds every English string. The build turns it into the game's own string tables (STBL).

## Translate with JSON (recommended)

1. Create `src/Localization/<language>/strings.json`, for example `fr-FR/strings.json`. If the file exists, add to it.
2. Copy the lines you want to translate from `en-US/strings.json` and translate the text on the right. Leave the keys alone.
3. Run `build.bat`. It stops and names the line if something is wrong.

You don't have to translate everything. Anything missing shows in English, or in Spanish (`es-ES`) for `es-MX`.

## What is translated now

Every language below works, but only English is complete.

- **English:** all lines.
- **All languages:** the names in `native.json`, which use the game's own translations.
- **19 languages:** also the Alchemy Station's name and description. `es-MX` shows the `es-ES` lines. `zh-CN` and `th-TH` don't have these two lines yet.

Languages: `zh-CN` `zh-TW` `cs-CZ` `da-DK` `nl-NL` `fi-FI` `fr-FR` `de-DE` `el-GR` `hu-HU` `it-IT` `ja-JP` `ko-KR` `no-NO` `pl-PL` `pt-PT` `pt-BR` `ru-RU` `es-ES` `es-MX` `sv-SE` `th-TH`

- Keep `{0}`, `{1}`, `{name}` and `{Name}`. You can move them, but each must appear.
- Don't start a string with `@`.
- In `[Bottle Emotion|Arcana.Fairy.Ability.bottle_emotion.Name]`, translate only the part before the `|`. It is the name as your sentence needs it.
- Leave `classic.json` alone. It holds the classic names, which are the same in every language. They replace the normal names, and the names in brackets, when **Classic Spells & Enchantments** is on.
- Skip the keys in `native.json`. The game already has official translations for those names, and Arcana uses them. Translate one only to replace the game's wording.

## Translate with S3PE

Export the string table for your language, translate it, and share it as a package that keeps the same type, group and instance.
The instance is the language number (`00` for `en-US`, then in the order listed above from `01`) followed by `48BFDE02453998`. French is `0748BFDE02453998`.

The table also holds the classic names, such as `Emotio Corkus`, and the sentences that use them. Leave the names as they are and translate the words around them.

Text such as `@0123456789ABCDEFGarlic` means "use the game's string with this ID, or Garlic". Replace all of it to use your own text.
