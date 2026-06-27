# Runtime Export Drafts

These files are generated from `LabSafetyContent/labs/` for Unity runtime import testing.

Do not automatically copy this draft over `Assets/LabSafety/Data/Resources/LabSafetyEquipmentCatalog.json`.
Most equipment records still have no Vuforia target names, so importing the full draft directly would add devices that cannot be scanned yet.

Recommended use:

1. Build or update Vuforia targets for a selected equipment item.
2. Add the target names to that equipment folder's `equipment.json`.
3. Run `python3 LabSafetyContent/tools/build_content_indexes.py`.
4. Copy only the reviewed, target-ready equipment records into the Unity runtime catalog.

- Draft catalog: `lab_001_main_lab_equipment_catalog_draft.json`

Current Unity catalog policy:

- `four_axis_001` is scan-ready because its Vuforia targets are already present in `Lab001_CoreTargets`.
- `beltsanding_001` and `cncengraving_001` may appear in Unity as `isReferenceOnly` entries for materials preview and controlled AI comparison.
- Reference-only entries must not count toward certificate progress and should not be treated as scan-ready until Vuforia target names and teacher review are complete.
