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

- `machining_center_001` is scan-ready through legacy `four-axis_001_*` target names.
- `beltsanding_001` and `cncengraving_001` are scan-ready in the current Unity catalog.
- First-rollout entries still require teacher review before they become formal admission content.
