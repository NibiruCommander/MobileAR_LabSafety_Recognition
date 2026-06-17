#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LabSafetyEditorSetup
{
    [MenuItem("Lab Safety/Setup AR Target Info Cards")]
    public static void SetupARTargetInfoCards()
    {
        VuforiaRecognitionHandler[] handlers = Object.FindObjectsOfType<VuforiaRecognitionHandler>(true);

        foreach (VuforiaRecognitionHandler handler in handlers)
        {
            ARTargetInfoCard card = handler.GetComponent<ARTargetInfoCard>();

            if (card == null)
            {
                card = Undo.AddComponent<ARTargetInfoCard>(handler.gameObject);
            }

            card.localOffset = new Vector3(0f, 0.025f, 0.05f);
            card.cardScale = 0.00025f;
            card.faceCamera = true;

            handler.targetInfoCard = card;

            EditorUtility.SetDirty(card);
            EditorUtility.SetDirty(handler);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"Lab Safety setup complete. Updated {handlers.Length} Vuforia target handler(s).");
    }
}
#endif
