# Vuforia Database Workflow

Keep Vuforia source archives and notes here. Unity runtime database files still
need to be imported into `Assets/StreamingAssets/Vuforia/`.

## Recommended Database Strategy

Start with one Device Database for the first real lab:

```text
Lab001_CoreTargets
```

Put the first 20-50 high-quality Image Targets here. This is simpler for the MVP
and easier to manage in Unity.

Split into multiple databases later only when there is a clear reason:

- many labs with separate deployment schedules
- very large target count
- different permissions or content ownership
- separate test/prod target sets
- performance or loading-time issues

Example later split:

```text
Lab001_CoreTargets
Lab001_InstrumentRoomTargets
Lab002_ChemistryTargets
```

## How To Add Targets

1. Choose selected photos from each equipment folder's `images/recognition/`.
2. Upload them to Vuforia Target Manager as Image Targets.
3. Use stable target names, e.g. `centrifuge_001_front`.
4. Prefer 4-5 star target ratings.
5. Download the database as a Unity package.
6. Import the package into Unity.
7. Confirm Unity generated:

```text
Assets/StreamingAssets/Vuforia/<DatabaseName>.dat
Assets/StreamingAssets/Vuforia/<DatabaseName>.xml
```

8. Copy the downloaded source package or zip into this folder for archive.

## Database Archive Layout

```text
vuforia/databases/
  Lab001_CoreTargets/
    README.md
    source_uploads/
    downloads/
      Lab001_CoreTargets_2026-06-26.unitypackage
    exported_runtime/
      Lab001_CoreTargets.dat
      Lab001_CoreTargets.xml
```

## Target Count Guidance

Do not create one Vuforia database per equipment item at the beginning. That
adds management overhead without helping recognition stability.

For this MVP:

- one database per lab is the default
- multiple targets per equipment item are okay
- each target name must map back to one equipment ID

Recognition stability depends more on target quality, lighting, feature points,
and tracking behavior than on splitting databases.

