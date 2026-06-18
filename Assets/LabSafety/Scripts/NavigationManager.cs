using TMPro;
using UnityEngine;

public class NavigationManager : MonoBehaviour
{
    public bool demoNavigationMode;
    public GameObject arrowLayer;
    public GameObject exitMarkerRoot;
    public RectTransform exitMarkerRect;
    public TMP_Text exitMarkerText;
    public TMP_Text statusText;
    public float exitBearingDegrees;
    public float horizontalFovDegrees = 70f;

    private Camera trackingCamera;

    private void Update()
    {
        UpdateDirectionalExitMarker();
    }

    public void SetNavigationMode(bool active)
    {
        demoNavigationMode = active;
        if (arrowLayer != null)
        {
            arrowLayer.SetActive(active);
        }

        if (statusText != null)
        {
            statusText.text = active
                ? "Demo Navigation Mode\nRoute arrows are placeholders and will be driven by future map coordinates."
                : "Emergency scaffold ready. Add real exits and coordinates before enabling route planning.";
        }

        if (!active && exitMarkerRoot != null)
        {
            exitMarkerRoot.SetActive(false);
        }
    }

    private void UpdateDirectionalExitMarker()
    {
        if (!demoNavigationMode || exitMarkerRoot == null || exitMarkerRect == null)
        {
            return;
        }

        if (trackingCamera == null)
        {
            trackingCamera = Camera.main;
        }

        float cameraYaw = trackingCamera != null ? trackingCamera.transform.eulerAngles.y : 0f;
        float angleFromViewCenter = Mathf.DeltaAngle(cameraYaw, exitBearingDegrees);
        float halfFov = Mathf.Max(20f, horizontalFovDegrees * 0.5f);

        if (Mathf.Abs(angleFromViewCenter) > halfFov)
        {
            exitMarkerRoot.SetActive(false);
            return;
        }

        float normalizedX = Mathf.InverseLerp(-halfFov, halfFov, angleFromViewCenter);
        float centerX = Mathf.Lerp(0.22f, 0.78f, normalizedX);
        Vector2 center = new Vector2(centerX, 0.64f);

        exitMarkerRect.anchorMin = center - new Vector2(0.10f, 0.04f);
        exitMarkerRect.anchorMax = center + new Vector2(0.10f, 0.04f);
        exitMarkerRect.offsetMin = Vector2.zero;
        exitMarkerRect.offsetMax = Vector2.zero;

        if (exitMarkerText != null)
        {
            exitMarkerText.text = "Exit";
        }

        exitMarkerRoot.SetActive(true);
    }
}
