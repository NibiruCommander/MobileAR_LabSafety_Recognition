using UnityEngine;

public class AppHomeBootstrap : MonoBehaviour
{
    private void Awake()
    {
        if (FindObjectOfType<SafetyContentManager>() == null)
        {
            gameObject.AddComponent<SafetyContentManager>();
        }

        TrainingProgressManager.EnsureInstance();

        if (FindObjectOfType<LabHomeDashboardUI>() == null)
        {
            LabHomeDashboardUI.CreateDefaultDashboard();
        }
    }
}
