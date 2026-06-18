using TMPro;
using UnityEngine;

public class NavigationManager : MonoBehaviour
{
    public bool demoNavigationMode;
    public GameObject arrowLayer;
    public TMP_Text statusText;

    public void SetNavigationMode(bool active)
    {
        demoNavigationMode = active;
        if (arrowLayer != null)
        {
            arrowLayer.SetActive(active);
        }

        if (statusText != null)
        {
            statusText.text = active
                ? "Demo Navigation Mode\nRoute arrows are placeholders and will be driven by future map coordinates."
                : "Emergency scaffold ready. Add real exits and coordinates before enabling route planning.";
        }
    }
}
