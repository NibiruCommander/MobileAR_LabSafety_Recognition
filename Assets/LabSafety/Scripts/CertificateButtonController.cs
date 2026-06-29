using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CertificateButtonController : MonoBehaviour
{
    public Button certificateButton;
    public TMP_Text buttonText;
    public TrainingProgressManager progressManager;
    public SafetyContentManager contentManager;
    public CertificatePanelUI certificatePanel;

    public void Initialize(Button button, CertificatePanelUI panel, TrainingProgressManager progress, SafetyContentManager content)
    {
        certificateButton = button;
        buttonText = button != null ? button.GetComponentInChildren<TMP_Text>() : null;
        certificatePanel = panel;
        progressManager = progress;
        contentManager = content;
        certificatePanel?.Initialize(contentManager, progressManager);
        if (certificateButton != null)
        {
            certificateButton.onClick.RemoveListener(OpenCertificate);
            certificateButton.onClick.AddListener(OpenCertificate);
        }
        Refresh();
    }

    private void OnEnable()
    {
        TrainingProgressManager.ProgressChanged += Refresh;
        LocalizationManager.LanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        TrainingProgressManager.ProgressChanged -= Refresh;
        LocalizationManager.LanguageChanged -= Refresh;
    }

    public void Refresh()
    {
        if (certificateButton == null || progressManager == null || contentManager == null)
        {
            return;
        }

        bool unlocked = progressManager.GetProgressPercent(contentManager.equipments) >= 100f;
        certificateButton.interactable = unlocked;
        Image image = certificateButton.targetGraphic as Image;
        if (image != null)
        {
            image.color = unlocked ? LabSafetyUIFactory.Gold : new Color(0.42f, 0.46f, 0.52f, 1f);
        }

        if (buttonText != null)
        {
            buttonText.text = LocalizationManager.T("home.certificate");
            buttonText.color = unlocked ? LabSafetyUIFactory.TextDark : new Color(0.82f, 0.84f, 0.87f, 1f);
        }
    }

    private void OpenCertificate()
    {
        if (certificateButton != null && certificateButton.interactable)
        {
            certificatePanel?.Show();
        }
    }
}
