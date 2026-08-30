#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class LabSafetyIosBatchBuild
{
    private const string BuildPathEnvironmentVariable = "LABSAFETY_IOS_BUILD_PATH";
    private const string DevelopmentBuildEnvironmentVariable = "LABSAFETY_DEVELOPMENT_BUILD";
    private const string LocationUsageDescription = "Lab Safety uses iBeacon ranging to estimate your position for emergency navigation.";
    private const string MicrophoneUsageDescription = "Lab Safety uses the microphone for optional AI tutor voice questions and transcription.";
    public const BuildOptions LocalizationValidationBuildOptions =
        BuildOptions.Development | BuildOptions.AllowDebugging;

    public static void Build()
    {
        string buildPath = Environment.GetEnvironmentVariable(BuildPathEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(buildPath))
        {
            throw new InvalidOperationException(BuildPathEnvironmentVariable + " is not set.");
        }

        bool developmentBuild = string.Equals(
            Environment.GetEnvironmentVariable(DevelopmentBuildEnvironmentVariable),
            "true",
            StringComparison.OrdinalIgnoreCase);
        BuildAtPath(
            buildPath,
            developmentBuild ? LocalizationValidationBuildOptions : BuildOptions.None);
    }

    [MenuItem("Lab Safety/Build iOS Localization Validation")]
    public static void BuildLocalizationValidation()
    {
        string defaultPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            "LabSafety_iOS_Localization_Validation");
        string buildPath = EditorUtility.SaveFolderPanel(
            "Choose iOS localization validation build folder",
            Path.GetDirectoryName(defaultPath),
            Path.GetFileName(defaultPath));
        if (string.IsNullOrWhiteSpace(buildPath))
        {
            return;
        }

        BuildAtPath(buildPath, LocalizationValidationBuildOptions);
        EditorUtility.DisplayDialog(
            "Localization validation build completed",
            "Open the generated Unity-iPhone.xcodeproj in Xcode and install it on the iPhone.",
            "OK");
    }

    private static void BuildAtPath(string buildPath, BuildOptions options)
    {
        string[] scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();
        if (scenes.Length == 0)
        {
            throw new InvalidOperationException("No enabled scenes are configured in Build Settings.");
        }

        PlayerSettings.iOS.locationUsageDescription = LocationUsageDescription;
        PlayerSettings.iOS.microphoneUsageDescription = MicrophoneUsageDescription;

        Directory.CreateDirectory(buildPath);
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = buildPath,
            target = BuildTarget.iOS,
            options = options
        });

        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new InvalidOperationException("iOS build failed: " + report.summary.result);
        }
    }
}
#endif
