# Repository instructions

This repository stores Anki study decks and a PowerShell importer. It does not contain a compiled application or a test project.

## Validation commands

Run commands from the repository root in PowerShell.

### Validate the importer script

```powershell
$script = Get-Content -LiteralPath '.\tools\Import-Dp800Anki.ps1' -Raw
[scriptblock]::Create($script) | Out-Null
```

### Validate all Anki CSV files without importing

```powershell
.\tools\Import-Dp800Anki.ps1 -RootPath .\dp800 -WhatIf
```

The `-WhatIf` run parses the CSV metadata and records, checks field counts, groups notes, and skips AnkiConnect calls.

There are no repository build, lint, or automated test commands. There is no single-test command because the repository has no test project. For a focused change, run the importer against the smallest directory that still preserves the expected three-level deck path.

## Repository architecture

- `dp800\` contains DP-800 study material. Its first directory level is the exam area, its second level is the objective or topic, and its CSV files are Anki note sources.
- `safe_agilist\` contains SAFe Agile study cards in simpler question-and-answer CSV files.
- `.github\agents\` contains chat-mode instructions for Anki card generation and Microsoft study guidance.
- `.github\skills\sql-server-card-generator\` contains the repository skill for SQL Server and T-SQL cards. Read it before creating or changing SQL study cards.
- `tools\Import-Dp800Anki.ps1` reads CSV files recursively, groups them by deck, note type, and GUID behavior, writes temporary Anki import files, and sends imports to AnkiConnect.

The importer derives the Anki deck name from the second path segment below `-RootPath`. Keep DP-800 files at least three path segments below the import root. The default root is `.\dp800`.

## Anki file conventions

- Treat each CSV as an Anki import source, not as a generic CSV table.
- Preserve the metadata lines at the start of an existing file, including `#separator`, `#html`, `#guid column`, `#notetype`, `#tags`, and `#columns`.
- Preserve the existing column order and note type. DP-800 files commonly use GUID-backed `Front,Back` notes and GUID-backed `Text,Back Extra` Cloze notes. Other files use `Front,Answer,Explanation` or `Front,Back`.
- Keep question-and-answer cards and Cloze cards in separate files. The paired filename convention uses the `_cloze.csv` suffix.
- Keep stable `guid` values when editing existing DP-800 cards. Do not regenerate them unless the user asks for new note identities.
- Keep topic tags in the `#tags` metadata line. Use the existing lowercase snake_case naming style for new tags and filenames.
- Files with `#html:true` contain HTML in their fields. Preserve HTML escaping, left-aligned display wrappers, SQL `<pre>` blocks, and review links when editing those records.
- SQL card answers must include a direct, verified Microsoft Learn or other approved source link. Follow `.github\skills\sql-server-card-generator\SKILL.md` for card scope, source checks, CSV quoting, and HTML rules.
- Use UTF-8 CSV output and standard CSV quoting. Quote fields that contain commas, quotes, or line breaks. Double embedded quotes.
- Read the target file before changing it. Preserve its records, field names, metadata, note type, and import behavior unless the request explicitly changes them.

## Import workflow

1. Make or review CSV changes under `dp800\` or `safe_agilist\`.
2. Run the `-WhatIf` validation command.
3. If an Anki import is requested, make sure Anki and AnkiConnect are running.
4. Use the importer with the required endpoint and optional API key:

   ```powershell
   .\tools\Import-Dp800Anki.ps1 -RootPath .\dp800 -Endpoint 'http://127.0.0.1:8765/api/v1'
   ```

5. Use `-CleanTempFiles` only when the import completed and the temporary files are no longer needed. Use `-KeepTempFiles` when troubleshooting an import.

The importer can pause for Anki confirmation dialogs. Close the dialog when prompted before continuing.
