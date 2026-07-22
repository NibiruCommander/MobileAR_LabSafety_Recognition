# Lab 001 Beacon Fingerprint Data Collection

## Purpose

The six iBeacons provide coarse absolute position fixes. Vuforia Device Tracking provides continuous relative movement between fixes. A radio map improves absolute BLE positioning in the metal-filled laboratory where a single path-loss formula is not reliable.

## Collection Setup

- Use the same iPhone and the same app build for one complete session.
- Hold the phone in normal navigation posture at chest height, screen facing the user.
- Keep the body behind the phone rather than between the phone and a beacon.
- At each reference point, stand still for 30 seconds and retain at least 30 scan frames.
- Repeat each point facing two opposite directions. Store the direction as a separate reference point if the RSSI vector differs materially.
- Record all six beacon values in every scan frame. Use `-100 dBm` for a beacon that was not detected in that frame; do not silently remove missing values.
- Record the beacon installation height and the typical phone height once for the session.

## Automated Field Workflow

Manual spreadsheets are no longer required for normal collection:

1. In Unity, select `Lab Safety > Start BLE Calibration Receiver`. This starts the isolated calibration service on port `8002`; the speech service remains on port `8000`. Keep the Mac and iPhone on the same Wi-Fi.
2. Export the iOS app with `Development Build` enabled. Production builds intentionally hide calibration controls.
3. Open Emergency Navigation and tap `定位采集`.
4. Tap `在地图选择位置`, then tap the exact measured standing point on the expanded map.
5. Tap `开始 30 秒采集` and stand still in normal navigation posture. The app records every iBeacon payload and all six anchors automatically.
6. The phone calculates mean, median, standard deviation, sample count, frame coverage, heading, device model, and timestamps.
7. Every session is saved under the phone's persistent data directory. Upload failures remain as `.pending.json` and retry when the calibration component starts again.
8. The local FastAPI receiver stores the raw session under `Backend/data/beacon_calibration/`. A sample is imported into `beaconFingerprints` only when both the phone and Mac quality gates accept it.

The quality gate currently requires at least 20 payload frames, at least 12 readings from each covered beacon, at least four covered beacons, and at least four beacons with RSSI standard deviation no greater than 10 dB. Rejected sessions remain available for diagnosis and never modify the positioning model.

After an accepted upload, Unity detects the map JSON change automatically. Commit accepted fingerprints only after running map validation and reviewing the point coordinates.

## Minimum Reference Points

Collect at least 15 walkable positions. Prioritize:

1. Directly beside each of D2, D3, 39, 49, 46, and 52.
2. The far-left belt-sander aisle where beacon 39 currently fails to pull the estimate left.
3. Both sides of the central table group.
4. The walkable side of the central stair/measuring-platform area.
5. The corridor between beacon 52 and D3.
6. The two emergency exits and the main aisle turns.

Reference points should normally be 2-3 metres apart. Add more points near metal machines and locations where the current estimate is systematically biased.

## JSON Shape

Add measured points to `beaconFingerprints` in `lab_001_main_lab_map_draft.json`:

```json
{
  "id": "fp_left_belt_sander_east",
  "displayName": "Left belt-sander aisle, facing east",
  "mapX": 1.2,
  "mapY": 7.4,
  "signals": [
    {
      "uuid": "01122334-4556-6778-899A-ABBCCDDEEFF0",
      "major": 256,
      "minor": 1024,
      "meanRssi": -76.4,
      "medianRssi": -76,
      "standardDeviation": 4.2,
      "sampleCount": 30
    }
  ]
}
```

Every reference point should contain one signal object for each of the six beacons. The runtime uses differential weighted K-nearest-neighbour matching, so a uniform receiver-gain difference between phones is removed before comparing the signal pattern.

## Height Calibration

The 1 m calibration distance is the straight three-dimensional distance from the phone antenna to the beacon, not only floor distance. For elevated beacons, raise the phone to beacon height for the 1 m measurement. For operational 2 m and 4 m measurements at normal phone height, record both horizontal floor distance and vertical height difference.

The current navigation profile assumes a typical receiver height of 1.30 m:

| Beacon | Installation height | Vertical separation | RSSI at 1 m |
| --- | ---: | ---: | ---: |
| D2 | 1.60 m | 0.30 m | -64 dBm |
| D3 | 2.35 m | 1.05 m | -61 dBm |
| RFstar 39 | 1.85 m | 0.55 m | -69 dBm |
| RFstar 49 | 1.45 m | 0.15 m | -64 dBm |
| 46 | 2.64 m | 1.34 m | -64 dBm |
| 52 | 2.64 m | 1.34 m | -66 dBm |

The map stores `installationHeightMeters` and `receiverHeightMeters`. The loader derives the vertical separation, then the range model converts three-dimensional radio distance into horizontal floor distance:

`spatialDistance = 10 ^ ((referenceRssi - measuredRssi) / (10 * pathLossExponent))`

`horizontalDistance = sqrt(max(spatialDistance^2 - verticalSeparation^2, 0.2^2))`

## Visual Localization Upgrade

The preferred final architecture is:

1. BLE fingerprinting supplies an initial location and occasional global corrections.
2. Vuforia Device Tracking supplies continuous movement and heading between BLE corrections.
3. A Vuforia Area Target, generated from a LiDAR scan of the laboratory, supplies visual relocalization to the measured floor-plan coordinate system.
4. Existing equipment Image Targets remain fallback visual anchors in areas where the Area Target is temporarily lost.

Do not add AR Foundation to the current camera scene merely to obtain visual odometry. Vuforia already owns the AR camera and Device Pose Observer; a second AR camera stack would duplicate tracking and complicate iOS lifecycle management.
