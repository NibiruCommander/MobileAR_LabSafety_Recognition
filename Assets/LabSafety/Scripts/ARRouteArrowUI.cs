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
        routeGraphic.color = new Color(0.02f, 0.48f, 1f, 0.62f);
        routeGraphic.raycastTarget = false;
        RectTransform routeRect = routeGraphic.rectTransform;
        routeRect.anchorMin = new Vector2(0.08f, 0f);
        routeRect.anchorMax = new Vector2(0.92f, 0.78f);
        routeRect.offsetMin = Vector2.zero;
        routeRect.offsetMax = Vector2.zero;

        GameObject instructionCard = LabSafetyUIFactory.Panel(root.transform, "FallbackInstructionCard", new Vector2(0.20f, 0.78f), new Vector2(0.80f, 1f), new Color(0.015f, 0.055f, 0.13f, 0.88f));
        instructionCard.GetComponent<Image>().raycastTarget = false;
        instructionText = LabSafetyUIFactory.Text(instructionCard.transform, "Instruction", 20, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f), TextAlignmentOptions.Center, Color.white);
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
        if (!active || navigation.NextNode == null || userPose.CurrentNode == null)
        {
            return;
        }

        Vector2 delta = navigation.NextNode.mapPosition - userPose.CurrentNode.mapPosition;
        float targetBearing = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
        float relativeAngle = Mathf.DeltaAngle(userPose.GetCurrentHeadingDegrees(), targetBearing);
        float absolute = Mathf.Abs(relativeAngle);
        string directionKey;
        if (absolute <= 25f) directionKey = "navigation.forward";
        else if (absolute >= 145f) directionKey = "navigation.around";
        else directionKey = relativeAngle < 0f ? "navigation.left" : "navigation.right";

        routeGraphic.turnAmount = absolute >= 145f ? Mathf.Sign(relativeAngle == 0f ? 1f : relativeAngle) : Mathf.Clamp(relativeAngle / 90f, -1f, 1f);
        routeGraphic.SetVerticesDirty();
        instructionText.text = LocalizationManager.T("navigation.nextStep") + ": " + LocalizationManager.T(directionKey) + "\n" + LocalizationManager.T("navigation.fallback");
    }
}

public class PerspectiveRouteGraphic : MaskableGraphic
{
    [Range(-1f, 1f)] public float turnAmount;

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
            float curve = t * t * (3f - 2f * t);
            centers[i] = new Vector2(area.center.x + turnAmount * curve * area.width * 0.28f, Mathf.Lerp(area.yMin, area.yMax, t));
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
        foreach (int row in arrowRows)
        {
            Vector2 forward = (centers[Mathf.Min(row + 1, segments)] - centers[Mathf.Max(row - 1, 0)]).normalized;
            Vector2 right = new Vector2(forward.y, -forward.x);
            Vector2 center = centers[row];
            float arrowLength = area.height * 0.055f;
            float arrowWidth = widths[row] * 0.52f;
            int start = vertexHelper.currentVertCount;
            AddVertex(vertexHelper, center + forward * arrowLength, arrowColor);
            AddVertex(vertexHelper, center - forward * arrowLength * 0.4f + right * arrowWidth, arrowColor);
            AddVertex(vertexHelper, center - forward * arrowLength * 0.05f, arrowColor);
            AddVertex(vertexHelper, center - forward * arrowLength * 0.4f - right * arrowWidth, arrowColor);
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
