using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using UnityEngine;

public class MacBeaconScannerController : MonoBehaviour
{
    public const string LabBeaconUuid = IosBeaconScannerController.LabBeaconUuid;

    public BeaconLocalizationBridge beaconLocalizationBridge;
    public string beaconUuid = LabBeaconUuid;
    public string scannerScriptPath = "Assets/LabSafety/Tools/mac_ibeacon_scanner.swift.txt";
    public string compiledScannerPath = "Library/LabSafety/MacBeaconScanner/lab_mac_ibeacon_scanner";
    [Min(0.2f)] public float outputIntervalSeconds = 0.8f;
    public string lastStatus = "Mac BLE scanner idle.";
    public bool IsScanning { get; private set; }
    public bool IsAvailable
    {
        get
        {
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            return true;
#else
            return false;
#endif
        }
    }

    public event Action<string> StatusChanged;
    public event Action<string> PayloadReceived;

    private readonly Queue<string> outputQueue = new Queue<string>();
    private readonly Queue<string> errorQueue = new Queue<string>();
    private readonly object queueLock = new object();
    private Process scannerProcess;
    private Thread outputThread;
    private Thread errorThread;

    public void Initialize(BeaconLocalizationBridge bridge)
    {
        beaconLocalizationBridge = bridge != null ? bridge : beaconLocalizationBridge;
    }

    private void Update()
    {
        DrainProcessQueues();
        if (IsScanning && scannerProcess != null && scannerProcess.HasExited)
        {
            int exitCode = scannerProcess.ExitCode;
            CleanupProcess();
            IsScanning = false;
            SetStatus("Mac BLE scanner stopped unexpectedly: exit code " + exitCode + ".");
        }
    }

    private void OnDestroy()
    {
        StopScanning();
    }

    public void StartScanning()
    {
        if (!IsAvailable)
        {
            SetStatus("Mac BLE scanner unavailable on this platform.");
            return;
        }

        if (IsScanning)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(beaconUuid))
        {
            SetStatus("Mac BLE scanner unavailable: missing UUID.");
            return;
        }

        string scriptFullPath = ResolveScannerScriptPath();
        if (!File.Exists(scriptFullPath))
        {
            SetStatus("Mac BLE scanner unavailable: script missing at " + scriptFullPath + ".");
            return;
        }

        try
        {
            string materializedSwiftPath = MaterializeSwiftSource(scriptFullPath);
            string scannerExecutable = EnsureCompiledScanner(materializedSwiftPath);
            string scannerFileName = string.IsNullOrWhiteSpace(scannerExecutable)
                ? ResolveSwiftPath()
                : scannerExecutable;
            string scannerArguments = string.IsNullOrWhiteSpace(scannerExecutable)
                ? QuoteArgument(materializedSwiftPath) + " " + QuoteArgument(beaconUuid) + " " + outputIntervalSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                : QuoteArgument(beaconUuid) + " " + outputIntervalSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(scannerFileName))
            {
                SetStatus("Mac BLE scanner unavailable: Swift runtime not found.");
                return;
            }

            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = scannerFileName,
                Arguments = scannerArguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Directory.GetCurrentDirectory()
            };

            scannerProcess = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            scannerProcess.Start();
            IsScanning = true;
            StartReaderThreads(scannerProcess);
            SetStatus("Mac BLE scanner starting.");
        }
        catch (Exception exception)
        {
            CleanupProcess();
            IsScanning = false;
            SetStatus("Mac BLE scanner failed to start: " + exception.Message);
        }
    }

    public void StopScanning()
    {
        if (!IsScanning && scannerProcess == null)
        {
            return;
        }

        try
        {
            if (scannerProcess != null && !scannerProcess.HasExited)
            {
                scannerProcess.Kill();
            }
        }
        catch (Exception)
        {
            // The scanner is best-effort diagnostic tooling; shutdown should never block page navigation.
        }

        CleanupProcess();
        IsScanning = false;
        SetStatus("Mac BLE scanner stopped.");
    }

    private void StartReaderThreads(Process process)
    {
        outputThread = new Thread(() => ReadStream(process.StandardOutput, outputQueue));
        errorThread = new Thread(() => ReadStream(process.StandardError, errorQueue));
        outputThread.IsBackground = true;
        errorThread.IsBackground = true;
        outputThread.Start();
        errorThread.Start();
    }

    private void ReadStream(StreamReader reader, Queue<string> queue)
    {
        try
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                lock (queueLock)
                {
                    queue.Enqueue(line);
                }
            }
        }
        catch (Exception)
        {
            // Scanner process shutdown can close streams while the reader thread is waiting.
        }
    }

    private void DrainProcessQueues()
    {
        while (TryDequeue(outputQueue, out string outputLine))
        {
            HandleScannerOutput(outputLine);
        }

        while (TryDequeue(errorQueue, out string errorLine))
        {
            if (!string.IsNullOrWhiteSpace(errorLine))
            {
                SetStatus("Mac BLE scanner error: " + errorLine);
            }
        }
    }

    private bool TryDequeue(Queue<string> queue, out string line)
    {
        lock (queueLock)
        {
            if (queue.Count > 0)
            {
                line = queue.Dequeue();
                return true;
            }
        }

        line = string.Empty;
        return false;
    }

    private void HandleScannerOutput(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        if (line.IndexOf("\"readings\"", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            bool applied = false;
            if (beaconLocalizationBridge == null)
            {
                beaconLocalizationBridge = GetComponent<BeaconLocalizationBridge>();
            }

            if (beaconLocalizationBridge != null)
            {
                applied = beaconLocalizationBridge.ApplyBeaconJsonPayload(line);
            }

            PayloadReceived?.Invoke(line);
            SetStatus(applied ? "Mac BLE scan received." : "Mac BLE scan ignored: no matching anchor.");
            return;
        }

        SetStatus(ExtractJsonStatus(line, "Mac BLE scanner running."));
    }

    private string ExtractJsonStatus(string line, string fallback)
    {
        const string marker = "\"status\":\"";
        int start = line.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return string.IsNullOrWhiteSpace(line) ? fallback : line;
        }

        start += marker.Length;
        int end = line.IndexOf('"', start);
        if (end <= start)
        {
            return fallback;
        }

        return line.Substring(start, end - start).Replace("\\\"", "\"").Replace("\\\\", "\\");
    }

    private string ResolveScannerScriptPath()
    {
        if (Path.IsPathRooted(scannerScriptPath))
        {
            return scannerScriptPath;
        }

        return Path.Combine(Directory.GetCurrentDirectory(), scannerScriptPath);
    }

    private string MaterializeSwiftSource(string sourceAssetPath)
    {
        string buildDirectory = Path.GetDirectoryName(ResolveCompiledScannerPath());
        Directory.CreateDirectory(buildDirectory);
        string swiftSourcePath = Path.Combine(buildDirectory, "mac_ibeacon_scanner.swift");
        if (!File.Exists(swiftSourcePath) ||
            File.GetLastWriteTimeUtc(swiftSourcePath) < File.GetLastWriteTimeUtc(sourceAssetPath))
        {
            File.Copy(sourceAssetPath, swiftSourcePath, true);
        }

        return swiftSourcePath;
    }

    private string EnsureCompiledScanner(string scriptFullPath)
    {
        string compilerPath = ResolveSwiftCompilerPath();
        if (string.IsNullOrWhiteSpace(compilerPath))
        {
            return string.Empty;
        }

        string executablePath = ResolveCompiledScannerPath();
        try
        {
            bool needsBuild = !File.Exists(executablePath) ||
                File.GetLastWriteTimeUtc(executablePath) < File.GetLastWriteTimeUtc(scriptFullPath);
            if (!needsBuild)
            {
                return executablePath;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(executablePath));
            SetStatus("Mac BLE scanner preparing.");
            ProcessStartInfo buildInfo = new ProcessStartInfo
            {
                FileName = compilerPath,
                Arguments = "-framework CoreBluetooth -o " + QuoteArgument(executablePath) + " " + QuoteArgument(scriptFullPath),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Directory.GetCurrentDirectory()
            };

            using (Process buildProcess = Process.Start(buildInfo))
            {
                string error = buildProcess.StandardError.ReadToEnd();
                buildProcess.WaitForExit(8000);
                if (!buildProcess.HasExited || buildProcess.ExitCode != 0)
                {
                    SetStatus("Mac BLE scanner compile failed; using Swift script fallback. " + error);
                    if (!buildProcess.HasExited)
                    {
                        buildProcess.Kill();
                    }

                    return string.Empty;
                }
            }

            return executablePath;
        }
        catch (Exception exception)
        {
            SetStatus("Mac BLE scanner compile skipped: " + exception.Message);
            return string.Empty;
        }
    }

    private string ResolveCompiledScannerPath()
    {
        if (Path.IsPathRooted(compiledScannerPath))
        {
            return compiledScannerPath;
        }

        return Path.Combine(Directory.GetCurrentDirectory(), compiledScannerPath);
    }

    private static string ResolveSwiftPath()
    {
        if (File.Exists("/usr/bin/swift"))
        {
            return "/usr/bin/swift";
        }

        return string.Empty;
    }

    private static string ResolveSwiftCompilerPath()
    {
        if (File.Exists("/usr/bin/swiftc"))
        {
            return "/usr/bin/swiftc";
        }

        return string.Empty;
    }

    private static string QuoteArgument(string value)
    {
        return "\"" + (value ?? string.Empty).Replace("\"", "\\\"") + "\"";
    }

    private void CleanupProcess()
    {
        if (scannerProcess != null)
        {
            scannerProcess.Dispose();
            scannerProcess = null;
        }

        outputThread = null;
        errorThread = null;
    }

    private void SetStatus(string status)
    {
        lastStatus = string.IsNullOrWhiteSpace(status) ? "Mac BLE scanner status unavailable." : status;
        StatusChanged?.Invoke(lastStatus);
    }
}
