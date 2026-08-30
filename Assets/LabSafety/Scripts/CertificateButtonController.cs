using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CertificateButtonController : MonoBehaviour
{
    public Button certificateButton;
    public TMP_Text buttonText;
    public TrainingProgressManager progressManager;
    public AdmissionProgressManager admissionProgressManager;
    public SafetyContentManager contentManager;
    public CertificatePanelUI certificatePanel;

    public void Initialize(Button button, CertificatePanelUI panel, TrainingProgressManager progress, SafetyContentManager content)
    {
        Initialize(button, panel, progress, content, AdmissionProgressManager.EnsureInstance());
    }

    public void Initialize(Button button, CertificatePanelUI panel, TrainingProgressManager progress, SafetyContentManager content, AdmissionProgressManager admissionProgress)
    {
        certificateButton = button;
        buttonText = button != null ? button.GetComponentInChildren<TMP_Text>() : null;
        certificatePanel = panel;
        progressManager = progress;
        admissionProgressManager = admissionProgress != null ? admissionProgress : AdmissionProgressManager.EnsureInstance();
        contentManager = content;
        certificatePanel?.Initialize(contentManager, progressManager, admissionProgressManager);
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
        AdmissionProgressManager.AdmissionProgressChanged += Refresh;
        LocalizationManager.LanguageChanged += Refresh;
        AppSessionManager.SessionChanged += Refresh;
        AppSessionManager.SyncStateChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        TrainingProgressManager.ProgressChanged -= Refresh;
        AdmissionProgressManager.AdmissionProgressChanged -= Refresh;
        LocalizationManager.LanguageChanged -= Refresh;
        AppSessionManager.SessionChanged -= Refresh;
        AppSessionManager.SyncStateChanged -= Refresh;
    }

    public void Refresh()
    {
        if (certificateButton == null || admissionProgressManager == null || contentManager == null)
        {
            return;
        }

        bool unlocked = AppSessionManager.EnsureInstance().HasActiveCertificate;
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
