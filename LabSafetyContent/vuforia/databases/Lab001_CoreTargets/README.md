# Lab001_CoreTargets

First real-lab Vuforia Device Database for the MVP.

## Intended Use

- first landing laboratory
- selected high-quality Image Targets
- multiple targets can map to the same equipment item

## Current Targets

All current targets map to `four_axis_001`:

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
