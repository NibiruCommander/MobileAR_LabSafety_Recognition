using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour
{
    public string localizationKey;
    private TMP_Text targetText;

    public static LocalizedText Bind(TMP_Text text, string key)
    {
        if (text == null)
        {
            return null;
        }

        LocalizedText localizedText = text.GetComponent<LocalizedText>() ?? text.gameObject.AddComponent<LocalizedText>();
        localizedText.targetText = text;
        localizedText.localizationKey = key;
        localizedText.Refresh();
        return localizedText;
    }

    private void Awake()
    {
        targetText = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        LocalizationManager.LanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        LocalizationManager.LanguageChanged -= Refresh;
    }

    public void Refresh()
    {
        if (targetText == null)
        {
            targetText = GetComponent<TMP_Text>();
        }

        if (targetText != null && !string.IsNullOrWhiteSpace(localizationKey))
        {
            targetText.text = LocalizationManager.T(localizationKey);
            LocalizationManager.ApplyCurrentFont(targetText);
            targetText.fontStyle |= FontStyles.Bold;
        }
    }
}
