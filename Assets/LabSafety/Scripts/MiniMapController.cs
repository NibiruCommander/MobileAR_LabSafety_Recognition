using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MiniMapController : MonoBehaviour
{
    public GameObject miniMapRoot;
    public GameObject expandedMapRoot;
    public RectTransform miniSurface;
    public RectTransform expandedSurface;
    public float routeWidth = 8f;

    public event Action<IReadOnlyList<HazardPoint>> HazardsChanged;
    public event Action<bool> ExpandedMapVisibilityChanged;

    public IReadOnlyList<HazardPoint> DynamicHazards => dynamicHazards;

    private readonly List<HazardPoint> dynamicHazards = new List<HazardPoint>();
    private LabMapData mapData;
    private UserPoseProvider userPose;
    private NavigationManager navigation;
    private bool markHazardMode;
    private TMP_Text expandedHint;
    private int hazardSequence;
    private static Sprite hazardCircleSprite;

    public void Initialize(LabMapData data, UserPoseProvider pose, NavigationManager navigationManager)
    {
        mapData = data;
        userPose = pose;
        navigation = navigationManager;
        if (userPose != null)
        {
            userPose.PoseChanged += Refresh;
        }

        if (navigation != null)
        {
            navigation.NavigationChanged += Refresh;
        }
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
    }

    public void Build(Transform chromeParent, Transform overlayParent)
    {
        miniMapRoot = LabSafetyUIFactory.Panel(chromeParent, "MiniMap", new Vector2(0.03f, 0.67f), new Vector2(0.31f, 0.89f), LabSafetyUIFactory.Navy);
        LabSafetyUIFactory.LocalizedTextElement(miniMapRoot.transform, "MiniMapTitle", "map.title", 20, new Vector2(0.06f, 0.82f), new Vector2(0.94f, 0.96f), TextAlignmentOptions.Center, Color.white);
        miniSurface = CreateSurface(miniMapRoot.transform, "MiniMapSurface", new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.80f));
        Button openButton = miniSurface.gameObject.AddComponent<Button>();
        openButton.targetGraphic = miniSurface.GetComponent<Image>();
        openButton.transition = Selectable.Transition.None;
        openButton.onClick.AddListener(OpenExpandedMap);

        expandedMapRoot = LabSafetyUIFactory.Panel(overlayParent, "ExpandedMapOverlay", Vector2.zero, Vector2.one, new Color(0.015f, 0.055f, 0.13f, 0.995f));
        LabSafetyUIFactory.LocalizedTextElement(expandedMapRoot.transform, "ExpandedTitle", "map.title", 34, new Vector2(0.05f, 0.90f), new Vector2(0.56f, 0.98f), TextAlignmentOptions.Left, Color.white);
        expandedSurface = CreateSurface(expandedMapRoot.transform, "ExpandedMapSurface", new Vector2(0.05f, 0.16f), new Vector2(0.95f, 0.88f));
        MapClickHandler clickHandler = expandedSurface.gameObject.AddComponent<MapClickHandler>();
        clickHandler.Clicked += HandleExpandedMapClick;

        Button markButton = LabSafetyUIFactory.LocalizedButton(expandedMapRoot.transform, "MarkHazardButton", "map.markHazard", 20, new Vector2(0.05f, 0.04f), new Vector2(0.31f, 0.12f), LabSafetyUIFactory.Red, Color.white);
        markButton.onClick.AddListener(BeginMarkHazard);
        Button clearButton = LabSafetyUIFactory.LocalizedButton(expandedMapRoot.transform, "ClearHazardsButton", "map.clearHazards", 20, new Vector2(0.37f, 0.04f), new Vector2(0.63f, 0.12f), LabSafetyUIFactory.TechBlue, Color.white);
        clearButton.onClick.AddListener(ClearHazards);
        Button closeButton = LabSafetyUIFactory.LocalizedButton(expandedMapRoot.transform, "CloseMapButton", "common.close", 20, new Vector2(0.69f, 0.04f), new Vector2(0.95f, 0.12f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
        closeButton.onClick.AddListener(CloseExpandedMap);
        expandedHint = LabSafetyUIFactory.Text(expandedMapRoot.transform, "MapHint", 18, new Vector2(0.34f, 0.90f), new Vector2(0.95f, 0.98f), TextAlignmentOptions.Right, LabSafetyUIFactory.Gold);

        expandedMapRoot.SetActive(false);
        Refresh();
    }

    public Vector2 MapToUIPosition(Vector2 mapPosition)
    {
        return MapToUIPosition(mapPosition, expandedSurface != null ? expandedSurface : miniSurface);
    }

    public Vector2 UIToMapPosition(Vector2 localUIPosition)
    {
        return UIToMapPosition(localUIPosition, expandedSurface != null ? expandedSurface : miniSurface);
    }

    public void Refresh()
    {
        RenderSurface(miniSurface, false);
        if (expandedMapRoot != null && expandedMapRoot.activeSelf)
        {
            RenderSurface(expandedSurface, true);
        }
    }

    private RectTransform CreateSurface(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject surface = LabSafetyUIFactory.Panel(parent, name, anchorMin, anchorMax, new Color(0.035f, 0.08f, 0.13f, 1f));
        return surface.GetComponent<RectTransform>();
    }

    public void OpenExpandedMap()
    {
        expandedMapRoot.SetActive(true);
        expandedMapRoot.transform.SetAsLastSibling();
        markHazardMode = false;
        expandedHint.text = string.Empty;
        ExpandedMapVisibilityChanged?.Invoke(true);
        Refresh();
    }

    public void CloseExpandedMap()
    {
        markHazardMode = false;
        expandedMapRoot.SetActive(false);
        ExpandedMapVisibilityChanged?.Invoke(false);
    }

    private void BeginMarkHazard()
    {
        markHazardMode = true;
        expandedHint.text = LocalizationManager.T("map.tapHazard");
    }

    private void HandleExpandedMapClick(Vector2 localPosition)
    {
        if (!markHazardMode || mapData == null)
        {
            return;
        }

        markHazardMode = false;
        expandedHint.text = string.Empty;
        dynamicHazards.Add(new HazardPoint
        {
            id = "user_hazard_" + (++hazardSequence),
            mapPosition = UIToMapPosition(localPosition, expandedSurface),
            radius = mapData.hazardAvoidRadius,
            createdByUser = true
        });
        HazardsChanged?.Invoke(dynamicHazards);
        Refresh();
    }

    private void ClearHazards()
    {
        dynamicHazards.Clear();
        markHazardMode = false;
        expandedHint.text = string.Empty;
        HazardsChanged?.Invoke(dynamicHazards);
        Refresh();
    }

    private void RenderSurface(RectTransform surface, bool showLabels)
    {
        if (surface == null || mapData == null)
        {
            return;
        }

        for (int i = surface.childCount - 1; i >= 0; i--)
        {
            Destroy(surface.GetChild(i).gameObject);
        }

        foreach (MapObstacle obstacle in mapData.obstacles)
        {
            CreateObstacle(surface, obstacle);
        }

        foreach (LabEdge edge in mapData.edges)
        {
            LabNode from = mapData.GetNode(edge.fromNodeId);
            LabNode to = mapData.GetNode(edge.toNodeId);
            if (from != null && to != null)
            {
                LabSafetyUIFactory.Line(surface, "MapEdge", MapToUIPosition(from.mapPosition, surface), MapToUIPosition(to.mapPosition, surface), 3f, new Color(0.35f, 0.43f, 0.52f, 0.75f));
            }
        }

        if (navigation != null && navigation.CurrentPath != null)
        {
            if (userPose != null && navigation.CurrentPath.Count > 1)
            {
                LabSafetyUIFactory.Line(surface, "RouteFromUser", MapToUIPosition(userPose.CurrentMapPosition, surface), MapToUIPosition(navigation.CurrentPath[1].mapPosition, surface), routeWidth, LabSafetyUIFactory.Green);
            }

            for (int i = 2; i < navigation.CurrentPath.Count; i++)
            {
                LabSafetyUIFactory.Line(surface, "RouteSegment", MapToUIPosition(navigation.CurrentPath[i - 1].mapPosition, surface), MapToUIPosition(navigation.CurrentPath[i].mapPosition, surface), routeWidth, LabSafetyUIFactory.Green);
            }
        }

        foreach (EmergencyPoint point in mapData.emergencyPoints)
        {
            LabNode node = mapData.GetNode(point.nodeId);
            if (node != null)
            {
                string label = point.pointType == EmergencyPointType.Exit ? "E" : point.pointType == EmergencyPointType.FireExtinguisher ? "F" : "+";
                Color color = point.pointType == EmergencyPointType.Exit ? LabSafetyUIFactory.Gold : point.pointType == EmergencyPointType.FireExtinguisher ? LabSafetyUIFactory.Red : LabSafetyUIFactory.TechBlue;
                CreateIcon(surface, "Point_" + point.id, node.mapPosition, label, color, showLabels ? point.DisplayName : string.Empty);
            }
        }

        foreach (HazardPoint hazard in dynamicHazards)
        {
            CreateHazardZone(surface, hazard);
            CreateIcon(surface, "Hazard_" + hazard.id, hazard.mapPosition, "!", LabSafetyUIFactory.Red, showLabels ? hazard.DisplayName : string.Empty, 34f);
        }

        if (userPose != null && userPose.CurrentNode != null)
        {
            Color userColor = userPose.isHeadingCalibrated ? LabSafetyUIFactory.Green : new Color(0.55f, 0.60f, 0.66f, 1f);
            GameObject userIcon = CreateIcon(surface, "UserPosition", userPose.CurrentMapPosition, "▲", userColor, showLabels ? LocalizationManager.T("map.user") : string.Empty, 30f);
            float heading = userPose.isHeadingCalibrated ? userPose.GetCurrentHeadingDegrees() : 0f;
            userIcon.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, -heading);
        }
    }

    private void CreateObstacle(RectTransform surface, MapObstacle obstacle)
    {
        Vector2 center = MapToUIPosition(obstacle.center, surface);
        Vector2 size = new Vector2(
            obstacle.size.x / mapData.mapSize.x * surface.rect.width,
            obstacle.size.y / mapData.mapSize.y * surface.rect.height);
        GameObject block = LabSafetyUIFactory.Panel(surface, "Obstacle_" + obstacle.id, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0.28f, 0.31f, 0.35f, 0.95f));
        RectTransform rect = block.GetComponent<RectTransform>();
        rect.anchoredPosition = center;
        rect.sizeDelta = size;
    }

    private void CreateHazardZone(RectTransform surface, HazardPoint hazard)
    {
        Vector2 center = MapToUIPosition(hazard.mapPosition, surface);
        float diameter = Mathf.Max(0.2f, hazard.radius) * 2f;
        float pixelsPerMapUnit = Mathf.Min(surface.rect.width / mapData.mapSize.x, surface.rect.height / mapData.mapSize.y);
        float circleSize = diameter * pixelsPerMapUnit;
        GameObject zone = LabSafetyUIFactory.Panel(surface, "HazardZone_" + hazard.id, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0.86f, 0.12f, 0.12f, 0.28f));
        Image zoneImage = zone.GetComponent<Image>();
        zoneImage.sprite = GetHazardCircleSprite();
        zoneImage.raycastTarget = false;
        RectTransform rect = zone.GetComponent<RectTransform>();
        rect.anchoredPosition = center;
        rect.sizeDelta = new Vector2(circleSize, circleSize);
    }

    private static Sprite GetHazardCircleSprite()
    {
        if (hazardCircleSprite != null)
        {
            return hazardCircleSprite;
        }

        const int size = 64;
        float radius = (size - 2f) * 0.5f;
        Vector2 center = new Vector2((size - 1f) * 0.5f, (size - 1f) * 0.5f);
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Hazard Circle",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float edgeDistance = radius - Vector2.Distance(new Vector2(x, y), center);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(edgeDistance + 0.5f)));
            }
        }

        texture.Apply();
        hazardCircleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        hazardCircleSprite.name = "Hazard Circle Sprite";
        return hazardCircleSprite;
    }

    private GameObject CreateIcon(RectTransform surface, string name, Vector2 mapPosition, string symbol, Color color, string label, float size = 26f)
    {
        Vector2 local = MapToUIPosition(mapPosition, surface);
        GameObject icon = LabSafetyUIFactory.Panel(surface, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), color);
        RectTransform rect = icon.GetComponent<RectTransform>();
        rect.anchoredPosition = local;
        rect.sizeDelta = new Vector2(size, size);
        LabSafetyUIFactory.Text(icon.transform, name + "Symbol", Mathf.RoundToInt(size * 0.55f), Vector2.zero, Vector2.one, TextAlignmentOptions.Center, Color.white).text = symbol;
        if (!string.IsNullOrWhiteSpace(label))
        {
            TMP_Text labelText = LabSafetyUIFactory.Text(icon.transform, name + "Label", 15, new Vector2(1.05f, -0.15f), new Vector2(5.5f, 1.15f), TextAlignmentOptions.Left, Color.white);
            labelText.text = label;
        }
        return icon;
    }

    private Vector2 MapToUIPosition(Vector2 mapPosition, RectTransform surface)
    {
        if (surface == null || mapData == null)
        {
            return Vector2.zero;
        }

        float width = Mathf.Max(1f, surface.rect.width);
        float height = Mathf.Max(1f, surface.rect.height);
        return new Vector2(
            Mathf.Clamp01(mapPosition.x / mapData.mapSize.x) * width - width * 0.5f,
            Mathf.Clamp01(mapPosition.y / mapData.mapSize.y) * height - height * 0.5f);
    }

    private Vector2 UIToMapPosition(Vector2 localUIPosition, RectTransform surface)
    {
        if (surface == null || mapData == null)
        {
            return Vector2.zero;
        }

        float width = Mathf.Max(1f, surface.rect.width);
        float height = Mathf.Max(1f, surface.rect.height);
        return new Vector2(
            Mathf.Clamp01(localUIPosition.x / width + 0.5f) * mapData.mapSize.x,
            Mathf.Clamp01(localUIPosition.y / height + 0.5f) * mapData.mapSize.y);
    }
}

public class MapClickHandler : MonoBehaviour, IPointerClickHandler
{
    public event Action<Vector2> Clicked;

    public void OnPointerClick(PointerEventData eventData)
    {
        RectTransform rect = transform as RectTransform;
        if (rect != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            Clicked?.Invoke(localPoint);
        }
    }
}
