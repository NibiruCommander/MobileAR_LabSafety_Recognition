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
    private const string SpeechRecognitionUsageDescription = "Lab Safety converts optional AI tutor voice questions to text on this device.";
    private const string LocalNetworkUsageDescription = "Lab Safety connects to laboratory account, certificate, and AI tutor services on the same local network.";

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
        root.SetString("NSSpeechRecognitionUsageDescription", SpeechRecognitionUsageDescription);
        root.SetString("NSLocalNetworkUsageDescription", LocalNetworkUsageDescription);
        PlistElementDict transportSecurity;
        PlistElement transportSecurityElement;
        if (root.values.TryGetValue("NSAppTransportSecurity", out transportSecurityElement))
        {
            transportSecurity = transportSecurityElement.AsDict();
        }
        else
        {
            transportSecurity = root.CreateDict("NSAppTransportSecurity");
        }

        transportSecurity.SetBoolean("NSAllowsLocalNetworking", true);

        File.WriteAllText(plistPath, plist.WriteToString());
        Debug.Log("Lab Safety iOS permissions added to Info.plist.");
    }

    private static void UpdateXcodeProject(string pathToBuiltProject)
    {
        string projectPath = PBXProject.GetPBXProjectPath(pathToBuiltProject);
        PBXProject project = new PBXProject();
        project.ReadFromFile(projectPath);

        string unityMainTarget = project.GetUnityMainTargetGuid();
        string unityFrameworkTarget = project.GetUnityFrameworkTargetGuid();
        project.AddFrameworkToProject(unityMainTarget, "CoreLocation.framework", false);
        project.AddFrameworkToProject(unityFrameworkTarget, "CoreLocation.framework", false);
        project.AddFrameworkToProject(unityMainTarget, "Security.framework", false);
        project.AddFrameworkToProject(unityFrameworkTarget, "Security.framework", false);
        project.AddFrameworkToProject(unityMainTarget, "Speech.framework", false);
        project.AddFrameworkToProject(unityFrameworkTarget, "Speech.framework", false);

        File.WriteAllText(projectPath, project.WriteToString());
        Debug.Log("Lab Safety iOS CoreLocation and Security frameworks linked.");
    }
}
