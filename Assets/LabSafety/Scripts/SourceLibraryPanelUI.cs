using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
    private GameObject root;
    private TMP_Text titleText;
    private Transform listContent;
    private RectTransform listContentRect;
    private ScrollRect sourceListScrollRect;
    private RawImage previewImage;
    private AspectRatioFitter previewAspectFitter;
    private Button previewOpenButton;
    private Texture currentPreviewTexture;
    private TMP_Text previewText;
    private Button previousButton;
    private Button nextButton;
    private Button playPauseButton;
    private VideoPlayer videoPlayer;
    private AudioSource videoAudioSource;
    private GameObject fullscreenVideoRoot;
    private RawImage fullscreenVideoImage;
    private AspectRatioFitter fullscreenVideoAspectFitter;
    private TMP_Text fullscreenVideoStatus;
    private Button fullscreenPlayPauseButton;
    private Slider fullscreenVideoProgress;
    private TMP_Text fullscreenVideoTime;
    private GameObject fullscreenDocumentRoot;
    private RawImage fullscreenDocumentImage;
    private AspectRatioFitter fullscreenDocumentAspectFitter;
    private TMP_Text fullscreenDocumentTitle;
    private ZoomableDocumentView fullscreenDocumentZoom;

    private EquipmentData currentEquipment;
    private SourceAssetData currentAsset;
    private int currentPageIndex;
    private Action returnToDetails;

    public void Build(Transform parent)
    {
        if (root != null)
        {
            return;
        }

        root = CreatePanel(parent, "SourceLibraryPanel", Vector2.zero, Vector2.one, PageBackground);
        root.SetActive(false);

        titleText = LabSafetyUIFactory.Text(root.transform, "SourceLibraryTitle", LabSafetyTextRole.PageTitle, new Vector2(0.08f, 0.91f), new Vector2(0.78f, 0.98f), TextAlignmentOptions.Left, TextDark, true);
        Button closeButton = LabSafetyUIFactory.LocalizedButton(root.transform, "SourceLibraryClose", "common.back", LabSafetyTextRole.Button, new Vector2(0.80f, 0.91f), new Vector2(0.94f, 0.97f), CardWhite, Color.white);
        closeButton.onClick.AddListener(ReturnToDetails);

        GameObject listPanel = CreatePanel(root.transform, "SourceListPanel", new Vector2(0.05f, 0.10f), new Vector2(0.35f, 0.88f), CardWhite);
        AddSoftShadow(listPanel);
        AddGlassOutline(listPanel);
        BuildSourceList(listPanel.transform);

        GameObject previewPanel = CreatePanel(root.transform, "SourcePreviewPanel", new Vector2(0.38f, 0.10f), new Vector2(0.95f, 0.88f), CardWhite);
        AddSoftShadow(previewPanel);
        AddGlassOutline(previewPanel);
        GameObject previewViewport = CreatePanel(previewPanel.transform, "SourcePreviewViewport", new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.92f), new Color(0.02f, 0.05f, 0.10f, 0.20f));
        previewViewport.AddComponent<RectMask2D>();
        previewImage = CreateRawImage(previewViewport.transform, "SourcePreviewImage", Vector2.zero, Vector2.one);
        previewAspectFitter = previewImage.gameObject.AddComponent<AspectRatioFitter>();
        previewAspectFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        previewAspectFitter.enabled = false;
        previewOpenButton = previewImage.gameObject.AddComponent<Button>();
        previewOpenButton.transition = Selectable.Transition.None;
        previewOpenButton.interactable = false;
        previewOpenButton.onClick.AddListener(OpenFullscreenDocument);
        previewText = LabSafetyUIFactory.Text(previewPanel.transform, "SourcePreviewText", LabSafetyTextRole.Body, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.16f), TextAlignmentOptions.Center, TextDark, true);

        previousButton = CreateButton(previewPanel.transform, "SourcePrevious", "<", 32, new Vector2(0.05f, 0.02f), new Vector2(0.20f, 0.08f), CardWhite, Color.white);
        previousButton.onClick.AddListener(() => ChangePage(-1));
        playPauseButton = CreateButton(previewPanel.transform, "SourcePlayPause", "Play", 31, new Vector2(0.32f, 0.02f), new Vector2(0.68f, 0.08f), TechBlue, Color.white);
        playPauseButton.onClick.AddListener(ToggleVideoPlayback);
        nextButton = CreateButton(previewPanel.transform, "SourceNext", ">", 32, new Vector2(0.80f, 0.02f), new Vector2(0.95f, 0.08f), CardWhite, Color.white);
        nextButton.onClick.AddListener(() => ChangePage(1));

        videoPlayer = root.AddComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = false;
        videoPlayer.renderMode = VideoRenderMode.APIOnly;
        videoAudioSource = root.AddComponent<AudioSource>();
        videoAudioSource.playOnAwake = false;
        videoAudioSource.loop = false;
        videoAudioSource.spatialBlend = 0f;
        videoAudioSource.volume = 1f;
        videoAudioSource.mute = false;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        videoPlayer.controlledAudioTrackCount = 1;
        videoPlayer.EnableAudioTrack(0, true);
        videoPlayer.SetTargetAudioSource(0, videoAudioSource);
        videoPlayer.prepareCompleted += HandleVideoPrepared;
        videoPlayer.loopPointReached += HandleVideoFinished;
        videoPlayer.errorReceived += HandleVideoError;
        Transform canvasTransform = parent.GetComponentInParent<Canvas>()?.transform ?? parent;
        BuildFullscreenDocument(canvasTransform);
        BuildFullscreenVideo(canvasTransform);
    }

    public void Show(EquipmentData equipment, Action onReturn = null)
    {
        returnToDetails = onReturn;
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
        returnToDetails = null;
        StopVideo();
        CloseFullscreenDocument();
        if (root != null)
        {
            root.SetActive(false);
        }
    }

    private void ReturnToDetails()
    {
        Action callback = returnToDetails;
        Hide();
        callback?.Invoke();
    }

    private void Update()
    {
        if (fullscreenVideoRoot == null || !fullscreenVideoRoot.activeSelf || videoPlayer == null || !videoPlayer.isPrepared)
        {
            return;
        }

        double duration = videoPlayer.length;
        double currentTime = Math.Max(0d, videoPlayer.time);
        if (fullscreenVideoProgress != null && duration > 0.01d)
        {
            fullscreenVideoProgress.SetValueWithoutNotify((float)(currentTime / duration));
        }

        if (fullscreenVideoTime != null)
        {
            fullscreenVideoTime.text = $"{FormatTime(currentTime)} / {FormatTime(duration)}";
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
            TMP_Text emptyText = LabSafetyUIFactory.Text(listContent, "NoSources", LabSafetyTextRole.Secondary, new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), TextAlignmentOptions.Center, TextDark);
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
            Button button = LabSafetyUIFactory.Button(listContent, "SourceAsset" + i, GetSourceButtonLabel(asset), LabSafetyTextRole.Secondary, new Vector2(0f, 1f), new Vector2(1f, 1f), DeepBlue, Color.white, true);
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

        ShowPreviewTexture(texture);
        UsePreviewCaptionLayout();
        previewText.text = LocalizationManager.IsChinese
            ? $"{asset.DisplayTitle} · 第 {currentPageIndex + 1}/{asset.pageImageResources.Count} 页 · 点击放大"
            : $"{asset.DisplayTitle} · Page {currentPageIndex + 1}/{asset.pageImageResources.Count} · Tap to enlarge";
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

        ShowPreviewTexture(texture);
        UsePreviewCaptionLayout();
        previewText.text = LocalizationManager.IsChinese
            ? $"{asset.DisplayTitle} · 点击放大"
            : $"{asset.DisplayTitle} · Tap to enlarge";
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

        HidePreviewTexture();
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = videoUrl;
        UsePreviewMessageLayout();
        previewText.text = LocalizationManager.IsChinese
            ? $"{asset.DisplayTitle}\n\n点击下方按钮全屏播放"
            : $"{asset.DisplayTitle}\n\nTap below to play full screen";
        SetButtonText(playPauseButton, LocalizationManager.IsChinese ? "全屏播放" : "Play Full Screen");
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

        if (fullscreenVideoRoot == null || !fullscreenVideoRoot.activeSelf)
        {
            OpenFullscreenVideo();
            return;
        }

        if (videoPlayer.isPlaying)
        {
            videoPlayer.Pause();
            SetButtonText(fullscreenPlayPauseButton, LocalizationManager.IsChinese ? "继续" : "Resume");
        }
        else
        {
            if (videoPlayer.length > 0.01d && videoPlayer.time >= videoPlayer.length - 0.1d)
            {
                videoPlayer.time = 0d;
            }
            videoPlayer.Play();
            SetButtonText(fullscreenPlayPauseButton, LocalizationManager.IsChinese ? "暂停" : "Pause");
        }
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

        if (videoAudioSource != null)
        {
            videoAudioSource.Stop();
        }

        if (fullscreenVideoRoot != null)
        {
            fullscreenVideoRoot.SetActive(false);
        }

        if (fullscreenVideoImage != null)
        {
            fullscreenVideoImage.texture = null;
        }

        if (playPauseButton != null)
        {
            SetButtonText(playPauseButton, LocalizationManager.IsChinese ? "全屏播放" : "Play Full Screen");
        }

        fullscreenVideoProgress?.SetValueWithoutNotify(0f);
        if (fullscreenVideoTime != null)
        {
            fullscreenVideoTime.text = "00:00 / 00:00";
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
        HidePreviewTexture();
        UsePreviewMessageLayout();
        previewText.text = message;
    }

    private void BuildFullscreenDocument(Transform canvasTransform)
    {
        fullscreenDocumentRoot = CreatePanel(canvasTransform, "SourceFullscreenDocument", Vector2.zero, Vector2.one, new Color(0.01f, 0.02f, 0.04f, 0.98f));
        fullscreenDocumentRoot.transform.SetAsLastSibling();

        GameObject viewport = CreatePanel(fullscreenDocumentRoot.transform, "FullscreenDocumentViewport", new Vector2(0.03f, 0.13f), new Vector2(0.97f, 0.89f), Color.black);
        viewport.AddComponent<RectMask2D>();
        fullscreenDocumentImage = CreateRawImage(viewport.transform, "FullscreenDocumentImage", Vector2.zero, Vector2.one);
        fullscreenDocumentAspectFitter = fullscreenDocumentImage.gameObject.AddComponent<AspectRatioFitter>();
        fullscreenDocumentAspectFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fullscreenDocumentZoom = viewport.AddComponent<ZoomableDocumentView>();
        fullscreenDocumentZoom.Initialize(fullscreenDocumentImage.rectTransform, viewport.GetComponent<RectTransform>());

        fullscreenDocumentTitle = LabSafetyUIFactory.Text(fullscreenDocumentRoot.transform, "FullscreenDocumentTitle", LabSafetyTextRole.Secondary, new Vector2(0.23f, 0.91f), new Vector2(0.96f, 0.98f), TextAlignmentOptions.Center, Color.white, true);
        Button close = LabSafetyUIFactory.Button(fullscreenDocumentRoot.transform, "CloseFullscreenDocument", LocalizationManager.IsChinese ? "关闭" : "Close", LabSafetyTextRole.Button, new Vector2(0.03f, 0.91f), new Vector2(0.21f, 0.98f), new Color(1f, 1f, 1f, 0.18f), Color.white, true);
        close.onClick.AddListener(CloseFullscreenDocument);

        Button zoomOut = LabSafetyUIFactory.Button(fullscreenDocumentRoot.transform, "DocumentZoomOut", "−", LabSafetyTextRole.Button, new Vector2(0.22f, 0.035f), new Vector2(0.38f, 0.105f), new Color(1f, 1f, 1f, 0.18f), Color.white, true);
        zoomOut.onClick.AddListener(() => fullscreenDocumentZoom.ZoomBy(-0.5f));
        Button reset = LabSafetyUIFactory.Button(fullscreenDocumentRoot.transform, "DocumentZoomReset", LocalizationManager.IsChinese ? "适合屏幕" : "Fit", LabSafetyTextRole.Button, new Vector2(0.40f, 0.035f), new Vector2(0.60f, 0.105f), TechBlue, Color.white, true);
        reset.onClick.AddListener(fullscreenDocumentZoom.ResetView);
        Button zoomIn = LabSafetyUIFactory.Button(fullscreenDocumentRoot.transform, "DocumentZoomIn", "+", LabSafetyTextRole.Button, new Vector2(0.62f, 0.035f), new Vector2(0.78f, 0.105f), new Color(1f, 1f, 1f, 0.18f), Color.white, true);
        zoomIn.onClick.AddListener(() => fullscreenDocumentZoom.ZoomBy(0.5f));
        fullscreenDocumentRoot.SetActive(false);
    }

    private void OpenFullscreenDocument()
    {
        if (currentPreviewTexture == null || fullscreenDocumentRoot == null)
        {
            return;
        }

        fullscreenDocumentImage.texture = currentPreviewTexture;
        fullscreenDocumentAspectFitter.aspectRatio = currentPreviewTexture.height > 0
            ? currentPreviewTexture.width / (float)currentPreviewTexture.height
            : 1f;
        fullscreenDocumentTitle.text = currentAsset != null ? currentAsset.DisplayTitle : string.Empty;
        fullscreenDocumentRoot.SetActive(true);
        fullscreenDocumentRoot.transform.SetAsLastSibling();
        Canvas.ForceUpdateCanvases();
        fullscreenDocumentZoom.ResetView();
    }

    private void CloseFullscreenDocument()
    {
        if (fullscreenDocumentRoot != null)
        {
            fullscreenDocumentRoot.SetActive(false);
        }
    }

    private void BuildFullscreenVideo(Transform canvasTransform)
    {
        fullscreenVideoRoot = CreatePanel(canvasTransform, "SourceFullscreenVideo", Vector2.zero, Vector2.one, new Color(0.01f, 0.02f, 0.04f, 0.98f));
        fullscreenVideoRoot.transform.SetAsLastSibling();

        GameObject viewport = CreatePanel(fullscreenVideoRoot.transform, "FullscreenVideoViewport", new Vector2(0.03f, 0.16f), new Vector2(0.97f, 0.89f), Color.black);
        viewport.AddComponent<RectMask2D>();
        fullscreenVideoImage = CreateRawImage(viewport.transform, "FullscreenVideoImage", Vector2.zero, Vector2.one);
        fullscreenVideoAspectFitter = fullscreenVideoImage.gameObject.AddComponent<AspectRatioFitter>();
        fullscreenVideoAspectFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fullscreenVideoAspectFitter.aspectRatio = 16f / 9f;

        fullscreenVideoStatus = LabSafetyUIFactory.Text(fullscreenVideoRoot.transform, "FullscreenVideoStatus", LabSafetyTextRole.Secondary, new Vector2(0.23f, 0.91f), new Vector2(0.96f, 0.98f), TextAlignmentOptions.Center, Color.white, true);
        Button close = LabSafetyUIFactory.Button(fullscreenVideoRoot.transform, "CloseFullscreenVideo", LocalizationManager.IsChinese ? "关闭" : "Close", LabSafetyTextRole.Button, new Vector2(0.03f, 0.91f), new Vector2(0.21f, 0.98f), new Color(1f, 1f, 1f, 0.18f), Color.white, true);
        close.onClick.AddListener(CloseFullscreenVideo);
        fullscreenPlayPauseButton = LabSafetyUIFactory.Button(fullscreenVideoRoot.transform, "FullscreenVideoPlayPause", LocalizationManager.IsChinese ? "暂停" : "Pause", LabSafetyTextRole.Button, new Vector2(0.03f, 0.035f), new Vector2(0.23f, 0.115f), TechBlue, Color.white, true);
        fullscreenPlayPauseButton.onClick.AddListener(ToggleVideoPlayback);
        fullscreenVideoProgress = CreateProgressSlider(fullscreenVideoRoot.transform, new Vector2(0.27f, 0.055f), new Vector2(0.76f, 0.095f));
        fullscreenVideoProgress.onValueChanged.AddListener(SeekVideo);
        fullscreenVideoTime = LabSafetyUIFactory.Text(fullscreenVideoRoot.transform, "FullscreenVideoTime", LabSafetyTextRole.Compact, new Vector2(0.78f, 0.035f), new Vector2(0.97f, 0.115f), TextAlignmentOptions.Center, Color.white, true);
        fullscreenVideoTime.text = "00:00 / 00:00";
        fullscreenVideoRoot.SetActive(false);
    }

    private void OpenFullscreenVideo()
    {
        string videoUrl = GetVideoUrl(currentAsset);
        if (string.IsNullOrWhiteSpace(videoUrl))
        {
            ShowMessage(LocalizationManager.IsChinese ? "视频文件路径不可用。" : "Video file path is unavailable.");
            return;
        }

        fullscreenVideoRoot.SetActive(true);
        fullscreenVideoRoot.transform.SetAsLastSibling();
        fullscreenVideoStatus.text = LocalizationManager.IsChinese ? "正在加载视频…" : "Loading video...";
        fullscreenVideoImage.texture = null;
        fullscreenVideoProgress.SetValueWithoutNotify(0f);
        fullscreenVideoTime.text = "00:00 / 00:00";
        SetButtonText(fullscreenPlayPauseButton, LocalizationManager.IsChinese ? "暂停" : "Pause");
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = videoUrl;
        videoPlayer.controlledAudioTrackCount = 1;
        videoPlayer.EnableAudioTrack(0, true);
        videoPlayer.SetTargetAudioSource(0, videoAudioSource);
        videoAudioSource.mute = false;
        videoAudioSource.volume = 1f;
        videoPlayer.Prepare();
    }

    private void CloseFullscreenVideo()
    {
        if (videoPlayer != null)
        {
            videoPlayer.Stop();
        }

        if (fullscreenVideoRoot != null)
        {
            fullscreenVideoRoot.SetActive(false);
        }
    }

    private void HandleVideoPrepared(VideoPlayer player)
    {
        Texture texture = player.texture;
        if (texture == null)
        {
            HandleVideoError(player, LocalizationManager.IsChinese ? "视频纹理不可用。" : "Video texture is unavailable.");
            return;
        }

        fullscreenVideoImage.texture = texture;
        float width = player.width > 0 ? (float)player.width : texture.width;
        float height = player.height > 0 ? (float)player.height : texture.height;
        fullscreenVideoAspectFitter.aspectRatio = height > 0f ? width / height : 16f / 9f;
        fullscreenVideoStatus.text = currentAsset != null ? currentAsset.DisplayTitle : string.Empty;
        if (player.audioTrackCount > 0)
        {
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, videoAudioSource);
        }
        player.Play();
    }

    private void HandleVideoFinished(VideoPlayer player)
    {
        fullscreenVideoProgress?.SetValueWithoutNotify(1f);
        SetButtonText(fullscreenPlayPauseButton, LocalizationManager.IsChinese ? "重新播放" : "Replay");
    }

    private void HandleVideoError(VideoPlayer player, string message)
    {
        if (fullscreenVideoStatus != null)
        {
            fullscreenVideoStatus.text = LocalizationManager.IsChinese ? $"视频无法播放：{message}" : $"Unable to play video: {message}";
        }
    }

    private void ShowPreviewTexture(Texture texture)
    {
        currentPreviewTexture = texture;
        previewImage.enabled = true;
        previewImage.texture = texture;
        previewImage.color = Color.white;
        previewAspectFitter.enabled = true;
        previewAspectFitter.aspectRatio = texture != null && texture.height > 0 ? texture.width / (float)texture.height : 1f;
        previewOpenButton.interactable = texture != null;
    }

    private void HidePreviewTexture()
    {
        currentPreviewTexture = null;
        previewImage.texture = null;
        previewImage.enabled = false;
        previewAspectFitter.enabled = false;
        previewOpenButton.interactable = false;
    }

    private void SeekVideo(float normalizedTime)
    {
        if (videoPlayer == null || !videoPlayer.isPrepared || videoPlayer.length <= 0.01d)
        {
            return;
        }

        videoPlayer.time = Mathf.Clamp01(normalizedTime) * videoPlayer.length;
    }

    private static string FormatTime(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0d)
        {
            seconds = 0d;
        }

        int totalSeconds = Mathf.FloorToInt((float)seconds);
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    private void UsePreviewCaptionLayout()
    {
        previewText.rectTransform.anchorMin = new Vector2(0.05f, 0.08f);
        previewText.rectTransform.anchorMax = new Vector2(0.95f, 0.16f);
        previewText.alignment = TextAlignmentOptions.Center;
    }

    private void UsePreviewMessageLayout()
    {
        previewText.rectTransform.anchorMin = new Vector2(0.08f, 0.24f);
        previewText.rectTransform.anchorMax = new Vector2(0.92f, 0.78f);
        previewText.alignment = TextAlignmentOptions.Center;
    }

    private static void SetButtonText(Button button, string text)
    {
        TMP_Text label = button != null ? button.GetComponentInChildren<TMP_Text>() : null;
        if (label != null)
        {
            label.text = text;
        }
    }

    private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        return LabSafetyUIFactory.Panel(parent, name, anchorMin, anchorMax, color);
    }

    private static Button CreateButton(Transform parent, string name, string label, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color backgroundColor, Color textColor)
    {
        return LabSafetyUIFactory.Button(parent, name, label, fontSize, anchorMin, anchorMax, backgroundColor, textColor);
    }

    private static TMP_Text CreateText(Transform parent, string name, int fontSize, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions alignment, Color color)
    {
        return LabSafetyUIFactory.Text(parent, name, fontSize, anchorMin, anchorMax, alignment, color);
    }

    private static void AddSoftShadow(GameObject target)
    {
        LabSafetyUIFactory.AddSoftShadow(target, new Vector2(0f, -7f), 0.12f);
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

    private static Slider CreateProgressSlider(Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject sliderObject = new GameObject("FullscreenVideoProgress", typeof(RectTransform));
        sliderObject.transform.SetParent(parent, false);
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = anchorMin;
        sliderRect.anchorMax = anchorMax;
        sliderRect.offsetMin = Vector2.zero;
        sliderRect.offsetMax = Vector2.zero;

        Image background = LabSafetyUIFactory.Panel(sliderObject.transform, "Background", Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.28f)).GetComponent<Image>();
        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObject.transform, false);
        RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0f);
        fillAreaRect.anchorMax = new Vector2(1f, 1f);
        fillAreaRect.offsetMin = new Vector2(10f, 4f);
        fillAreaRect.offsetMax = new Vector2(-10f, -4f);
        Image fill = LabSafetyUIFactory.Panel(fillArea.transform, "Fill", Vector2.zero, Vector2.one, TechBlue).GetComponent<Image>();

        GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderObject.transform, false);
        RectTransform handleAreaRect = handleArea.GetComponent<RectTransform>();
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.offsetMin = new Vector2(10f, -8f);
        handleAreaRect.offsetMax = new Vector2(-10f, 8f);
        Image handle = LabSafetyUIFactory.Panel(handleArea.transform, "Handle", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Color.white).GetComponent<Image>();
        RectTransform handleRect = handle.rectTransform;
        handleRect.sizeDelta = new Vector2(34f, 34f);

        Slider slider = sliderObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handleRect;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0f;
        background.raycastTarget = true;
        return slider;
    }

}

public sealed class ZoomableDocumentView : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
{
    private const float MinZoom = 1f;
    private const float MaxZoom = 4f;
    private RectTransform content;
    private RectTransform viewport;
    private Canvas canvas;
    private float zoom = MinZoom;
    private float previousPinchDistance;

    public void Initialize(RectTransform targetContent, RectTransform targetViewport)
    {
        content = targetContent;
        viewport = targetViewport;
        canvas = GetComponentInParent<Canvas>();
    }

    public void ResetView()
    {
        zoom = MinZoom;
        if (content == null)
        {
            return;
        }

        content.localScale = Vector3.one;
        content.anchoredPosition = Vector2.zero;
        previousPinchDistance = 0f;
    }

    public void ZoomBy(float delta)
    {
        SetZoom(zoom + delta);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (content == null || zoom <= MinZoom)
        {
            return;
        }

        float scaleFactor = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        content.anchoredPosition += eventData.delta / scaleFactor;
        ClampPosition();
    }

    public void OnScroll(PointerEventData eventData)
    {
        SetZoom(zoom + eventData.scrollDelta.y * 0.2f);
    }

    private void Update()
    {
        if (Input.touchCount != 2 || content == null)
        {
            previousPinchDistance = 0f;
            return;
        }

        Touch first = Input.GetTouch(0);
        Touch second = Input.GetTouch(1);
        float distance = Vector2.Distance(first.position, second.position);
        if (previousPinchDistance > 0f)
        {
            SetZoom(zoom + (distance - previousPinchDistance) * 0.005f);
        }

        previousPinchDistance = distance;
    }

    private void SetZoom(float value)
    {
        zoom = Mathf.Clamp(value, MinZoom, MaxZoom);
        if (content == null)
        {
            return;
        }

        content.localScale = Vector3.one * zoom;
        ClampPosition();
    }

    private void ClampPosition()
    {
        if (content == null || viewport == null)
        {
            return;
        }

        Vector2 scaledSize = content.rect.size * zoom;
        Vector2 viewportSize = viewport.rect.size;
        float maxX = Mathf.Max(0f, (scaledSize.x - viewportSize.x) * 0.5f);
        float maxY = Mathf.Max(0f, (scaledSize.y - viewportSize.y) * 0.5f);
        Vector2 position = content.anchoredPosition;
        position.x = Mathf.Clamp(position.x, -maxX, maxX);
        position.y = Mathf.Clamp(position.y, -maxY, maxY);
        content.anchoredPosition = position;
    }
}
