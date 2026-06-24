using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CertificatePanelUI : MonoBehaviour
{
    public GameObject panelRoot;
    public TMP_Text titleText;
    public TMP_Text completionText;
    public TMP_Text qrText;

    public void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "CertificateOverlay", Vector2.zero, Vector2.one, new Color(0.015f, 0.055f, 0.13f, 1f));
        GameObject certificatePage = LabSafetyUIFactory.Panel(panelRoot.transform, "CertificatePage", new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.88f), LabSafetyUIFactory.CardWhite);
        titleText = LabSafetyUIFactory.LocalizedTextElement(certificatePage.transform, "CertificateTitle", "certificate.title", 40, new Vector2(0.08f, 0.78f), new Vector2(0.92f, 0.93f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);
        completionText = LabSafetyUIFactory.LocalizedTextElement(certificatePage.transform, "CertificateCompletion", "certificate.completion", 28, new Vector2(0.10f, 0.66f), new Vector2(0.90f, 0.76f), TextAlignmentOptions.Center, LabSafetyUIFactory.Green);

        GameObject qrPlaceholder = LabSafetyUIFactory.Panel(certificatePage.transform, "QRCodePlaceholder", new Vector2(0.29f, 0.24f), new Vector2(0.71f, 0.61f), Color.white);
        Outline outline = qrPlaceholder.AddComponent<Outline>();
        outline.effectColor = LabSafetyUIFactory.TextDark;
        outline.effectDistance = new Vector2(3f, -3f);
        qrText = LabSafetyUIFactory.LocalizedTextElement(qrPlaceholder.transform, "QRCodePlaceholderText", "certificate.placeholder", 24, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);

        Button closeButton = LabSafetyUIFactory.LocalizedButton(panelRoot.transform, "CloseCertificateButton", "common.close", 23, new Vector2(0.73f, 0.91f), new Vector2(0.94f, 0.975f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
        closeButton.onClick.AddListener(Hide);
        panelRoot.SetActive(false);
    }

    public void Show()
    {
        if (panelRoot != null)
        {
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
}
