# Mirror source-of-truth CSV files

Use this procedure when the user requests synchronization from CSV files to Anki.
The CSV wins for managed field contents and note membership.
Removed entries must disappear from the managed Anki scope after a successful sync.
Do not modify the CSV to match changes made in Anki.
Do not run this procedure merely because the user requests an export or ordinary import.
AnkiWeb `sync` does not perform this reconciliation.

## Establish ownership and identities

Read every selected CSV completely before any collection writes.
Parse Anki metadata and records with a CSV parser.
Reject malformed records, duplicate source identities, missing required fields, and incomplete reads.
Use the declared `#guid column` rather than assuming that the first column always contains a GUID.
Use the topic tag from `#tags`, not an inferred filename tag.
Use the CSV's immediate containing folder name as the target deck.
Preserve its spaces and wording rather than converting it to a tag or filename style.
Do not prepend ancestor folders or construct a `::` deck hierarchy.
For example, `design_implement_constraints_cloze.csv` maps to the deck `Design and implement database objects with SQL`.
Resolve the folder-derived deck name with `list_decks` and discover the exact note type.
Basic and Cloze CSVs in the same folder share that deck.
If metadata or a saved mapping names another deck, ask before changing destinations or moving existing cards.
Preserve source metadata, GUIDs, HTML, and cloze syntax.

Define each managed scope by topic tag, deck selection, and note type.
Make deck selection explicit, including whether it includes subdecks.
Exclude subdecks by default for the folder-derived deck.
Make sure that the topic tag belongs to this source group before treating unmatched notes as removable.
If unrelated notes share that scope, ask for a narrower ownership rule.
Do not add an ownership field or change model schemas to solve this problem.

Basic and Cloze files commonly share a topic tag but use different note types.
Never subtract one file's IDs from the entire topic-tag result.
If multiple CSVs share a scope, use the union of their rows as its desired state.
Include the other sources in that scope before calculating deletions.
If the user excludes a source, preserve its known notes and exclude them from deletion candidates.
If ownership cannot be separated, stop and ask.
Do not treat a missing, unreadable, or unselected CSV as an empty file.
For an intentionally empty CSV, ask before deleting every note in its managed scope.

Use source GUIDs as stable CSV identities when present.
Use Anki's numeric note IDs only for MCP calls.
Do not use row numbers, row order, counts, or content hashes as stable identities.
A content hash changes when a note changes.
If a source has no stable identity column, establish an explicit persistent mapping before destructive synchronization.
If an identity change cannot be distinguished from removal and addition, ask before proceeding.

### Persist the mapping

Use an existing trusted mapping when available.
Otherwise, save a UTF-8 JSON sidecar named `<csv-filename>.anki-sync.json` beside each managed CSV.
For example, use `design_implement_tables.csv.anki-sync.json`.
This sidecar is transfer state, not another source of note content.
Do not create a sidecar while merely editing this skill.

Record the source path, collection identity, target deck selection, topic tag, and note type.
Use an established collection or profile identifier, or ask for a user-supplied label if none is available.
For each entry, record its source identity, numeric Anki note ID, and last synchronized full field values.
Record Anki's GUID separately if the server returns it.
Never claim that a CSV GUID equals Anki's internal GUID merely because the mapping associates them.
Do not apply numeric IDs from another collection.
If the collection was replaced or the mapping is stale, re-establish identities before writing.

Keep removed source entries in the mapping until their deletion is confirmed.
Save successful additions and updates promptly so a partial failure does not lose their identities.
Write the sidecar through a temporary sibling file and replace it only after parsing the complete JSON.
Retain the previous valid state if saving fails.
If state cannot be saved reliably, stop before deletion and report the incomplete sync.
Do not discard mappings for failed or unresolved operations.

### First-time matching

If available, compare genuine returned Anki GUIDs against source GUIDs first.
Otherwise, use a trusted sidecar mapping.
Make sure that each mapped numeric ID still refers to the intended note type and managed scope.
If a mapped note moved or lost its topic tag, do not silently treat it as a new note.
Ask before restoring its membership or changing its destination.

For an unmapped source, compare full parsed field values against complete Anki records.
Use only unique, one-to-one matches.
An unchanged, unique first field can identify an existing note whose other fields changed.
Do not use fuzzy text, excerpts, or approximate similarity to authorize deletion.
If multiple notes match, stop and resolve the ambiguity.
If unmatched source rows and unmatched Anki notes could represent edited notes, ask for their identity mapping.
Do not turn that ambiguity into automatic delete-and-recreate operations.
Do not delete unmatched existing notes until every source row has a reliable identity or a proven creation plan.

The inspected `add_notes` tool cannot set Anki's internal GUID.
For new MCP-created notes, persist the returned numeric ID against the unchanged CSV identity.
Explain that this preserves the transfer mapping, not Anki's internal GUID.
If native GUID-preserving creation is required, use native text import and then establish the mapping.
Do not regenerate source GUIDs.

## Reconciliation procedure

1. Establish the complete source groups, ownership rules, and trusted identity mappings.
2. Retrieve all matching Anki IDs with paginated `find_notes`, then retrieve complete records with `notes_info`.
3. Build an identity-based plan for additions, updates, unchanged notes, and deletions.
4. Preview updates with `update_notes(dry_run: true)` and deletions with `delete_notes(dry_run: true)`.
5. Apply additions and updates, then persist every successful identity mapping.
6. Re-read the sources and collection before applying the planned deletions.
7. Delete only the confirmed surplus note IDs with `confirmDeletion: true`.
8. Retrieve the full managed scope again and compare identities, contents, and counts.
9. Save the reconciled mapping and report the result for each source and topic.

For example, search the selected deck and topic:

```json
{
  "query": "deck:\"Design and implement database objects with SQL\" tag:design_implement_constraints",
  "limit": 500,
  "offset": 0
}
```

Use actual discovered names and tags.
Read every page before calculating counts or differences.
Filter complete records by the exact topic tag and intended note types.
Apply the declared deck selection rather than assuming that a deck search excludes subdecks.
Count distinct numeric note IDs, not returned cards.
Complete fields are required for content comparison.
Do not use `excerpt_chars`.

Let `desired_ids` contain all resolved numeric IDs for current CSV entries in a managed scope.
Let `actual_ids` contain all Anki note IDs owned by that same scope.
After successful additions, deletion candidates are `actual_ids - desired_ids`.
Changed contents under an existing identity require an update, not deletion.
Rows without an existing identity require creation only after first-time matching rules are satisfied.
Leave review history and scheduling intact for existing notes.
Use the CSV's managed field values for updates.
Preserve unrelated tags and make sure that required source tags remain present.
If `tag_add` is needed, pass tags as a space-separated string.

Cross-reference counts before and after the plan:

- Record CSV row counts per file and desired counts per managed scope.
- Record actual distinct note counts by topic tag and note type.
- Sum Basic and Cloze source counts for the combined managed topic count.
- Make sure that planned actual counts equal `before + created - deleted`.
- Compare identity sets and every managed field even when the counts already agree.

For example, removing one row and adding another leaves the count unchanged.
The removed identity still requires deletion, and the new identity still requires creation.
If a topic spans several decks or source groups, distinguish managed counts from the global tag count.
Report excluded notes separately rather than forcing an unrelated global count to match.

## Deletion safeguards and recovery

A request to mirror the established source scope includes deletion of proven removed entries.
Show the deletion preview before writing.
If scope or deletion impact is unclear, ask for confirmation before proceeding.
Do not interpret a generic AnkiWeb sync request as permission to delete notes.

Example arguments for a deletion preview:

```json
{"notes": [1234567890123], "dry_run": true, "confirmDeletion": false}
```

Example arguments for the corresponding authorized deletion:

```json
{"notes": [1234567890123], "dry_run": false, "confirmDeletion": true}
```

Use actual reconciled note IDs, not example values.
Inspect `deletedCount`, `cardsDeleted`, and `notFoundCount` from the preview and write.
Deletion permanently removes each note and all associated cards.
This includes cards outside the selected deck.
If such cards exist, explain that wider impact and obtain permission before deleting the note.
If card placement cannot be established, resolve that uncertainty before deletion.

Do not delete if parsing, pagination, identity matching, additions, updates, or mapping persistence fails.
If the CSV or collection changed after planning, recompute the plan before deletion.
If an addition is skipped as a duplicate, reconcile the existing note instead of treating the skip as creation.
After a timeout or partial failure, retrieve the actual collection state before retrying.
Never retry a successful creation blindly.
Do not treat `notFoundCount` as proof of a successful deletion.
Re-read the collection and reconcile the missing IDs.

Final success requires one-to-one source mappings, equal managed identity sets, matching field contents, and matching counts.
Report added, updated, unchanged, deleted, skipped, and failed notes.
Report deleted card counts separately from deleted note counts.
If any requirement fails, report an incomplete sync rather than success.
Run AnkiWeb `sync` only when separately authorized, and follow the skill's conflict safeguards.
