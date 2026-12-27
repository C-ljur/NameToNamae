# Name to Namaé

Namaé replaces RimWorld's built-in English pawn and animal names when they are
generated. The bundled name pack provides Japanese kana readings, and additional
languages can be added as separate name-pack mods. Namaé also includes Japanese
translations for developer-mode labels.

## Requirements

- RimWorld 1.6 or 1.7
- Harmony

## Build

For RimWorld 1.6, set `RIMWORLD_MANAGED_DIR` to its managed-assembly directory:

```text
dotnet build Source/Namae/Namae.csproj -c Release
```

The build uses the `Lib.Harmony` compile-time package and does not copy
`0Harmony.dll` into the mod.

For RimWorld 1.7, use the .NET 10 SDK. Set `RIMWORLD_DIR` to the 1.7 game
directory and `HARMONY_ASSEMBLIES_DIR` to Harmony's `1.7/Assemblies` directory:

```text
dotnet build Source/Namae.1.7/Namae.1.7.csproj -c Release
```

The projects write to `v1.6/Assemblies` and `v1.7/Assemblies` separately.
`LoadFolders.xml` selects the DLL for the running game version. Both versions
share the name and translation data.

Build the Steam Workshop folder with:

```text
python Source/tools/build_workshop_package.py
```

If the development copy keeps its Workshop metadata outside `About/`, pass that
directory explicitly. It is still packaged as `About/`:

```text
python Source/tools/build_workshop_package.py --about-source _About-Development
```

The outputs are written to `dist/GitHub/Namae/` and `dist/Steam/Namae/`.

## Pawn names

Namaé replaces first names, last names, and nicknames when a pawn is generated.
RimWorld stores the result in the save file, so installing the mod does not
change existing pawns.

Existing pawn names can be converted from the mod settings. Back up the save first.
On RimWorld 1.7, preview the proposed names and select which pawns or animals to
convert. Protect individual names to exclude them from bulk conversion; these
choices are saved with the game. Apply commits both the selected conversions and
protection choices. Cancel discards both. Protection does not prevent manual
renaming or changes made by other mods.

On RimWorld 1.7, search the preview by current or proposed name, or filter by
colonists, current map, and protected names. Hidden names are deselected.
Undo last name conversion restores the most recent batch across pawns and
animals. It leaves names alone if they were renamed or protected afterward.
This single undo batch is saved with the game; it is not a replacement for a backup.

Custom name readings can be added, updated, or deleted in the mod settings on
RimWorld 1.7. Readings are stored separately for each language and name category
and take priority over name packs. Registering a reading does not rename existing
pawns. Use the preview to apply it; for an already translated name, register its
current spelling as the original name.

On RimWorld 1.7, optional automatic baby naming gives colony newborns a name
while retaining the game's chosen surname. It is off by default and requires
Biotech. Birth letters and manual renaming remain available; the naming prompt
does not open automatically. Existing pawns are unchanged. This option yields
to Auto Name Babies when that mod is active.

When name translation is active, surnames selected during family-relation
generation are applied to the newly generated pawn without changing its first
name or nickname.

## Animal names

Generated animal names are transliterated as proper names rather than translated
by meaning. For example, `Death` becomes `デス`.

When a colony animal is born, hatched, tamed, self-tamed, or joins the colony,
Namaé replaces a numbered name such as `Labrador 1` with a generated proper
name. It leaves player-entered names and existing proper names unchanged.

By default, animals of the same species receive unused names when possible.
Automatic naming and duplicate avoidance can be disabled separately.
On RimWorld 1.7, automatic naming also has separate switches for birth/hatching/game start,
taming/other joins, and trader purchases. All three are enabled by default.
Changing a switch does not rename animals already in the colony.

## Reading data

`NameReadings.csv` is a simple correspondence table for the bundled Japanese
pawn-name data. The file is UTF-8 with BOM and comma-separated.

| Column | Meaning |
|---|---|
| カテゴリ | RimWorld name category |
| 原綴り | Original spelling |
| 日本語表記 | Kana spelling used by the name pack |
| 由来・語圏 | Assumed origin or naming tradition |
| 発音（簡易IPA） | Simplified pronunciation, when known |
| 出典名 | Reference name |
| 出典URL | Reference URL |

Some kana spellings are adjusted to keep names unique within RimWorld's name
categories.

## Name reports

The report buttons are in the mod settings. Files are written to
`Config/Namae/`.

| Report | File | Contents |
|---|---|---|
| New names | `NewNames.csv` | Names found in the game but absent from every loaded name pack |
| Untranslated names | `UntranslatedNames.csv` | Rows whose `t` value is empty |
| New animal names | `NewAnimalNames.csv` | Animal names absent from the loaded animal-name pack |
| Untranslated animal names | `UntranslatedAnimalNames.csv` | Animal-name rows whose `t` value is empty |
| Nickname classification | `NickAudit.csv` | The gender category RimWorld uses for each nickname |
| Developer UI translations | `DeveloperTranslations.csv` | Actions, outputs, settings, dynamic nodes, submenus, categories, tabs, and toolbar tooltips observed during the session |

Name-report CSV rows include the name category, spelling, script classification, source package ID, mod name, vanilla/mod origin, and report status. Non-Latin names are retained and marked as `NonLatin` or `Mixed`. The `sourceKind` column distinguishes the base name bank, rule packs, pawn biographies, name files, and pawn-kind candidates. Source attribution is based on the active mods' name and solid-biography files; entries that cannot be traced are marked `unknown`. If multiple mods provide the same name, the report contains one row for each source. `DeveloperTranslations.csv` uses its `kind` column to distinguish developer actions, outputs, settings, dynamic nodes, submenus, categories, tabs, and toolbar tooltips.

Developer-menu translation packs can place keys from `DeveloperTranslations.csv`
in their normal `Languages/<Language>/Keyed/*.xml` files. Namaé
uses those translations at runtime; the base mod does not need to contain the
translation for another mod's developer action or toolbar tooltip. Generated
toolbar-tooltip keys contain a reversible encoding of the source package ID and
a 64-bit hash of the original text, so different mods use separate key namespaces.

A name row has one of these forms:

```xml
<n en="Aaron" t="アーロン" />  <!-- translated -->
<n en="Aaron" t="" />          <!-- untranslated -->
<!-- no row -->                <!-- new -->
```

## Language packs

Additional languages are supplied as standalone XML-only mods. Start with the
files in `NamaePackExample/`.

### Dependency

The language pack must depend on Namaé and load after it.

```xml
<modDependencies>
  <li>
    <packageId>cljur.namae</packageId>
    <displayName>Name to Namaé</displayName>
  </li>
</modDependencies>
<loadAfter>
  <li>cljur.namae</li>
</loadAfter>
```

### Name-set Def

Place the Def in `Defs/NameSets/<Language>.xml`. Omit categories that the pack
does not provide.

```xml
<?xml version="1.0" encoding="utf-8"?>
<Defs>
  <Namae.NamaeNameSetDef>
    <defName>MyPack_Korean</defName>
    <language>Korean</language>
    <firstMale>Data/Names/Korean/FirstMale.xml</firstMale>
    <firstFemale>Data/Names/Korean/FirstFemale.xml</firstFemale>
    <last>Data/Names/Korean/Last.xml</last>
    <nickMale>Data/Names/Korean/NickMale.xml</nickMale>
    <nickFemale>Data/Names/Korean/NickFemale.xml</nickFemale>
    <nickUnisex>Data/Names/Korean/NickUnisex.xml</nickUnisex>
    <animalMale>Data/Names/Korean/AnimalMale.xml</animalMale>
    <animalFemale>Data/Names/Korean/AnimalFemale.xml</animalFemale>
    <animalUnisex>Data/Names/Korean/AnimalUnisex.xml</animalUnisex>
  </Namae.NamaeNameSetDef>
</Defs>
```

`<language>` must match RimWorld's language code. Regional variants require the
full code, such as `ChineseSimplified`, `ChineseTraditional`, `SpanishLatin`, or
`PortugueseBrazilian`. Directory names do not select the language.

### Name files

Each file uses a `<Names>` root and `<n>` rows. Save the file as UTF-8. The `en`
value is case-sensitive and must exactly match the name used by RimWorld.

```xml
<?xml version="1.0" encoding="utf-8"?>
<Names>
  <n en="Aaron" t="에런" />
  <n en="Hansen" t="한센" />
</Names>
```

`NamaePackExample/Data/Names/Example/` contains a complete template with every
bundled English key and an empty `t` value. Only rows with a non-empty `t` value
are applied.

After changing the bundled key list, rebuild the empty template with:

```text
python Source/tools/build_name_pack_template.py
```

### Categories

| Element | Contents |
|---|---|
| `firstMale` | Male first names |
| `firstFemale` | Female first names |
| `last` | Last names |
| `nickMale` | Male nicknames |
| `nickFemale` | Female nicknames |
| `nickUnisex` | Unisex nicknames |
| `animalMale` | Male animal names |
| `animalFemale` | Female animal names |
| `animalUnisex` | Unisex animal names |

If a nickname is missing from the gender-specific file, Namaé checks the
unisex nickname, last-name, and first-name data in that order.

### Names that need no translation

Some mods generate names such as `A-001` through `Z-100`. Whether those need
transliterating depends on the writing system, not on the name, so the language
pack declares it rather than Namaé. In Japanese `A-001` is already readable; in
Russian, Latin A and Cyrillic А are different letters and the name has to be
transcribed.

Add `skipPatterns` to the Def for whole classes of names, and `skip="true"` on a
row for one-off exceptions.

```xml
<Namae.NamaeNameSetDef>
  <!-- ... -->
  <skipPatterns>
    <li>^[A-Za-z]{1,3}-[0-9]{1,4}$</li>
  </skipPatterns>
</Namae.NamaeNameSetDef>
```

```xml
<n en="XYZ-9" t="" skip="true" />
```

Patterns are .NET regular expressions and apply to every category. Skipping
affects the reports only: the name is still passed through unchanged in game, so
nothing can break. The reports always log how many names each pattern hid, so a
pattern cannot quietly bury untranslated work. A pattern that fails to compile is
reported in the log and ignored; the rest of the pack keeps working.

### Multiple name packs

Namaé loads every `NamaeNameSetDef` whose `<language>` matches the active
language. If the same `en` value appears more than once, the value from the
later-loaded mod is used. An empty `t=""` does not replace an earlier
translation.

## Compatibility and FAQ

### Does Namaé conflict with JP Unified Names?

No direct conflict is expected. JP Unified Names and Namaé work at different
points in the name-generation process, and Namaé applies its dictionary to the
final name. JP Unified Names can cover generation paths that a name-pack mod
cannot reach by itself; Namaé can then transliterate the resulting name when it
is present in the active name pack.

### Does Namaé work with Pawn Name Variety (Continued)?

Yes. The two mods are complementary. Pawn Name Variety can change the chance of
using predefined names and can add names from RimWorld's backer-bio pool. Namaé's
Japanese pack contains that same pool; the current RimWorld 1.6 data was checked
against the added names with no uncovered name categories.

### What about other name mods?

Namaé does not replace another mod's name generator. It translates the final
name only when the spelling is present in an active Namaé name pack. Names from
other mods that are not in the pack pass through unchanged and can be found with
the name reports. Do not install multiple copies of Namaé from different
sources at the same time; the local and Workshop copies use the same package ID.

## License

Source code, compiled assemblies, scripts, Defs, and functional XML are licensed
under the MIT License. See `LICENSE`.

Original translations, documentation, artwork, audio, and other expressive
materials created for Namae are licensed under the Creative Commons Attribution
4.0 International License. See `LICENSE-CONTENT`.

Materials originating from RimWorld, Unity, Harmony, or other third parties are
excluded and remain subject to their respective terms.
