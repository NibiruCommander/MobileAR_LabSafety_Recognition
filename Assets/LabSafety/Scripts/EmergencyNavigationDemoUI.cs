using System;
using System.Linq;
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
    public FacilityManager facilityManager;
    public BeaconLocalizationBridge beaconLocalizationBridge;
    public IosBeaconScannerController iosBeaconScannerController;
    public MacBeaconScannerController macBeaconScannerController;
    public BeaconCalibrationRecorder beaconCalibrationRecorder;
    public BeaconCalibrationPanelUI beaconCalibrationPanelUI;
    public LocalizationValidationRecorder localizationValidationRecorder;
    public LocalizationValidationPanelUI localizationValidationPanelUI;
    public GameObject navigationChromeRoot;
    public GameObject navigationActionsRoot;
    public Button escapeRouteButton;
    public Button extinguisherRouteButton;
    public Button emergencyKitRouteButton;
    public GameObject locationSelectorRoot;
    public TMP_Text locationSelectorText;
    public Button previousLocationButton;
    public Button nextLocationButton;
    public Button pickMapPositionButton;
    public Button rotateHeadingButton;
    public GameObject debugLocationToggleRoot;
    public GameObject routeGuidanceRoot;
    public TMP_Text routeGuidanceTitle;
    public TMP_Text routeGuidanceBody;

    private LabHomeDashboardUI returnDashboard;
    private LabNode[] mockLocationNodes = Array.Empty<LabNode>();
    private int mockLocationIndex;
    private bool controllersInitialized;

    public static EmergencyNavigationDemoUI CreateDefaultNavigation()
    {
        EnsureEventSystem();
        LocalizationManager.EnsureInstance();

        GameObject canvasObject = new GameObject("EmergencyNavigationCanvas");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 260;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        LabSafetyUIFactory.ConfigureMobileCanvasScaler(scaler);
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

        if (iosBeaconScannerController != null)
        {
            iosBeaconScannerController.StatusChanged -= HandleBeaconScannerStatusChanged;
            iosBeaconScannerController.PayloadReceived -= HandleBeaconScannerPayloadReceived;
            iosBeaconScannerController.StopScanning();
        }

        if (macBeaconScannerController != null)
        {
            macBeaconScannerController.StatusChanged -= HandleBeaconScannerStatusChanged;
            macBeaconScannerController.PayloadReceived -= HandleBeaconScannerPayloadReceived;
            macBeaconScannerController.StopScanning();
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
        LabSafetyUIAnimator.FadeIn(this, panel, 0.18f);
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
        iosBeaconScannerController.StartScanning();
        macBeaconScannerController.StartScanning();
        miniMapController.Refresh();
        RefreshStatus();
        if (navigationActionsRoot != null)
        {
            LabSafetyUIAnimator.SlideIn(this, navigationActionsRoot.GetComponent<RectTransform>(), new Vector2(40f, 0f), 0.24f);
        }
    }

    public void Hide(bool returnHome)
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }

        groundRouteController?.EndSession();
        beaconCalibrationRecorder?.CancelCollection();
        beaconCalibrationPanelUI?.Hide();
        localizationValidationPanelUI?.Hide();
        iosBeaconScannerController?.StopScanning();
        macBeaconScannerController?.StopScanning();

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
        mapData = mapData != null ? mapData : LabMapJsonLoader.LoadDefaultMap();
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
        facilityManager = facilityManager != null ? facilityManager : gameObject.GetComponent<FacilityManager>() ?? gameObject.AddComponent<FacilityManager>();
        beaconLocalizationBridge = beaconLocalizationBridge != null ? beaconLocalizationBridge : gameObject.GetComponent<BeaconLocalizationBridge>() ?? gameObject.AddComponent<BeaconLocalizationBridge>();
        iosBeaconScannerController = iosBeaconScannerController != null ? iosBeaconScannerController : gameObject.GetComponent<IosBeaconScannerController>() ?? gameObject.AddComponent<IosBeaconScannerController>();
        macBeaconScannerController = macBeaconScannerController != null ? macBeaconScannerController : gameObject.GetComponent<MacBeaconScannerController>() ?? gameObject.AddComponent<MacBeaconScannerController>();
        beaconCalibrationRecorder = beaconCalibrationRecorder != null ? beaconCalibrationRecorder : gameObject.GetComponent<BeaconCalibrationRecorder>() ?? gameObject.AddComponent<BeaconCalibrationRecorder>();
        beaconCalibrationPanelUI = beaconCalibrationPanelUI != null ? beaconCalibrationPanelUI : gameObject.GetComponent<BeaconCalibrationPanelUI>() ?? gameObject.AddComponent<BeaconCalibrationPanelUI>();
        localizationValidationRecorder = localizationValidationRecorder != null ? localizationValidationRecorder : gameObject.GetComponent<LocalizationValidationRecorder>() ?? gameObject.AddComponent<LocalizationValidationRecorder>();
        localizationValidationPanelUI = localizationValidationPanelUI != null ? localizationValidationPanelUI : gameObject.GetComponent<LocalizationValidationPanelUI>() ?? gameObject.AddComponent<LocalizationValidationPanelUI>();

        if (controllersInitialized)
        {
            return;
        }

        userPoseProvider.Initialize(mapData);
        facilityManager.Initialize(mapData);
        beaconLocalizationBridge.Initialize(userPoseProvider, mapData);
        iosBeaconScannerController.Initialize(beaconLocalizationBridge);
        macBeaconScannerController.Initialize(beaconLocalizationBridge);
        beaconCalibrationRecorder.Initialize(mapData, userPoseProvider, iosBeaconScannerController, macBeaconScannerController);
        beaconCalibrationPanelUI.Initialize(beaconCalibrationRecorder, miniMapController);
        localizationValidationRecorder.Initialize(mapData, beaconLocalizationBridge);
        localizationValidationPanelUI.Initialize(localizationValidationRecorder, miniMapController);
        iosBeaconScannerController.StatusChanged -= HandleBeaconScannerStatusChanged;
        iosBeaconScannerController.StatusChanged += HandleBeaconScannerStatusChanged;
        iosBeaconScannerController.PayloadReceived -= HandleBeaconScannerPayloadReceived;
        iosBeaconScannerController.PayloadReceived += HandleBeaconScannerPayloadReceived;
        macBeaconScannerController.StatusChanged -= HandleBeaconScannerStatusChanged;
        macBeaconScannerController.StatusChanged += HandleBeaconScannerStatusChanged;
        macBeaconScannerController.PayloadReceived -= HandleBeaconScannerPayloadReceived;
        macBeaconScannerController.PayloadReceived += HandleBeaconScannerPayloadReceived;
        navigationManager.Initialize(mapData, userPoseProvider);
        groundRouteController.Initialize(navigationManager, userPoseProvider, Camera.main);
        controllersInitialized = true;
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

        Color glass = LabSafetyUIFactory.GlassPanel;
        Color glassButton = LabSafetyUIFactory.GlassButton;
        Color glassText = LabSafetyUIFactory.GlassText;

        GameObject statusCard = LabSafetyUIFactory.Panel(navigationChromeRoot.transform, "StatusCard", new Vector2(0.12f, 0.80f), new Vector2(0.88f, 0.88f), glass);
        LabSafetyUIFactory.AddSoftShadow(statusCard, new Vector2(0f, -8f), 0.13f);
        Outline statusOutline = statusCard.AddComponent<Outline>();
        statusOutline.effectColor = new Color(1f, 1f, 1f, 0.16f);
        statusOutline.effectDistance = new Vector2(2f, -2f);
        statusText = LabSafetyUIFactory.Text(statusCard.transform, "StatusText", LabSafetyTextRole.Body, new Vector2(0.035f, 0.08f), new Vector2(0.965f, 0.92f), TextAlignmentOptions.Center, glassText, true);
        statusText.enableAutoSizing = true;
        statusText.fontSizeMin = 30f;
        statusText.fontSizeMax = 36f;
        statusText.fontStyle = FontStyles.Bold;
        BuildRouteGuidanceCard(navigationChromeRoot.transform);

        miniMapController.Initialize(mapData, userPoseProvider, navigationManager, facilityManager, beaconLocalizationBridge);
        miniMapController.HazardsChanged += navigationManager.SetDynamicHazards;
        miniMapController.ExpandedMapVisibilityChanged += HandleExpandedMapVisibilityChanged;
        miniMapController.Build(navigationChromeRoot.transform, panel.transform);

        navigationActionsRoot = LabSafetyUIFactory.Panel(navigationChromeRoot.transform, "NavigationActions", new Vector2(0.78f, 0.42f), new Vector2(0.97f, 0.72f), glass);
        LabSafetyUIFactory.AddSoftShadow(navigationActionsRoot, new Vector2(0f, -8f), 0.14f);
        Outline actionsOutline = navigationActionsRoot.AddComponent<Outline>();
        actionsOutline.effectColor = new Color(1f, 1f, 1f, 0.16f);
        actionsOutline.effectDistance = new Vector2(2f, -2f);
        escapeRouteButton = LabSafetyUIFactory.LocalizedButton(navigationActionsRoot.transform, "EscapeRouteButton", "navigation.escape", LabSafetyTextRole.Button, new Vector2(0.08f, 0.69f), new Vector2(0.92f, 0.92f), glassButton, glassText);
        escapeRouteButton.onClick.AddListener(navigationManager.ToggleEscapeRoute);
        extinguisherRouteButton = LabSafetyUIFactory.LocalizedButton(navigationActionsRoot.transform, "ExtinguisherRouteButton", "navigation.extinguisherRoute", LabSafetyTextRole.Button, new Vector2(0.08f, 0.39f), new Vector2(0.92f, 0.62f), glassButton, glassText);
        extinguisherRouteButton.onClick.AddListener(navigationManager.ToggleFireExtinguisherRoute);
        emergencyKitRouteButton = LabSafetyUIFactory.LocalizedButton(navigationActionsRoot.transform, "EmergencyKitRouteButton", "navigation.emergencyKitRoute", LabSafetyTextRole.Button, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.31f), glassButton, glassText);
        emergencyKitRouteButton.onClick.AddListener(navigationManager.ToggleEmergencyKitRoute);

        facilityInfoPanel.Build(navigationChromeRoot.transform);
        directionMarkerUI.Initialize(mapData, userPoseProvider, navigationManager, facilityInfoPanel, facilityManager);
        directionMarkerUI.Build(navigationChromeRoot.transform);
        routeArrowUI.Initialize(navigationManager, userPoseProvider, groundRouteController);
        routeArrowUI.Build(navigationChromeRoot.transform);

        // The compact map must remain readable above moving AR labels.
        miniMapController.miniMapRoot.transform.SetAsLastSibling();
        BuildLocationSelector(navigationChromeRoot.transform);
        beaconCalibrationPanelUI.Build(navigationChromeRoot.transform);
        localizationValidationPanelUI.Build(navigationChromeRoot.transform);
        // Primary navigation actions must win raycasts when AR direction labels overlap them.
        navigationActionsRoot.transform.SetAsLastSibling();
        navigationManager.NavigationChanged += RefreshStatus;
        groundRouteController.StateChanged += RefreshStatus;
        RefreshStatus();
    }

    private void BuildRouteGuidanceCard(Transform parent)
    {
        routeGuidanceRoot = LabSafetyUIFactory.Panel(parent, "RouteGuidanceCard", new Vector2(0.34f, 0.665f), new Vector2(0.76f, 0.775f), new Color(0.05f, 0.09f, 0.15f, 0.66f));
        LabSafetyUIFactory.AddSoftShadow(routeGuidanceRoot, new Vector2(0f, -8f), 0.13f);
        Outline guidanceOutline = routeGuidanceRoot.AddComponent<Outline>();
        guidanceOutline.effectColor = new Color(1f, 1f, 1f, 0.16f);
        guidanceOutline.effectDistance = new Vector2(2f, -2f);
        routeGuidanceBody = LabSafetyUIFactory.Text(routeGuidanceRoot.transform, "RouteGuidanceBody", LabSafetyTextRole.Body, new Vector2(0.05f, 0.10f), new Vector2(0.95f, 0.90f), TextAlignmentOptions.Left, Color.white, true);
        routeGuidanceBody.fontStyle = FontStyles.Bold;
    }

    private void HandleExpandedMapVisibilityChanged(bool expanded)
    {
        if (navigationChromeRoot != null)
        {
            navigationChromeRoot.SetActive(!expanded);
        }

        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }

        if (recognitionManager != null && recognitionManager.arExperienceToolbarUI != null)
        {
            if (expanded)
            {
                recognitionManager.arExperienceToolbarUI.Hide();
            }
            else if (panel != null && panel.activeSelf)
            {
                recognitionManager.arExperienceToolbarUI.Show(recognitionManager, recognitionManager.currentMode);
            }
        }

        groundRouteController?.SetModalSuppressed(expanded);
        routeArrowUI?.SetModalSuppressed(expanded);

        if (expanded)
        {
            facilityInfoPanel?.Hide();
        }
    }

    private void BuildLocationSelector(Transform parent)
    {
#if !UNITY_EDITOR
        if (!Debug.isDebugBuild)
        {
            return;
        }
#endif
        Color glassButton = LabSafetyUIFactory.GlassButton;
        Color glassText = LabSafetyUIFactory.GlassText;
        Button debugToggleButton = LabSafetyUIFactory.LocalizedButton(parent, "DebugLocationToggle", "navigation.mockLocation", LabSafetyTextRole.Compact, new Vector2(0.03f, 0.61f), new Vector2(0.24f, 0.655f), new Color(0.05f, 0.09f, 0.15f, 0.66f), Color.white, true);
        debugLocationToggleRoot = debugToggleButton.gameObject;
        LabSafetyUIFactory.AddSoftShadow(debugLocationToggleRoot, new Vector2(0f, -6f), 0.12f);
        debugToggleButton.onClick.AddListener(ToggleDebugLocationTools);

        locationSelectorRoot = LabSafetyUIFactory.Panel(parent, "ManualPositionSelector", new Vector2(0.03f, 0.45f), new Vector2(0.31f, 0.60f), new Color(0.05f, 0.09f, 0.15f, 0.66f));
        LabSafetyUIFactory.AddSoftShadow(locationSelectorRoot, new Vector2(0f, -8f), 0.13f);
        Outline selectorOutline = locationSelectorRoot.AddComponent<Outline>();
        selectorOutline.effectColor = new Color(1f, 1f, 1f, 0.16f);
        selectorOutline.effectDistance = new Vector2(2f, -2f);
        TMP_Text manualTitle = LabSafetyUIFactory.LocalizedTextElement(locationSelectorRoot.transform, "ManualPositionTitle", "navigation.mockLocation", LabSafetyTextRole.Secondary, new Vector2(0.06f, 0.80f), new Vector2(0.94f, 0.94f), TextAlignmentOptions.Left, new Color(0.78f, 0.86f, 0.98f, 1f), true);
        manualTitle.fontStyle = FontStyles.Bold;
        locationSelectorText = LabSafetyUIFactory.Text(locationSelectorRoot.transform, "ManualPositionText", 30, new Vector2(0.06f, 0.58f), new Vector2(0.94f, 0.78f), TextAlignmentOptions.Left, Color.white);
        locationSelectorText.fontStyle = FontStyles.Bold;

        pickMapPositionButton = LabSafetyUIFactory.LocalizedButton(locationSelectorRoot.transform, "PickMapPositionButton", "navigation.pickOnMap", LabSafetyTextRole.Secondary, new Vector2(0.06f, 0.34f), new Vector2(0.94f, 0.54f), LabSafetyUIFactory.TechBlue, Color.white, true);
        pickMapPositionButton.onClick.AddListener(() => miniMapController?.OpenPositionPicker());
        previousLocationButton = LabSafetyUIFactory.Button(locationSelectorRoot.transform, "PreviousMockLocationButton", "<", 26, new Vector2(0.06f, 0.08f), new Vector2(0.23f, 0.28f), glassButton, glassText);
        previousLocationButton.onClick.AddListener(() => ApplyMockLocationOffset(-1));
        nextLocationButton = LabSafetyUIFactory.Button(locationSelectorRoot.transform, "NextMockLocationButton", ">", 26, new Vector2(0.27f, 0.08f), new Vector2(0.44f, 0.28f), LabSafetyUIFactory.TechBlue, Color.white);
        nextLocationButton.onClick.AddListener(() => ApplyMockLocationOffset(1));
        rotateHeadingButton = LabSafetyUIFactory.LocalizedButton(locationSelectorRoot.transform, "RotateHeadingButton", "navigation.rotateHeading", LabSafetyTextRole.Secondary, new Vector2(0.50f, 0.08f), new Vector2(0.94f, 0.28f), glassButton, glassText, true);
        rotateHeadingButton.onClick.AddListener(() =>
        {
            userPoseProvider.SetDebugHeading(userPoseProvider.rawDeviceYawDegrees + 45f);
            RefreshStatus();
        });

        RefreshMockLocationNodes();
        RefreshLocationSelector();
        locationSelectorRoot.SetActive(false);
    }

    private void ToggleDebugLocationTools()
    {
        if (locationSelectorRoot != null)
        {
            locationSelectorRoot.SetActive(!locationSelectorRoot.activeSelf);
        }
    }

    private void RefreshMockLocationNodes()
    {
        if (mapData == null || mapData.nodes == null || mapData.nodes.Count == 0)
        {
            mockLocationNodes = Array.Empty<LabNode>();
            return;
        }

        mockLocationNodes = mapData.nodes
            .FindAll(node => node != null && node.isWalkable && node.nodeType == LabNodeType.MockLocation)
            .ToArray();
        if (mockLocationNodes.Length == 0)
        {
            mockLocationNodes = mapData.nodes.FindAll(node => node != null && node.isWalkable).ToArray();
        }

        if (mockLocationNodes.Length == 0)
        {
            return;
        }

        int currentIndex = Array.FindIndex(mockLocationNodes, node => userPoseProvider != null && userPoseProvider.CurrentNode != null && node.id == userPoseProvider.CurrentNode.id);
        if (currentIndex >= 0)
        {
            mockLocationIndex = currentIndex;
        }
    }

    private void ApplyMockLocationOffset(int offset)
    {
        if (mockLocationNodes == null || mockLocationNodes.Length == 0)
        {
            RefreshMockLocationNodes();
        }

        if (mockLocationNodes == null || mockLocationNodes.Length == 0)
        {
            return;
        }

        mockLocationIndex = (mockLocationIndex + offset + mockLocationNodes.Length) % mockLocationNodes.Length;
        userPoseProvider.ApplyManualNodeSelection(mockLocationNodes[mockLocationIndex].id);
        RefreshLocationSelector();
    }

    private void RefreshLocationSelector()
    {
        if (locationSelectorText == null)
        {
            return;
        }

        RefreshMockLocationNodes();
        LabNode currentNode = userPoseProvider != null ? userPoseProvider.CurrentNode : null;
        if (userPoseProvider != null && !userPoseProvider.HasLocalizedPosition)
        {
            locationSelectorText.text = LocalizationManager.T("localization.waiting");
            return;
        }

        if (currentNode == null && mockLocationNodes.Length > 0)
        {
            currentNode = mockLocationNodes[Mathf.Clamp(mockLocationIndex, 0, mockLocationNodes.Length - 1)];
        }

        locationSelectorText.text = currentNode != null
            ? currentNode.DisplayName
            : LocalizationManager.T("navigation.noMockLocation");
    }

    private void RefreshStatus()
    {
        if (statusText == null || navigationManager == null)
        {
            return;
        }

        statusText.text = BuildPrimaryNavigationStatus();
        directionMarkerUI?.Refresh();
        routeArrowUI?.Refresh();
        groundRouteController?.RefreshRoute();
        miniMapController?.Refresh();
        RefreshLocationSelector();
        RefreshRouteGuidanceCard();
        RefreshNavigationActionButtons();
    }

    private string BuildPrimaryNavigationStatus()
    {
        if (userPoseProvider == null || !userPoseProvider.HasLocalizedPosition)
        {
            return LocalizationManager.T("navigation.waitingLocalization");
        }

        if (navigationManager.state == EmergencyNavigationState.Idle)
        {
            return LocalizationManager.T("navigation.ready");
        }

        if (navigationManager.state == EmergencyNavigationState.NoSafeRoute)
        {
            return LocalizationManager.T("navigation.noRoute");
        }

        if (navigationManager.state == EmergencyNavigationState.Arrived)
        {
            return LocalizationManager.T("navigation.arrived");
        }

        string primary = navigationManager.StatusMessage;
        if (groundRouteController == null || groundRouteController.state == ARGroundRouteState.GroundAnchored)
        {
            return primary;
        }

        string groundStatus = groundRouteController.state == ARGroundRouteState.SearchingForGround
            ? LocalizationManager.T("navigation.detectingGround")
            : LocalizationManager.T(groundRouteController.StatusLocalizationKey);
        return string.IsNullOrWhiteSpace(groundStatus) || string.Equals(primary, groundStatus, StringComparison.Ordinal)
            ? primary
            : primary + "\n" + groundStatus;
    }

    private void RefreshRouteGuidanceCard()
    {
        if (routeGuidanceRoot == null || routeGuidanceBody == null || navigationManager == null || userPoseProvider == null)
        {
            return;
        }

        bool navigating = navigationManager.state == EmergencyNavigationState.NavigatingToExit ||
            navigationManager.state == EmergencyNavigationState.NavigatingToTool ||
            navigationManager.state == EmergencyNavigationState.Arrived ||
            navigationManager.state == EmergencyNavigationState.NoSafeRoute;
        routeGuidanceRoot.SetActive(navigating);

        if (!navigating)
        {
            return;
        }

        if (navigationManager.state == EmergencyNavigationState.NoSafeRoute)
        {
            routeGuidanceBody.text = LocalizationManager.T("navigation.noRoute");
            return;
        }

        if (navigationManager.state == EmergencyNavigationState.Arrived)
        {
            routeGuidanceBody.text = LocalizationManager.T("navigation.arrived");
            return;
        }

        LabNode next = navigationManager.NextNode;
        if (next == null)
        {
            routeGuidanceBody.text = LocalizationManager.T("navigation.ready");
            return;
        }

        Vector2 delta = next.mapPosition - userPoseProvider.CurrentMapPosition;
        float targetBearing = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
        float relativeAngle = GroundRouteMeshBuilder.GetRelativeTurnDegrees(userPoseProvider.GetCurrentHeadingDegrees(), targetBearing);
        string directionKey = GetDirectionLocalizationKey(relativeAngle);
        string targetName = navigationManager.CurrentTarget != null ? navigationManager.CurrentTarget.DisplayName : string.Empty;
        string angle = $"{Mathf.RoundToInt(Mathf.Abs(relativeAngle))}°";
        string nextDistance = $"{delta.magnitude:0.0} m";

        routeGuidanceBody.text =
            $"{LocalizationManager.T(directionKey)} · {angle} · {nextDistance}\n" +
            $"{navigationManager.CurrentPathDistance:0.0} m" +
            (string.IsNullOrWhiteSpace(targetName) ? string.Empty : $" · {targetName}");
    }

    private string BuildCompactPositionStatus()
    {
        if (userPoseProvider == null)
        {
            return string.Empty;
        }

        if (!userPoseProvider.HasLocalizedPosition)
        {
            return LocalizationManager.T("navigation.waitingLocalization");
        }

        if (userPoseProvider.CurrentNode != null)
        {
            return userPoseProvider.CurrentNode.DisplayName;
        }

        return LocalizationManager.T("navigation.position") + " OK";
    }

    private static string GetDirectionLocalizationKey(float relativeAngle)
    {
        float absolute = Mathf.Abs(relativeAngle);
        if (absolute <= 25f) return "navigation.forward";
        if (absolute >= 145f) return "navigation.around";
        return relativeAngle < 0f ? "navigation.left" : "navigation.right";
    }

    private string BuildPositionStatus()
    {
        if (userPoseProvider == null)
        {
            return string.Empty;
        }

        if (!userPoseProvider.HasLocalizedPosition)
        {
            string waiting = LocalizationManager.T("navigation.waitingLocalization");
            string waitingScannerStatus = BuildBeaconScannerStatus();
            return string.IsNullOrWhiteSpace(waitingScannerStatus)
                ? waiting
                : waiting + "\n" + waitingScannerStatus;
        }

        string source = LocalizeLocalizationSource(userPoseProvider.lastLocalizationSource);
        Vector2 position = userPoseProvider.CurrentMapPosition;
        string positionText = $"{LocalizationManager.T("navigation.position")}: ({position.x:0.0}, {position.y:0.0}) m";
        if (userPoseProvider.CurrentNode != null &&
            Vector2.Distance(userPoseProvider.CurrentNode.mapPosition, userPoseProvider.CurrentMapPosition) <= Mathf.Max(0.1f, userPoseProvider.nodeArrivalRadius))
        {
            positionText += " · " + userPoseProvider.CurrentNode.DisplayName;
        }

        string confidenceText = $"{LocalizationManager.T("navigation.localization")}: {source} · {LocalizationManager.T("navigation.confidence")}: {Mathf.RoundToInt(userPoseProvider.localizationConfidence * 100f)}%";
        if (beaconLocalizationBridge != null &&
            IsBeaconLocalizationSource(userPoseProvider.lastLocalizationSource) &&
            !string.IsNullOrWhiteSpace(beaconLocalizationBridge.lastEstimate.strongestBeaconId))
        {
            string beaconName = !string.IsNullOrWhiteSpace(beaconLocalizationBridge.lastEstimate.strongestBeaconName)
                ? beaconLocalizationBridge.lastEstimate.strongestBeaconName
                : beaconLocalizationBridge.lastEstimate.strongestBeaconId;
            confidenceText += $" · {LocalizationManager.T("localization.strongestBeacon")}: {beaconName}";
            if (beaconLocalizationBridge.lastEstimate.strongestRssi < 0f)
            {
                confidenceText += $" {beaconLocalizationBridge.lastEstimate.strongestRssi:0} dBm";
            }
        }

        if (navigationManager != null && navigationManager.CurrentPath != null && navigationManager.CurrentPath.Count > 1)
        {
            confidenceText += $" · {LocalizationManager.T("navigation.distance")}: {navigationManager.CurrentPathDistance:0.0} m";
        }

        string anchorStatus = BuildBeaconAnchorStatus();
        if (!string.IsNullOrWhiteSpace(anchorStatus))
        {
            confidenceText += "\n" + anchorStatus;
        }

        string scannerStatus = BuildBeaconScannerStatus();
        if (!string.IsNullOrWhiteSpace(scannerStatus))
        {
            confidenceText += "\n" + scannerStatus;
        }

        return positionText + "\n" + confidenceText;
    }

    private string BuildBeaconScannerStatus()
    {
        if (macBeaconScannerController != null && macBeaconScannerController.IsAvailable)
        {
            return macBeaconScannerController.lastStatus;
        }

        if (iosBeaconScannerController != null)
        {
            return iosBeaconScannerController.lastStatus;
        }

        return string.Empty;
    }

    private string BuildBeaconAnchorStatus()
    {
        if (beaconLocalizationBridge == null)
        {
            return string.Empty;
        }

        int mapAnchorCount = mapData != null && mapData.beaconAnchors != null ? mapData.beaconAnchors.Count : 0;
        bool isBeaconSource = userPoseProvider != null && !string.IsNullOrWhiteSpace(userPoseProvider.lastLocalizationSource) &&
            userPoseProvider.lastLocalizationSource.IndexOf("Beacon", StringComparison.OrdinalIgnoreCase) >= 0;
        if (mapAnchorCount <= 0 && !isBeaconSource)
        {
            return string.Empty;
        }

        int activeAnchorCount = beaconLocalizationBridge.beaconAnchors != null ? beaconLocalizationBridge.beaconAnchors.Count : 0;
        if (mapAnchorCount > 0)
        {
            return $"{LocalizationManager.T("localization.mapAnchors")}: {mapAnchorCount} · {LocalizationManager.T("localization.activeAnchors")}: {activeAnchorCount}";
        }

        return $"{LocalizationManager.T("localization.activeAnchors")}: {activeAnchorCount}";
    }

    private static bool IsBeaconLocalizationSource(string source)
    {
        return !string.IsNullOrWhiteSpace(source) &&
            source.IndexOf("Beacon", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void HandleBeaconScannerStatusChanged(string status)
    {
        RefreshStatus();
    }

    private void HandleBeaconScannerPayloadReceived(string payload)
    {
        RefreshStatus();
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

        if (string.Equals(source, "Mac BLE iBeacon", StringComparison.OrdinalIgnoreCase))
        {
            return "Mac BLE";
        }

        if (string.Equals(source, "iOS iBeacon", StringComparison.OrdinalIgnoreCase))
        {
            return "iOS iBeacon";
        }

        if (string.Equals(source, "Manual Map Selection", StringComparison.OrdinalIgnoreCase))
        {
            return LocalizationManager.T("localization.manualMap");
        }

        return string.IsNullOrWhiteSpace(source) ? LocalizationManager.T("localization.manual") : source;
    }

    private void RefreshNavigationActionButtons()
    {
        SetNavigationButtonLabel(escapeRouteButton,
            navigationManager.ActiveRouteKind == NavigationRouteKind.Escape ? "navigation.stopEscape" : "navigation.escape");
        SetNavigationButtonLabel(extinguisherRouteButton,
            navigationManager.ActiveRouteKind == NavigationRouteKind.FireExtinguisher ? "navigation.stopExtinguisher" : "navigation.extinguisherRoute");
        SetNavigationButtonLabel(emergencyKitRouteButton,
            navigationManager.ActiveRouteKind == NavigationRouteKind.EmergencyKit ? "navigation.stopEmergencyKit" : "navigation.emergencyKitRoute");
        SetNavigationButtonVisual(escapeRouteButton, navigationManager.ActiveRouteKind == NavigationRouteKind.Escape);
        SetNavigationButtonVisual(extinguisherRouteButton, navigationManager.ActiveRouteKind == NavigationRouteKind.FireExtinguisher);
        SetNavigationButtonVisual(emergencyKitRouteButton, navigationManager.ActiveRouteKind == NavigationRouteKind.EmergencyKit);
    }

    private static void SetNavigationButtonVisual(Button button, bool active)
    {
        if (button == null) return;

        Color activeColor = LabSafetyUIFactory.TechBlue;
        Color idleColor = new Color(1f, 1f, 1f, 0.20f);
        Image image = button.targetGraphic as Image;
        if (image != null)
        {
            image.color = active ? activeColor : idleColor;
        }

        ColorBlock colors = button.colors;
        colors.normalColor = active ? activeColor : idleColor;
        colors.highlightedColor = Color.Lerp(colors.normalColor, Color.white, 0.08f);
        colors.pressedColor = Color.Lerp(colors.normalColor, Color.black, 0.08f);
        colors.selectedColor = colors.normalColor;
        button.colors = colors;

        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        if (label != null)
        {
            label.color = active ? Color.white : new Color(0.88f, 0.94f, 1f, 1f);
        }
    }

    private static void SetNavigationButtonLabel(Button button, string localizationKey)
    {
        if (button == null) return;
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        if (label == null) return;
        LabSafetyUIFactory.ApplyTypography(label, LabSafetyTextRole.Button, true);
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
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
