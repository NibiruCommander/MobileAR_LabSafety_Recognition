# HKUST(GZ) Smart Lab Implementation Pack

This folder turns the latest Smart Lab proposal into concrete implementation and
data-collection work for the Unity MVP.

Current target:

- Lab: `lab_001_main_lab`
- Deployment focus: Red Bird Workshop / current workshop landing scenario
- First rollout devices: `machining_center_001`, `beltsanding_001`, `cncengraving_001`
- Platform direction: AI tutor + AR training + digital certificate + management export

Recommended order:

1. Use `teacher_sync_checklist.md` with the advisor, senior student, and lab owner.
2. Fill `templates/equipment_rollout_tracker.csv` for the first 2-3 devices.
3. Fill `templates/safety_facilities.csv` and `templates/map_nodes.csv` from the real lab.
4. Review `admission_policy_draft.md` and decide what unlocks the certificate.
5. Use `ai_rag_scope_policy.md` to keep AI answers inside approved equipment material.
6. Use `management_export_schema.md` as the temporary data interface before a real backend exists.

Do not treat draft quiz or draft SOP content as formal admission material until
the responsible teacher or lab owner has reviewed it.
