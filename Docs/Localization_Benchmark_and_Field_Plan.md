# BLE + Visual Localization Benchmark and Field Plan

## Evidence boundary

The localization pipeline separates three kinds of data:

1. Ground truth:
   - The map coordinates selected by the tester at each checkpoint.
   - The measured installation coordinates and heights of the six beacons.
2. Sensor observations:
   - UUID, major, minor, RSSI, timestamps, camera world pose, gyroscope heading, and compass heading.
3. Derived values:
   - iBeacon `distanceMeters`, map position, confidence, fingerprint ID, and fused heading.

Derived values must never be treated as ground truth.

## Frozen data split

- Training set: 30 fingerprint captures at 15 unique map positions.
- Validation set: `route_validation_20260724_062416`, containing 19 labelled checkpoints.
- Unlabelled diagnostics:
  - `diagnostic_20260724_062126`
  - `diagnostic_20260724_073341`

The validation checkpoints are not imported into `beaconFingerprints`.
`Tools/import_validation_fingerprints.py` now exports a validation-only
candidate file and cannot modify the training map. The model loader also rejects
IDs beginning with `validation_`, entries carrying
`sourceValidationSessionId`, and any entry whose `datasetRole` is not
`training`.

The historical diagnostic session `diagnostic_20260724_073341` contains 153
matches to validation-derived references from an older build. It is explicitly
marked contaminated and may be used only to diagnose motion and sensor
behavior, never as independent accuracy evidence. The current map contains 30
training captures and zero validation-derived fingerprints.

## Current measured baseline

| Metric | Recorded runtime |
|---|---:|
| Median position error | 3.61 m |
| P90 position error | 6.37 m |
| Mean position error | 3.80 m |
| Maximum position error | 8.26 m |
| Coarse 3 x 2 zone accuracy | 39.3% |
| Route teleports >= 2 m | 48 |
| Mean reported heading error | 90.0 degrees |

The heading result is not a clean sensor benchmark because the old collector
assumed the user faced the direction travelled from the previous checkpoint.
The old fused heading also covered only 4.7 degrees while expected headings
covered most of a full rotation. The new build records raw gyroscope, compass,
and camera headings separately.

## Training consistency

Leave-one-orientation-out replay tests whether one heading capture can be
localized using the other heading captures:

- Median error: 3.96 m.
- Same-position recovery within 0.5 m: 9/30 (30%).
- Beacon 46 (minor 43504) distance-to-RSSI correlation: approximately -0.29.
- The other beacons have stronger but still imperfect distance-to-RSSI
  correlations, approximately -0.71 to -0.88.

The fingerprint library therefore does not yet support reliable continuous
absolute coordinates by itself. Body shielding, orientation, metal equipment,
missing packets, and multipath all contribute.

## Candidate decision

Five offline BLE candidates were compared on the same independent route. None
passed the accuracy, continuity, and convergence-latency gates together.

| Algorithm | Median | P90 | Zone accuracy | Teleports | 4 m convergence |
|---|---:|---:|---:|---:|---:|
| Recorded runtime | 3.61 m | 6.37 m | 39.3% | 48 | 68.4%, median 0.92 s |
| Robust hybrid BLE | 3.13 m | 5.83 m | 44.9% | 94 | 73.7%, median 1.74 s |
| Orientation-robust zone fingerprint | 5.31 m | 8.55 m | 30.7% | 254 | 47.4%, median 7.85 s |
| Map-constrained zone fingerprint | 5.26 m | 8.35 m | 30.7% | 258 | 52.6%, median 6.76 s |
| Temporal zone consensus, BLE-only | 5.30 m | 10.37 m | 22.1% | 8 | 31.6%, median 8.40 s |
| Training-selected bounded BLE correction | 3.61 m | 7.07 m | 39.5% | 0 | 78.9%, median 1.88 s |

The temporal BLE-only candidate demonstrates the main tradeoff: it can hide
jumps, but it holds or slowly moves an already incorrect location. Lower jump
count alone is not evidence of better positioning. The bounded candidate
eliminates two-metre jumps but worsens P90 accuracy and convergence time, so it
is also rejected. All five candidates remain
offline-only.

The bounded candidate's fingerprint/centroid weight is selected only with
leave-one-capture-out training replay. Validation coordinates are not read
during parameter selection.

## Runtime fusion architecture

The production direction is:

1. Acquire an initial absolute position only after stable fingerprint consensus
   or a reliable close-beacon lock.
2. Track continuous movement with camera visual-inertial odometry.
3. Treat BLE as a low-frequency correction, not as the per-frame position.
4. Require repeated confirmation before accepting a correction into a different
   coarse map zone.
5. Keep RSSI path-loss ranging limited to startup fallback and proximity checks.
6. Rebase the visual map origin after an accepted absolute correction instead of
   replacing the visual trajectory.
7. During relative tracking, use the AR camera pose as the visual heading
   reference, with gyroscope fallback. Use CoreLocation heading only to provide
   a slowly corrected absolute north reference.
8. Compute the world-to-map transform from the current AR camera world heading
   and current calibrated map heading. Never assume the gyroscope and camera
   world frames share the same zero yaw.

The current Vuforia Device Tracker supplies the relative camera trajectory used
by this design. The labelled 19-point validation session predates raw camera
pose collection, so VIO absolute accuracy cannot be replayed against ground
truth yet. The new collector records camera pose, raw gyro, raw compass, and
fused heading separately.

## Visual absolute anchors

The project now contains a disabled-by-default visual localization anchor
framework. It only activates for entries explicitly enabled in:

`Assets/LabSafety/Data/Resources/Localization/VisualLocalizationAnchors.json`

Each enabled target requires:

- The exact Vuforia target name.
- The measured map coordinate of the physical image center.
- The map bearing faced by the image front.
- Verification of the target-local right and forward signs.
- A maximum reliable recognition distance.

The existing equipment targets identify equipment but do not yet include these
measured installation transforms. They are therefore not used as position
anchors. A recognized target must never snap the user to the machine center.
Three or four dedicated QR/image anchors at separated, visually accessible
locations are sufficient for the first visual-relocalization experiment.

## Automated workflow

After a validation session uploads, the Mac now generates:

- `<session>.json`: raw labelled session.
- `<session>.report.json` and `.report.md`: ground-truth accuracy, drift,
  continuity, convergence, RSSI stability, and heading metrics.
- `<session>.benchmark.json` and `.benchmark.md`: frozen training/validation
  split, training consistency, candidate comparison, and deployment gates.

Every benchmark also contains an evidence-quality gate. A BLE benchmark
requires at least eight checkpoints, a median of eight recorded samples per
checkpoint, at least 90% valid raw BLE coverage, finite ground-truth
coordinates, and monotonic route timestamps. A fusion benchmark additionally
requires at least 80% raw gyroscope and AR camera-pose coverage. Heading
evaluation additionally requires at least three checkpoints with known facing
directions.

The historical 19-point route passes the BLE evidence gate but fails the fusion
and heading gates because its raw gyroscope and camera-pose coverage are both
zero. It remains valid BLE baseline evidence and cannot approve a VIO or
heading change.

For a new sensor-complete route, the benchmark automatically replays a pure VIO
baseline. The first labelled checkpoint is its only absolute map anchor. Every
later ground-truth coordinate is scoring-only and is never read by the pose
estimator. The VIO candidate must independently improve median error, P90
error, jump count, and convergence latency before the report can approve it for
integration.

Manual replay is also available:

```bash
Backend/.venv/bin/python Tools/run_localization_benchmark.py \
  Backend/data/localization_validation/<session>.json
```

Unlabelled diagnostics can be analyzed without pretending they contain ground
truth:

```bash
Backend/.venv/bin/python Tools/analyze_localization_diagnostics.py \
  Backend/data/localization_diagnostics
```

## Beacon signal calibration

The project now fits each beacon independently instead of assigning one common
RSSI calibration to all hardware:

```bash
Backend/.venv/bin/python Tools/fit_beacon_signal_models.py \
  --manual \
  LabSafetyContent/labs/lab_001_main_lab/localization/beacon_distance_calibration_20260714.json
```

The fit uses three-dimensional phone-to-beacon distance. The labelled
fingerprint set and the manually measured 1 m, 2 m, and 4 m set remain separate
so that one can expose inconsistencies in the other.

| Beacon | Current A / n | Manual distance fit | Fingerprint fit | Range decision |
|---|---:|---:|---:|---|
| D2 | -64 / 1.50 | -63.2 / 1.80 | -58.3 / 1.77 | Manual model is usable |
| D3 | -61 / 1.80 | -62.6 / 0.88 | -62.3 / 1.62 | Bootstrap only; remeasure |
| FA39 | -69 / 1.75 | -67.3 / 2.00 | -68.5 / 1.18 | Manual model is usable |
| FA49 | -64 / 1.55 | -63.9 / 1.59 | -58.1 / 2.38 | Manual model is usable |
| 46 | -64 / 1.70 | No manual set | -70.5 / 0.55 | Do not use for ranging |
| 52 | -66 / 1.70 | No manual set | -62.7 / 1.61 | Bootstrap only; remeasure |

`A` is the expected RSSI at one metre and `n` is the path-loss exponent.
Models with weak distance correlation or an implausible exponent are rejected
from range positioning and trilateration even when their signal can still help
fingerprint matching.

Changing the beacon's advertised `RSSI@1m` does not change raw RSSI. It changes
the calibrated transmit-power field used by CoreLocation to report its
approximate `accuracy` distance. Unity separately recalculates range from raw
RSSI and the map anchor's `referenceRssiAtOneMeter` and `pathLossExponent`.
Device and map values should agree, but neither value can remove multipath.

### Targeted signal collection

Before capturing, set all six beacons to the same transmit power and advertising
interval. For the experiment use `0 dBm` and `300 ms`. Keep the phone at
approximately 1.3 m height in portrait orientation. At every point capture one
30-second session facing the target beacon and one with the phone/user facing
away from it.

The following map points are walkable under the measured obstacle model:

| Target | Horizontal distance | Map coordinate | Direction from beacon |
|---|---:|---:|---|
| D3 | 1 m | (17.40, 11.04) | West |
| D3 | 2 m | (16.40, 11.04) | West |
| D3 | 4 m | (14.40, 11.04) | West |
| 52 | 1 m | (14.69, 7.65) | North |
| 52 | 2 m | (14.69, 8.65) | North |
| 52 | 4 m | (14.69, 10.65) | North |
| 52 | 6 m | (14.69, 12.65) | North |

Beacon 46 is mounted at `(8.00, 4.95)` inside the mapped stair obstacle. A
person cannot occupy a clean one-metre ring around it, so installed-position
data cannot reliably determine its one-metre reference. Temporarily bench-test
46 in open space at the same height as the phone for its advertised
`RSSI@1m`. After reinstalling it, retain it as a fingerprint/zone feature and
do not enable range or proximity snapping unless a later installed-position
fit becomes physically plausible.

No manual spreadsheet is required. The existing calibration recorder stores
raw RSSI and known map coordinates. After upload, rerun the signal-model tool;
it derives three-dimensional distance from the map coordinate and installation
height and reports whether each beacon is usable for ranging.

## Minimum next field validation

Use `Lab Safety > Build iOS Localization Validation` in Unity. This command
always generates a Development Build with debugging enabled, so the validation
entry and raw sensor diagnostics cannot be accidentally omitted. Open the
generated `Unity-iPhone.xcodeproj` in Xcode and install it on the iPhone.

Keep Unity and the BLE receiver running on the Mac. One phone route is
sufficient for the next decision. Do not collect more training fingerprints
before this validation route; the next report must first separate
sensor/heading defects from fingerprint coverage defects.

Visit these eight representative checkpoints in order:

| Point | Map coordinate | Purpose |
|---|---:|---|
| V01 | (7.12, 4.88) | Central-left transition |
| V02 | (9.62, 7.88) | Central open area |
| V03 | (14.62, 6.62) | Near beacon 52 |
| V04 | (18.12, 11.38) | Near D3 / upper-right |
| V05 | (4.38, 11.38) | Near beacon 39 |
| V06 | (0.38, 9.12) | Left-wall failure area |
| V07 | (0.38, 2.62) | Lower-left / D2 coverage |
| V08 | (13.62, 2.12) | Lower-right / beacon 49 |

At each point:

1. Select the exact map coordinate.
2. Face the direction just walked, as shown by the app.
3. Tap Check In.
4. Hold the phone normally and stand still.
5. The app automatically ignores the first 3 seconds and records the next 12
   seconds.

Walk normally between points. Do not return Home, restart the app, manually set
the blue point, or rotate solely to improve RSSI during this validation route.

### Phone sensor preflight

The Development Build shows a live sensor preflight line in the ground-truth
check-in panel. `Check In` is enabled only when all of these are true:

- A BLE diagnostic frame arrived during the last three seconds.
- The frame contains a raw BLE payload or a matched strongest beacon.
- Raw gyroscope heading is available.
- AR camera heading is available.
- The recent diagnostic frame rate is at least 0.5 Hz.

Compass availability and the absolute map-heading lock are displayed but do not
block capture. They are test outputs: a metal-disturbed compass or a heading
lock that never stabilizes must remain visible in the report instead of
preventing the route from being collected.

Wait until the panel says `传感器预检通过` before selecting the first point. If
the check-in button remains disabled, the same panel names the missing sensor.
Do not continue a route by repeatedly tapping while the preflight is red; doing
so would produce a validation set that cannot distinguish BLE error from a
missing VIO or gyroscope stream.

## Additional training only if the next report requires it

Do not repeat all 15 training positions yet. If the next report confirms that
the gyroscope and visual trajectory are valid but initial zone selection remains
weak, collect 30-second calibration sessions at only the failure regions. Use
four headings at each selected position (approximately 0, 90, 180, and 270
degrees). These captures become training candidates; a separate route remains
the validation set.

## Practical accuracy limit

The present evidence does not support sub-meter BLE-only positioning in this
metal laboratory. The immediate engineering target is stable zone selection and
approximately 2-3 m absolute initialization, followed by continuous visual
tracking. Reliable 1-2 m navigation throughout the room is more likely to
require periodic visual absolute anchors, such as existing Vuforia equipment
targets or dedicated QR/image anchors, in addition to BLE and visual-inertial
tracking.

This work can support a research evaluation when the final report compares
baselines, ablations, independent validation routes, orientation robustness,
continuity, latency, and failure cases. The current result is an experimental
system and evaluation framework, not yet evidence of a novel localization
algorithm.
