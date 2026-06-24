using UnityEngine;

public class LocationAnchorHandler : MonoBehaviour
{
    public string nodeId;
    public UserPoseProvider userPoseProvider;

    public void ReportAnchorDetected()
    {
        if (userPoseProvider == null)
        {
            userPoseProvider = FindObjectOfType<UserPoseProvider>();
        }

        userPoseProvider?.OnLocationAnchorDetected(nodeId);
    }
}
