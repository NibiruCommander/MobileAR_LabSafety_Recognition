using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class LabSafetyUITypographyValidator
{
    private const float MainScreenMinimum = 26f;
    private const float AiScreenMinimum = 14f;

    private static readonly string[] CompactHierarchyMarkers =
    {
        "MiniMap",
        "MapLabel",
        "Hazard",
        "ARDirection",
        "ARRoute",
        "TargetInfo",
        "WorldSpace"
    };

    [MenuItem("Lab Safety/Validate UI Typography")]
    public static void Validate()
    {
        TMP_Text[] texts = Resources.FindObjectsOfTypeAll<TMP_Text>();
        List<string> warnings = new List<string>();
        int checkedCount = 0;

        foreach (TMP_Text text in texts)
        {
            if (!IsSceneText(text, out Canvas canvas) || IsCompactSpatialText(text, canvas))
            {
                continue;
            }

            checkedCount++;
            bool aiCanvas = IsInHierarchy(text.transform, "AITutor");
            float requiredMinimum = aiCanvas ? AiScreenMinimum : MainScreenMinimum;
            float configuredMinimum = text.enableAutoSizing ? text.fontSizeMin : text.fontSize;
            if (configuredMinimum + 0.01f < requiredMinimum)
            {
                warnings.Add($"{GetHierarchyPath(text.transform)}: {configuredMinimum:0.#} < {requiredMinimum:0.#}");
            }
        }

        foreach (CanvasScaler scaler in Resources.FindObjectsOfTypeAll<CanvasScaler>())
        {
            if (scaler == null || !scaler.gameObject.scene.IsValid() || !scaler.gameObject.scene.isLoaded || IsInHierarchy(scaler.transform, "AITutor"))
            {
                continue;
            }

            if (Vector2.Distance(scaler.referenceResolution, LabSafetyUIFactory.MobileReferenceResolution) > 0.5f)
            {
                warnings.Add($"{GetHierarchyPath(scaler.transform)}: Canvas reference {scaler.referenceResolution} should be {LabSafetyUIFactory.MobileReferenceResolution}");
            }
        }

        if (warnings.Count == 0)
        {
            Debug.Log($"UI typography validation passed. Checked {checkedCount} screen text elements; compact map and world-space labels were excluded.");
            return;
        }

        StringBuilder message = new StringBuilder();
        message.AppendLine($"UI typography validation found {warnings.Count} undersized screen text elements:");
        foreach (string warning in warnings)
        {
            message.AppendLine("- " + warning);
        }

        Debug.LogWarning(message.ToString());
    }

    private static bool IsSceneText(TMP_Text text, out Canvas canvas)
    {
        canvas = null;
        if (text == null || text.gameObject == null)
        {
            return false;
        }

        Scene scene = text.gameObject.scene;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            return false;
        }

        canvas = text.GetComponentInParent<Canvas>(true);
        return canvas != null;
    }

    private static bool IsCompactSpatialText(TMP_Text text, Canvas canvas)
    {
        if (canvas.renderMode == RenderMode.WorldSpace)
        {
            return true;
        }

        foreach (string marker in CompactHierarchyMarkers)
        {
            if (IsInHierarchy(text.transform, marker))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInHierarchy(Transform transform, string marker)
    {
        while (transform != null)
        {
            if (transform.name.IndexOf(marker, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            transform = transform.parent;
        }

        return false;
    }

    private static string GetHierarchyPath(Transform transform)
    {
        string path = transform.name;
        while (transform.parent != null)
        {
            transform = transform.parent;
            path = transform.name + "/" + path;
        }

        return path;
    }
}
