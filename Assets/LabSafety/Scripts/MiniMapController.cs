using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MiniMapController : MonoBehaviour
{
    public GameObject mapRoot;
    public TMP_Text titleText;

    public void Build(Transform parent, System.Func<Transform, string, Vector2, Vector2, Color, GameObject> createPanel, System.Func<Transform, string, int, Vector2, Vector2, TextAlignmentOptions, Color, TMP_Text> createText)
    {
        mapRoot = createPanel(parent, "MiniMapPlaceholder", new Vector2(0.04f, 0.74f), new Vector2(0.34f, 0.93f), new Color(0.02f, 0.16f, 0.32f, 0.94f));
        titleText = createText(mapRoot.transform, "MiniMapTitle", 20, new Vector2(0.08f, 0.72f), new Vector2(0.92f, 0.94f), TextAlignmentOptions.Center, Color.white);
        titleText.text = "Map Placeholder";

        createPanel(mapRoot.transform, "MapCanvas", new Vector2(0.12f, 0.16f), new Vector2(0.88f, 0.68f), new Color(0.04f, 0.10f, 0.18f, 1f));
        CreateMapIcon(mapRoot.transform, createPanel, createText, "User", new Vector2(0.22f, 0.30f), new Color(0.12f, 0.60f, 0.34f, 1f), "User");
        CreateMapIcon(mapRoot.transform, createPanel, createText, "Exit", new Vector2(0.64f, 0.50f), new Color(0.86f, 0.66f, 0.24f, 1f), "Exit");
        CreateMapIcon(mapRoot.transform, createPanel, createText, "Facility", new Vector2(0.48f, 0.32f), new Color(0.02f, 0.36f, 0.68f, 1f), "Facility");
    }

    private static void CreateMapIcon(Transform parent, System.Func<Transform, string, Vector2, Vector2, Color, GameObject> createPanel, System.Func<Transform, string, int, Vector2, Vector2, TextAlignmentOptions, Color, TMP_Text> createText, string name, Vector2 center, Color color, string label)
    {
        GameObject icon = createPanel(parent, "MiniMap" + name, center - new Vector2(0.065f, 0.035f), center + new Vector2(0.065f, 0.035f), color);
        createText(icon.transform, name + "Text", 11, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, Color.white).text = label;
    }
}
