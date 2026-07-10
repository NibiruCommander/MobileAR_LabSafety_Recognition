using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

public class SourceLibraryPanelUI : MonoBehaviour
{
    private static readonly Color Navy = new Color(0.03f, 0.12f, 0.24f, 1f);
    private static readonly Color DeepBlue = new Color(0.20f, 0.45f, 0.75f, 0.32f);
    private static readonly Color TechBlue = new Color(0.24f, 0.55f, 0.95f, 1f);
    private static readonly Color Gold = new Color(0.73f, 0.56f, 0.18f, 1f);
    private static readonly Color CardWhite = new Color(1f, 1f, 1f, 0.16f);
    private static readonly Color PageBackground = Color.clear;
    private static readonly Color TextDark = Color.white;
    private static Sprite roundedSprite;

    private GameObject root;
    private TMP_Text titleText;
    private Transform listContent;
    private RectTransform listContentRect;
    private ScrollRect sourceListScrollRect;
    private RawImage previewImage;
    private TMP_Text previewText;
    private Button previousButton;
    private Button nextButton;
    private Button playPauseButton;
    private VideoPlayer videoPlayer;
    private RenderTexture videoTexture;

    private EquipmentData currentEquipment;
    private SourceAssetData currentAsset;
    private int currentPageIndex;

    public void Build(Transform parent)
    {
        if (root != null)
        {
            return;
        }

        root = CreatePanel(parent, "SourceLibraryPanel", Vector2.zero, Vector2.one, PageBackground);
        root.SetActive(false);

        titleText = CreateText(root.transform, "SourceLibraryTitle", 46, new Vector2(0.08f, 0.91f), new Vector2(0.78f, 0.98f), TextAlignmentOptions.Left, TextDark);
        titleText.fontStyle = FontStyles.Bold;
        Button closeButton = CreateButton(root.transform, "SourceLibraryClose", "Close", 31, new Vector2(0.80f, 0.91f), new Vector2(0.94f, 0.97f), CardWhite, Color.white);
        LocalizedText.Bind(closeButton.GetComponentInChildren<TMP_Text>(), "common.close");
        closeButton.onClick.AddListener(Hide);

        GameObject listPanel = CreatePanel(root.transform, "SourceListPanel", new Vector2(0.05f, 0.10f), new Vector2(0.35f, 0.88f), CardWhite);
        AddSoftShadow(listPanel);
        AddGlassOutline(listPanel);
        BuildSourceList(listPanel.transform);

        GameObject previewPanel = CreatePanel(root.transform, "SourcePreviewPanel", new Vector2(0.38f, 0.10f), new Vector2(0.95f, 0.88f), CardWhite);
        AddSoftShadow(previewPanel);
        AddGlassOutline(previewPanel);
        previewImage = CreateRawImage(previewPanel.transform, "SourcePreviewImage", new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.92f));
        previewText = CreateText(previewPanel.transform, "SourcePreviewText", 30, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.16f), TextAlignmentOptions.Center, TextDark);
        previewText.fontStyle = FontStyles.Bold;

        previousButton = CreateButton(previewPanel.transform, "SourcePrevious", "<", 32, new Vector2(0.05f, 0.02f), new Vector2(0.20f, 0.08f), CardWhite, Color.white);
        previousButton.onClick.AddListener(() => ChangePage(-1));
        playPauseButton = CreateButton(previewPanel.transform, "SourcePlayPause", "Play", 31, new Vector2(0.32f, 0.02f), new Vector2(0.68f, 0.08f), TechBlue, Color.white);
        playPauseButton.onClick.AddListener(ToggleVideoPlayback);
        nextButton = CreateButton(previewPanel.transform, "SourceNext", ">", 32, new Vector2(0.80f, 0.02f), new Vector2(0.95f, 0.08f), CardWhite, Color.white);
        nextButton.onClick.AddListener(() => ChangePage(1));

        videoPlayer = root.AddComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = false;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
        videoTexture = new RenderTexture(1280, 720, 0);
        videoPlayer.targetTexture = videoTexture;
    }

    public void Show(EquipmentData equipment)
    {
        currentEquipment = equipment;
        currentAsset = null;
        currentPageIndex = 0;

        if (root == null)
        {
            return;
        }

        StopVideo();
        root.SetActive(true);
        titleText.text = LocalizationManager.IsChinese
            ? $"{equipment.LocalizedDisplayName} - 原始资料"
            : $"{equipment.LocalizedDisplayName} - Source Library";
        RebuildSourceButtons();
        ShowEmptyPreview();
    }

    public void Hide()
    {
        StopVideo();
        if (root != null)
        {
            root.SetActive(false);
        }
    }

    private void BuildSourceList(Transform parent)
    {
        GameObject viewport = new GameObject("SourceListViewport");
        viewport.transform.SetParent(parent, false);
        Image viewportImage = viewport.AddComponent<Image>();
        viewportImage.color = new Color(1f, 1f, 1f, 0.01f);
        Mask mask = viewport.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = new Vector2(0.05f, 0.04f);
        viewportRect.anchorMax = new Vector2(0.95f, 0.96f);
        viewportRect.offsetMin = Vector2.zero;
        viewportRect.offsetMax = Vector2.zero;

        GameObject content = new GameObject("SourceListContent");
        content.transform.SetParent(viewport.transform, false);
        listContentRect = content.AddComponent<RectTransform>();
        listContentRect.anchorMin = new Vector2(0f, 1f);
        listContentRect.anchorMax = new Vector2(1f, 1f);
        listContentRect.pivot = new Vector2(0.5f, 1f);
        listContentRect.sizeDelta = new Vector2(0f, 400f);
        listContent = content.transform;

        sourceListScrollRect = parent.gameObject.AddComponent<ScrollRect>();
        sourceListScrollRect.viewport = viewportRect;
        sourceListScrollRect.content = listContentRect;
        sourceListScrollRect.horizontal = false;
        sourceListScrollRect.vertical = true;
        sourceListScrollRect.movementType = ScrollRect.MovementType.Clamped;
        sourceListScrollRect.scrollSensitivity = 40f;
    }

    private void RebuildSourceButtons()
    {
        foreach (Transform child in listContent)
        {
            Destroy(child.gameObject);
        }

        List<SourceAssetData> assets = GetSourceAssets();
        RefreshSourceListContentHeight(Mathf.Max(1, assets.Count));
        if (assets.Count == 0)
        {
            TMP_Text emptyText = CreateText(listContent, "NoSources", 24, new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), TextAlignmentOptions.Center, TextDark);
            RectTransform emptyRect = emptyText.GetComponent<RectTransform>();
            emptyRect.pivot = new Vector2(0.5f, 1f);
            emptyRect.anchoredPosition = new Vector2(0f, -28f);
            emptyRect.sizeDelta = new Vector2(0f, 90f);
            emptyText.text = LocalizationManager.IsChinese ? "暂无可打开的原始资料。" : "No source assets available.";
            return;
        }

        const float topPadding = 24f;
        const float buttonHeight = 92f;
        const float spacing = 18f;
        for (int i = 0; i < assets.Count; i++)
        {
            SourceAssetData asset = assets[i];
            Button button = CreateButton(listContent, "SourceAsset" + i, GetSourceButtonLabel(asset), 25, new Vector2(0f, 1f), new Vector2(1f, 1f), DeepBlue, Color.white);
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(-20f, buttonHeight);
            rect.anchoredPosition = new Vector2(0f, -topPadding - i * (buttonHeight + spacing));
            button.onClick.AddListener(() => SelectAsset(asset));
        }

        if (sourceListScrollRect != null)
        {
            sourceListScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void RefreshSourceListContentHeight(int itemCount)
    {
        if (listContentRect == null)
        {
            return;
        }

        const float topPadding = 24f;
        const float bottomPadding = 24f;
        const float buttonHeight = 92f;
        const float spacing = 18f;
        float viewportHeight = sourceListScrollRect != null && sourceListScrollRect.viewport != null
            ? sourceListScrollRect.viewport.rect.height
            : 1f;
        float listHeight = topPadding + bottomPadding + itemCount * buttonHeight + Mathf.Max(0, itemCount - 1) * spacing;
        listContentRect.sizeDelta = new Vector2(0f, Mathf.Max(viewportHeight + 1f, listHeight));
    }

    private List<SourceAssetData> GetSourceAssets()
    {
        if (currentEquipment == null)
        {
            return new List<SourceAssetData>();
        }

        if (currentEquipment.sourceAssets != null && currentEquipment.sourceAssets.Count > 0)
        {
            return currentEquipment.sourceAssets;
        }

        List<SourceAssetData> fallbackAssets = new List<SourceAssetData>();
        if (currentEquipment.sourceDocuments != null)
        {
            foreach (string source in currentEquipment.sourceDocuments)
            {
                fallbackAssets.Add(new SourceAssetData
                {
                    assetType = "document",
                    title = source,
                    titleCN = source,
                    filePath = source
                });
            }
        }

        return fallbackAssets;
    }

    private string GetSourceButtonLabel(SourceAssetData asset)
    {
        string type = string.IsNullOrWhiteSpace(asset.assetType) ? "source" : asset.assetType;
        string label = asset.DisplayTitle;
        if (!string.IsNullOrWhiteSpace(asset.pageRange))
        {
            label += "\n" + (LocalizationManager.IsChinese ? "页码：" : "Pages: ") + asset.pageRange;
        }

        return $"{type.ToUpperInvariant()}\n{label}";
    }

    private void SelectAsset(SourceAssetData asset)
    {
        currentAsset = asset;
        currentPageIndex = 0;
        StopVideo();

        string type = asset.assetType == null ? string.Empty : asset.assetType.ToLowerInvariant();
        if (type == "video")
        {
            ShowVideo(asset);
            return;
        }

        if (type == "image")
        {
            ShowImage(asset);
            return;
        }

        if (type == "document")
        {
            ShowDocument(asset);
            return;
        }

        ShowPdfPage(asset);
    }

    private void ShowPdfPage(SourceAssetData asset)
    {
        previousButton.gameObject.SetActive(asset.pageImageResources != null && asset.pageImageResources.Count > 1);
        nextButton.gameObject.SetActive(asset.pageImageResources != null && asset.pageImageResources.Count > 1);
        playPauseButton.gameObject.SetActive(false);

        if (asset.pageImageResources == null || asset.pageImageResources.Count == 0)
        {
            ShowMessage(LocalizationManager.IsChinese
                ? "该 PDF 尚未生成页面图。"
                : "PDF page images are not generated for this asset yet.");
            return;
        }

        currentPageIndex = Mathf.Clamp(currentPageIndex, 0, asset.pageImageResources.Count - 1);
        Texture2D texture = Resources.Load<Texture2D>(asset.pageImageResources[currentPageIndex]);
        if (texture == null)
        {
            ShowMessage(LocalizationManager.IsChinese
                ? "页面图资源未找到。"
                : "Page image resource was not found.");
            return;
        }

        previewImage.texture = texture;
        previewImage.color = Color.white;
        previewText.text = LocalizationManager.IsChinese
            ? $"{asset.DisplayTitle}\n第 {currentPageIndex + 1}/{asset.pageImageResources.Count} 页"
            : $"{asset.DisplayTitle}\nPage {currentPageIndex + 1}/{asset.pageImageResources.Count}";
    }

    private void ShowImage(SourceAssetData asset)
    {
        previousButton.gameObject.SetActive(false);
        nextButton.gameObject.SetActive(false);
        playPauseButton.gameObject.SetActive(false);

        Texture2D texture = string.IsNullOrWhiteSpace(asset.resourcesPath) ? null : Resources.Load<Texture2D>(asset.resourcesPath);
        if (texture == null)
        {
            ShowMessage(LocalizationManager.IsChinese ? "图片资源未找到。" : "Image resource was not found.");
            return;
        }

        previewImage.texture = texture;
        previewImage.color = Color.white;
        previewText.text = asset.DisplayTitle;
    }

    private void ShowVideo(SourceAssetData asset)
    {
        previousButton.gameObject.SetActive(false);
        nextButton.gameObject.SetActive(false);
        playPauseButton.gameObject.SetActive(true);

        string videoUrl = GetVideoUrl(asset);
        if (string.IsNullOrWhiteSpace(videoUrl))
        {
            ShowMessage(LocalizationManager.IsChinese ? "视频文件路径不可用。" : "Video file path is unavailable.");
            return;
        }

        previewImage.texture = videoTexture;
        previewImage.color = Color.white;
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = videoUrl;
        videoPlayer.Prepare();
        previewText.text = LocalizationManager.IsChinese
            ? $"{asset.DisplayTitle}\n点击播放。"
            : $"{asset.DisplayTitle}\nTap Play.";
    }

    private void ShowDocument(SourceAssetData asset)
    {
        previousButton.gameObject.SetActive(false);
        nextButton.gameObject.SetActive(false);
        playPauseButton.gameObject.SetActive(false);
        string path = string.IsNullOrWhiteSpace(asset.filePath) ? asset.DisplayTitle : asset.filePath;
        ShowMessage(LocalizationManager.IsChinese
            ? $"{asset.DisplayTitle}\n\n该资料已登记为原始文件，当前版本不直接预览此格式。\n文件：{path}"
            : $"{asset.DisplayTitle}\n\nThis source is registered as an original file. This version does not preview this format directly.\nFile: {path}");
    }

    private string GetVideoUrl(SourceAssetData asset)
    {
        if (!string.IsNullOrWhiteSpace(asset.url))
        {
            return asset.url;
        }

        string path = asset.filePath;
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        if (!Path.IsPathRooted(path))
        {
            string streamingPath = Path.Combine(Application.streamingAssetsPath, path);
            if (File.Exists(streamingPath))
            {
                return streamingPath;
            }

            string projectPath = Path.Combine(Application.dataPath, "..", path);
            if (File.Exists(projectPath))
            {
                return projectPath;
            }
        }

        return File.Exists(path) ? path : string.Empty;
    }

    private void ToggleVideoPlayback()
    {
        if (currentAsset == null || videoPlayer == null)
        {
            return;
        }

        if (videoPlayer.isPlaying)
        {
            videoPlayer.Pause();
            playPauseButton.GetComponentInChildren<TMP_Text>().text = LocalizationManager.IsChinese ? "播放" : "Play";
            return;
        }

        videoPlayer.Play();
        playPauseButton.GetComponentInChildren<TMP_Text>().text = LocalizationManager.IsChinese ? "暂停" : "Pause";
    }

    private void ChangePage(int delta)
    {
        if (currentAsset == null || currentAsset.pageImageResources == null || currentAsset.pageImageResources.Count == 0)
        {
            return;
        }

        currentPageIndex = Mathf.Clamp(currentPageIndex + delta, 0, currentAsset.pageImageResources.Count - 1);
        ShowPdfPage(currentAsset);
    }

    private void StopVideo()
    {
        if (videoPlayer != null)
        {
            videoPlayer.Stop();
        }

        if (playPauseButton != null)
        {
            playPauseButton.GetComponentInChildren<TMP_Text>().text = LocalizationManager.IsChinese ? "播放" : "Play";
        }
    }

    private void ShowEmptyPreview()
    {
        previousButton.gameObject.SetActive(false);
        nextButton.gameObject.SetActive(false);
        playPauseButton.gameObject.SetActive(false);
        ShowMessage(LocalizationManager.IsChinese ? "请选择左侧资料。" : "Select a source from the left.");
    }

    private void ShowMessage(string message)
    {
        previewImage.texture = null;
        previewImage.color = new Color(1f, 1f, 1f, 0.08f);
        previewText.text = message;
    }

    private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject panelObject = new GameObject(name);
        panelObject.transform.SetParent(parent, false);
        Image image = panelObject.AddComponent<Image>();
        image.color = color;
        image.sprite = CreateRoundedSprite();
        image.type = Image.Type.Sliced;
        RectTransform rect = panelObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return panelObject;
    }

    private static Button CreateButton(Transform parent, string name, string label, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color backgroundColor, Color textColor)
    {
        GameObject buttonObject = CreatePanel(parent, name, anchorMin, anchorMax, backgroundColor);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();
        ColorBlock colors = button.colors;
        colors.normalColor = backgroundColor;
        colors.highlightedColor = Color.Lerp(backgroundColor, Color.white, 0.08f);
        colors.pressedColor = Color.Lerp(backgroundColor, Color.black, 0.08f);
        colors.selectedColor = backgroundColor;
        colors.disabledColor = new Color(0.78f, 0.80f, 0.84f, 0.75f);
        button.colors = colors;
        LabSafetyUIAnimator.AddPressFeedback(button);
        TMP_Text text = CreateText(buttonObject.transform, name + "Text", fontSize, Vector2.zero, Vector2.one, TextAlignmentOptions.Center, textColor);
        text.text = label;
        text.fontStyle = FontStyles.Bold;
        text.raycastTarget = false;
        RectTransform textRect = text.GetComponent<RectTransform>();
        textRect.offsetMin = new Vector2(6f, 3f);
        textRect.offsetMax = new Vector2(-6f, -3f);
        return button;
    }

    private static TMP_Text CreateText(Transform parent, string name, int fontSize, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions alignment, Color color)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        LocalizationManager.ApplyCurrentFont(text);
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return text;
    }

    private static void AddSoftShadow(GameObject target)
    {
        if (target == null || target.GetComponent<Shadow>() != null)
        {
            return;
        }

        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.12f);
        shadow.effectDistance = new Vector2(0f, -7f);
        shadow.useGraphicAlpha = true;
    }

    private static void AddGlassOutline(GameObject target)
    {
        if (target == null || target.GetComponent<Outline>() != null)
        {
            return;
        }

        Outline outline = target.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.22f);
        outline.effectDistance = new Vector2(2f, -2f);
    }

    private static RawImage CreateRawImage(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject imageObject = new GameObject(name);
        imageObject.transform.SetParent(parent, false);
        RawImage image = imageObject.AddComponent<RawImage>();
        image.color = Color.white;
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return image;
    }

    private static Sprite CreateRoundedSprite()
    {
        if (roundedSprite != null)
        {
            return roundedSprite;
        }

        const int size = 64;
        const int radius = 14;
        Texture2D texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside =
                    IsInsideRoundedCorner(x, y, radius, radius, radius) &&
                    IsInsideRoundedCorner(size - 1 - x, y, radius, radius, radius) &&
                    IsInsideRoundedCorner(x, size - 1 - y, radius, radius, radius) &&
                    IsInsideRoundedCorner(size - 1 - x, size - 1 - y, radius, radius, radius);
                texture.SetPixel(x, y, inside ? Color.white : Color.clear);
            }
        }

        texture.Apply();
        roundedSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        return roundedSprite;
    }

    private static bool IsInsideRoundedCorner(int x, int y, int radius, int centerX, int centerY)
    {
        if (x >= radius || y >= radius)
        {
            return true;
        }

        int dx = x - centerX;
        int dy = y - centerY;
        return dx * dx + dy * dy <= radius * radius;
    }
}
