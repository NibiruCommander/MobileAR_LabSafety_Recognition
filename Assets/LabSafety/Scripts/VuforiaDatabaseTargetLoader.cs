using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using UnityEngine;
using Vuforia;

public class VuforiaDatabaseTargetLoader : MonoBehaviour
{
    public RecognitionManager recognitionManager;
    public SafetyContentManager safetyContentManager;
    public List<string> databasePaths = new List<string> { "Vuforia/Lab001_CoreTargets.xml" };
    public bool loadOnStart = true;

    private readonly HashSet<string> createdTargetKeys = new HashSet<string>();

    private void Start()
    {
        if (loadOnStart)
        {
            StartCoroutine(CreateMappedTargetsWhenReady());
        }
    }

    public void CreateMappedTargets()
    {
        EnsureReferences();

        if (VuforiaBehaviour.Instance == null || VuforiaBehaviour.Instance.ObserverFactory == null)
        {
            Debug.LogWarning("VuforiaDatabaseTargetLoader cannot create targets before VuforiaBehaviour is ready.");
            return;
        }

        foreach (string databasePath in databasePaths)
        {
            if (string.IsNullOrWhiteSpace(databasePath))
            {
                continue;
            }

            foreach (string targetName in ReadImageTargetNames(databasePath))
            {
                EquipmentData equipment = safetyContentManager != null
                    ? safetyContentManager.GetEquipmentByTargetName(targetName)
                    : null;
                string admissionCheckpointId = AdmissionProgressManager.NormalizePointId(targetName);

                if ((equipment == null && string.IsNullOrWhiteSpace(admissionCheckpointId)) || ExistingTargetExists(targetName))
                {
                    continue;
                }

                CreateTarget(databasePath, targetName, equipment, admissionCheckpointId);
            }
        }
    }

    private IEnumerator CreateMappedTargetsWhenReady()
    {
        EnsureReferences();

        while (VuforiaBehaviour.Instance == null || VuforiaBehaviour.Instance.ObserverFactory == null)
        {
            yield return null;
        }

        CreateMappedTargets();
    }

    private void CreateTarget(string databasePath, string targetName, EquipmentData equipment, string admissionCheckpointId)
    {
        string key = $"{databasePath}|{targetName}";
        if (createdTargetKeys.Contains(key))
        {
            return;
        }

        ImageTargetBehaviour imageTarget;
        try
        {
            imageTarget = VuforiaBehaviour.Instance.ObserverFactory.CreateImageTarget(databasePath, targetName);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Failed to create Vuforia Image Target '{targetName}' from '{databasePath}': {exception.Message}");
            return;
        }

        if (imageTarget == null)
        {
            return;
        }

        imageTarget.gameObject.name = $"ImageTarget_{targetName}";
        imageTarget.transform.SetParent(transform, false);

        VuforiaRecognitionHandler handler = imageTarget.GetComponent<VuforiaRecognitionHandler>();
        if (handler == null)
        {
            handler = imageTarget.gameObject.AddComponent<VuforiaRecognitionHandler>();
        }

        ARTargetInfoCard infoCard = null;
        if (equipment != null)
        {
            infoCard = imageTarget.GetComponent<ARTargetInfoCard>();
            if (infoCard == null)
            {
                infoCard = imageTarget.gameObject.AddComponent<ARTargetInfoCard>();
            }
        }

        handler.deviceId = equipment != null ? equipment.Id : admissionCheckpointId;
        handler.targetNameOverride = targetName;
        handler.recognitionManager = recognitionManager;
        handler.targetInfoCard = infoCard;
        handler.admissionCheckpointOnly = equipment == null && !string.IsNullOrWhiteSpace(admissionCheckpointId);

        createdTargetKeys.Add(key);
    }

    private void EnsureReferences()
    {
        if (recognitionManager == null)
        {
            recognitionManager = FindObjectOfType<RecognitionManager>();
        }

        if (safetyContentManager == null && recognitionManager != null)
        {
            safetyContentManager = recognitionManager.safetyContentManager;
        }

        if (safetyContentManager == null)
        {
            safetyContentManager = FindObjectOfType<SafetyContentManager>();
        }
    }

    private bool ExistingTargetExists(string targetName)
    {
        ObserverBehaviour[] observers = FindObjectsOfType<ObserverBehaviour>(true);
        foreach (ObserverBehaviour observer in observers)
        {
            if (observer != null && string.Equals(observer.TargetName, targetName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> ReadImageTargetNames(string databasePath)
    {
        string fullPath = Path.Combine(Application.streamingAssetsPath, databasePath);
        if (!File.Exists(fullPath))
        {
            yield break;
        }

        XmlDocument document = new XmlDocument();
        document.Load(fullPath);

        XmlNodeList nodes = document.SelectNodes("//ImageTarget");
        if (nodes == null)
        {
            yield break;
        }

        foreach (XmlNode node in nodes)
        {
            string name = node.Attributes?["name"]?.Value;
            if (!string.IsNullOrWhiteSpace(name))
            {
                yield return name;
            }
        }
    }
}
