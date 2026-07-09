using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FacilityInfoPanel : MonoBehaviour
{
    public GameObject panelRoot;
    public TMP_Text titleText;
    public TMP_Text categoryText;
    public TMP_Text bodyText;

    private FacilityData currentFacility;

    public void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "FacilityInfoPanel", new Vector2(0.08f, 0.04f), new Vector2(0.78f, 0.29f), LabSafetyUIFactory.CardWhite);
        LabSafetyUIFactory.AddSoftShadow(panelRoot, new Vector2(0f, -8f), 0.14f);
        titleText = LabSafetyUIFactory.Text(panelRoot.transform, "FacilityTitle", 34, new Vector2(0.06f, 0.76f), new Vector2(0.66f, 0.93f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark);
        titleText.fontStyle = FontStyles.Bold;
        GameObject categoryChip = LabSafetyUIFactory.Panel(panelRoot.transform, "FacilityCategoryChip", new Vector2(0.06f, 0.61f), new Vector2(0.36f, 0.73f), LabSafetyUIFactory.PaleBlue);
        categoryText = LabSafetyUIFactory.Text(categoryChip.transform, "FacilityCategory", 22, new Vector2(0.08f, 0.12f), new Vector2(0.92f, 0.88f), TextAlignmentOptions.Center, LabSafetyUIFactory.TechBlue);
        categoryText.fontStyle = FontStyles.Bold;
        TMP_Text verified = LabSafetyUIFactory.LocalizedTextElement(panelRoot.transform, "FacilityVerified", "facility.verifiedMapPoint", 21, new Vector2(0.40f, 0.61f), new Vector2(0.78f, 0.73f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted);
        verified.fontStyle = FontStyles.Bold;
        verified.text = LocalizationManager.T("facility.verifiedMapPoint");
        bodyText = LabSafetyUIFactory.Text(panelRoot.transform, "FacilityBody", 24, new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.56f), TextAlignmentOptions.TopLeft, LabSafetyUIFactory.TextDark);
        Button close = LabSafetyUIFactory.LocalizedButton(panelRoot.transform, "CloseFacilityInfo", "common.close", 23, new Vector2(0.81f, 0.76f), new Vector2(0.95f, 0.93f), LabSafetyUIFactory.PaleBlue, LabSafetyUIFactory.TechBlue);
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
        if (categoryText != null)
        {
            categoryText.text = GetCategoryLabel(currentFacility.category);
        }

        bodyText.text =
            BuildField(LocalizationManager.T("common.location"), currentFacility.Location) + "\n" +
            BuildField(LocalizationManager.T("common.description"), currentFacility.Description) + "\n" +
            BuildField(LocalizationManager.T("common.usageGuide"), currentFacility.UsageGuide);
    }

    private static string BuildField(string label, string value)
    {
        return label + ": " + (string.IsNullOrWhiteSpace(value) ? "-" : value);
    }

    private static string GetCategoryLabel(FacilityCategory category)
    {
        if (category == FacilityCategory.Exit) return LocalizationManager.T("map.exit");
        if (category == FacilityCategory.FireExtinguisher) return LocalizationManager.T("map.extinguisher");
        return LocalizationManager.T("map.firstAid");
    }
}
