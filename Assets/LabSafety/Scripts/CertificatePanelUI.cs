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
        panelRoot = LabSafetyUIFactory.Panel(parent, "CertificateOverlay", new Vector2(0.08f, 0.15f), new Vector2(0.92f, 0.85f), new Color(0.94f, 0.97f, 1f, 0.995f));
        titleText = LabSafetyUIFactory.LocalizedTextElement(panelRoot.transform, "CertificateTitle", "certificate.title", 40, new Vector2(0.08f, 0.80f), new Vector2(0.92f, 0.94f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);
        completionText = LabSafetyUIFactory.LocalizedTextElement(panelRoot.transform, "CertificateCompletion", "certificate.completion", 28, new Vector2(0.10f, 0.68f), new Vector2(0.90f, 0.78f), TextAlignmentOptions.Center, LabSafetyUIFactory.Green);

        GameObject qrPlaceholder = LabSafetyUIFactory.Panel(panelRoot.transform, "QRCodePlaceholder", new Vector2(0.30f, 0.27f), new Vector2(0.70f, 0.64f), Color.white);
        Outline outline = qrPlaceholder.AddComponent<Outline>();
        outline.effectColor = LabSafetyUIFactory.TextDark;
        outline.effectDistance = new Vector2(3f, -3f);
        qrText = LabSafetyUIFactory.LocalizedTextElement(qrPlaceholder.transform, "QRCodePlaceholderText", "certificate.placeholder", 24, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextDark);

        Button closeButton = LabSafetyUIFactory.LocalizedButton(panelRoot.transform, "CloseCertificateButton", "common.close", 25, new Vector2(0.34f, 0.08f), new Vector2(0.66f, 0.17f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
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
