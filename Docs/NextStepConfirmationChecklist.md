# AR+AI Lab Safety Confirmation Checklist

Use this checklist before replacing demo data with real lab data.

## Mentor / Senior Student Confirmation

- Admission rule: what counts as passing lab access training?
- Existing materials: equipment list, SOP, safety quiz bank, emergency plan, floor plan.
- Training record: does the app need export, teacher review, or backend approval?
- Login identity: student ID, phone, national ID, visitor mode, or school SSO.
- Privacy boundary: do not collect phone or national ID until approved.
- First lab scope: lab name, room, equipment list, required vs. demo-only targets.
- AI boundary: can students ask free questions, or must answers stay inside reviewed materials?
- AI model/API: which provider, account, budget, and network/VPN requirement.
- Emergency navigation: fixed route acceptable for phase 1, or real floor plan required.
- School navigation: whether later integration is expected outside the lab.

## Data Replacement Checklist

- Replace `Assets/LabSafety/Data/Resources/LabSafetyEquipmentCatalog.json`.
- Keep equipment IDs stable once progress records depend on them.
- For each real equipment, provide target names, risk level, risk description, operation guide, precautions, emergency response, and quiz questions.
- Mark test-only records with `isDemoPlaceholder: true`.
- Keep official quiz questions fixed; do not generate formal quiz answers with AI.
