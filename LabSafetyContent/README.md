# Lab Safety Content Library

This folder is the source content library for the real laboratory rollout.
Keep raw teacher materials, photos, reviewed quiz content, knowledge-base text,
and Vuforia database archives here.

Do not put this folder under `Assets/`. Unity should not automatically import
every raw PDF, Word document, or photo. Only selected runtime assets should be
copied into `Assets/` after processing.

## Recommended Workflow

1. Create one folder per real lab under `labs/`.
2. Create one folder per equipment item under that lab's `equipment/` folder.
3. Put raw materials in `source_docs/`.
4. Put recognition photos in `images/recognition/`.
5. Put UI/gallery photos in `images/gallery/`.
6. Convert reviewed text into `knowledge/`.
7. Put AI-generated quiz drafts and teacher-reviewed quiz files in `quiz/`.
8. Build Vuforia databases from selected recognition photos, then archive the
   downloaded database package under `vuforia/databases/`.

## Folder Layout

```text
LabSafetyContent/
  README.md
  naming-guidelines.md
  labs/
    lab_001_main_lab/
      lab_info.md
      map/
        floor_plan_placeholder.txt
        nodes.csv
        edges.csv
        facilities.csv
      equipment/
        equipment_template/
          equipment.json
          source_docs/
          images/
            recognition/
            gallery/
            annotation/
          knowledge/
            chunks.md
            faq.md
          quiz/
            quiz_draft.json
            quiz_reviewed.json
  vuforia/
    README.md
    databases/
```

## What Goes Into Git

Good to commit:

- text templates
- reviewed markdown content
- JSON/CSV metadata
- Vuforia `.dat` and `.xml` runtime databases
- selected compressed JPG/PNG recognition images

Use Git LFS for:

- photos
- videos
- PDFs
- Word documents
- Vuforia `.dat`
- models and audio

The project already tracks common image, video, and `.dat` files with Git LFS.

## Unity Runtime Import Rule

Keep source content here. Copy only runtime-ready assets into Unity:

- Vuforia runtime databases: `Assets/StreamingAssets/Vuforia/`
- equipment catalog JSON: `Assets/LabSafety/Data/Resources/`
- UI images that Unity must render: `Assets/LabSafety/Resources/` or a later
  dedicated content folder

For the latest HKUST(GZ) Smart Lab implementation work, start with:

- `smartlab/README.md`
- `smartlab/teacher_sync_checklist.md`
- `smartlab/implementation_gap_matrix.md`

These files translate the proposal into actionable data collection, review, and
admission-management tasks.
