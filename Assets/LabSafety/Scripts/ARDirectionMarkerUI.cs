using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ARDirectionMarkerUI : MonoBehaviour
{
    public float horizontalFovDegrees = 70f;

    private readonly Dictionary<EmergencyPointType, MarkerBinding> markers = new Dictionary<EmergencyPointType, MarkerBinding>();
    private LabMapData mapData;
    private UserPoseProvider userPose;
    private NavigationManager navigation;
    private FacilityInfoPanel infoPanel;
    private FacilityManager facilityManager;

    public void Initialize(LabMapData data, UserPoseProvider pose, NavigationManager navigationManager, FacilityInfoPanel facilityInfoPanel, FacilityManager manager = null)
    {
        mapData = data;
        userPose = pose;
        navigation = navigationManager;
        infoPanel = facilityInfoPanel;
        facilityManager = manager;
        if (userPose != null)
        {
            userPose.PoseChanged += Refresh;
        }

        if (navigation != null)
        {
            navigation.NavigationChanged += Refresh;
        }

        LocalizationManager.LanguageChanged += Refresh;
    }

    private void OnDestroy()
    {
        if (userPose != null)
        {
            userPose.PoseChanged -= Refresh;
        }

        if (navigation != null)
        {
            navigation.NavigationChanged -= Refresh;
        }

        LocalizationManager.LanguageChanged -= Refresh;
    }

    public void Build(Transform parent)
    {
        CreateMarker(parent, FacilityCategory.Exit, "ExitDirectionMarker", 0.61f, LabSafetyUIFactory.CardWhite);
        CreateMarker(parent, FacilityCategory.FireExtinguisher, "ExtinguisherDirectionMarker", 0.49f, LabSafetyUIFactory.CardWhite);
        CreateMarker(parent, FacilityCategory.FirstAidKit, "FirstAidDirectionMarker", 0.37f, LabSafetyUIFactory.CardWhite);
        Refresh();
    }

    public void Refresh()
    {
        if (mapData == null || userPose == null || navigation == null || navigation.Pathfinding == null)
        {
            SetMarkersVisible(false);
            return;
        }

        UpdateMarker(FacilityCategory.Exit);
        UpdateMarker(FacilityCategory.FireExtinguisher);
        UpdateMarker(FacilityCategory.FirstAidKit);
    }

    private void CreateMarker(Transform parent, FacilityCategory type, string name, float y, Color color)
    {
        Button button = LabSafetyUIFactory.Button(parent, name, string.Empty, 34, new Vector2(0.32f, y - 0.045f), new Vector2(0.68f, y + 0.045f), color, Color.white);
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        if (label != null && color == LabSafetyUIFactory.CardWhite)
        {
            label.color = LabSafetyUIFactory.TechBlue;
            label.enableAutoSizing = true;
            label.fontStyle = FontStyles.Bold;
            label.fontSizeMin = 30f;
            label.fontSizeMax = 34f;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }
        MarkerBinding binding = new MarkerBinding
        {
            type = type,
            y = y,
            button = button,
            rect = button.GetComponent<RectTransform>(),
            text = button.GetComponentInChildren<TMP_Text>()
        };
        button.onClick.AddListener(() => infoPanel?.Show(binding.facility));
        markers[FacilityData.ToEmergencyPointType(type)] = binding;
    }

    private void UpdateMarker(FacilityCategory category)
    {
        EmergencyPointType pointType = FacilityData.ToEmergencyPointType(category);
        MarkerBinding marker = markers[pointType];
        FacilityData facility;
        List<LabNode> route = null;
        if (facilityManager != null)
        {
            if (!facilityManager.TryGetNearestReachableFacility(navigation.Pathfinding, userPose.CurrentMapPosition, new[] { category }, out facility, out route))
            {
                marker.button.gameObject.SetActive(false);
                return;
            }
        }
        else
        {
            if (!navigation.Pathfinding.TryGetNearestReachablePath(userPose.CurrentMapPosition, new[] { pointType }, out route, out EmergencyPoint point))
            {
                marker.button.gameObject.SetActive(false);
                return;
            }

            facility = FacilityData.FromEmergencyPoint(point, mapData.GetNode(point.nodeId));
        }

        if (facility == null)
        {
            marker.button.gameObject.SetActive(false);
            return;
        }

        LabNode node = mapData.GetNode(facility.nodeId);
        if (node == null)
        {
            marker.button.gameObject.SetActive(false);
            return;
        }

        Vector2 delta = node.mapPosition - userPose.CurrentMapPosition;
        float targetBearing = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
        float relativeAngle = Mathf.DeltaAngle(userPose.GetCurrentHeadingDegrees(), targetBearing);
        float halfFov = Mathf.Max(20f, horizontalFovDegrees * 0.5f);
        bool inView = Mathf.Abs(relativeAngle) <= halfFov;
        float centerX = inView
            ? Mathf.Lerp(0.34f, 0.60f, Mathf.InverseLerp(-halfFov, halfFov, relativeAngle))
            : relativeAngle < 0f ? 0.34f : 0.60f;
        string edge = inView ? string.Empty : relativeAngle < 0f ? "  ◀" : "  ▶";
        float routeDistance = route != null ? navigation.Pathfinding.CalculatePathDistance(route) : delta.magnitude;

        marker.facility = facility;
        marker.rect.anchorMin = new Vector2(centerX - 0.17f, marker.y - 0.043f);
        marker.rect.anchorMax = new Vector2(centerX + 0.17f, marker.y + 0.043f);
        marker.rect.offsetMin = Vector2.zero;
        marker.rect.offsetMax = Vector2.zero;
        marker.text.text = BuildMarkerText(facility, routeDistance, edge);
        marker.button.gameObject.SetActive(true);
    }

    private static string BuildMarkerText(FacilityData facility, float routeDistance, string edge)
    {
        string distance = routeDistance > 0.05f ? $"{routeDistance:0.0} m" : string.Empty;
        if (LocalizationManager.IsChinese)
        {
            return facility.DisplayName + (string.IsNullOrEmpty(distance) ? string.Empty : " · " + distance) + edge;
        }

        return facility.DisplayName + (string.IsNullOrEmpty(distance) ? string.Empty : "\n" + distance) + edge;
    }

    private void SetMarkersVisible(bool visible)
    {
        foreach (MarkerBinding marker in markers.Values)
        {
            if (marker.button != null)
            {
                marker.button.gameObject.SetActive(visible);
            }
        }
    }

    private class MarkerBinding
    {
        public FacilityCategory type;
        public float y;
        public Button button;
        public RectTransform rect;
        public TMP_Text text;
        public FacilityData facility;
    }
}
