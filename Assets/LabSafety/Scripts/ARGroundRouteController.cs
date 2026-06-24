using System;
using UnityEngine;
using Vuforia;

public enum ARGroundRouteState
{
    WaitingForCalibration,
    SearchingForGround,
    GroundAnchored,
    Fallback
}

public class ARGroundRouteController : MonoBehaviour
{
    public float fallbackActivationDelay = 6f;
    public float estimatedDeviceHeight = 1.4f;
    public float routeLength = 4f;
    public float routeWidth = 0.55f;
    public float routeHeightOffset = 0.015f;
    public float routeStartDistance = 0.45f;
    public int routeSegments = 10;
    public ARGroundRouteState state = ARGroundRouteState.WaitingForCalibration;

    public event Action StateChanged;

    public bool IsGroundReady => state == ARGroundRouteState.GroundAnchored;
    public bool IsFallbackActive => state == ARGroundRouteState.Fallback;
    public bool IsContinuouslySearchingForGround => sessionActive && !groundAnchored && userPose != null && userPose.isHeadingCalibrated;
    public string StatusLocalizationKey
    {
        get
        {
            if (state == ARGroundRouteState.SearchingForGround) return "navigation.detectingGround";
            if (state == ARGroundRouteState.GroundAnchored) return "navigation.groundReady";
            if (state == ARGroundRouteState.Fallback) return "navigation.fallback";
            return "navigation.calibrationRequired";
        }
    }

    private NavigationManager navigation;
    private UserPoseProvider userPose;
    private Camera arCamera;
    private GameObject groundPlaneRoot;
    private AnchorBehaviour anchorStage;
    private PlaneFinderBehaviour planeFinder;
    private ContentPositioningBehaviour contentPositioning;
    private GameObject planeIndicator;
    private MeshRenderer planeIndicatorRenderer;
    private GameObject routeRoot;
    private MeshFilter ribbonFilter;
    private MeshFilter chevronFilter;
    private Material ribbonMaterial;
    private Material chevronMaterial;
    private Material planeIndicatorMaterial;
    private float searchStartedAt;
    private bool groundAnchored;
    private bool modalSuppressed;
    private bool sessionActive;

    public void Initialize(NavigationManager navigationManager, UserPoseProvider pose, Camera camera = null)
    {
        Unsubscribe();
        navigation = navigationManager;
        userPose = pose;
        arCamera = camera != null ? camera : Camera.main;
        if (navigation != null) navigation.NavigationChanged += RefreshRoute;
        if (userPose != null)
        {
            userPose.LocationChanged += RefreshRoute;
            userPose.PoseChanged += RefreshRoute;
            userPose.HeadingCalibrationChanged += HandleHeadingCalibrationChanged;
        }

        if (Application.isPlaying)
        {
            EnsureGroundPlaneRuntime();
        }
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (planeFinder != null && planeFinder.OnAutomaticHitTest != null)
        {
            planeFinder.OnAutomaticHitTest.RemoveListener(HandleAutomaticHitTest);
        }

        DestroyMesh(ribbonFilter);
        DestroyMesh(chevronFilter);
        if (ribbonMaterial != null) Destroy(ribbonMaterial);
        if (chevronMaterial != null) Destroy(chevronMaterial);
        if (planeIndicatorMaterial != null) Destroy(planeIndicatorMaterial);
        if (groundPlaneRoot != null) Destroy(groundPlaneRoot);
    }

    private void Update()
    {
        // Vuforia still needs an indicator object for automatic hit testing, but the app uses status text instead of a large world-space preview.
        if (planeIndicatorRenderer != null && planeIndicatorRenderer.enabled)
        {
            planeIndicatorRenderer.enabled = false;
        }

        if (!sessionActive || groundAnchored || userPose == null || !userPose.isHeadingCalibrated)
        {
            return;
        }

        if (state == ARGroundRouteState.SearchingForGround && Time.unscaledTime - searchStartedAt >= fallbackActivationDelay)
        {
            SetState(ARGroundRouteState.Fallback);
        }
    }

    public void BeginSession()
    {
        sessionActive = true;
        groundAnchored = false;
        modalSuppressed = false;
        if (anchorStage != null)
        {
            try
            {
                anchorStage.UnconfigureAnchor();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Ground anchor reset was deferred: " + exception.Message);
            }
        }
        if (planeFinder != null)
        {
            planeFinder.enabled = true;
        }
        userPose?.ResetHeadingCalibration();
        SetState(ARGroundRouteState.WaitingForCalibration, true);
        SetRouteVisible(false);
        if (Application.isPlaying) EnsureGroundPlaneRuntime();
    }

    public void EndSession()
    {
        sessionActive = false;
        userPose?.StopRelativePositionTracking();
        SetRouteVisible(false);
    }

    public void CalibrateAndStartPlacement()
    {
        if (userPose == null)
        {
            return;
        }

        userPose.CalibrateHeadingToMapNorth();
        userPose.BeginRelativePositionTracking();
        if (groundAnchored)
        {
            SetState(ARGroundRouteState.GroundAnchored, true);
            RefreshRoute();
            return;
        }

        searchStartedAt = Time.unscaledTime;
        SetState(ARGroundRouteState.SearchingForGround, true);
        if (Application.isPlaying) EnsureGroundPlaneRuntime();
        RefreshRoute();
    }

    public void SetModalSuppressed(bool suppressed)
    {
        modalSuppressed = suppressed;
        RefreshRoute();
    }

    public void RefreshRoute()
    {
        bool navigating = navigation != null &&
            (navigation.state == EmergencyNavigationState.NavigatingToExit || navigation.state == EmergencyNavigationState.NavigatingToTool);
        if (!navigating || !groundAnchored || modalSuppressed || userPose == null || !userPose.isHeadingCalibrated ||
            navigation.NextNode == null || userPose.CurrentNode == null)
        {
            SetRouteVisible(false);
            return;
        }

        EnsureRouteVisual();
        Vector2 delta = navigation.NextNode.mapPosition - userPose.CurrentMapPosition;
        float targetMapBearing = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
        float relativeAngle = GroundRouteMeshBuilder.GetRelativeTurnDegrees(userPose.GetCurrentHeadingDegrees(), targetMapBearing);
        if (arCamera == null) arCamera = Camera.main;
        Vector3 cameraForward = arCamera != null ? Vector3.ProjectOnPlane(arCamera.transform.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 cameraPosition = arCamera != null ? arCamera.transform.position : anchorStage.transform.position;
        float groundHeight = anchorStage != null ? anchorStage.transform.position.y : cameraPosition.y - estimatedDeviceHeight;
        Vector3 routeOrigin = cameraPosition + cameraForward * routeStartDistance;
        routeOrigin.y = groundHeight + routeHeightOffset;
        routeRoot.transform.position = routeOrigin;
        routeRoot.transform.rotation = Quaternion.Euler(0f, userPose.rawDeviceYawDegrees, 0f);
        float remainingDistanceMetres = delta.magnitude / Mathf.Max(0.01f, userPose.mapUnitsPerMeter);
        float visualLength = Mathf.Clamp(remainingDistanceMetres, 1.5f, routeLength);
        ReplaceMesh(ribbonFilter, GroundRouteMeshBuilder.BuildRibbon(relativeAngle, visualLength, routeWidth, routeSegments));
        ReplaceMesh(chevronFilter, GroundRouteMeshBuilder.BuildChevrons(relativeAngle, visualLength, routeWidth, routeSegments));
        SetRouteVisible(true);
    }

    private void EnsureGroundPlaneRuntime()
    {
        if (groundPlaneRoot != null)
        {
            return;
        }

        groundPlaneRoot = new GameObject("GroundPlaneNavigationRoot");
        groundPlaneRoot.SetActive(false);
        GameObject anchorStageObject = new GameObject("GroundPlaneStage");
        anchorStageObject.transform.SetParent(groundPlaneRoot.transform, false);
        anchorStage = anchorStageObject.AddComponent<AnchorBehaviour>();

        planeIndicator = CreatePlaneIndicator(groundPlaneRoot.transform);

        contentPositioning = groundPlaneRoot.AddComponent<ContentPositioningBehaviour>();
        contentPositioning.AnchorStage = anchorStage;
        contentPositioning.DuplicateStage = false;

        planeFinder = groundPlaneRoot.AddComponent<PlaneFinderBehaviour>();
        planeFinder.Height = Mathf.Max(0.5f, estimatedDeviceHeight);
        planeFinder.HitTestMode = HitTestMode.AUTOMATIC;
        planeFinder.PlaneIndicator = planeIndicator;
        if (planeFinder.OnAutomaticHitTest == null)
        {
            planeFinder.OnAutomaticHitTest = new HitTestEvent();
        }
        planeFinder.OnAutomaticHitTest.AddListener(HandleAutomaticHitTest);
        EnsureRouteVisual();
        SetRouteVisible(false);
        groundPlaneRoot.SetActive(true);
    }

    private void EnsureRouteVisual()
    {
        if (routeRoot != null)
        {
            return;
        }

        Transform parent = anchorStage != null ? anchorStage.transform : transform;
        routeRoot = new GameObject("ARGroundRouteVisual");
        routeRoot.transform.SetParent(parent, false);

        ribbonFilter = CreateMeshLayer(routeRoot.transform, "BlueRouteRibbon", out MeshRenderer ribbonRenderer);
        chevronFilter = CreateMeshLayer(routeRoot.transform, "RouteChevrons", out MeshRenderer chevronRenderer);
        ribbonMaterial = CreateTransparentMaterial("AR Route Blue", new Color(0.02f, 0.48f, 1f, 0.48f));
        chevronMaterial = CreateTransparentMaterial("AR Route Chevrons", new Color(0.72f, 0.92f, 1f, 0.95f));
        ribbonRenderer.sharedMaterial = ribbonMaterial;
        chevronRenderer.sharedMaterial = chevronMaterial;
    }

    private void HandleAutomaticHitTest(HitTestResult hitTestResult)
    {
        if (!sessionActive || groundAnchored || modalSuppressed || userPose == null || !userPose.isHeadingCalibrated || contentPositioning == null)
        {
            return;
        }

        try
        {
            contentPositioning.PositionContentAtPlaneAnchor(hitTestResult);
            groundAnchored = true;
            if (planeIndicator != null) planeIndicator.SetActive(false);
            if (planeFinder != null) planeFinder.enabled = false;
            SetState(ARGroundRouteState.GroundAnchored, true);
            RefreshRoute();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Ground Plane placement failed; Canvas guidance remains available. " + exception.Message);
            SetState(ARGroundRouteState.Fallback, true);
        }
    }

    private void HandleHeadingCalibrationChanged()
    {
        RefreshRoute();
        StateChanged?.Invoke();
    }

    private void SetState(ARGroundRouteState nextState, bool force = false)
    {
        if (!force && state == nextState)
        {
            return;
        }

        state = nextState;
        StateChanged?.Invoke();
    }

    private void SetRouteVisible(bool visible)
    {
        if (routeRoot != null)
        {
            routeRoot.SetActive(visible && sessionActive && !modalSuppressed);
        }
    }

    private static MeshFilter CreateMeshLayer(Transform parent, string name, out MeshRenderer renderer)
    {
        GameObject layer = new GameObject(name);
        layer.transform.SetParent(parent, false);
        MeshFilter filter = layer.AddComponent<MeshFilter>();
        renderer = layer.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return filter;
    }

    private GameObject CreatePlaneIndicator(Transform parent)
    {
        GameObject indicator = GameObject.CreatePrimitive(PrimitiveType.Quad);
        indicator.name = "GroundPlaneIndicator";
        indicator.transform.SetParent(parent, false);
        indicator.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        indicator.transform.localScale = Vector3.one * 0.22f;
        Collider collider = indicator.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        planeIndicatorMaterial = CreateTransparentMaterial("Ground Plane Indicator", new Color(0.15f, 0.85f, 1f, 0.38f));
        planeIndicatorRenderer = indicator.GetComponent<MeshRenderer>();
        planeIndicatorRenderer.sharedMaterial = planeIndicatorMaterial;
        planeIndicatorRenderer.enabled = false;
        return indicator;
    }

    private static Material CreateTransparentMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");
        Material material = new Material(shader) { name = name, color = color };
        material.renderQueue = 3100;
        return material;
    }

    private static void ReplaceMesh(MeshFilter filter, Mesh mesh)
    {
        if (filter == null) return;
        if (filter.sharedMesh != null) Destroy(filter.sharedMesh);
        filter.sharedMesh = mesh;
    }

    private static void DestroyMesh(MeshFilter filter)
    {
        if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
    }

    private void Unsubscribe()
    {
        if (navigation != null) navigation.NavigationChanged -= RefreshRoute;
        if (userPose != null)
        {
            userPose.LocationChanged -= RefreshRoute;
            userPose.PoseChanged -= RefreshRoute;
            userPose.HeadingCalibrationChanged -= HandleHeadingCalibrationChanged;
        }
    }
}
