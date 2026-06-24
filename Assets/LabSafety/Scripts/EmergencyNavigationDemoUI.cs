using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class EmergencyNavigationDemoUI : MonoBehaviour
{
    public RecognitionManager recognitionManager;
    public GameObject panel;
    public TMP_Text statusText;
    public LabMapData mapData;
    public UserPoseProvider userPoseProvider;
    public NavigationManager navigationManager;
    public MiniMapController miniMapController;
    public ARDirectionMarkerUI directionMarkerUI;
    public ARRouteArrowUI routeArrowUI;
    public ARGroundRouteController groundRouteController;
    public FacilityInfoPanel facilityInfoPanel;
    public GameObject navigationChromeRoot;
    public GameObject navigationActionsRoot;
    public Button escapeRouteButton;
    public Button extinguisherRouteButton;
    public Button emergencyKitRouteButton;

    private LabHomeDashboardUI returnDashboard;
    private int debugNodeIndex;

    public static EmergencyNavigationDemoUI CreateDefaultNavigation()
    {
        EnsureEventSystem();
        LocalizationManager.EnsureInstance();

        GameObject canvasObject = new GameObject("EmergencyNavigationCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 260;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 2560f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();

        EmergencyNavigationDemoUI ui = canvasObject.AddComponent<EmergencyNavigationDemoUI>();
        ui.EnsureControllers();
        ui.BuildUI(canvasObject.transform);
        ui.Hide(false);
        return ui;
    }

    private void OnEnable()
    {
        LocalizationManager.LanguageChanged += RefreshStatus;
    }

    private void OnDisable()
    {
        LocalizationManager.LanguageChanged -= RefreshStatus;
    }

    private void OnDestroy()
    {
        if (navigationManager != null)
        {
            navigationManager.NavigationChanged -= RefreshStatus;
        }

        if (groundRouteController != null)
        {
            groundRouteController.StateChanged -= RefreshStatus;
        }

        if (miniMapController != null)
        {
            miniMapController.HazardsChanged -= navigationManager.SetDynamicHazards;
            miniMapController.ExpandedMapVisibilityChanged -= HandleExpandedMapVisibilityChanged;
        }
    }

    public void Show(LabHomeDashboardUI dashboard)
    {
        returnDashboard = dashboard;
        EnsureControllers();
        if (panel == null)
        {
            BuildUI(transform);
        }

        panel.SetActive(true);
        miniMapController.CloseExpandedMap();
        groundRouteController.BeginSession();
        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }

        if (recognitionManager != null)
        {
            recognitionManager.SetRecognitionPaused(true);
            recognitionManager.SetTargetInfoCardsSuppressed(true);
        }

        facilityInfoPanel.Hide();
        navigationManager.SetIdle();
        miniMapController.Refresh();
        RefreshStatus();
    }

    public void Hide(bool returnHome)
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }

        groundRouteController?.EndSession();

        if (!returnHome)
        {
            return;
        }

        if (recognitionManager != null)
        {
            recognitionManager.EnterHomeMode();
        }
        else if (returnDashboard != null)
        {
            returnDashboard.ShowHome();
        }
        else
        {
            LabSafetySceneFlow.LoadHome();
        }
    }

    private void EnsureControllers()
    {
        mapData = mapData != null ? mapData : Resources.Load<LabMapData>("MockLabMap");
        if (mapData == null)
        {
            mapData = LabMapData.CreateRuntimeMock();
        }

        userPoseProvider = userPoseProvider != null ? userPoseProvider : gameObject.GetComponent<UserPoseProvider>() ?? gameObject.AddComponent<UserPoseProvider>();
        navigationManager = navigationManager != null ? navigationManager : gameObject.GetComponent<NavigationManager>() ?? gameObject.AddComponent<NavigationManager>();
        miniMapController = miniMapController != null ? miniMapController : gameObject.GetComponent<MiniMapController>() ?? gameObject.AddComponent<MiniMapController>();
        directionMarkerUI = directionMarkerUI != null ? directionMarkerUI : gameObject.GetComponent<ARDirectionMarkerUI>() ?? gameObject.AddComponent<ARDirectionMarkerUI>();
        routeArrowUI = routeArrowUI != null ? routeArrowUI : gameObject.GetComponent<ARRouteArrowUI>() ?? gameObject.AddComponent<ARRouteArrowUI>();
        groundRouteController = groundRouteController != null ? groundRouteController : gameObject.GetComponent<ARGroundRouteController>() ?? gameObject.AddComponent<ARGroundRouteController>();
        facilityInfoPanel = facilityInfoPanel != null ? facilityInfoPanel : gameObject.GetComponent<FacilityInfoPanel>() ?? gameObject.AddComponent<FacilityInfoPanel>();

        userPoseProvider.Initialize(mapData);
        navigationManager.Initialize(mapData, userPoseProvider);
        groundRouteController.Initialize(navigationManager, userPoseProvider, Camera.main);
    }

    private void BuildUI(Transform canvasTransform)
    {
        panel = LabSafetyUIFactory.Panel(canvasTransform, "EmergencyNavigationPanel", Vector2.zero, Vector2.one, Color.clear);
        panel.GetComponent<Image>().raycastTarget = false;

        navigationChromeRoot = new GameObject("NavigationChrome");
        navigationChromeRoot.transform.SetParent(panel.transform, false);
        RectTransform chromeRect = navigationChromeRoot.AddComponent<RectTransform>();
        chromeRect.anchorMin = Vector2.zero;
        chromeRect.anchorMax = Vector2.one;
        chromeRect.offsetMin = Vector2.zero;
        chromeRect.offsetMax = Vector2.zero;

        Button home = LabSafetyUIFactory.LocalizedButton(navigationChromeRoot.transform, "BackHomeButton", "common.home", 22, new Vector2(0.03f, 0.91f), new Vector2(0.20f, 0.975f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
        home.onClick.AddListener(() => Hide(true));
        Button calibrate = LabSafetyUIFactory.LocalizedButton(navigationChromeRoot.transform, "CalibrateDirectionButton", "navigation.calibrate", 18, new Vector2(0.62f, 0.91f), new Vector2(0.97f, 0.975f), LabSafetyUIFactory.Green, Color.white);
        calibrate.onClick.AddListener(groundRouteController.CalibrateAndStartPlacement);

        GameObject statusCard = LabSafetyUIFactory.Panel(navigationChromeRoot.transform, "StatusCard", new Vector2(0.34f, 0.82f), new Vector2(0.73f, 0.895f), LabSafetyUIFactory.Navy);
        statusText = LabSafetyUIFactory.Text(statusCard.transform, "StatusText", 18, new Vector2(0.04f, 0.10f), new Vector2(0.96f, 0.90f), TextAlignmentOptions.Center, Color.white);

        miniMapController.Initialize(mapData, userPoseProvider, navigationManager);
        miniMapController.HazardsChanged += navigationManager.SetDynamicHazards;
        miniMapController.ExpandedMapVisibilityChanged += HandleExpandedMapVisibilityChanged;
        miniMapController.Build(navigationChromeRoot.transform, panel.transform);

        navigationActionsRoot = LabSafetyUIFactory.Panel(navigationChromeRoot.transform, "NavigationActions", new Vector2(0.76f, 0.43f), new Vector2(0.97f, 0.73f), LabSafetyUIFactory.Navy);
        escapeRouteButton = LabSafetyUIFactory.LocalizedButton(navigationActionsRoot.transform, "EscapeRouteButton", "navigation.escape", 17, new Vector2(0.08f, 0.69f), new Vector2(0.92f, 0.92f), LabSafetyUIFactory.Red, Color.white);
        escapeRouteButton.onClick.AddListener(navigationManager.ToggleEscapeRoute);
        extinguisherRouteButton = LabSafetyUIFactory.LocalizedButton(navigationActionsRoot.transform, "ExtinguisherRouteButton", "navigation.extinguisherRoute", 16, new Vector2(0.08f, 0.39f), new Vector2(0.92f, 0.62f), new Color(0.82f, 0.28f, 0.12f, 1f), Color.white);
        extinguisherRouteButton.onClick.AddListener(navigationManager.ToggleFireExtinguisherRoute);
        emergencyKitRouteButton = LabSafetyUIFactory.LocalizedButton(navigationActionsRoot.transform, "EmergencyKitRouteButton", "navigation.emergencyKitRoute", 16, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.31f), LabSafetyUIFactory.TechBlue, Color.white);
        emergencyKitRouteButton.onClick.AddListener(navigationManager.ToggleEmergencyKitRoute);

        facilityInfoPanel.Build(navigationChromeRoot.transform);
        directionMarkerUI.Initialize(mapData, userPoseProvider, navigationManager, facilityInfoPanel);
        directionMarkerUI.Build(navigationChromeRoot.transform);
        routeArrowUI.Initialize(navigationManager, userPoseProvider, groundRouteController);
        routeArrowUI.Build(navigationChromeRoot.transform);

        // The compact map must remain readable above moving AR labels.
        miniMapController.miniMapRoot.transform.SetAsLastSibling();
        BuildDebugControls(navigationChromeRoot.transform);
        // Primary navigation actions must win raycasts when AR direction labels overlap them.
        navigationActionsRoot.transform.SetAsLastSibling();
        navigationManager.NavigationChanged += RefreshStatus;
        groundRouteController.StateChanged += RefreshStatus;
        RefreshStatus();
    }

    private void HandleExpandedMapVisibilityChanged(bool expanded)
    {
        if (navigationChromeRoot != null)
        {
            navigationChromeRoot.SetActive(!expanded);
        }

        groundRouteController?.SetModalSuppressed(expanded);
        routeArrowUI?.SetModalSuppressed(expanded);

        if (expanded)
        {
            facilityInfoPanel?.Hide();
        }
    }

    private void BuildDebugControls(Transform parent)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        GameObject debug = LabSafetyUIFactory.Panel(parent, "NavigationDebugControls", new Vector2(0.03f, 0.02f), new Vector2(0.43f, 0.10f), new Color(0.015f, 0.055f, 0.13f, 0.88f));
        Button nextNode = LabSafetyUIFactory.LocalizedButton(debug.transform, "NextNodeButton", "debug.nextNode", 16, new Vector2(0.04f, 0.18f), new Vector2(0.47f, 0.82f), LabSafetyUIFactory.TechBlue, Color.white);
        nextNode.onClick.AddListener(CycleCurrentNode);
        Button heading = LabSafetyUIFactory.LocalizedButton(debug.transform, "HeadingButton", "debug.heading", 15, new Vector2(0.53f, 0.18f), new Vector2(0.96f, 0.82f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
        heading.onClick.AddListener(() => userPoseProvider.SetDebugHeading(userPoseProvider.rawDeviceYawDegrees + 45f));
#endif
    }

    private void CycleCurrentNode()
    {
        string[] demoNodes = { "entrance", "bench_area", "chemical_area", "corridor" };
        debugNodeIndex = (debugNodeIndex + 1) % demoNodes.Length;
        userPoseProvider.SetCurrentNode(demoNodes[debugNodeIndex]);
    }

    private void RefreshStatus()
    {
        if (statusText == null || navigationManager == null)
        {
            return;
        }

        string groundStatus;
        if (!userPoseProvider.isHeadingCalibrated)
        {
            groundStatus = LocalizationManager.T("navigation.calibrationRequired");
        }
        else if (groundRouteController.state == ARGroundRouteState.SearchingForGround)
        {
            groundStatus = LocalizationManager.T("navigation.calibrated") + " " + LocalizationManager.T("navigation.detectingGround");
        }
        else
        {
            groundStatus = LocalizationManager.T(groundRouteController.StatusLocalizationKey);
        }

        string location = userPoseProvider.CurrentNode != null ? userPoseProvider.CurrentNode.DisplayName : string.Empty;
        statusText.text = navigationManager.StatusMessage + "\n" + groundStatus + (string.IsNullOrEmpty(location) ? string.Empty : "  ·  " + location);
        directionMarkerUI?.Refresh();
        routeArrowUI?.Refresh();
        groundRouteController?.RefreshRoute();
        miniMapController?.Refresh();
        RefreshNavigationActionButtons();
    }

    private void RefreshNavigationActionButtons()
    {
        SetNavigationButtonLabel(escapeRouteButton,
            navigationManager.ActiveRouteKind == NavigationRouteKind.Escape ? "navigation.stopEscape" : "navigation.escape");
        SetNavigationButtonLabel(extinguisherRouteButton,
            navigationManager.ActiveRouteKind == NavigationRouteKind.FireExtinguisher ? "navigation.stopExtinguisher" : "navigation.extinguisherRoute");
        SetNavigationButtonLabel(emergencyKitRouteButton,
            navigationManager.ActiveRouteKind == NavigationRouteKind.EmergencyKit ? "navigation.stopEmergencyKit" : "navigation.emergencyKitRoute");
    }

    private static void SetNavigationButtonLabel(Button button, string localizationKey)
    {
        if (button == null) return;
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        if (label == null) return;
        LocalizedText localizedLabel = label.GetComponent<LocalizedText>();
        if (localizedLabel != null)
        {
            localizedLabel.localizationKey = localizationKey;
            localizedLabel.Refresh();
        }
        else
        {
            label.text = LocalizationManager.T(localizationKey);
        }
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        eventSystemObject.AddComponent<StandaloneInputModule>();
    }
}
