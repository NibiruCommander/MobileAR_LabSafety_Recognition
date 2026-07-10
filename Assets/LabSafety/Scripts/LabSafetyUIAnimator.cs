using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class LabSafetyUIAnimator : MonoBehaviour
{
    private const float DefaultDuration = 0.22f;

    public static void FadeIn(MonoBehaviour host, GameObject target, float duration = DefaultDuration)
    {
        if (host == null || target == null) return;
        CanvasGroup group = EnsureCanvasGroup(target);
        host.StartCoroutine(FadeRoutine(group, 0f, 1f, duration));
    }

    public static void SlideIn(MonoBehaviour host, RectTransform target, Vector2 offset, float duration = DefaultDuration)
    {
        if (host == null || target == null) return;
        host.StartCoroutine(SlideRoutine(target, offset, duration));
    }

    public static void Pulse(MonoBehaviour host, Transform target, float scale = 1.04f, float duration = 0.16f)
    {
        if (host == null || target == null) return;
        host.StartCoroutine(PulseRoutine(target, scale, duration));
    }

    public static void AnimateFill(MonoBehaviour host, RectTransform fillRect, float targetValue, float duration = DefaultDuration)
    {
        if (host == null || fillRect == null) return;
        host.StartCoroutine(FillRoutine(fillRect, Mathf.Clamp01(targetValue), duration));
    }

    public static void AnimateImageColor(MonoBehaviour host, Image image, Color targetColor, float duration = DefaultDuration)
    {
        if (host == null || image == null) return;
        host.StartCoroutine(ColorRoutine(image, targetColor, duration));
    }

    public static void AddPressFeedback(Button button, float pressedScale = 0.97f)
    {
        if (button == null) return;

        EventTrigger trigger = button.gameObject.GetComponent<EventTrigger>() ?? button.gameObject.AddComponent<EventTrigger>();
        AddTrigger(trigger, EventTriggerType.PointerDown, _ => button.transform.localScale = Vector3.one * pressedScale);
        AddTrigger(trigger, EventTriggerType.PointerUp, _ => button.transform.localScale = Vector3.one);
        AddTrigger(trigger, EventTriggerType.PointerExit, _ => button.transform.localScale = Vector3.one);
    }

    private static CanvasGroup EnsureCanvasGroup(GameObject target)
    {
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = target.AddComponent<CanvasGroup>();
        }

        return group;
    }

    private static void AddTrigger(EventTrigger trigger, EventTriggerType eventType, UnityEngine.Events.UnityAction<BaseEventData> callback)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = eventType };
        entry.callback.AddListener(callback);
        trigger.triggers.Add(entry);
    }

    private static IEnumerator FadeRoutine(CanvasGroup group, float from, float to, float duration)
    {
        group.alpha = from;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Smooth01(elapsed / duration);
            group.alpha = Mathf.Lerp(from, to, t);
            yield return null;
        }

        group.alpha = to;
    }

    private static IEnumerator SlideRoutine(RectTransform target, Vector2 offset, float duration)
    {
        Vector2 end = target.anchoredPosition;
        Vector2 start = end + offset;
        target.anchoredPosition = start;

        CanvasGroup group = EnsureCanvasGroup(target.gameObject);
        group.alpha = 0f;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Smooth01(elapsed / duration);
            target.anchoredPosition = Vector2.Lerp(start, end, t);
            group.alpha = t;
            yield return null;
        }

        target.anchoredPosition = end;
        group.alpha = 1f;
    }

    private static IEnumerator PulseRoutine(Transform target, float scale, float duration)
    {
        Vector3 baseScale = target.localScale;
        float half = Mathf.Max(0.01f, duration * 0.5f);

        float elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Smooth01(elapsed / half);
            target.localScale = Vector3.Lerp(baseScale, baseScale * scale, t);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Smooth01(elapsed / half);
            target.localScale = Vector3.Lerp(baseScale * scale, baseScale, t);
            yield return null;
        }

        target.localScale = baseScale;
    }

    private static IEnumerator FillRoutine(RectTransform fillRect, float targetValue, float duration)
    {
        float start = fillRect.anchorMax.x;
        float minX = fillRect.anchorMin.x;
        float anchorMaxY = fillRect.anchorMax.y;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Smooth01(elapsed / duration);
            fillRect.anchorMax = new Vector2(Mathf.Max(minX, Mathf.Lerp(start, targetValue, t)), anchorMaxY);
            fillRect.offsetMax = Vector2.zero;
            yield return null;
        }

        fillRect.anchorMax = new Vector2(Mathf.Max(minX, targetValue), anchorMaxY);
        fillRect.offsetMax = Vector2.zero;
    }

    private static IEnumerator ColorRoutine(Image image, Color targetColor, float duration)
    {
        Color start = image.color;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            image.color = Color.Lerp(start, targetColor, Smooth01(elapsed / duration));
            yield return null;
        }

        image.color = targetColor;
    }

    private static float Smooth01(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }
}
