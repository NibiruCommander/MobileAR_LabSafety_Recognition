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

    public void Initialize(LabMapData data, UserPoseProvider pose, NavigationManager navigationManager, FacilityInfoPanel facilityInfoPanel)
    {
        mapData = data;
        userPose = pose;
        navigation = navigationManager;
        infoPanel = facilityInfoPanel;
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
        CreateMarker(parent, EmergencyPointType.Exit, "ExitDirectionMarker", 0.61f, LabSafetyUIFactory.CardWhite);
        CreateMarker(parent, EmergencyPointType.FireExtinguisher, "ExtinguisherDirectionMarker", 0.49f, LabSafetyUIFactory.CardWhite);
        CreateMarker(parent, EmergencyPointType.FirstAidKit, "FirstAidDirectionMarker", 0.37f, LabSafetyUIFactory.CardWhite);
        Refresh();
    }

    public void Refresh()
    {
        if (mapData == null || userPose == null || navigation == null || navigation.Pathfinding == null)
        {
            SetMarkersVisible(false);
            return;
        }

        if (!userPose.isHeadingCalibrated)
        {
            SetMarkersVisible(false);
            return;
        }

        UpdateMarker(EmergencyPointType.Exit);
        UpdateMarker(EmergencyPointType.FireExtinguisher);
        UpdateMarker(EmergencyPointType.FirstAidKit);
    }

    private void CreateMarker(Transform parent, EmergencyPointType type, string name, float y, Color color)
    {
        Button button = LabSafetyUIFactory.Button(parent, name, string.Empty, 19, new Vector2(0.36f, y - 0.035f), new Vector2(0.64f, y + 0.035f), color, Color.white);
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        if (label != null && color == LabSafetyUIFactory.CardWhite)
        {
            label.color = LabSafetyUIFactory.TechBlue;
        }
        MarkerBinding binding = new MarkerBinding
        {
            type = type,
            y = y,
            button = button,
            rect = button.GetComponent<RectTransform>(),
            text = button.GetComponentInChildren<TMP_Text>()
        };
        button.onClick.AddListener(() => infoPanel?.Show(binding.point));
        markers[type] = binding;
    }

    private void UpdateMarker(EmergencyPointType type)
    {
        MarkerBinding marker = markers[type];
        if (!navigation.Pathfinding.TryGetNearestReachablePath(userPose.CurrentMapPosition, new[] { type }, out _, out EmergencyPoint point))
        {
            marker.button.gameObject.SetActive(false);
            return;
        }

        LabNode node = mapData.GetNode(point.nodeId);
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
            ? Mathf.Lerp(0.20f, 0.80f, Mathf.InverseLerp(-halfFov, halfFov, relativeAngle))
            : relativeAngle < 0f ? 0.12f : 0.88f;
        string edge = inView ? string.Empty : relativeAngle < 0f ? "  ◀" : "  ▶";

        marker.point = point;
        marker.rect.anchorMin = new Vector2(centerX - 0.10f, marker.y - 0.03f);
        marker.rect.anchorMax = new Vector2(centerX + 0.10f, marker.y + 0.03f);
        marker.rect.offsetMin = Vector2.zero;
        marker.rect.offsetMax = Vector2.zero;
        marker.text.text = point.DisplayName + edge;
        marker.button.gameObject.SetActive(true);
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
        public EmergencyPointType type;
        public float y;
        public Button button;
        public RectTransform rect;
        public TMP_Text text;
        public EmergencyPoint point;
    }
}
