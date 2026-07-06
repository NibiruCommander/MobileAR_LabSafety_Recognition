using UnityEditor;
using UnityEngine;

public static class LabMapNavigationValidationEditor
{
    [MenuItem("Lab Safety/Validate Measured Map Navigation")]
    public static void ValidateMeasuredMapNavigation()
    {
        LabMapNavigationValidationReport report = LabMapNavigationValidator.ValidateMeasuredMap();
        if (report.IsValid)
        {
            Debug.Log(report.ToSummary());
        }
        else
        {
            Debug.LogError(report.ToSummary());
        }
    }

    public static void RunMeasuredMapValidationBatch()
    {
        LabMapNavigationValidationReport report = LabMapNavigationValidator.ValidateMeasuredMap();
        if (report.IsValid)
        {
            Debug.Log(report.ToSummary());
            EditorApplication.Exit(0);
        }
        else
        {
            Debug.LogError(report.ToSummary());
            EditorApplication.Exit(1);
        }
    }
}
