using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MiniMapController : MonoBehaviour
{
    private enum ExpandedMapDrawer
    {
        None,
        Route,
        Facilities,
        Legend,
        Tools
    }

    public GameObject miniMapRoot;
    public GameObject expandedMapRoot;
    public RectTransform miniSurface;
    public RectTransform expandedSurface;
    public float routeWidth = 18f;
    public BeaconLocalizationBridge beaconLocalizationBridge;

    public event Action<IReadOnlyList<HazardPoint>> HazardsChanged;
    public event Action<bool> ExpandedMapVisibilityChanged;

    public IReadOnlyList<HazardPoint> DynamicHazards => dynamicHazards;

    private readonly List<HazardPoint> dynamicHazards = new List<HazardPoint>();
    private LabMapData mapData;
    private UserPoseProvider userPose;
    private NavigationManager navigation;
    private FacilityManager facilityManager;
    private bool markHazardMode;
    private bool setPositionMode;
    private TMP_Text expandedHint;
    private TMP_Text expandedLanguageButtonText;
    private GameObject drawerRoot;
    private RectTransform drawerContent;
    private TMP_Text drawerTitle;
    private readonly Dictionary<ExpandedMapDrawer, Button> drawerButtons = new Dictionary<ExpandedMapDrawer, Button>();
    private ExpandedMapDrawer activeDrawer = ExpandedMapDrawer.None;
    private FacilityData selectedMapFacility;
    private string expandedHintLocalizationKey;
    private int hazardSequence;
    private static Sprite hazardCircleSprite;
    private static Sprite mapBlockSprite;

    public void Initialize(LabMapData data, UserPoseProvider pose, NavigationManager navigationManager, FacilityManager manager = null, BeaconLocalizationBridge bridge = null)
    {
        mapData = data;
        userPose = pose;
        navigation = navigationManager;
        facilityManager = manager;
        BeaconLocalizationBridge nextBridge = bridge != null ? bridge : beaconLocalizationBridge;
        if (beaconLocalizationBridge != nextBridge)
        {
            if (beaconLocalizationBridge != null)
            {
                beaconLocalizationBridge.AnchorsChanged -= Refresh;
            }

            beaconLocalizationBridge = nextBridge;
        }

        if (beaconLocalizationBridge != null)
        {
            beaconLocalizationBridge.AnchorsChanged -= Refresh;
            beaconLocalizationBridge.AnchorsChanged += Refresh;
        }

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

        if (beaconLocalizationBridge != null)
        {
            beaconLocalizationBridge.AnchorsChanged -= Refresh;
        }

        LocalizationManager.LanguageChanged -= HandleLanguageChanged;
    }

    public void Build(Transform chromeParent, Transform overlayParent)
    {
        miniMapRoot = LabSafetyUIFactory.Panel(chromeParent, "MiniMap", new Vector2(0.03f, 0.61f), new Vector2(0.31f, 0.79f), LabSafetyUIFactory.CardWhite);
        LabSafetyUIFactory.AddSoftShadow(miniMapRoot, new Vector2(0f, -8f), 0.13f);
        LabSafetyUIFactory.LocalizedTextElement(miniMapRoot.transform, "MiniMapTitle", "map.title", 20, new Vector2(0.06f, 0.82f), new Vector2(0.94f, 0.96f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);
        miniSurface = CreateSurface(miniMapRoot.transform, "MiniMapSurface", new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.80f));
        Button openButton = miniSurface.gameObject.AddComponent<Button>();
        openButton.targetGraphic = miniSurface.GetComponent<Image>();
        openButton.transition = Selectable.Transition.None;
        openButton.onClick.AddListener(OpenExpandedMap);

        expandedMapRoot = LabSafetyUIFactory.Panel(overlayParent, "ExpandedMapOverlay", Vector2.zero, Vector2.one, new Color(0.88f, 0.93f, 1f, 0.42f));
        LabSafetyUIFactory.LocalizedTextElement(expandedMapRoot.transform, "ExpandedTitle", "map.title", 34, new Vector2(0.05f, 0.90f), new Vector2(0.56f, 0.98f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark);
        expandedSurface = CreateSurface(expandedMapRoot.transform, "ExpandedMapSurface", new Vector2(0.05f, 0.16f), new Vector2(0.95f, 0.87f));
        MapClickHandler clickHandler = expandedSurface.gameObject.AddComponent<MapClickHandler>();
        clickHandler.Clicked += HandleExpandedMapClick;

        expandedHint = LabSafetyUIFactory.Text(expandedMapRoot.transform, "MapHint", 18, new Vector2(0.34f, 0.90f), new Vector2(0.82f, 0.98f), TextAlignmentOptions.Right, new Color(0.56f, 0.44f, 0.20f, 1f));
        Button languageButton = LabSafetyUIFactory.Button(expandedMapRoot.transform, "MapLanguageButton", LocalizationManager.IsChinese ? "EN" : "CN", 18, new Vector2(0.86f, 0.91f), new Vector2(0.95f, 0.97f), new Color(1f, 1f, 1f, 0.62f), LabSafetyUIFactory.TechBlue);
        LabSafetyUIFactory.AddSoftShadow(languageButton.gameObject, new Vector2(0f, -5f), 0.10f);
        expandedLanguageButtonText = languageButton.GetComponentInChildren<TMP_Text>();
        languageButton.onClick.AddListener(() => LocalizationManager.EnsureInstance().ToggleLanguage());
        LocalizationManager.LanguageChanged -= HandleLanguageChanged;
        LocalizationManager.LanguageChanged += HandleLanguageChanged;
        RefreshLanguageButton();
        BuildExpandedMapControlBar();
        BuildDrawer();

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
            if (activeDrawer != ExpandedMapDrawer.None)
            {
                RefreshDrawer();
            }
        }
    }

    private void HandleLanguageChanged()
    {
        RefreshLanguageButton();
        RefreshExpandedHint();
        RefreshDrawer();
        Refresh();
    }

    private void RefreshLanguageButton()
    {
        if (expandedLanguageButtonText != null)
        {
            expandedLanguageButtonText.text = LocalizationManager.IsChinese ? "EN" : "CN";
        }
    }

    private RectTransform CreateSurface(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject surface = LabSafetyUIFactory.Panel(parent, name, anchorMin, anchorMax, new Color(0.90f, 0.96f, 1f, 0.62f));
        Outline outline = surface.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.35f);
        outline.effectDistance = new Vector2(2f, -2f);
        return surface.GetComponent<RectTransform>();
    }

    private static void ConfigureToolbarButtonText(Button button)
    {
        if (button == null)
        {
            return;
        }

        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        if (label == null)
        {
            return;
        }

        label.enableAutoSizing = true;
        label.fontSizeMin = 9f;
        label.fontSizeMax = 16f;
        label.overflowMode = TextOverflowModes.Ellipsis;
    }

    private void BuildExpandedMapControlBar()
    {
        GameObject bar = LabSafetyUIFactory.Panel(expandedMapRoot.transform, "ExpandedMapControlBar", new Vector2(0.05f, 0.035f), new Vector2(0.95f, 0.125f), new Color(0.05f, 0.09f, 0.15f, 0.58f));
        LabSafetyUIFactory.AddSoftShadow(bar, new Vector2(0f, -8f), 0.14f);
        AddGlassOutline(bar, 0.22f);

        drawerButtons.Clear();
        AddDrawerButton(bar.transform, ExpandedMapDrawer.Route, "map.drawerRoute", new Vector2(0.02f, 0.16f), new Vector2(0.20f, 0.84f));
        AddDrawerButton(bar.transform, ExpandedMapDrawer.Facilities, "map.drawerFacilities", new Vector2(0.22f, 0.16f), new Vector2(0.42f, 0.84f));
        AddDrawerButton(bar.transform, ExpandedMapDrawer.Legend, "map.drawerLegend", new Vector2(0.44f, 0.16f), new Vector2(0.62f, 0.84f));
        AddDrawerButton(bar.transform, ExpandedMapDrawer.Tools, "map.drawerTools", new Vector2(0.64f, 0.16f), new Vector2(0.82f, 0.84f));
        Button closeButton = LabSafetyUIFactory.LocalizedButton(bar.transform, "ExpandedMapClose", "common.close", 15, new Vector2(0.84f, 0.16f), new Vector2(0.98f, 0.84f), new Color(1f, 1f, 1f, 0.58f), LabSafetyUIFactory.TextDark);
        closeButton.onClick.AddListener(CloseExpandedMap);
        ConfigureToolbarButtonText(closeButton);
    }

    private void AddDrawerButton(Transform parent, ExpandedMapDrawer drawer, string localizationKey, Vector2 min, Vector2 max)
    {
        Button button = LabSafetyUIFactory.LocalizedButton(parent, "MapDrawer_" + drawer, localizationKey, 15, min, max, new Color(1f, 1f, 1f, 0.20f), Color.white);
        button.onClick.AddListener(() => ToggleDrawer(drawer));
        ConfigureToolbarButtonText(button);
        drawerButtons[drawer] = button;
    }

    private void BuildDrawer()
    {
        drawerRoot = LabSafetyUIFactory.Panel(expandedMapRoot.transform, "ExpandedMapDrawer", new Vector2(0.05f, 0.14f), new Vector2(0.95f, 0.42f), new Color(0.05f, 0.09f, 0.15f, 0.66f));
        LabSafetyUIFactory.AddSoftShadow(drawerRoot, new Vector2(0f, -8f), 0.15f);
        AddGlassOutline(drawerRoot, 0.20f);

        drawerTitle = LabSafetyUIFactory.Text(drawerRoot.transform, "DrawerTitle", 20, new Vector2(0.045f, 0.82f), new Vector2(0.78f, 0.96f), TextAlignmentOptions.Left, Color.white);
        drawerTitle.fontStyle = FontStyles.Bold;
        Button close = LabSafetyUIFactory.Button(drawerRoot.transform, "DrawerClose", "×", 20, new Vector2(0.86f, 0.80f), new Vector2(0.96f, 0.96f), new Color(1f, 1f, 1f, 0.18f), Color.white);
        close.onClick.AddListener(() => ToggleDrawer(ExpandedMapDrawer.None));

        // RectMask2D does not depend on a visible image alpha, so transparent glass viewports still clip correctly.
        GameObject viewportObject = LabSafetyUIFactory.Panel(drawerRoot.transform, "DrawerViewport", new Vector2(0.035f, 0.08f), new Vector2(0.965f, 0.78f), Color.clear);
        viewportObject.AddComponent<RectMask2D>();
        ScrollRect scroll = drawerRoot.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.viewport = viewportObject.GetComponent<RectTransform>();

        drawerContent = new GameObject("DrawerContent", typeof(RectTransform)).GetComponent<RectTransform>();
        drawerContent.SetParent(viewportObject.transform, false);
        drawerContent.anchorMin = new Vector2(0f, 1f);
        drawerContent.anchorMax = new Vector2(1f, 1f);
        drawerContent.pivot = new Vector2(0.5f, 1f);
        drawerContent.anchoredPosition = Vector2.zero;
        drawerContent.sizeDelta = Vector2.zero;
        scroll.content = drawerContent;

        VerticalLayoutGroup layout = drawerContent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(4, 4, 4, 8);
        layout.spacing = 8;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = drawerContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        drawerRoot.SetActive(false);
    }

    public void OpenExpandedMap()
    {
        expandedMapRoot.SetActive(true);
        expandedMapRoot.transform.SetAsLastSibling();
        markHazardMode = false;
        setPositionMode = false;
        activeDrawer = ExpandedMapDrawer.None;
        selectedMapFacility = null;
        RefreshDrawer();
        SetExpandedHint("map.tapFacility");
        ExpandedMapVisibilityChanged?.Invoke(true);
        Refresh();
    }

    public void OpenPositionPicker()
    {
        if (expandedMapRoot == null)
        {
            return;
        }

        OpenExpandedMap();
        BeginSetPosition();
    }

    public void CloseExpandedMap()
    {
        markHazardMode = false;
        setPositionMode = false;
        activeDrawer = ExpandedMapDrawer.None;
        selectedMapFacility = null;
        RefreshDrawer();
        expandedMapRoot.SetActive(false);
        expandedHintLocalizationKey = string.Empty;
        ExpandedMapVisibilityChanged?.Invoke(false);
    }

    private void BeginMarkHazard()
    {
        markHazardMode = true;
        setPositionMode = false;
        activeDrawer = ExpandedMapDrawer.Tools;
        RefreshDrawer();
        SetExpandedHint("map.tapHazard");
    }

    private void BeginSetPosition()
    {
        setPositionMode = true;
        markHazardMode = false;
        activeDrawer = ExpandedMapDrawer.Tools;
        RefreshDrawer();
        SetExpandedHint("map.tapPosition");
    }

    private void HandleExpandedMapClick(Vector2 localPosition)
    {
        if (mapData == null)
        {
            return;
        }

        if (setPositionMode)
        {
            setPositionMode = false;
            Vector2 requestedPosition = UIToMapPosition(localPosition, expandedSurface);
            Vector2 finalPosition = GetNearestWalkablePosition(requestedPosition);
            bool adjusted = Vector2.Distance(requestedPosition, finalPosition) > 0.05f;
            if (adjusted)
            {
                SetExpandedHintText(LocalizationManager.T("map.positionAdjusted"));
            }
            else
            {
                SetExpandedHint("map.tapFacility");
            }

            userPose?.ApplyBeaconEstimate(finalPosition, 1f, "Manual Map Selection");
            Refresh();
            return;
        }

        if (markHazardMode)
        {
            markHazardMode = false;
            int hazardNumber = ++hazardSequence;
            string hazardNameEN = "Hazard " + hazardNumber;
            string hazardNameCN = "危险源 " + hazardNumber;
            dynamicHazards.Add(new HazardPoint
            {
                id = "user_hazard_" + hazardNumber,
                mapPosition = UIToMapPosition(localPosition, expandedSurface),
                radius = mapData.hazardAvoidRadius,
                createdByUser = true,
                displayNameEN = hazardNameEN,
                displayNameCN = hazardNameCN
            });
            SetExpandedHintText(LocalizationManager.T("map.hazardAdded") + ": " + (LocalizationManager.IsChinese ? hazardNameCN : hazardNameEN));
            HazardsChanged?.Invoke(dynamicHazards);
            Refresh();
            return;
        }

        if (TryGetFacilityAtLocalPosition(localPosition, out FacilityData tappedFacility))
        {
            selectedMapFacility = tappedFacility;
            SetExpandedHintText(tappedFacility.DisplayName);
            activeDrawer = ExpandedMapDrawer.Facilities;
            RefreshDrawer();
            Refresh();
        }
    }

    private void ToggleDrawer(ExpandedMapDrawer drawer)
    {
        activeDrawer = activeDrawer == drawer ? ExpandedMapDrawer.None : drawer;
        markHazardMode = activeDrawer == ExpandedMapDrawer.Tools && markHazardMode;
        setPositionMode = activeDrawer == ExpandedMapDrawer.Tools && setPositionMode;
        RefreshDrawer();
    }

    private void RefreshDrawer()
    {
        foreach (KeyValuePair<ExpandedMapDrawer, Button> pair in drawerButtons)
        {
            bool active = pair.Key == activeDrawer;
            SetDrawerButtonVisual(pair.Value, active);
        }

        if (drawerRoot == null)
        {
            return;
        }

        bool visible = activeDrawer != ExpandedMapDrawer.None;
        drawerRoot.SetActive(visible);
        if (!visible)
        {
            return;
        }

        drawerRoot.transform.SetAsLastSibling();
        if (drawerContent != null)
        {
            for (int i = drawerContent.childCount - 1; i >= 0; i--)
            {
                Destroy(drawerContent.GetChild(i).gameObject);
            }
        }

        if (drawerTitle != null)
        {
            drawerTitle.text = GetDrawerTitle(activeDrawer);
        }

        switch (activeDrawer)
        {
            case ExpandedMapDrawer.Route:
                BuildRouteDrawer();
                break;
            case ExpandedMapDrawer.Facilities:
                BuildFacilitiesDrawer();
                break;
            case ExpandedMapDrawer.Legend:
                BuildLegendDrawer();
                break;
            case ExpandedMapDrawer.Tools:
                BuildToolsDrawer();
                break;
        }

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(drawerContent);
    }

    private static void SetDrawerButtonVisual(Button button, bool active)
    {
        if (button == null)
        {
            return;
        }

        Color background = active ? new Color(1f, 1f, 1f, 0.82f) : new Color(1f, 1f, 1f, 0.20f);
        Color foreground = active ? LabSafetyUIFactory.TextDark : Color.white;
        Image image = button.targetGraphic as Image;
        if (image != null)
        {
            image.color = background;
        }

        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        if (label != null)
        {
            label.color = foreground;
        }

        LabSafetyUIFactory.ApplyButtonColors(button, background);
    }

    private static string GetDrawerTitle(ExpandedMapDrawer drawer)
    {
        switch (drawer)
        {
            case ExpandedMapDrawer.Route: return LocalizationManager.T("map.drawerRoute");
            case ExpandedMapDrawer.Facilities: return LocalizationManager.T("map.drawerFacilities");
            case ExpandedMapDrawer.Legend: return LocalizationManager.T("map.drawerLegend");
            case ExpandedMapDrawer.Tools: return LocalizationManager.T("map.drawerTools");
            default: return string.Empty;
        }
    }

    private void BuildRouteDrawer()
    {
        AddDrawerText("RouteSummaryText", BuildRouteSummaryText(), 15, new Color(0.88f, 0.94f, 1f, 1f), 72f);
        if (navigation != null && navigation.CurrentPath != null && navigation.CurrentPath.Count > 1)
        {
            AddDrawerText("RouteStepsText", BuildRouteStepsText(), 14, new Color(1f, 1f, 1f, 0.92f), 104f);
        }
        else
        {
            AddDrawerText("RouteEmptyText", LocalizationManager.T("map.noActiveRoute"), 15, new Color(0.88f, 0.94f, 1f, 1f), 56f);
        }
    }

    private void BuildFacilitiesDrawer()
    {
        IReadOnlyList<FacilityData> facilities = facilityManager != null
            ? facilityManager.Facilities
            : BuildFacilitiesFromMapData();
        List<FacilityRouteListItem> items = BuildFacilityRouteItems(facilities);
        if (items.Count == 0)
        {
            AddDrawerText("FacilitiesEmpty", LocalizationManager.T("map.noFacilities"), 15, new Color(0.88f, 0.94f, 1f, 1f), 56f);
            return;
        }

        if (selectedMapFacility != null)
        {
            AddSelectedFacilityCard(selectedMapFacility);
        }

        foreach (FacilityRouteListItem item in items)
        {
            FacilityData facility = item.facility;
            if (facility == null)
            {
                continue;
            }

            bool active = navigation != null && navigation.CurrentTarget != null && navigation.CurrentTarget.id == facility.id;
            string distanceLabel = item.reachable ? $"{item.distance:0.0} m" : LocalizationManager.T("map.unreachable");
            string label = $"{facility.MapIconLabel}  {facility.DisplayName}\n{distanceLabel}";
            Button row = AddDrawerButtonRow("FacilityDrawer_" + facility.id, label, active ? facility.MarkerColor : new Color(1f, 1f, 1f, 0.16f), active ? Color.white : new Color(0.90f, 0.95f, 1f, 1f), 58f);
            row.interactable = item.reachable;
            string facilityId = facility.id;
            string displayName = facility.DisplayName;
            if (item.reachable)
            {
                row.onClick.AddListener(() =>
                {
                    navigation?.StartRouteToPoint(facilityId);
                    SetExpandedHintText(LocalizationManager.T("navigation.routeUpdated") + " " + displayName);
                    activeDrawer = ExpandedMapDrawer.Route;
                    RefreshDrawer();
                    Refresh();
                });
            }
        }
    }

    private void BuildLegendDrawer()
    {
        AddLegendDrawerRow("LegendExit", LabSafetyUIFactory.Gold, "E", LocalizationManager.T("map.exit"));
        AddLegendDrawerRow("LegendExtinguisher", LabSafetyUIFactory.Red, "F", LocalizationManager.T("map.extinguisher"));
        AddLegendDrawerRow("LegendFirstAid", LabSafetyUIFactory.TechBlue, "+", LocalizationManager.T("map.firstAid"));
        AddLegendDrawerRow("LegendHazard", LabSafetyUIFactory.Red, "!", LocalizationManager.T("map.hazard"));
        if (GetRenderableBeaconAnchors().Count > 0)
        {
            AddLegendDrawerRow("LegendBeacon", LabSafetyUIFactory.Green, "B", LocalizationManager.T("map.beaconAnchor"));
        }

        AddDrawerText("ScaleDrawerText", $"{LocalizationManager.T("map.scale")}: {(mapData != null && mapData.mapSize.x >= 12f ? 2f : 1f):0.#} m", 14, new Color(0.88f, 0.94f, 1f, 1f), 34f);
    }

    private void AddSelectedFacilityCard(FacilityData facility)
    {
        string location = string.IsNullOrWhiteSpace(facility.Location) ? LocalizationManager.T("common.location") : facility.Location;
        string body = $"{facility.MapIconLabel}  {facility.DisplayName}\n{LocalizationManager.T("common.location")}: {location}";
        AddDrawerText("SelectedFacilityText", body, 15, new Color(0.95f, 0.98f, 1f, 1f), 72f);
        Button start = AddDrawerButtonRow("SelectedFacilityStartRoute", LocalizationManager.T("map.startRoute"), LabSafetyUIFactory.TechBlue, Color.white, 44f);
        string facilityId = facility.id;
        string displayName = facility.DisplayName;
        start.onClick.AddListener(() =>
        {
            navigation?.StartRouteToPoint(facilityId);
            SetExpandedHintText(LocalizationManager.T("navigation.routeUpdated") + " " + displayName);
            activeDrawer = ExpandedMapDrawer.Route;
            RefreshDrawer();
            Refresh();
        });
    }

    private void BuildToolsDrawer()
    {
        AddDrawerButtonRow("DrawerMarkHazard", LocalizationManager.T("map.markHazard"), markHazardMode ? LabSafetyUIFactory.Red : new Color(1f, 1f, 1f, 0.16f), Color.white, 48f)
            .onClick.AddListener(BeginMarkHazard);
        AddDrawerButtonRow("DrawerSetPosition", LocalizationManager.T("map.setPosition"), setPositionMode ? LabSafetyUIFactory.TechBlue : new Color(1f, 1f, 1f, 0.16f), Color.white, 48f)
            .onClick.AddListener(BeginSetPosition);
        AddDrawerButtonRow("DrawerUndoHazard", LocalizationManager.T("map.undoHazard"), new Color(1f, 1f, 1f, 0.16f), Color.white, 48f)
            .onClick.AddListener(UndoLastHazard);
        AddDrawerButtonRow("DrawerClearHazards", LocalizationManager.T("map.clearHazards"), new Color(1f, 1f, 1f, 0.16f), Color.white, 48f)
            .onClick.AddListener(ClearHazards);
    }

    private void AddLegendDrawerRow(string name, Color color, string symbol, string label)
    {
        GameObject row = CreateDrawerRow(name, 44f, new Color(1f, 1f, 1f, 0.12f));
        GameObject swatch = LabSafetyUIFactory.Panel(row.transform, name + "Swatch", new Vector2(0.03f, 0.18f), new Vector2(0.13f, 0.82f), color);
        LabSafetyUIFactory.Text(swatch.transform, name + "Symbol", 14, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, Color.white).text = symbol;
        TMP_Text text = LabSafetyUIFactory.Text(row.transform, name + "Label", 15, new Vector2(0.17f, 0.10f), new Vector2(0.96f, 0.90f), TextAlignmentOptions.Left, new Color(0.90f, 0.95f, 1f, 1f));
        text.text = label;
    }

    private void AddDrawerText(string name, string text, int fontSize, Color color, float height)
    {
        GameObject row = CreateDrawerRow(name + "Row", height, new Color(1f, 1f, 1f, 0.10f));
        TMP_Text label = LabSafetyUIFactory.Text(row.transform, name, fontSize, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f), TextAlignmentOptions.TopLeft, color);
        label.text = text;
        label.overflowMode = TextOverflowModes.Ellipsis;
    }

    private Button AddDrawerButtonRow(string name, string label, Color background, Color foreground, float height)
    {
        GameObject row = CreateDrawerRow(name + "Row", height, background);
        Button button = row.AddComponent<Button>();
        button.targetGraphic = row.GetComponent<Image>();
        TMP_Text text = LabSafetyUIFactory.Text(row.transform, name + "Text", 15, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f), TextAlignmentOptions.Left, foreground);
        text.text = label;
        text.overflowMode = TextOverflowModes.Ellipsis;
        LabSafetyUIFactory.ApplyButtonColors(button, background);
        return button;
    }

    private GameObject CreateDrawerRow(string name, float height, Color background)
    {
        GameObject row = LabSafetyUIFactory.Panel(drawerContent, name, Vector2.zero, Vector2.one, background);
        LayoutElement element = row.AddComponent<LayoutElement>();
        element.preferredHeight = height;
        element.minHeight = height;
        return row;
    }

    private bool TryGetFacilityAtLocalPosition(Vector2 localPosition, out FacilityData selectedFacility)
    {
        selectedFacility = null;
        if (mapData == null || expandedSurface == null)
        {
            return false;
        }

        IReadOnlyList<FacilityData> facilities = facilityManager != null
            ? facilityManager.Facilities
            : BuildFacilitiesFromMapData();
        if (facilities == null || facilities.Count == 0)
        {
            return false;
        }

        const float tapRadiusPixels = 48f;
        float bestDistance = float.PositiveInfinity;
        foreach (FacilityData facility in facilities)
        {
            if (facility == null)
            {
                continue;
            }

            LabNode node = mapData.GetNode(facility.nodeId);
            if (node == null)
            {
                continue;
            }

            float distance = Vector2.Distance(localPosition, MapToUIPosition(node.mapPosition, expandedSurface));
            if (distance < bestDistance && distance <= tapRadiusPixels)
            {
                bestDistance = distance;
                selectedFacility = facility;
            }
        }

        return selectedFacility != null;
    }

    private Vector2 GetNearestWalkablePosition(Vector2 requestedPosition)
    {
        if (navigation != null && navigation.Pathfinding != null &&
            navigation.Pathfinding.TryProjectToNearestWalkablePosition(requestedPosition, out Vector2 walkablePosition))
        {
            return walkablePosition;
        }

        if (mapData == null)
        {
            return requestedPosition;
        }

        return new Vector2(
            Mathf.Clamp(requestedPosition.x, 0f, mapData.mapSize.x),
            Mathf.Clamp(requestedPosition.y, 0f, mapData.mapSize.y));
    }

    private void ClearHazards()
    {
        dynamicHazards.Clear();
        markHazardMode = false;
        setPositionMode = false;
        SetExpandedHintText(LocalizationManager.T("map.hazardsCleared"));
        HazardsChanged?.Invoke(dynamicHazards);
        RefreshDrawer();
        Refresh();
    }

    private void UndoLastHazard()
    {
        markHazardMode = false;
        setPositionMode = false;
        if (dynamicHazards.Count == 0)
        {
            SetExpandedHintText(LocalizationManager.T("map.noHazardsToUndo"));
            Refresh();
            return;
        }

        dynamicHazards.RemoveAt(dynamicHazards.Count - 1);
        SetExpandedHintText(LocalizationManager.T("map.hazardUndone"));
        HazardsChanged?.Invoke(dynamicHazards);
        RefreshDrawer();
        Refresh();
    }

    private void SetExpandedHint(string localizationKey)
    {
        expandedHintLocalizationKey = localizationKey;
        RefreshExpandedHint();
    }

    private void SetExpandedHintText(string text)
    {
        expandedHintLocalizationKey = string.Empty;
        if (expandedHint != null)
        {
            expandedHint.text = text ?? string.Empty;
        }
    }

    private void RefreshExpandedHint()
    {
        if (expandedHint != null && !string.IsNullOrWhiteSpace(expandedHintLocalizationKey))
        {
            expandedHint.text = LocalizationManager.T(expandedHintLocalizationKey);
        }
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

        CreateMapViewportBackdrop(surface);
        CreateRoomBoundary(surface);

        foreach (MapObstacle obstacle in mapData.obstacles)
        {
            CreateObstacle(surface, obstacle, showLabels);
        }

        foreach (LabEdge edge in mapData.edges)
        {
            LabNode from = mapData.GetNode(edge.fromNodeId);
            LabNode to = mapData.GetNode(edge.toNodeId);
            if (from != null && to != null)
            {
                LabSafetyUIFactory.Line(surface, "MapEdge", MapToUIPosition(from.mapPosition, surface), MapToUIPosition(to.mapPosition, surface), 3f, new Color(0.74f, 0.80f, 0.86f, 0.85f));
            }
        }

        DrawRoute(surface, showLabels);

        IReadOnlyList<FacilityData> facilities = facilityManager != null
            ? facilityManager.Facilities
            : BuildFacilitiesFromMapData();
        foreach (FacilityData facility in facilities)
        {
            LabNode node = mapData.GetNode(facility.nodeId);
            if (node != null)
            {
                bool activeTarget = IsCurrentTarget(facility);
                if (activeTarget)
                {
                    CreateTargetHighlight(surface, node.mapPosition, facility.MarkerColor, showLabels);
                }

                string label = showLabels
                    ? (activeTarget
                        ? LocalizationManager.T("map.currentTarget") + ": " + facility.DisplayName
                        : facility.DisplayName)
                    : string.Empty;
                CreateIcon(surface, "Point_" + facility.id, node.mapPosition, facility.MapIconLabel, facility.MarkerColor, label, activeTarget ? 34f : 26f);
            }
        }

        foreach (HazardPoint hazard in dynamicHazards)
        {
            CreateHazardZone(surface, hazard, showLabels);
            CreateIcon(surface, "Hazard_" + hazard.id, hazard.mapPosition, "!", LabSafetyUIFactory.Red, string.Empty, 34f);
        }

        CreateBeaconAnchorIcons(surface, showLabels);

        if (userPose != null && userPose.HasLocalizedPosition)
        {
            Color userColor = userPose.isHeadingCalibrated ? LabSafetyUIFactory.TechBlue : new Color(0.55f, 0.60f, 0.66f, 1f);
            GameObject userIcon = CreateIcon(surface, "UserPosition", userPose.CurrentMapPosition, "▲", userColor, showLabels ? LocalizationManager.T("map.user") : string.Empty, 30f);
            float heading = userPose.isHeadingCalibrated ? userPose.GetCurrentHeadingDegrees() : 0f;
            userIcon.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, -heading);
        }

        if (showLabels)
        {
            CreateScaleBar(surface);
        }
    }

    private void CreateRoomBoundary(RectTransform surface)
    {
        LabSafetyUIFactory.Line(surface, "MapBoundaryBottom", MapToUIPosition(Vector2.zero, surface), MapToUIPosition(new Vector2(mapData.mapSize.x, 0f), surface), 4f, new Color(0.12f, 0.18f, 0.26f, 0.9f));
        LabSafetyUIFactory.Line(surface, "MapBoundaryRight", MapToUIPosition(new Vector2(mapData.mapSize.x, 0f), surface), MapToUIPosition(mapData.mapSize, surface), 4f, new Color(0.12f, 0.18f, 0.26f, 0.9f));
        LabSafetyUIFactory.Line(surface, "MapBoundaryTop", MapToUIPosition(mapData.mapSize, surface), MapToUIPosition(new Vector2(0f, mapData.mapSize.y), surface), 4f, new Color(0.12f, 0.18f, 0.26f, 0.9f));
        LabSafetyUIFactory.Line(surface, "MapBoundaryLeft", MapToUIPosition(new Vector2(0f, mapData.mapSize.y), surface), MapToUIPosition(Vector2.zero, surface), 4f, new Color(0.12f, 0.18f, 0.26f, 0.9f));
    }

    private void CreateMapViewportBackdrop(RectTransform surface)
    {
        Rect viewport = GetMapViewport(surface);
        GameObject backdrop = LabSafetyUIFactory.Panel(surface, "MapViewportBackdrop", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0.985f, 0.995f, 1f, 0.95f));
        Image image = backdrop.GetComponent<Image>();
        image.raycastTarget = false;
        RectTransform rect = backdrop.GetComponent<RectTransform>();
        rect.anchoredPosition = viewport.center;
        rect.sizeDelta = viewport.size;
    }

    private void DrawRoute(RectTransform surface, bool expanded)
    {
        if (surface == null || navigation == null || navigation.CurrentPath == null || navigation.CurrentPath.Count <= 1)
        {
            return;
        }

        Color routeColor = GetRouteColor();
        float width = expanded ? routeWidth : Mathf.Max(7f, routeWidth * 0.58f);
        List<Vector2> mapRoutePoints = new List<Vector2>();
        mapRoutePoints.Add(userPose != null && userPose.HasLocalizedPosition
            ? userPose.CurrentMapPosition
            : navigation.CurrentPath[0].mapPosition);

        for (int i = 0; i < navigation.CurrentPath.Count; i++)
        {
            Vector2 nextPoint = navigation.CurrentPath[i].mapPosition;
            if (Vector2.Distance(mapRoutePoints[mapRoutePoints.Count - 1], nextPoint) >= 0.05f)
            {
                mapRoutePoints.Add(nextPoint);
            }
        }

        List<Vector2> routePoints = BuildOrthogonalDisplayRoute(mapRoutePoints, surface);
        if (routePoints.Count <= 1)
        {
            return;
        }

        Color shadow = new Color(0.08f, 0.12f, 0.18f, expanded ? 0.16f : 0.10f);
        for (int i = 1; i < routePoints.Count; i++)
        {
            DrawRouteSegment(surface, routePoints[i - 1], routePoints[i], shadow, width + (expanded ? 9f : 5f), "RouteShadow_" + i);
        }

        for (int i = 1; i < routePoints.Count; i++)
        {
            DrawRouteSegment(surface, routePoints[i - 1], routePoints[i], routeColor, width, "RouteBand_" + i);
        }

        DrawRouteArrows(surface, routePoints, routeColor, expanded);
    }

    private void DrawRouteSegment(RectTransform surface, Vector2 from, Vector2 to, Color color, float width, string name)
    {
        if (Vector2.Distance(from, to) < 2f)
        {
            return;
        }

        LabSafetyUIFactory.Line(surface, name, from, to, width, color);
    }

    private List<Vector2> BuildOrthogonalDisplayRoute(IReadOnlyList<Vector2> mapPoints, RectTransform surface)
    {
        List<Vector2> orthogonalMapPoints = new List<Vector2>();
        if (mapPoints == null || mapPoints.Count == 0)
        {
            return orthogonalMapPoints;
        }

        orthogonalMapPoints.Add(mapPoints[0]);
        for (int i = 1; i < mapPoints.Count; i++)
        {
            Vector2 from = orthogonalMapPoints[orthogonalMapPoints.Count - 1];
            Vector2 to = mapPoints[i];
            if (Mathf.Abs(from.x - to.x) > 0.01f && Mathf.Abs(from.y - to.y) > 0.01f)
            {
                orthogonalMapPoints.Add(new Vector2(from.x, to.y));
            }

            orthogonalMapPoints.Add(to);
        }

        List<Vector2> uiPoints = new List<Vector2>();
        foreach (Vector2 point in RemoveRedundantDisplayPoints(orthogonalMapPoints))
        {
            uiPoints.Add(MapToUIPosition(point, surface));
        }

        return uiPoints;
    }

    private static List<Vector2> RemoveRedundantDisplayPoints(List<Vector2> points)
    {
        if (points == null || points.Count <= 2)
        {
            return points ?? new List<Vector2>();
        }

        List<Vector2> result = new List<Vector2> { points[0] };
        for (int i = 1; i < points.Count - 1; i++)
        {
            Vector2 previous = result[result.Count - 1];
            Vector2 current = points[i];
            Vector2 next = points[i + 1];
            if (Vector2.Distance(previous, current) < 0.01f)
            {
                continue;
            }

            bool sameX = Mathf.Abs(previous.x - current.x) < 0.01f && Mathf.Abs(current.x - next.x) < 0.01f;
            bool sameY = Mathf.Abs(previous.y - current.y) < 0.01f && Mathf.Abs(current.y - next.y) < 0.01f;
            if (sameX || sameY)
            {
                continue;
            }

            result.Add(current);
        }

        if (Vector2.Distance(result[result.Count - 1], points[points.Count - 1]) >= 0.01f)
        {
            result.Add(points[points.Count - 1]);
        }

        return result;
    }

    private void DrawRouteArrows(RectTransform surface, List<Vector2> points, Color routeColor, bool expanded)
    {
        if (points == null || points.Count <= 1)
        {
            return;
        }

        float totalLength = CalculateUiPolylineLength(points);
        if (totalLength < 28f)
        {
            return;
        }

        int arrowCount = expanded
            ? Mathf.Clamp(Mathf.FloorToInt(totalLength / 150f), 1, 5)
            : Mathf.Clamp(Mathf.FloorToInt(totalLength / 120f), 1, 3);
        for (int i = 0; i < arrowCount; i++)
        {
            float distance = arrowCount == 1
                ? totalLength * 0.55f
                : Mathf.Lerp(totalLength * 0.22f, totalLength * 0.82f, i / (float)(arrowCount - 1));
            if (TrySamplePolyline(points, distance, out Vector2 position, out Vector2 direction))
            {
                CreateRouteArrowSymbol(surface, "RouteArrow_" + i, position, direction, routeColor, expanded ? 24f : 15f);
            }
        }
    }

    private static float CalculateUiPolylineLength(IReadOnlyList<Vector2> points)
    {
        float total = 0f;
        if (points == null)
        {
            return total;
        }

        for (int i = 1; i < points.Count; i++)
        {
            total += Vector2.Distance(points[i - 1], points[i]);
        }

        return total;
    }

    private static bool TrySamplePolyline(IReadOnlyList<Vector2> points, float distance, out Vector2 position, out Vector2 direction)
    {
        position = Vector2.zero;
        direction = Vector2.right;
        if (points == null || points.Count <= 1)
        {
            return false;
        }

        float remaining = Mathf.Max(0f, distance);
        for (int i = 1; i < points.Count; i++)
        {
            Vector2 from = points[i - 1];
            Vector2 to = points[i];
            float segmentLength = Vector2.Distance(from, to);
            if (segmentLength < 0.001f)
            {
                continue;
            }

            if (remaining <= segmentLength)
            {
                float t = remaining / segmentLength;
                position = Vector2.Lerp(from, to, t);
                direction = (to - from).normalized;
                return true;
            }

            remaining -= segmentLength;
        }

        position = points[points.Count - 1];
        direction = (points[points.Count - 1] - points[points.Count - 2]).normalized;
        return direction.sqrMagnitude > 0.001f;
    }

    private void CreateRouteArrowSymbol(RectTransform surface, string name, Vector2 position, Vector2 direction, Color routeColor, float size)
    {
        if (direction.sqrMagnitude < 0.001f)
        {
            return;
        }

        TMP_Text symbol = LabSafetyUIFactory.Text(surface, name, Mathf.RoundToInt(size), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), TextAlignmentOptions.Center, Color.white);
        symbol.text = ">";
        symbol.fontStyle = FontStyles.Bold;
        symbol.enableWordWrapping = false;
        RectTransform rect = symbol.rectTransform;
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(size * 1.4f, size * 1.4f);
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }

    private Color GetRouteColor()
    {
        if (navigation == null)
        {
            return LabSafetyUIFactory.TechBlue;
        }

        if (navigation.ActiveRouteKind == NavigationRouteKind.Escape)
        {
            return LabSafetyUIFactory.Gold;
        }

        if (navigation.ActiveRouteKind == NavigationRouteKind.FireExtinguisher)
        {
            return LabSafetyUIFactory.Red;
        }

        return LabSafetyUIFactory.TechBlue;
    }

    private void CreateObstacle(RectTransform surface, MapObstacle obstacle, bool showLabel)
    {
        Vector2 center = MapToUIPosition(obstacle.center, surface);
        Rect viewport = GetMapViewport(surface);
        Vector2 size = new Vector2(
            obstacle.size.x / mapData.mapSize.x * viewport.width,
            obstacle.size.y / mapData.mapSize.y * viewport.height);
        GameObject block = LabSafetyUIFactory.Panel(surface, "Obstacle_" + obstacle.id, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), GetObstacleColor(obstacle));
        Image blockImage = block.GetComponent<Image>();
        blockImage.sprite = GetMapBlockSprite();
        blockImage.raycastTarget = false;
        Outline outline = block.AddComponent<Outline>();
        outline.effectColor = new Color(0.22f, 0.32f, 0.44f, 0.20f);
        outline.effectDistance = new Vector2(1f, -1f);
        RectTransform rect = block.GetComponent<RectTransform>();
        rect.anchoredPosition = center;
        rect.sizeDelta = size;
        if (showLabel && !string.IsNullOrWhiteSpace(obstacle.DisplayName))
        {
            TMP_Text label = LabSafetyUIFactory.Text(block.transform, "Label", 14, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);
            label.text = obstacle.DisplayName;
            label.enableAutoSizing = true;
            label.fontSizeMin = 7f;
            label.fontSizeMax = 14f;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.fontStyle = FontStyles.Normal;
        }
    }

    private static Sprite GetMapBlockSprite()
    {
        if (mapBlockSprite != null)
        {
            return mapBlockSprite;
        }

        const int size = 128;
        const int radius = 10;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Map Block",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - x, x - (size - radius - 1), 0f);
                float dy = Mathf.Max(radius - y, y - (size - radius - 1), 0f);
                float edge = radius - Mathf.Sqrt(dx * dx + dy * dy);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(edge + 0.5f)));
            }
        }

        texture.Apply();
        mapBlockSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius));
        mapBlockSprite.name = "Map Block Sprite";
        return mapBlockSprite;
    }

    private static Color GetObstacleColor(MapObstacle obstacle)
    {
        string type = obstacle != null ? obstacle.obstacleType : string.Empty;
        if (type == "machine") return new Color(0.84f, 0.91f, 1f, 0.96f);
        if (type == "table" || type == "desk") return new Color(1f, 0.95f, 0.78f, 0.96f);
        if (type == "wall" || type == "wall_or_storage") return new Color(0.88f, 0.91f, 0.95f, 0.98f);
        if (type == "stair_or_platform" || type == "platform") return new Color(0.91f, 0.88f, 1f, 0.96f);
        return new Color(0.97f, 0.985f, 1f, 0.95f);
    }

    private void CreateBeaconAnchorIcons(RectTransform surface, bool showLabels)
    {
        List<BeaconAnchorDefinition> anchors = GetRenderableBeaconAnchors();
        if (anchors.Count == 0)
        {
            return;
        }

        int index = 0;
        foreach (BeaconAnchorDefinition anchor in anchors)
        {
            if (anchor == null || !TryResolveBeaconAnchorPosition(anchor, out Vector2 position))
            {
                continue;
            }

            string label = showLabels ? GetBeaconAnchorDisplayName(anchor) : string.Empty;
            CreateIcon(surface, "BeaconAnchor_" + index, position, "B", LabSafetyUIFactory.Green, label, 24f);
            index++;
        }
    }

    private static string GetBeaconAnchorDisplayName(BeaconAnchorDefinition anchor)
    {
        if (anchor == null)
        {
            return LocalizationManager.T("map.beaconAnchor");
        }

        if (LocalizationManager.IsChinese)
        {
            if (!string.IsNullOrWhiteSpace(anchor.displayNameCN)) return anchor.displayNameCN;
            if (!string.IsNullOrWhiteSpace(anchor.displayNameEN)) return anchor.displayNameEN;
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(anchor.displayNameEN)) return anchor.displayNameEN;
            if (!string.IsNullOrWhiteSpace(anchor.displayNameCN)) return anchor.displayNameCN;
        }

        return !string.IsNullOrWhiteSpace(anchor.beaconId) ? anchor.beaconId : LocalizationManager.T("map.beaconAnchor");
    }

    private List<BeaconAnchorDefinition> GetRenderableBeaconAnchors()
    {
        List<BeaconAnchorDefinition> anchors = new List<BeaconAnchorDefinition>();
        HashSet<string> seen = new HashSet<string>();
        AddRenderableBeaconAnchors(mapData != null ? mapData.beaconAnchors : null, anchors, seen, false);
        AddRenderableBeaconAnchors(beaconLocalizationBridge != null ? beaconLocalizationBridge.beaconAnchors : null, anchors, seen, true);
        return anchors;
    }

    private void AddRenderableBeaconAnchors(IEnumerable<BeaconAnchorDefinition> source, List<BeaconAnchorDefinition> anchors, HashSet<string> seen, bool skipMockAnchors)
    {
        if (source == null)
        {
            return;
        }

        foreach (BeaconAnchorDefinition anchor in source)
        {
            if (anchor == null || string.IsNullOrWhiteSpace(anchor.beaconId))
            {
                continue;
            }

            if (skipMockAnchors && IsAutoMockBeaconAnchor(anchor))
            {
                continue;
            }

            string key = anchor.beaconId.Trim().ToLowerInvariant();
            if (!seen.Add(key))
            {
                continue;
            }

            anchors.Add(anchor);
        }
    }

    private bool IsAutoMockBeaconAnchor(BeaconAnchorDefinition anchor)
    {
        if (anchor == null || beaconLocalizationBridge == null || string.IsNullOrWhiteSpace(beaconLocalizationBridge.mockBeaconIdPrefix))
        {
            return false;
        }

        return !string.IsNullOrWhiteSpace(anchor.beaconId) &&
            anchor.beaconId.StartsWith(beaconLocalizationBridge.mockBeaconIdPrefix, StringComparison.OrdinalIgnoreCase);
    }

    private bool TryResolveBeaconAnchorPosition(BeaconAnchorDefinition anchor, out Vector2 position)
    {
        position = Vector2.zero;
        if (anchor == null)
        {
            return false;
        }

        if (anchor.hasMapPosition)
        {
            position = anchor.mapPosition;
            return true;
        }

        LabNode node = mapData != null ? mapData.GetNode(anchor.nodeId) : null;
        if (node == null)
        {
            return false;
        }

        position = node.mapPosition;
        return true;
    }

    private IReadOnlyList<FacilityData> BuildFacilitiesFromMapData()
    {
        List<FacilityData> facilities = new List<FacilityData>();
        if (mapData == null || mapData.emergencyPoints == null)
        {
            return facilities;
        }

        foreach (EmergencyPoint point in mapData.emergencyPoints)
        {
            FacilityData facility = FacilityData.FromEmergencyPoint(point, mapData.GetNode(point.nodeId));
            if (facility != null)
            {
                facilities.Add(facility);
            }
        }

        return facilities;
    }

    private void CreateMapLegend(RectTransform surface)
    {
        GameObject legend = LabSafetyUIFactory.Panel(surface, "ExpandedMapLegend", new Vector2(0.015f, 0.015f), new Vector2(0.245f, 0.205f), new Color(1f, 1f, 1f, 0.58f));
        LabSafetyUIFactory.AddSoftShadow(legend, new Vector2(0f, -5f), 0.10f);
        AddGlassOutline(legend, 0.26f);
        LabSafetyUIFactory.LocalizedTextElement(legend.transform, "LegendTitle", "map.legend", 13, new Vector2(0.08f, 0.78f), new Vector2(0.92f, 0.96f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark);
        bool hasBeaconAnchors = GetRenderableBeaconAnchors().Count > 0;
        CreateLegendRow(legend.transform, "LegendExit", hasBeaconAnchors ? 0.62f : 0.58f, LabSafetyUIFactory.Gold, "E", "map.exit");
        CreateLegendRow(legend.transform, "LegendExtinguisher", hasBeaconAnchors ? 0.47f : 0.40f, LabSafetyUIFactory.Red, "F", "map.extinguisher");
        CreateLegendRow(legend.transform, "LegendFirstAid", hasBeaconAnchors ? 0.32f : 0.22f, LabSafetyUIFactory.TechBlue, "+", "map.firstAid");
        CreateLegendRow(legend.transform, "LegendHazard", hasBeaconAnchors ? 0.17f : 0.04f, LabSafetyUIFactory.Red, "!", "map.hazard");
        if (hasBeaconAnchors)
        {
            CreateLegendRow(legend.transform, "LegendBeaconAnchor", 0.02f, LabSafetyUIFactory.Green, "B", "map.beaconAnchor");
        }
    }

    private void CreateLegendRow(Transform parent, string name, float y, Color color, string symbol, string labelKey)
    {
        GameObject swatch = LabSafetyUIFactory.Panel(parent, name + "Swatch", new Vector2(0.08f, y), new Vector2(0.20f, y + 0.14f), color);
        LabSafetyUIFactory.Text(swatch.transform, name + "Symbol", 12, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, Color.white).text = symbol;
        LabSafetyUIFactory.LocalizedTextElement(parent, name + "Label", labelKey, 12, new Vector2(0.25f, y), new Vector2(0.94f, y + 0.14f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted);
    }

    private void CreateScaleBar(RectTransform surface)
    {
        if (mapData == null || surface.rect.width <= 0f || surface.rect.height <= 0f)
        {
            return;
        }

        Rect viewport = GetMapViewport(surface);
        float pixelsPerMapUnit = Mathf.Min(viewport.width / mapData.mapSize.x, viewport.height / mapData.mapSize.y);
        float scaleMeters = mapData.mapSize.x >= 12f ? 2f : 1f;
        float scaleWidth = pixelsPerMapUnit * scaleMeters;
        float right = viewport.xMax - 34f;
        float bottom = viewport.yMin + 34f;
        Vector2 from = new Vector2(right - scaleWidth, bottom);
        Vector2 to = new Vector2(right, bottom);
        LabSafetyUIFactory.Line(surface, "MapScaleBar", from, to, 5f, LabSafetyUIFactory.TextDark);
        TMP_Text label = LabSafetyUIFactory.Text(surface, "MapScaleLabel", 13, new Vector2(0.72f, 0.02f), new Vector2(0.98f, 0.10f), TextAlignmentOptions.Right, LabSafetyUIFactory.TextDark);
        label.text = $"{LocalizationManager.T("map.scale")}: {scaleMeters:0.#} m";
    }

    private void CreateRouteSummary(RectTransform surface)
    {
        GameObject summary = LabSafetyUIFactory.Panel(surface, "RouteSummary", new Vector2(0.015f, 0.805f), new Vector2(0.42f, 0.98f), new Color(1f, 1f, 1f, 0.58f));
        LabSafetyUIFactory.AddSoftShadow(summary, new Vector2(0f, -5f), 0.10f);
        AddGlassOutline(summary, 0.26f);
        TMP_Text title = LabSafetyUIFactory.LocalizedTextElement(summary.transform, "RouteSummaryTitle", "map.routeSummary", 13, new Vector2(0.05f, 0.76f), new Vector2(0.95f, 0.95f), TextAlignmentOptions.Left, LabSafetyUIFactory.TechBlue);
        TMP_Text body = LabSafetyUIFactory.Text(summary.transform, "RouteSummaryBody", 12, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.73f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted);
        title.text = LocalizationManager.T("map.routeSummary");
        body.text = BuildRouteSummaryText();
    }

    private string BuildRouteSummaryText()
    {
        if (navigation == null || navigation.CurrentPath == null || navigation.CurrentPath.Count <= 1)
        {
            return LocalizationManager.T("map.noActiveRoute");
        }

        string routeType = GetRouteTypeLabel();
        string target = navigation.CurrentTarget != null ? navigation.CurrentTarget.DisplayName : LocalizationManager.T("navigation.target");
        string distance = $"{navigation.CurrentPathDistance:0.0} m";
        string hazards = dynamicHazards.Count.ToString();
        string location = userPose != null && userPose.HasLocalizedPosition
            ? $"{LocalizeLocalizationSource(userPose.lastLocalizationSource)} · {Mathf.RoundToInt(userPose.localizationConfidence * 100f)}%"
            : LocalizationManager.T("localization.waiting");

        return
            $"{routeType} · {LocalizationManager.T("navigation.target")}: {target}\n" +
            $"{LocalizationManager.T("navigation.distance")}: {distance} · {LocalizationManager.T("map.activeHazards")}: {hazards}\n" +
            $"{LocalizationManager.T("navigation.localization")}: {location}";
    }

    private void CreateRouteSteps(RectTransform surface)
    {
        if (navigation == null || navigation.CurrentPath == null || navigation.CurrentPath.Count <= 1)
        {
            return;
        }

        GameObject steps = LabSafetyUIFactory.Panel(surface, "RouteSteps", new Vector2(0.27f, 0.015f), new Vector2(0.69f, 0.205f), new Color(1f, 1f, 1f, 0.58f));
        LabSafetyUIFactory.AddSoftShadow(steps, new Vector2(0f, -5f), 0.10f);
        AddGlassOutline(steps, 0.26f);
        LabSafetyUIFactory.LocalizedTextElement(steps.transform, "RouteStepsTitle", "map.routeSteps", 13, new Vector2(0.05f, 0.76f), new Vector2(0.95f, 0.95f), TextAlignmentOptions.Left, LabSafetyUIFactory.TechBlue);
        TMP_Text body = LabSafetyUIFactory.Text(steps.transform, "RouteStepsBody", 12, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.73f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted);
        body.text = BuildRouteStepsText();
    }

    private string BuildRouteStepsText()
    {
        if (navigation == null || navigation.CurrentPath == null || navigation.CurrentPath.Count <= 1)
        {
            return LocalizationManager.T("map.noActiveRoute");
        }

        List<RouteStepInfo> routeSteps = RouteStepFormatter.BuildSteps(
            navigation.CurrentPath,
            userPose != null && userPose.HasLocalizedPosition ? userPose.CurrentMapPosition : navigation.CurrentPath[0].mapPosition,
            userPose != null && userPose.isHeadingCalibrated,
            userPose != null ? userPose.GetCurrentHeadingDegrees() : 0f,
            4);
        List<string> lines = new List<string>();
        foreach (RouteStepInfo step in routeSteps)
        {
            string direction = LocalizationManager.T(step.directionLocalizationKey);
            string angle = step.hasRelativeAngle ? $" · {Mathf.RoundToInt(Mathf.Abs(step.relativeAngleDegrees))}°" : string.Empty;
            lines.Add($"{step.stepNumber}. {direction}{angle} · {step.distanceMeters:0.0} m");
        }

        if (navigation.CurrentTarget != null && lines.Count < 4)
        {
            lines.Add($"{LocalizationManager.T("navigation.target")}: {navigation.CurrentTarget.DisplayName}");
        }

        return string.Join("\n", lines);
    }

    private string GetRouteTypeLabel()
    {
        if (navigation == null)
        {
            return LocalizationManager.T("map.routeSummary");
        }

        if (navigation.ActiveRouteKind == NavigationRouteKind.Escape)
        {
            return LocalizationManager.T("map.routeEscape");
        }

        if (navigation.ActiveRouteKind == NavigationRouteKind.FireExtinguisher)
        {
            return LocalizationManager.T("map.routeFireExtinguisher");
        }

        if (navigation.ActiveRouteKind == NavigationRouteKind.EmergencyKit)
        {
            return LocalizationManager.T("map.routeFirstAid");
        }

        return LocalizationManager.T("map.routeSummary");
    }

    private static string LocalizeLocalizationSource(string source)
    {
        if (string.Equals(source, "Beacon", StringComparison.OrdinalIgnoreCase))
        {
            return LocalizationManager.T("localization.beacon");
        }

        if (string.Equals(source, "Beacon RSSI", StringComparison.OrdinalIgnoreCase))
        {
            return LocalizationManager.T("localization.beaconRssi");
        }

        if (string.Equals(source, "Manual Map Selection", StringComparison.OrdinalIgnoreCase))
        {
            return LocalizationManager.T("localization.manualMap");
        }

        return string.IsNullOrWhiteSpace(source) ? LocalizationManager.T("localization.manual") : source;
    }

    private void CreateFacilityRouteList(RectTransform surface)
    {
        IReadOnlyList<FacilityData> facilities = facilityManager != null
            ? facilityManager.Facilities
            : BuildFacilitiesFromMapData();
        if (facilities == null || facilities.Count == 0)
        {
            return;
        }

        List<FacilityRouteListItem> items = BuildFacilityRouteItems(facilities);
        if (items.Count == 0)
        {
            return;
        }

        GameObject list = LabSafetyUIFactory.Panel(surface, "FacilityRouteList", new Vector2(0.72f, 0.23f), new Vector2(0.985f, 0.61f), new Color(1f, 1f, 1f, 0.58f));
        LabSafetyUIFactory.AddSoftShadow(list, new Vector2(0f, -5f), 0.10f);
        AddGlassOutline(list, 0.26f);
        LabSafetyUIFactory.LocalizedTextElement(list.transform, "FacilityRouteListTitle", "map.facilities", 13, new Vector2(0.06f, 0.88f), new Vector2(0.94f, 0.98f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark);

        int count = Mathf.Min(6, items.Count);
        float rowHeight = 0.78f / Mathf.Max(1, count);
        for (int i = 0; i < count; i++)
        {
            FacilityRouteListItem item = items[i];
            FacilityData facility = item.facility;
            if (facility == null)
            {
                continue;
            }

            bool active = navigation != null && navigation.CurrentTarget != null && navigation.CurrentTarget.id == facility.id;
            bool reachable = item.reachable;
            float rowTop = 0.84f - i * rowHeight;
            float rowBottom = Mathf.Max(0.04f, rowTop - rowHeight + 0.018f);
            Color background = active ? facility.MarkerColor : reachable ? new Color(1f, 1f, 1f, 0.50f) : new Color(0.90f, 0.92f, 0.95f, 0.48f);
            Color foreground = active ? Color.white : reachable ? LabSafetyUIFactory.TechBlue : LabSafetyUIFactory.TextMuted;
            string distanceLabel = reachable ? $" · {item.distance:0.0} m" : " · -";
            Button button = LabSafetyUIFactory.Button(list.transform, "FacilityRoute_" + facility.id, facility.MapIconLabel + "  " + facility.DisplayName + distanceLabel, 11, new Vector2(0.06f, rowBottom), new Vector2(0.94f, rowTop), background, foreground);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.enableAutoSizing = true;
                label.fontSizeMin = 8f;
                label.fontSizeMax = 12f;
                label.alignment = TextAlignmentOptions.Left;
                label.overflowMode = TextOverflowModes.Ellipsis;
            }

            string facilityId = facility.id;
            string displayName = facility.DisplayName;
            button.interactable = reachable;
            if (reachable)
            {
                button.onClick.AddListener(() =>
                {
                    navigation?.StartRouteToPoint(facilityId);
                    expandedHint.text = LocalizationManager.T("navigation.routeUpdated") + " " + displayName;
                    Refresh();
                });
            }
        }
    }

    private static void AddGlassOutline(GameObject target, float alpha)
    {
        if (target == null)
        {
            return;
        }

        Outline outline = target.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, alpha);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
    }

    private List<FacilityRouteListItem> BuildFacilityRouteItems(IReadOnlyList<FacilityData> facilities)
    {
        List<FacilityRouteListItem> items = new List<FacilityRouteListItem>();
        foreach (FacilityData facility in facilities)
        {
            if (facility == null)
            {
                continue;
            }

            bool reachable = TryGetFacilityRouteDistance(facility, out float distance);
            items.Add(new FacilityRouteListItem
            {
                facility = facility,
                reachable = reachable,
                distance = reachable ? distance : float.PositiveInfinity
            });
        }

        items.Sort((left, right) =>
        {
            int reachableComparison = right.reachable.CompareTo(left.reachable);
            if (reachableComparison != 0) return reachableComparison;

            int distanceComparison = left.distance.CompareTo(right.distance);
            if (distanceComparison != 0) return distanceComparison;

            return string.Compare(left.facility.DisplayName, right.facility.DisplayName, StringComparison.OrdinalIgnoreCase);
        });
        return items;
    }

    private bool TryGetFacilityRouteDistance(FacilityData facility, out float distance)
    {
        distance = 0f;
        if (facility == null || navigation == null || navigation.Pathfinding == null || userPose == null)
        {
            return false;
        }

        if (!navigation.Pathfinding.TryGetReachablePathToPoint(userPose.CurrentMapPosition, facility.id, out List<LabNode> route, out _))
        {
            return false;
        }

        distance = navigation.Pathfinding.CalculatePathDistance(route);
        return route.Count > 1;
    }

    private struct FacilityRouteListItem
    {
        public FacilityData facility;
        public bool reachable;
        public float distance;
    }

    private void CreateHazardSummary(RectTransform surface)
    {
        if (dynamicHazards.Count == 0)
        {
            return;
        }

        GameObject summary = LabSafetyUIFactory.Panel(surface, "HazardSummary", new Vector2(0.70f, 0.885f), new Vector2(0.985f, 0.98f), new Color(1f, 1f, 1f, 0.94f));
        LabSafetyUIFactory.AddSoftShadow(summary, new Vector2(0f, -5f), 0.10f);
        TMP_Text title = LabSafetyUIFactory.LocalizedTextElement(summary.transform, "HazardSummaryTitle", "map.activeHazards", 13, new Vector2(0.06f, 0.56f), new Vector2(0.94f, 0.90f), TextAlignmentOptions.Left, LabSafetyUIFactory.Red);
        TMP_Text body = LabSafetyUIFactory.Text(summary.transform, "HazardSummaryBody", 12, new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.56f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted);
        title.text = LocalizationManager.T("map.activeHazards");
        body.text = dynamicHazards.Count + " · " + LocalizationManager.T("map.routeAvoidsHazards");
    }

    private void CreateHazardZone(RectTransform surface, HazardPoint hazard, bool showLabels)
    {
        Vector2 center = MapToUIPosition(hazard.mapPosition, surface);
        float diameter = Mathf.Max(0.2f, hazard.radius) * 2f;
        Rect viewport = GetMapViewport(surface);
        float pixelsPerMapUnit = Mathf.Min(viewport.width / mapData.mapSize.x, viewport.height / mapData.mapSize.y);
        float circleSize = diameter * pixelsPerMapUnit;
        GameObject outerZone = LabSafetyUIFactory.Panel(surface, "HazardOuterZone_" + hazard.id, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0.86f, 0.12f, 0.12f, 0.11f));
        Image outerImage = outerZone.GetComponent<Image>();
        outerImage.sprite = GetHazardCircleSprite();
        outerImage.raycastTarget = false;
        RectTransform outerRect = outerZone.GetComponent<RectTransform>();
        outerRect.anchoredPosition = center;
        outerRect.sizeDelta = new Vector2(circleSize + (showLabels ? 20f : 10f), circleSize + (showLabels ? 20f : 10f));

        GameObject zone = LabSafetyUIFactory.Panel(surface, "HazardZone_" + hazard.id, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0.86f, 0.12f, 0.12f, 0.26f));
        Image zoneImage = zone.GetComponent<Image>();
        zoneImage.sprite = GetHazardCircleSprite();
        zoneImage.raycastTarget = false;
        RectTransform rect = zone.GetComponent<RectTransform>();
        rect.anchoredPosition = center;
        rect.sizeDelta = new Vector2(circleSize, circleSize);

        if (showLabels)
        {
            TMP_Text radius = LabSafetyUIFactory.Text(zone.transform, "HazardRadiusLabel", 11, new Vector2(0.08f, -0.10f), new Vector2(0.92f, 0.12f), TextAlignmentOptions.Center, LabSafetyUIFactory.Red);
            radius.text = $"R {hazard.radius:0.0} m";
        }
    }

    private bool IsCurrentTarget(FacilityData facility)
    {
        return facility != null &&
            navigation != null &&
            navigation.CurrentTarget != null &&
            navigation.CurrentTarget.id == facility.id;
    }

    private void CreateTargetHighlight(RectTransform surface, Vector2 mapPosition, Color color, bool expanded)
    {
        Vector2 center = MapToUIPosition(mapPosition, surface);
        float size = expanded ? 64f : 44f;
        Color outerColor = color;
        outerColor.a = expanded ? 0.22f : 0.18f;
        GameObject outer = LabSafetyUIFactory.Panel(surface, "CurrentTargetOuter", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), outerColor);
        Image outerImage = outer.GetComponent<Image>();
        outerImage.sprite = GetHazardCircleSprite();
        outerImage.raycastTarget = false;
        RectTransform outerRect = outer.GetComponent<RectTransform>();
        outerRect.anchoredPosition = center;
        outerRect.sizeDelta = new Vector2(size, size);

        Color innerColor = color;
        innerColor.a = expanded ? 0.34f : 0.28f;
        GameObject inner = LabSafetyUIFactory.Panel(surface, "CurrentTargetInner", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), innerColor);
        Image innerImage = inner.GetComponent<Image>();
        innerImage.sprite = GetHazardCircleSprite();
        innerImage.raycastTarget = false;
        RectTransform innerRect = inner.GetComponent<RectTransform>();
        innerRect.anchoredPosition = center;
        innerRect.sizeDelta = new Vector2(size * 0.64f, size * 0.64f);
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
            Rect viewport = GetMapViewport(surface);
            bool placeOnLeft = local.x > viewport.center.x + viewport.width * 0.24f;
            Vector2 labelMin = placeOnLeft ? new Vector2(-4.80f, -0.16f) : new Vector2(1.12f, -0.16f);
            Vector2 labelMax = placeOnLeft ? new Vector2(-0.12f, 1.16f) : new Vector2(5.80f, 1.16f);
            GameObject labelPanel = LabSafetyUIFactory.Panel(icon.transform, name + "LabelPanel", labelMin, labelMax, new Color(0.97f, 0.985f, 1f, 0.92f));
            Image labelImage = labelPanel.GetComponent<Image>();
            labelImage.sprite = GetMapBlockSprite();
            labelImage.raycastTarget = false;
            TMP_Text labelText = LabSafetyUIFactory.Text(labelPanel.transform, name + "Label", 13, new Vector2(0.08f, 0.10f), new Vector2(0.92f, 0.90f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);
            labelText.text = label;
            labelText.enableAutoSizing = true;
            labelText.fontSizeMin = 9f;
            labelText.fontSizeMax = 13f;
            labelText.overflowMode = TextOverflowModes.Ellipsis;
        }
        return icon;
    }

    private Vector2 MapToUIPosition(Vector2 mapPosition, RectTransform surface)
    {
        if (surface == null || mapData == null)
        {
            return Vector2.zero;
        }

        Rect viewport = GetMapViewport(surface);
        return new Vector2(
            viewport.xMin + Mathf.Clamp01(mapPosition.x / mapData.mapSize.x) * viewport.width,
            viewport.yMin + Mathf.Clamp01(mapPosition.y / mapData.mapSize.y) * viewport.height);
    }

    private Vector2 UIToMapPosition(Vector2 localUIPosition, RectTransform surface)
    {
        if (surface == null || mapData == null)
        {
            return Vector2.zero;
        }

        Rect viewport = GetMapViewport(surface);
        return new Vector2(
            Mathf.Clamp01((localUIPosition.x - viewport.xMin) / viewport.width) * mapData.mapSize.x,
            Mathf.Clamp01((localUIPosition.y - viewport.yMin) / viewport.height) * mapData.mapSize.y);
    }

    private Rect GetMapViewport(RectTransform surface)
    {
        float width = Mathf.Max(1f, surface != null ? surface.rect.width : 1f);
        float height = Mathf.Max(1f, surface != null ? surface.rect.height : 1f);
        if (mapData == null || mapData.mapSize.x <= 0f || mapData.mapSize.y <= 0f)
        {
            return new Rect(-width * 0.5f, -height * 0.5f, width, height);
        }

        float mapAspect = mapData.mapSize.x / mapData.mapSize.y;
        float surfaceAspect = width / height;
        float viewportWidth = width;
        float viewportHeight = height;
        if (surfaceAspect > mapAspect)
        {
            viewportWidth = height * mapAspect;
        }
        else
        {
            viewportHeight = width / mapAspect;
        }

        return new Rect(-viewportWidth * 0.5f, -viewportHeight * 0.5f, viewportWidth, viewportHeight);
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
