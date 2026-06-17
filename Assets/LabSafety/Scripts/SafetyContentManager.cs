using System.Collections.Generic;
using UnityEngine;

public class SafetyContentManager : MonoBehaviour
{
    public List<DeviceInfo> devices = new List<DeviceInfo>
    {
        new DeviceInfo
        {
            deviceId = "centrifuge_01",
            deviceName = "Centrifuge",
            riskLevel = "High",
            risk = "High-speed rotation and sample leakage.",
            operationRule = "Balance tubes before running and close the lid securely.",
            emergencyAction = "Stop immediately if abnormal vibration occurs.",
            trainingTip = "Always check tube balance before starting.",
            assessmentPlaceholder = "What should be checked before starting the centrifuge?"
        },
        new DeviceInfo
        {
            deviceId = "umbrella_01",
            deviceName = "Umbrella Test Target",
            riskLevel = "Low",
            risk = "Stand-in target for testing recognition under different shapes and textures.",
            operationRule = "Use a textured label, tag, or package image rather than a plain curved surface.",
            emergencyAction = "Move the target back into view if tracking is lost.",
            trainingTip = "Prefer flat, detailed areas for Image Target testing.",
            assessmentPlaceholder = "Which part of the umbrella is best for Image Target recognition?"
        },
        new DeviceInfo
        {
            deviceId = "cup_01",
            deviceName = "Cup Test Target",
            riskLevel = "Low",
            risk = "Stand-in target for testing small object recognition and tracking stability.",
            operationRule = "Use the cup label or a textured printed area as the Image Target.",
            emergencyAction = "Improve lighting or reduce reflection if recognition is unstable.",
            trainingTip = "Avoid plain, reflective, or transparent cup surfaces.",
            assessmentPlaceholder = "What cup surface is most suitable for recognition?"
        },
        new DeviceInfo
        {
            deviceId = "bottle_01",
            deviceName = "Bottle Test Target",
            riskLevel = "Medium",
            risk = "Stand-in target for testing recognition on a small labeled object.",
            operationRule = "Use the printed label area as the Image Target and keep lighting even.",
            emergencyAction = "Move the bottle back into view if tracking is lost.",
            trainingTip = "Labels with text, logos, and varied colors track better than plain surfaces.",
            assessmentPlaceholder = "Which bottle area should be used for stable recognition?"
        }
    };

    public DeviceInfo GetDeviceInfo(string deviceId)
    {
        return devices.Find(device => device.deviceId == deviceId);
    }
}
