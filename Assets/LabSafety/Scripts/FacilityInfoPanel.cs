using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FacilityInfoPanel : MonoBehaviour
{
    public GameObject panelRoot;
    public TMP_Text titleText;
    public TMP_Text bodyText;

    private EmergencyPoint currentPoint;

    public void Build(Transform parent)
    {
        panelRoot = LabSafetyUIFactory.Panel(parent, "FacilityInfoPanel", new Vector2(0.12f, 0.14f), new Vector2(0.72f, 0.38f), LabSafetyUIFactory.CardWhite);
        titleText = LabSafetyUIFactory.Text(panelRoot.transform, "FacilityTitle", 28, new Vector2(0.06f, 0.72f), new Vector2(0.78f, 0.94f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark);
        bodyText = LabSafetyUIFactory.Text(panelRoot.transform, "FacilityBody", 20, new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.70f), TextAlignmentOptions.TopLeft, LabSafetyUIFactory.TextDark);
        Button close = LabSafetyUIFactory.LocalizedButton(panelRoot.transform, "CloseFacilityInfo", "common.close", 17, new Vector2(0.80f, 0.76f), new Vector2(0.95f, 0.93f), LabSafetyUIFactory.Gold, LabSafetyUIFactory.TextDark);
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
        currentPoint = point;
        if (panelRoot == null || point == null)
        {
            return;
        }

        panelRoot.SetActive(true);
        panelRoot.transform.SetAsLastSibling();
        Refresh();
    }

    public void Hide()
    {
        currentPoint = null;
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void Refresh()
    {
        if (currentPoint == null || titleText == null || bodyText == null)
        {
            return;
        }

        titleText.text = currentPoint.DisplayName;
        bodyText.text =
            LocalizationManager.T("common.description") + ": " + currentPoint.Description + "\n\n" +
            LocalizationManager.T("common.location") + ": " + currentPoint.Location + "\n\n" +
            LocalizationManager.T("common.usageGuide") + ": " + currentPoint.UsageGuide;
    }
}
