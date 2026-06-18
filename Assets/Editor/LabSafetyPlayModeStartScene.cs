using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class LabSafetyPlayModeStartScene
{
    private const string HomeScenePath = "Assets/Scenes/AppHome.unity";

    static LabSafetyPlayModeStartScene()
    {
        EditorApplication.delayCall += SetPlayModeStartScene;
    }

    private static void SetPlayModeStartScene()
    {
        SceneAsset homeScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(HomeScenePath);
        if (homeScene == null || EditorSceneManager.playModeStartScene == homeScene)
        {
            return;
        }

        EditorSceneManager.playModeStartScene = homeScene;
    }
}
