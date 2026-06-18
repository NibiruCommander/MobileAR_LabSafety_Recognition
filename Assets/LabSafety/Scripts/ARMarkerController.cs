using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ARMarkerController : MonoBehaviour
{
    public FacilityManager facilityManager;
    public GameObject markerRoot;
    public Button markerButton;
    public TMP_Text markerText;
    public FacilityData currentFacility;

    public void Build(Transform parent, System.Func<Transform, string, string, int, Vector2, Vector2, Color, Color, Button> createButton)
    {
        markerButton = createButton(parent, "FacilityARMarker", "Facility", 22, new Vector2(0.36f, 0.54f), new Vector2(0.64f, 0.62f), new Color(0.02f, 0.36f, 0.68f, 0.94f), Color.white);
        markerRoot = markerButton.gameObject;
        markerText = markerButton.GetComponentInChildren<TMP_Text>();
        markerRoot.SetActive(false);
    }

    public void ShowFacility(FacilityData facility, System.Action<FacilityData> onSelected)
    {
        currentFacility = facility;
        if (markerRoot == null || markerText == null || facility == null)
        {
            return;
        }

        Vector2 center = facility.markerAnchor;
        RectTransform rect = markerRoot.GetComponent<RectTransform>();
        rect.anchorMin = center - new Vector2(0.14f, 0.04f);
        rect.anchorMax = center + new Vector2(0.14f, 0.04f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        markerText.text = facility.title;
        markerButton.onClick.RemoveAllListeners();
        markerButton.onClick.AddListener(() => onSelected?.Invoke(facility));
        markerRoot.SetActive(true);
    }

    public void HideMarker()
    {
        currentFacility = null;
        if (markerRoot != null)
        {
            markerRoot.SetActive(false);
        }
    }
}
