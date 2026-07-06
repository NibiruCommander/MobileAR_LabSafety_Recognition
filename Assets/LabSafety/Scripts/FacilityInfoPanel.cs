using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FacilityInfoPanel : MonoBehaviour
{
    public GameObject panelRoot;
    public TMP_Text titleText;
    public TMP_Text bodyText;

    private FacilityData currentFacility;

    public void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "FacilityInfoPanel", new Vector2(0.08f, 0.04f), new Vector2(0.74f, 0.25f), LabSafetyUIFactory.CardWhite);
        LabSafetyUIFactory.AddSoftShadow(panelRoot, new Vector2(0f, -8f), 0.14f);
        titleText = LabSafetyUIFactory.Text(panelRoot.transform, "FacilityTitle", 28, new Vector2(0.06f, 0.70f), new Vector2(0.76f, 0.92f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark);
        bodyText = LabSafetyUIFactory.Text(panelRoot.transform, "FacilityBody", 19, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.66f), TextAlignmentOptions.TopLeft, LabSafetyUIFactory.TextMuted);
        Button close = LabSafetyUIFactory.LocalizedButton(panelRoot.transform, "CloseFacilityInfo", "common.close", 17, new Vector2(0.80f, 0.72f), new Vector2(0.95f, 0.92f), LabSafetyUIFactory.PaleBlue, LabSafetyUIFactory.TechBlue);
        close.onClick.AddListener(Hide);
        panelRoot.SetActive(false);
    }

    private void OnEnable()
    {
        LocalizationManager.LanguageChanged += Refresh;
    }

    private void OnDisable()
    {
        LocalizationManager.LanguageChanged -= Refresh;
    }

    public void Show(EmergencyPoint point)
    {
        Show(FacilityData.FromEmergencyPoint(point, null));
    }

    public void Show(FacilityData facility)
    {
        currentFacility = facility;
        if (panelRoot == null || facility == null)
        {
            return;
        }

        panelRoot.SetActive(true);
        panelRoot.transform.SetAsLastSibling();
        Refresh();
    }

    public void Hide()
    {
        currentFacility = null;
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void Refresh()
    {
        if (currentFacility == null || titleText == null || bodyText == null)
        {
            return;
        }

        titleText.text = currentFacility.DisplayName;
        bodyText.text =
            LocalizationManager.T("common.description") + ": " + currentFacility.Description + "\n\n" +
            LocalizationManager.T("common.location") + ": " + currentFacility.Location + "\n\n" +
            LocalizationManager.T("common.usageGuide") + ": " + currentFacility.UsageGuide;
    }
}
