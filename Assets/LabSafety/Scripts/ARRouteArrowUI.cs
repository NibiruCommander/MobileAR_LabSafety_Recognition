using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ARRouteArrowUI : MonoBehaviour
{
    public GameObject root;
    public TMP_Text instructionText;
    public PerspectiveRouteGraphic routeGraphic;

    private NavigationManager navigation;
    private UserPoseProvider userPose;
    private ARGroundRouteController groundRoute;
    private bool modalSuppressed;

    private void Update()
    {
        if (root == null || !root.activeSelf || routeGraphic == null)
        {
            return;
        }

        routeGraphic.flowOffset = Mathf.Repeat(Time.unscaledTime * 0.85f, 1f);
        routeGraphic.SetVerticesDirty();
    }

    public void Initialize(NavigationManager navigationManager, UserPoseProvider pose, ARGroundRouteController groundRouteController)
    {
        navigation = navigationManager;
        userPose = pose;
        groundRoute = groundRouteController;
        if (navigation != null) navigation.NavigationChanged += Refresh;
        if (userPose != null) userPose.PoseChanged += Refresh;
        if (groundRoute != null) groundRoute.StateChanged += Refresh;
        LocalizationManager.LanguageChanged += Refresh;
    }

    private void OnDestroy()
    {
        if (navigation != null) navigation.NavigationChanged -= Refresh;
        if (userPose != null) userPose.PoseChanged -= Refresh;
        if (groundRoute != null) groundRoute.StateChanged -= Refresh;
        LocalizationManager.LanguageChanged -= Refresh;
    }

    public void Build(Transform parent)
    {
        root = LabSafetyUIFactory.Panel(parent, "ARRouteFallback", new Vector2(0.14f, 0.07f), new Vector2(0.86f, 0.46f), Color.clear);
        root.GetComponent<Image>().raycastTarget = false;

        GameObject graphicObject = new GameObject("PerspectiveGroundRoute");
        graphicObject.transform.SetParent(root.transform, false);
        routeGraphic = graphicObject.AddComponent<PerspectiveRouteGraphic>();
        routeGraphic.color = new Color(0.12f, 0.44f, 0.86f, 0.88f);
        routeGraphic.raycastTarget = false;
        RectTransform routeRect = routeGraphic.rectTransform;
        routeRect.anchorMin = new Vector2(0.08f, 0f);
        routeRect.anchorMax = new Vector2(0.92f, 0.78f);
        routeRect.offsetMin = Vector2.zero;
        routeRect.offsetMax = Vector2.zero;

        instructionText = LabSafetyUIFactory.Text(root.transform, "Instruction", 20, new Vector2(0.18f, 0.82f), new Vector2(0.82f, 0.98f), TextAlignmentOptions.Center, Color.white);
        instructionText.outlineColor = new Color(0f, 0f, 0f, 0.95f);
        instructionText.outlineWidth = 0.22f;
        Refresh();
    }

    public void SetModalSuppressed(bool suppressed)
    {
        modalSuppressed = suppressed;
        Refresh();
    }

    public void Refresh()
    {
        if (root == null || navigation == null || userPose == null)
        {
            return;
        }

        bool navigating = navigation.state == EmergencyNavigationState.NavigatingToExit || navigation.state == EmergencyNavigationState.NavigatingToTool;
        bool active = navigating && userPose.isHeadingCalibrated && !modalSuppressed && groundRoute != null && groundRoute.IsFallbackActive;
        root.SetActive(active);
        if (!active || navigation.NextNode == null)
        {
            return;
        }

        Vector2 delta = navigation.NextNode.mapPosition - userPose.CurrentMapPosition;
        float targetBearing = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
        float relativeAngle = GroundRouteMeshBuilder.GetRelativeTurnDegrees(userPose.GetCurrentHeadingDegrees(), targetBearing);
        string directionKey = GetDirectionLocalizationKey(relativeAngle);
        string angle = $"{Mathf.RoundToInt(Mathf.Abs(relativeAngle))}°";
        string nextDistance = $"{delta.magnitude:0.0} m";

        routeGraphic.turnAmount = GroundRouteMeshBuilder.GetVisualTurnAmount(relativeAngle);
        routeGraphic.SetVerticesDirty();
        instructionText.text =
            $"{LocalizationManager.T("navigation.nextStep")}: {LocalizationManager.T(directionKey)} · {angle} · {nextDistance}\n" +
            LocalizationManager.T("navigation.fallback");
    }

    private static string GetDirectionLocalizationKey(float relativeAngle)
    {
        float absolute = Mathf.Abs(relativeAngle);
        if (absolute <= 25f) return "navigation.forward";
        if (absolute >= 145f) return "navigation.around";
        return relativeAngle < 0f ? "navigation.left" : "navigation.right";
    }
}

public class PerspectiveRouteGraphic : MaskableGraphic
{
    [Range(-1f, 1f)] public float turnAmount;
    [Range(0f, 1f)] public float flowOffset;

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        Rect area = rectTransform.rect;
        const int segments = 9;
        Vector2[] centers = new Vector2[segments + 1];
        float[] widths = new float[segments + 1];

        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float bendT = Mathf.Clamp01((t - 0.04f) / 0.72f);
            float curve = bendT * bendT * (3f - 2f * bendT);
            centers[i] = new Vector2(area.center.x + turnAmount * curve * area.width * 0.42f, Mathf.Lerp(area.yMin, area.yMax, t));
            widths[i] = Mathf.Lerp(area.width * 0.30f, area.width * 0.055f, t);
            AddVertex(vertexHelper, centers[i] + Vector2.left * widths[i], color);
            AddVertex(vertexHelper, centers[i] + Vector2.right * widths[i], color);
            if (i < segments)
            {
                int start = i * 2;
                vertexHelper.AddTriangle(start, start + 2, start + 1);
                vertexHelper.AddTriangle(start + 1, start + 2, start + 3);
            }
        }

        Color arrowColor = new Color(0.78f, 0.94f, 1f, 0.95f);
        int[] arrowRows = { 2, 5, 8 };
        for (int arrowIndex = 0; arrowIndex < arrowRows.Length; arrowIndex++)
        {
            int row = arrowRows[arrowIndex];
            Vector2 forward = (centers[Mathf.Min(row + 1, segments)] - centers[Mathf.Max(row - 1, 0)]).normalized;
            Vector2 right = new Vector2(forward.y, -forward.x);
            Vector2 center = centers[row];
            float arrowLength = area.height * 0.055f;
            float arrowWidth = widths[row] * 0.52f;
            Color animatedArrowColor = arrowColor;
            animatedArrowColor.a = Mathf.Lerp(0.45f, 0.98f, Mathf.PingPong(flowOffset + arrowIndex * 0.28f, 1f));
            int start = vertexHelper.currentVertCount;
            AddVertex(vertexHelper, center + forward * arrowLength, animatedArrowColor);
            AddVertex(vertexHelper, center - forward * arrowLength * 0.4f + right * arrowWidth, animatedArrowColor);
            AddVertex(vertexHelper, center - forward * arrowLength * 0.05f, animatedArrowColor);
            AddVertex(vertexHelper, center - forward * arrowLength * 0.4f - right * arrowWidth, animatedArrowColor);
            vertexHelper.AddTriangle(start, start + 1, start + 2);
            vertexHelper.AddTriangle(start, start + 2, start + 3);
        }
    }

    private static void AddVertex(VertexHelper helper, Vector2 position, Color tint)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = tint;
        helper.AddVert(vertex);
    }
}
