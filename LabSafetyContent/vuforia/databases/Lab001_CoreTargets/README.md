# Lab001_CoreTargets

First real-lab Vuforia Device Database for the MVP.

## Intended Use

- first landing laboratory
- selected high-quality Image Targets
- multiple targets can map to the same equipment item

## Current Targets

These legacy target names now map to `machining_center_001`:

```text
four-axis_001_back
four-axis_001_face1
four-axis_001_face2
four-axis_001_front
four-axis_001_left1
four-axis_001_left2
four-axis_001_right
four-axis_001_right2
```

These targets map to `beltsanding_001`:

```text
beltsanding_001_back
beltsanding_001_face
beltsanding_001_left
beltsanding_001_right
beltsanding_001_up
```

These targets map to `cncengraving_001`:

```text
cncengraving_001_back
cncengraving_001_face
cncengraving_001_front
cncengraving_001_left
cncengraving_001_left02
cncengraving_001_right
```

Keep the legacy `four-axis_001_*` names in Vuforia. They are recognition target
IDs, not the student-facing equipment name.

## Target Naming

```text
<equipment_id>_<view_or_part>
```

Examples:

```text
centrifuge_001_front
centrifuge_001_panel
spectrometer_001_label
```

## Unity Runtime Files

After importing the downloaded Unity package, Unity should contain:

```text
Assets/StreamingAssets/Vuforia/Lab001_CoreTargets.dat
Assets/StreamingAssets/Vuforia/Lab001_CoreTargets.xml
```

Keep archived copies here:

```text
LabSafetyContent/vuforia/databases/Lab001_CoreTargets/exported_runtime/
```
