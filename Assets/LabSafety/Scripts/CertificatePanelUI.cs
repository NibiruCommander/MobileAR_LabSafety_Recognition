using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CertificatePanelUI : MonoBehaviour
{
    public GameObject panelRoot;
    public TMP_Text titleText;
    public TMP_Text completionText;
    public TMP_Text metadataText;
    public TMP_Text qrText;
    public TMP_Text verificationText;
    private SafetyContentManager contentManager;
    private TrainingProgressManager progressManager;
    private AdmissionProgressManager admissionProgressManager;

    public void Initialize(SafetyContentManager content, TrainingProgressManager progress)
    {
        Initialize(content, progress, AdmissionProgressManager.EnsureInstance());
    }

    public void Initialize(SafetyContentManager content, TrainingProgressManager progress, AdmissionProgressManager admissionProgress)
    {
        contentManager = content;
        progressManager = progress;
        admissionProgressManager = admissionProgress != null ? admissionProgress : AdmissionProgressManager.EnsureInstance();
    }

    public void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "CertificateOverlay", Vector2.zero, Vector2.one, new Color(0.015f, 0.055f, 0.13f, 1f));
        GameObject certificatePage = LabSafetyUIFactory.Panel(panelRoot.transform, "CertificatePage", new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.88f), LabSafetyUIFactory.CardWhite);
        titleText = LabSafetyUIFactory.LocalizedTextElement(certificatePage.transform, "CertificateTitle", "certificate.title", 38, new Vector2(0.08f, 0.82f), new Vector2(0.92f, 0.94f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);
        completionText = LabSafetyUIFactory.LocalizedTextElement(certificatePage.transform, "CertificateCompletion", "certificate.completion", 26, new Vector2(0.10f, 0.72f), new Vector2(0.90f, 0.80f), TextAlignmentOptions.Center, LabSafetyUIFactory.Green);
        metadataText = LabSafetyUIFactory.Text(certificatePage.transform, "CertificateMetadata", 20, new Vector2(0.10f, 0.47f), new Vector2(0.90f, 0.71f), TextAlignmentOptions.TopLeft, LabSafetyUIFactory.TextDark);

        GameObject qrPlaceholder = LabSafetyUIFactory.Panel(certificatePage.transform, "QRCodePlaceholder", new Vector2(0.29f, 0.20f), new Vector2(0.71f, 0.47f), Color.white);
        Outline outline = qrPlaceholder.AddComponent<Outline>();
        outline.effectColor = LabSafetyUIFactory.TextDark;
        outline.effectDistance = new Vector2(3f, -3f);
        qrText = LabSafetyUIFactory.LocalizedTextElement(qrPlaceholder.transform, "QRCodePlaceholderText", "certificate.placeholder", 24, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);
        verificationText = LabSafetyUIFactory.Text(certificatePage.transform, "CertificateVerificationPayload", 16, new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.17f), TextAlignmentOptions.TopLeft, new Color(0.32f, 0.36f, 0.42f, 1f));

        Button closeButton = LabSafetyUIFactory.LocalizedButton(panelRoot.transform, "CloseCertificateButton", "common.close", 23, new Vector2(0.73f, 0.91f), new Vector2(0.94f, 0.975f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
        closeButton.onClick.AddListener(Hide);
        panelRoot.SetActive(false);
    }

    public void Show()
    {
        if (panelRoot != null)
        {
            RefreshCertificateRecord();
            panelRoot.SetActive(true);
            panelRoot.transform.SetAsLastSibling();
        }
    }

    public void Hide()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void RefreshCertificateRecord()
    {
        AdmissionCertificateRecord record = AdmissionCertificateRecord.Create(contentManager, progressManager, admissionProgressManager);
        if (completionText != null)
        {
            completionText.text = LocalizationManager.IsChinese
                ? $"准入证书：{(record.admissionCertificateEligible ? "已解锁" : "未解锁")} · 通识考试 {record.generalExamScore} 分"
                : $"Admission certificate: {(record.admissionCertificateEligible ? "Unlocked" : "Locked")} · Exam {record.generalExamScore}";
        }

        if (metadataText != null)
        {
            metadataText.text = LocalizationManager.IsChinese
                ? $"证书编号：{record.certificateId}\n实验室：{record.laboratoryName}\n学生：{record.studentDisplayName} / {record.studentIdentifier}\n签发时间：{record.issuedAtLocal}\n急救箱：{YesNo(record.firstAidChecked)}\n灭火器 1：{YesNo(record.extinguisher1Checked)}\n灭火器 2：{YesNo(record.extinguisher2Checked)}\n安全出口一：{YesNo(record.safetyExit1Checked)}\n安全出口二：{YesNo(record.safetyExit2Checked)}"
                : $"Certificate ID: {record.certificateId}\nLab: {record.laboratoryName}\nStudent: {record.studentDisplayName} / {record.studentIdentifier}\nIssued: {record.issuedAtLocal}\nFirst aid: {YesNo(record.firstAidChecked)}\nExtinguisher 1: {YesNo(record.extinguisher1Checked)}\nExtinguisher 2: {YesNo(record.extinguisher2Checked)}\nSafety exit 1: {YesNo(record.safetyExit1Checked)}\nSafety exit 2: {YesNo(record.safetyExit2Checked)}";
        }

        if (verificationText != null)
        {
            verificationText.text = LocalizationManager.IsChinese
                ? "核验载荷（后续替换为真实二维码）：\n" + record.ToVerificationPayload()
                : "Verification payload (replace with real QR later):\n" + record.ToVerificationPayload();
        }
    }

    private static string YesNo(bool value)
    {
        return value
            ? (LocalizationManager.IsChinese ? "已完成" : "Done")
            : (LocalizationManager.IsChinese ? "未完成" : "Pending");
    }
}
