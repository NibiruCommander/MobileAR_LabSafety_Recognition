using UnityEngine.SceneManagement;

public static class LabSafetySceneFlow
{
    public const string HomeSceneName = "AppHome";
    public const string ARSceneName = "SampleScene";

    public static LabSafetyAppMode PendingMode { get; private set; } = LabSafetyAppMode.Home;

    public static void LoadHome()
    {
        PendingMode = LabSafetyAppMode.Home;
        if (ApplicationCanLoad(HomeSceneName))
        {
            SceneManager.LoadScene(HomeSceneName);
        }
    }

    public static void LoadARTraining()
    {
        PendingMode = LabSafetyAppMode.ARTraining;
        if (ApplicationCanLoad(ARSceneName))
        {
            SceneManager.LoadScene(ARSceneName);
        }
    }

    public static void LoadARExperience()
    {
        LoadARTraining();
    }

    public static void LoadEmergencyNavigation()
    {
        PendingMode = LabSafetyAppMode.EmergencyNavigation;
        if (ApplicationCanLoad(ARSceneName))
        {
            SceneManager.LoadScene(ARSceneName);
        }
    }

    public static void LoadAdmissionRoute()
    {
        PendingMode = LabSafetyAppMode.AdmissionRoute;
        if (ApplicationCanLoad(ARSceneName))
        {
            SceneManager.LoadScene(ARSceneName);
        }
    }

    public static void ClearPendingMode()
    {
        PendingMode = LabSafetyAppMode.Home;
    }

    public static bool IsHomeSceneAvailable()
    {
        return ApplicationCanLoad(HomeSceneName);
    }

    private static bool ApplicationCanLoad(string sceneName)
    {
        return SceneManager.GetActiveScene().name == sceneName || SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/" + sceneName + ".unity") >= 0;
    }
}
