using TMPro;
using UnityEngine;

public class ARRouteArrowUI : MonoBehaviour
{
    public GameObject root;
    public TMP_Text arrowText;
    public TMP_Text instructionText;

    private NavigationManager navigation;
    private UserPoseProvider userPose;

    public void Initialize(NavigationManager navigationManager, UserPoseProvider pose)
    {
        navigation = navigationManager;
        userPose = pose;
        if (navigation != null)
        {
            navigation.NavigationChanged += Refresh;
        }

        if (userPose != null)
        {
            userPose.PoseChanged += Refresh;
        }

        LocalizationManager.LanguageChanged += Refresh;
    }

    private void OnDestroy()
    {
        if (navigation != null)
        {
            navigation.NavigationChanged -= Refresh;
        }

        if (userPose != null)
        {
            userPose.PoseChanged -= Refresh;
        }

        LocalizationManager.LanguageChanged -= Refresh;
    }

    public void Build(Transform parent)
    {
        root = LabSafetyUIFactory.Panel(parent, "ARRouteArrow", new Vector2(0.31f, 0.12f), new Vector2(0.69f, 0.27f), new Color(0.015f, 0.055f, 0.13f, 0.88f));
        arrowText = LabSafetyUIFactory.Text(root.transform, "Arrow", 60, new Vector2(0.05f, 0.12f), new Vector2(0.32f, 0.88f), TextAlignmentOptions.Center, LabSafetyUIFactory.Gold);
        instructionText = LabSafetyUIFactory.Text(root.transform, "Instruction", 25, new Vector2(0.34f, 0.18f), new Vector2(0.95f, 0.82f), TextAlignmentOptions.Left, Color.white);
        Refresh();
    }

    public void Refresh()
    {
        if (root == null || navigation == null || userPose == null)
        {
            return;
        }

        bool active = navigation.state == EmergencyNavigationState.NavigatingToExit ||
                      navigation.state == EmergencyNavigationState.NavigatingToTool ||
                      navigation.state == EmergencyNavigationState.Arrived;
        root.SetActive(active);
        if (!active)
        {
            return;
        }

        if (navigation.state == EmergencyNavigationState.Arrived || navigation.NextNode == null || userPose.CurrentNode == null)
        {
            arrowText.text = "✓";
            instructionText.text = LocalizationManager.T("navigation.arrived");
            return;
        }

        Vector2 delta = navigation.NextNode.mapPosition - userPose.CurrentNode.mapPosition;
        float targetBearing = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
        float relativeAngle = Mathf.DeltaAngle(userPose.HeadingDegrees, targetBearing);
        float absolute = Mathf.Abs(relativeAngle);

        if (absolute <= 25f)
        {
            arrowText.text = "↑";
            instructionText.text = LocalizationManager.T("navigation.forward");
        }
        else if (absolute >= 145f)
        {
            arrowText.text = "↶";
            instructionText.text = LocalizationManager.T("navigation.around");
        }
        else if (relativeAngle < 0f)
        {
            arrowText.text = "←";
            instructionText.text = LocalizationManager.T("navigation.left");
        }
        else
        {
            arrowText.text = "→";
            instructionText.text = LocalizationManager.T("navigation.right");
        }
    }
}
