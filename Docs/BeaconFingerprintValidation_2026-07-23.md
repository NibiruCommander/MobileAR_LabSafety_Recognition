# BLE Fingerprint Validation - 2026-07-23

## Dataset

- Device: iPhone16,2
- Sessions: 30
- Unique map positions: 15
- Orientations per position: 2 opposite directions
- Frames per session: 30
- Beacons per session: 6
- Quality-gate result: 30 accepted, 0 rejected

At every position, the first capture faced the laboratory's normal forward
direction and the second capture faced Emergency Exit 1. The two captures are
treated as alternate body-attenuation signatures for one coordinate, not as
two independent position votes.

The accepted aggregate fingerprints are stored in
`Assets/LabSafety/Data/Resources/LabMaps/lab_001_main_lab_map_draft.json`.
Raw frame captures remain local under `Backend/data/beacon_calibration/` and are
not committed.

## Split-Half Repeatability

Each 30-frame session was divided into a 15-frame reference half and a
15-frame query half. The query was estimated against all reference halves.
Orientation variants at the same coordinate were collapsed before K-nearest
neighbour weighting.

For K=3:

- Mean position error: 1.61 m
- Median position error: 1.23 m
- 90th percentile error: 2.93 m
- Maximum error: 5.18 m
- Queries within 3 m: 27/30

K=1 had a lower mean error at sampled points but produced an 8.68 m maximum
error. K=3 was retained to reduce catastrophic single-fingerprint jumps.

## Range-Model Finding

RSSI-derived geometric range remained unreliable in the metal-filled lab.
The largest systematic errors were observed for RFstar_FA49 and beacon 46.
The runtime therefore gives the measured fingerprint estimate more fusion
weight and keeps geometric range as a weak supporting signal.

## Runtime Parameters

- Unique-position fingerprint neighbours: 3
- Minimum matched beacons: 4
- Maximum accepted differential RSSI error: 9 dB
- Minimum fingerprint confidence: 0.30
- Fingerprint fusion weight: 0.72-0.92, confidence dependent
- Map-north yaw offset: 47.5 degrees, robust median of the paired field headings
- Runtime BLE correction speed limit: 2.4 m/s

The paired heading offsets had a standard deviation of about 12.4 degrees,
which is consistent with local magnetic distortion around metal equipment.
The global offset removes the systematic map rotation error; AR/VIO heading
is then retained between BLE updates so local compass noise does not repeatedly
rotate the tracking frame.

These figures measure repeatability at collected points. Final accuracy must
be measured at separate validation positions that were not used for
fingerprint collection.
