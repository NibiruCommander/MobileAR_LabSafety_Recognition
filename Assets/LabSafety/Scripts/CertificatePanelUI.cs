using System;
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
    public RawImage qrImage;
    private SafetyContentManager contentManager;
    private TrainingProgressManager progressManager;
    private AdmissionProgressManager admissionProgressManager;
    private Texture2D qrTexture;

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
        titleText = LabSafetyUIFactory.LocalizedTextElement(certificatePage.transform, "CertificateTitle", "certificate.title", LabSafetyTextRole.PageTitle, new Vector2(0.08f, 0.82f), new Vector2(0.92f, 0.94f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark, true);
        completionText = LabSafetyUIFactory.LocalizedTextElement(certificatePage.transform, "CertificateCompletion", "certificate.completion", 30, new Vector2(0.10f, 0.72f), new Vector2(0.90f, 0.80f), TextAlignmentOptions.Center, LabSafetyUIFactory.AccentCyan);
        metadataText = LabSafetyUIFactory.Text(certificatePage.transform, "CertificateMetadata", 28, new Vector2(0.10f, 0.47f), new Vector2(0.90f, 0.71f), TextAlignmentOptions.TopLeft, LabSafetyUIFactory.TextDark);

        GameObject qrPlaceholder = LabSafetyUIFactory.Panel(certificatePage.transform, "QRCodePlaceholder", new Vector2(0.29f, 0.20f), new Vector2(0.71f, 0.47f), Color.white);
        Outline outline = qrPlaceholder.AddComponent<Outline>();
        outline.effectColor = LabSafetyUIFactory.TextDark;
        outline.effectDistance = new Vector2(3f, -3f);

        GameObject qrImageObject = new GameObject("QRCodeImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        qrImageObject.transform.SetParent(qrPlaceholder.transform, false);
        RectTransform qrImageRect = qrImageObject.GetComponent<RectTransform>();
        qrImageRect.anchorMin = new Vector2(0.06f, 0.06f);
        qrImageRect.anchorMax = new Vector2(0.94f, 0.94f);
        qrImageRect.offsetMin = Vector2.zero;
        qrImageRect.offsetMax = Vector2.zero;
        qrImage = qrImageObject.GetComponent<RawImage>();
        qrImage.color = Color.white;
        qrImage.raycastTarget = false;
        qrImage.gameObject.SetActive(false);

        qrText = LabSafetyUIFactory.Text(qrPlaceholder.transform, "QRCodeStatusText", LabSafetyTextRole.Secondary, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark, true);
        verificationText = LabSafetyUIFactory.Text(certificatePage.transform, "CertificateVerificationSummary", LabSafetyTextRole.Compact, new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.17f), TextAlignmentOptions.Center, new Color(0.32f, 0.36f, 0.42f, 1f), true);

        Button closeButton = LabSafetyUIFactory.LocalizedButton(panelRoot.transform, "CloseCertificateButton", "common.close", LabSafetyTextRole.Button, new Vector2(0.73f, 0.91f), new Vector2(0.94f, 0.975f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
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
        ReleaseQRCodeTexture();
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void RefreshCertificateRecord()
    {
        AppSessionManager session = AppSessionManager.EnsureInstance();
        CertificateSummary serverCertificate = session.CurrentCertificate ?? new CertificateSummary();
        AdmissionCertificateRecord record = AdmissionCertificateRecord.Create(contentManager, progressManager, admissionProgressManager);
        if (completionText != null)
        {
            completionText.text = LocalizationManager.IsChinese
                ? $"准入证书：{CertificateStatusLabel(serverCertificate.status)} · 通识考试 {record.generalExamScore} 分"
                : $"Admission certificate: {CertificateStatusLabel(serverCertificate.status)} · Exam {record.generalExamScore}";
        }

        if (metadataText != null)
        {
            metadataText.text = LocalizationManager.IsChinese
                ? $"证书编号：{serverCertificate.certificateId}\n实验室：{record.laboratoryName}\n学生：{record.studentDisplayName} / {record.studentIdentifier}\n签发时间：{FormatIssuedAt(serverCertificate.issuedAt)}\n规则版本：{serverCertificate.policyVersion}\n急救箱：{YesNo(record.firstAidChecked)}\n灭火器 1：{YesNo(record.extinguisher1Checked)}\n灭火器 2：{YesNo(record.extinguisher2Checked)}\n安全出口一：{YesNo(record.safetyExit1Checked)}\n安全出口二：{YesNo(record.safetyExit2Checked)}"
                : $"Certificate ID: {serverCertificate.certificateId}\nLab: {record.laboratoryName}\nStudent: {record.studentDisplayName} / {record.studentIdentifier}\nIssued: {FormatIssuedAt(serverCertificate.issuedAt)}\nPolicy: {serverCertificate.policyVersion}\nFirst aid: {YesNo(record.firstAidChecked)}\nExtinguisher 1: {YesNo(record.extinguisher1Checked)}\nExtinguisher 2: {YesNo(record.extinguisher2Checked)}\nSafety exit 1: {YesNo(record.safetyExit1Checked)}\nSafety exit 2: {YesNo(record.safetyExit2Checked)}";
        }

        if (verificationText != null)
        {
            verificationText.text = LocalizationManager.IsChinese
                ? $"使用微信或相机扫码，打开服务器实时验证页。\n公开页面仅显示脱敏身份和证书状态。\n{serverCertificate.certificateId}"
                : $"Scan with WeChat or a camera to open the live verification page.\nThe public page shows masked identity and certificate status only.\n{serverCertificate.certificateId}";
        }

        RefreshQRCode(serverCertificate);
    }

    private void RefreshQRCode(CertificateSummary certificate)
    {
        ReleaseQRCodeTexture();
        if (qrImage != null)
        {
            qrImage.gameObject.SetActive(false);
        }

        if (qrText != null)
        {
            qrText.gameObject.SetActive(true);
            qrText.text = LocalizationManager.T(certificate != null && certificate.IsActive
                ? "certificate.qrGenerating"
                : "certificate.locked");
        }

        if (certificate == null || !certificate.IsActive)
        {
            return;
        }

        try
        {
            qrTexture = QRCodeTextureGenerator.Generate(certificate.verificationUrl);
            if (qrImage != null)
            {
                qrImage.texture = qrTexture;
                qrImage.gameObject.SetActive(true);
            }

            if (qrText != null)
            {
                qrText.gameObject.SetActive(false);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Certificate QR code generation failed: {exception.Message}");
            if (qrText != null)
            {
                qrText.text = LocalizationManager.T("certificate.qrError");
            }
        }
    }

    private void ReleaseQRCodeTexture()
    {
        if (qrImage != null)
        {
            qrImage.texture = null;
        }

        if (qrTexture != null)
        {
            Destroy(qrTexture);
            qrTexture = null;
        }
    }

    private void OnDestroy()
    {
        ReleaseQRCodeTexture();
    }

    private static string YesNo(bool value)
    {
        return value
            ? (LocalizationManager.IsChinese ? "已完成" : "Done")
            : (LocalizationManager.IsChinese ? "未完成" : "Pending");
    }

    private static string CertificateStatusLabel(string status)
    {
        if (string.Equals(status, "active", StringComparison.OrdinalIgnoreCase))
            return LocalizationManager.IsChinese ? "有效" : "Active";
        if (string.Equals(status, "revoked", StringComparison.OrdinalIgnoreCase))
            return LocalizationManager.IsChinese ? "已撤销" : "Revoked";
        if (string.Equals(status, "expired", StringComparison.OrdinalIgnoreCase))
            return LocalizationManager.IsChinese ? "已过期" : "Expired";
        return LocalizationManager.IsChinese ? "等待服务器签发" : "Pending server issuance";
    }

    private static string FormatIssuedAt(string value)
    {
        if (DateTime.TryParse(value, out DateTime parsed))
        {
            return parsed.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        }
        return value ?? string.Empty;
    }
}
