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
