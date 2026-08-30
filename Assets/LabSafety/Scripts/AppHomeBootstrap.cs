using UnityEngine;

public class AppHomeBootstrap : MonoBehaviour
{
    private void Awake()
    {
        EnsureHomeCamera();
        LocalizationManager.EnsureInstance();

        if (FindObjectOfType<SafetyContentManager>() == null)
        {
            gameObject.AddComponent<SafetyContentManager>();
        }

        TrainingProgressManager.EnsureInstance();
        AdmissionProgressManager.EnsureInstance();
        AppSessionManager.EnsureInstance();

        if (FindObjectOfType<LabHomeDashboardUI>() == null)
        {
            LabHomeDashboardUI.CreateDefaultDashboard();
        }

        AccountAccessUI.EnsureInstance();
    }

    private void Start()
    {
        AccountAccessUI.EnsureInstance().ShowStartupIfNeeded();
    }

    private static void EnsureHomeCamera()
    {
        if (Camera.main != null || FindObjectOfType<Camera>() != null)
        {
            return;
        }

        GameObject cameraObject = new GameObject("AppHomeCamera");
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.015f, 0.055f, 0.13f, 1f);
        camera.cullingMask = 0;
        camera.depth = -10f;
        cameraObject.tag = "MainCamera";
    }
}
