using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class BeaconCalibrationReceiverEditor
{
    private const int Port = 8002;
    private const string PidRelativePath = "Library/LabSafety/beacon_calibration_receiver.pid";
    private const string LogRelativePath = "Library/LabSafety/beacon_calibration_receiver.log";
    private const string KeepRunningSessionKey = "LabSafety.BleCalibrationReceiver.KeepRunning";
    private static double nextHealthCheckTime;

    static BeaconCalibrationReceiverEditor()
    {
        EditorApplication.update += MonitorReceiver;
    }

    [MenuItem("Lab Safety/Start BLE Calibration Receiver")]
    public static void StartReceiver()
    {
        SessionState.SetBool(KeepRunningSessionKey, true);
        StartReceiverInternal(true);
    }

    private static void StartReceiverInternal(bool showDialog)
    {
        if (IsPortOpen())
        {
            if (showDialog)
            {
                ShowConnectionDetails("The local service is already running.");
            }
            return;
        }

        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        string scriptPath = Path.Combine(projectRoot ?? string.Empty, "Backend/start_calibration.sh");
        if (!File.Exists(scriptPath))
        {
            EditorUtility.DisplayDialog("BLE Calibration Receiver", "Backend/start_calibration.sh was not found.", "OK");
            return;
        }

        string pidPath = Path.Combine(projectRoot, PidRelativePath);
        string logPath = Path.Combine(projectRoot, LogRelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(pidPath));
        try
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = "/bin/zsh",
                Arguments = "-lc " + Quote($"exec {Quote(scriptPath)} >> {Quote(logPath)} 2>&1"),
                WorkingDirectory = projectRoot,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            Process process = Process.Start(startInfo);
            File.WriteAllText(pidPath, process.Id.ToString());
            nextHealthCheckTime = EditorApplication.timeSinceStartup + 5d;
            if (showDialog)
            {
                EditorApplication.delayCall += () => ShowConnectionDetails(
                    "The receiver was started and Unity will restart it if it exits. Keep Unity and the Mac awake while collecting.");
            }
        }
        catch (Exception exception)
        {
            EditorUtility.DisplayDialog("BLE Calibration Receiver", "Could not start the receiver:\n" + exception.Message, "OK");
        }
    }

    [MenuItem("Lab Safety/Stop BLE Calibration Receiver")]
    public static void StopReceiver()
    {
        SessionState.SetBool(KeepRunningSessionKey, false);
        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        string pidPath = Path.Combine(projectRoot ?? string.Empty, PidRelativePath);
        try
        {
            if (File.Exists(pidPath) && int.TryParse(File.ReadAllText(pidPath), out int pid))
            {
                Process process = Process.GetProcessById(pid);
                process.Kill();
                process.WaitForExit(2000);
            }
        }
        catch (Exception)
        {
            // A missing process means the receiver has already stopped.
        }
        finally
        {
            File.Delete(pidPath);
        }

        EditorUtility.DisplayDialog("BLE Calibration Receiver", "The local receiver was stopped.", "OK");
    }

    [MenuItem("Lab Safety/Open BLE Calibration Data Folder")]
    public static void OpenDataFolder()
    {
        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        string dataPath = Path.Combine(projectRoot ?? string.Empty, "Backend/data/beacon_calibration");
        Directory.CreateDirectory(dataPath);
        EditorUtility.RevealInFinder(dataPath);
    }

    [MenuItem("Lab Safety/Open Localization Diagnostic Data Folder")]
    public static void OpenDiagnosticDataFolder()
    {
        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        string dataPath = Path.Combine(projectRoot ?? string.Empty, "Backend/data/localization_diagnostics");
        Directory.CreateDirectory(dataPath);
        EditorUtility.RevealInFinder(dataPath);
    }

    [MenuItem("Lab Safety/Open Localization Validation Reports")]
    public static void OpenValidationReportFolder()
    {
        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        string dataPath = Path.Combine(projectRoot ?? string.Empty, "Backend/data/localization_validation");
        Directory.CreateDirectory(dataPath);
        EditorUtility.RevealInFinder(dataPath);
    }

    private static bool IsPortOpen()
    {
        try
        {
            using (TcpClient client = new TcpClient())
            {
                IAsyncResult result = client.BeginConnect(IPAddress.Loopback, Port, null, null);
                bool connected = result.AsyncWaitHandle.WaitOne(250);
                if (connected) client.EndConnect(result);
                return connected;
            }
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void ShowConnectionDetails(string prefix)
    {
        string host = Dns.GetHostName();
        if (!host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)) host += ".local";
        EditorUtility.DisplayDialog(
            "BLE Calibration Receiver",
            prefix + $"\n\nMac: http://127.0.0.1:{Port}\niPhone: http://{host}:{Port}\n\nBuild the iPhone as a Development Build to show the calibration panel.",
            "OK");
    }

    private static string Quote(string value)
    {
        return "'" + (value ?? string.Empty).Replace("'", "'\\''") + "'";
    }

    private static void MonitorReceiver()
    {
        if (!SessionState.GetBool(KeepRunningSessionKey, true) ||
            EditorApplication.timeSinceStartup < nextHealthCheckTime)
        {
            return;
        }

        nextHealthCheckTime = EditorApplication.timeSinceStartup + 5d;
        if (!IsPortOpen())
        {
            StartReceiverInternal(false);
        }
    }
}
