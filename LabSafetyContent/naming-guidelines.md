# Naming Guidelines

Use stable IDs. Do not use spaces, Chinese punctuation, WeChat image names, or
camera names such as `IMG_1234`.

## Lab IDs

```text
lab_001_main_lab
lab_002_chemistry_lab
lab_003_instrument_room
```

## Equipment IDs

Format:

```text
<equipment_type>_<number>
```

Examples:

```text
centrifuge_001
pcr_001
spectrometer_001
autoclave_001
fume_hood_001
```

## Photo Names

Format:

```text
<equipment_id>_<purpose>_<angle_or_part>_<number>.jpg
```

Examples:

```text
centrifuge_001_recognition_front_01.jpg
centrifuge_001_recognition_panel_01.jpg
centrifuge_001_gallery_overview_01.jpg
centrifuge_001_annotation_emergency_stop_01.jpg
```

## Vuforia Target Names

Use the same stable ID style, because Vuforia target names are later matched to
Unity equipment IDs.

Examples:

```text
centrifuge_001_front
centrifuge_001_panel
pcr_001_front
fume_hood_001_warning_label
```

## Document Names

Examples:

```text
centrifuge_001_sop_v1.pdf
centrifuge_001_teacher_notes_v1.docx
centrifuge_001_faq_reviewed_v1.md
```

## Versioning

When a teacher reviews or updates content, keep the previous file and add a
version suffix:

```text
quiz_reviewed_v1.json
quiz_reviewed_v2.json
faq_reviewed_v1.md
```

