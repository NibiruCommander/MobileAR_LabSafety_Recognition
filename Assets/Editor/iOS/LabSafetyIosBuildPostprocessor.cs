using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

public static class LabSafetyIosBuildPostprocessor
{
    private const string LocationUsageDescription = "Lab Safety uses iBeacon ranging to estimate your position for emergency navigation.";
    private const string BluetoothUsageDescription = "Lab Safety uses Bluetooth beacon signals to improve indoor emergency navigation.";
    private const string MicrophoneUsageDescription = "Lab Safety uses the microphone for optional AI tutor voice questions and transcription.";
    private const string LocalNetworkUsageDescription = "Lab Safety connects to the laboratory AI tutor service on the same local network.";

    [PostProcessBuild(100)]
    public static void OnPostProcessBuild(BuildTarget target, string pathToBuiltProject)
    {
        if (target != BuildTarget.iOS)
        {
            return;
        }

        UpdateInfoPlist(pathToBuiltProject);
        UpdateXcodeProject(pathToBuiltProject);
    }

    private static void UpdateInfoPlist(string pathToBuiltProject)
    {
        string plistPath = Path.Combine(pathToBuiltProject, "Info.plist");
        PlistDocument plist = new PlistDocument();
        plist.ReadFromFile(plistPath);

        PlistElementDict root = plist.root;
        root.SetString("NSLocationWhenInUseUsageDescription", LocationUsageDescription);
        root.SetString("NSLocationAlwaysUsageDescription", LocationUsageDescription);
        root.SetString("NSLocationAlwaysAndWhenInUseUsageDescription", LocationUsageDescription);
        root.SetString("NSBluetoothAlwaysUsageDescription", BluetoothUsageDescription);
        root.SetString("NSMicrophoneUsageDescription", MicrophoneUsageDescription);
        root.SetString("NSLocalNetworkUsageDescription", LocalNetworkUsageDescription);
        PlistElementDict transportSecurity = root.CreateDict("NSAppTransportSecurity");
        transportSecurity.SetBoolean("NSAllowsLocalNetworking", true);

        File.WriteAllText(plistPath, plist.WriteToString());
        Debug.Log("Lab Safety iOS permissions added to Info.plist.");
    }

    private static void UpdateXcodeProject(string pathToBuiltProject)
    {
        string projectPath = PBXProject.GetPBXProjectPath(pathToBuiltProject);
        PBXProject project = new PBXProject();
        project.ReadFromFile(projectPath);

        string unityFrameworkTarget = project.GetUnityFrameworkTargetGuid();
        project.AddFrameworkToProject(unityFrameworkTarget, "CoreLocation.framework", false);

        File.WriteAllText(projectPath, project.WriteToString());
        Debug.Log("Lab Safety iOS CoreLocation framework linked.");
    }
}
