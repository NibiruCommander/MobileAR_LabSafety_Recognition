# Beacon Localization Integration Notes

This document explains how Bluetooth beacon data should enter the Unity emergency navigation system.

The Unity side already owns the lab map, exits, facilities, route planning, AR overlay, and manual mock positions. The Bluetooth side does not need to calculate the route. It only needs to provide a stable estimate of where the user is, or enough beacon signal readings for Unity to estimate that position.

## Current Unity Entry Point

The integration class is:

`Assets/LabSafety/Scripts/BeaconLocalizationBridge.cs`

`EmergencyNavigationDemoUI` creates or finds this bridge automatically when the emergency navigation view starts:

```csharp
beaconLocalizationBridge = gameObject.GetComponent<BeaconLocalizationBridge>() ?? gameObject.AddComponent<BeaconLocalizationBridge>();
beaconLocalizationBridge.Initialize(userPoseProvider, mapData);
```

After the bridge receives a beacon estimate, it updates `UserPoseProvider`. The navigation UI then refreshes the current route from the user's new map position.

## Recommended Integration Levels

### Level 1: Area Estimate

Use this if the Bluetooth demo can only tell which area the user is in.

```csharp
beaconLocalizationBridge.ApplyAreaEstimate("mock_center_area", 0.75f);
```

This is coarse but useful for early testing. It means:

- user is likely near the selected map node
- confidence is between `0` and `1`
- Unity chooses a route from that area

### Level 2: Map Position Estimate

Use this if Bruce's demo can calculate an approximate coordinate on the lab map.

```csharp
beaconLocalizationBridge.ApplyMapPositionEstimate(8.5f, 6.2f, 0.8f);
```

This is the preferred target for the real version because route planning can start from an actual map coordinate.

### Level 3: Raw Beacon Readings

Use this if the Bluetooth scanner can provide several beacon ids and RSSI values. Unity can blend the known beacon anchor positions into a user position estimate.

Recommended for the real lab map: put the physical beacon anchors in `Assets/LabSafety/Data/Resources/LabMaps/lab_001_main_lab_map_draft.json` under `beaconAnchors`. Unity loads these anchors automatically with the map, so the scanner only needs to send readings.

Beacon anchor with a custom stable id:

```json
{
  "beaconAnchors": [
    {
      "beaconId": "beacon-exit-1",
      "labelEN": "Exit 1 Beacon",
      "labelCN": "一号出口信标",
      "mapX": 6.1,
      "mapY": 1.6,
      "hasMapPosition": true
    }
  ]
}
```

Beacon anchor with iBeacon fields:

```json
{
  "beaconAnchors": [
    {
      "uuid": "FDA50693-A4E2-4FB1-AFCF-C6EB07647825",
      "major": 1001,
      "minor": 1,
      "labelEN": "Center Beacon",
      "labelCN": "中心区信标",
      "mapX": 6.1,
      "mapY": 1.6,
      "hasMapPosition": true
    }
  ]
}
```

Beacon anchor linked to a coarse map node:

```json
{
  "beaconAnchors": [
    {
      "uuid": "FDA50693-A4E2-4FB1-AFCF-C6EB07647825",
      "major": 1001,
      "minor": 2,
      "nodeId": "mock_center_area"
    }
  ]
}
```

Use map coordinates when the installed position is known. Use `nodeId` only as a temporary coarse-location fallback.

`labelEN` and `labelCN` are optional but recommended. The expanded Mini Map uses these labels so the installed beacon can be checked visually without showing long UUID strings to the demo audience.

Manual code registration is still available for plugin experiments:

```csharp
beaconLocalizationBridge.RegisterBeaconAnchor("beacon-east-exit", 14.2f, 3.1f);
beaconLocalizationBridge.RegisterBeaconAnchor("beacon-center", 7.8f, 6.4f);
beaconLocalizationBridge.RegisterBeaconAnchor("beacon-west", 2.1f, 5.7f);

beaconLocalizationBridge.ApplyBeaconRssiReadings(
    new[] { "beacon-east-exit", "beacon-center", "beacon-west" },
    new[] { -68f, -54f, -81f }
);
```

RSSI values should normally be negative. A stronger signal is closer to zero, for example `-52` is stronger than `-80`.

If the scanner already estimates distance, use `BeaconSignalReading`:

```csharp
beaconLocalizationBridge.ApplyBeaconReadings(
    new BeaconSignalReading
    {
        beaconId = "beacon-center",
        rssi = -55f,
        distanceMeters = 2.4f,
        confidence = 0.8f
    }
);
```

### Level 4: JSON Payload from a Native Plugin

Use this if the Bluetooth scanner is implemented as an iOS or Android plugin and sends strings into Unity.

The Unity method is:

```csharp
beaconLocalizationBridge.ReceiveBeaconJsonPayload(json);
```

The same method can be called through `UnitySendMessage` if the bridge is attached to a named GameObject:

```text
UnitySendMessage("EmergencyNavigationCanvas", "ReceiveBeaconJsonPayload", json)
```

Raw RSSI payload:

```json
{
  "readings": [
    { "beaconId": "beacon-center", "rssi": -55, "confidence": 0.9 },
    { "beaconId": "beacon-east-exit", "rssi": -72, "confidence": 0.7 }
  ]
}
```

iBeacon RSSI payload:

```json
{
  "readings": [
    {
      "uuid": "FDA50693-A4E2-4FB1-AFCF-C6EB07647825",
      "major": 1001,
      "minor": 1,
      "rssi": -55,
      "confidence": 0.9
    }
  ]
}
```

Payload with anchor registration and readings:

```json
{
  "anchors": [
    {
      "beaconId": "beacon-center",
      "displayNameEN": "Center Beacon",
      "displayNameCN": "中心区信标",
      "mapX": 7.8,
      "mapY": 6.4,
      "hasMapPosition": true
    },
    {
      "beaconId": "beacon-east-exit",
      "displayNameEN": "East Exit Beacon",
      "displayNameCN": "东侧出口信标",
      "mapX": 14.2,
      "mapY": 3.1,
      "hasMapPosition": true
    }
  ],
  "readings": [
    { "beaconId": "beacon-center", "rssi": -55, "distanceMeters": 2.4, "confidence": 0.9 },
    { "beaconId": "beacon-east-exit", "rssi": -72, "distanceMeters": 5.8, "confidence": 0.7 }
  ]
}
```

Runtime `anchors` are shown on the expanded Mini Map immediately. This is useful when Bruce is trying different beacon placements before the final positions are written into the lab map JSON.

Direct map-position payload:

```json
{
  "hasMapPosition": true,
  "mapX": 8.5,
  "mapY": 6.2,
  "confidence": 0.8,
  "source": "Beacon Visual Fusion"
}
```

Direct area payload:

```json
{
  "nodeId": "mock_center_area",
  "confidence": 0.75,
  "source": "Beacon"
}
```

## Mock Beacon Anchors

For editor testing, Unity automatically creates mock beacon anchors for mock location nodes.

The default id format is:

```text
mock-beacon-<node id>
```

Examples:

```text
mock-beacon-mock_center_area
mock-beacon-mock_left_work_area
mock-beacon-mock_exit_1_area
mock-beacon-mock_exit_2_area
```

These mock ids are only for testing the Unity flow. Real beacon ids should use the physical beacon identifiers from the purchased hardware.

## What Bruce's Bluetooth Demo Should Provide

For each physical beacon, we need the exact id that the phone can read. This might be UUID, major/minor, MAC-like id, or another plugin-specific identifier. The important part is that it is stable and unique.

For each installed beacon, we also need its installed position on the lab map. If exact coordinates are not ready, give the nearest map area first. Coordinates can be refined later without changing the Unity interface.

For each scan update, Unity needs either a direct area estimate, a direct map coordinate estimate, or a list of visible beacon readings. The useful reading fields are beacon id, RSSI, optional estimated distance, and optional confidence.

The scan update does not need to be extremely fast. A practical first target is about two to five updates per second, with smoothing on the Bluetooth side if the signal jumps too much.

The demo should also report when a beacon has not been seen recently, so Unity does not keep using stale readings for too long during evacuation guidance.

Unity also has a fallback stale-signal guard. `BeaconLocalizationBridge.staleTimeoutSeconds` defaults to 8 seconds. If no new Beacon estimate arrives within that window, the app keeps the last position but lowers localization confidence and marks the source as stale. This prevents the navigation UI from presenting an old Bluetooth estimate as fresh.

## Suggested Beacon Placement Strategy

For this project, beacons are mainly for coarse indoor positioning during emergency navigation. AR recognition and camera markers can improve facility confirmation, but Bluetooth should not be expected to place the user exactly on a route arrow by itself.

A good first deployment is:

- one beacon near each confirmed emergency exit
- one beacon near the center/open work area
- one beacon near a facility-heavy or visually confusing zone

If only two beacons are available, place them near the two true escape exits first. That gives the system useful direction information even before high precision positioning is solved.

## How This Connects to the App

Bluetooth updates the user pose.

The real lab map provides exits, walls, walkable areas, and facility coordinates.

The navigation manager calculates the route from the current user pose to the best exit or selected facility.

The Mini Map and AR overlay render the route and labels.

This means replacing mock Bluetooth data with real Bluetooth data should not require rewriting the emergency navigation UI.

## Minimum Handoff Checklist

Before real integration, collect this from the Bluetooth test:

- physical beacon name or label
- stable id read by phone
- installed position in the lab
- normal RSSI range at one meter, three meters, and five meters if possible
- scan update frequency
- iOS support status
- Android support status
- Unity plugin or native bridge choice
- required phone permissions
- whether readings continue when camera/AR is active

Once those are available, update the beacon anchor registrations and feed scan readings into `BeaconLocalizationBridge`.
