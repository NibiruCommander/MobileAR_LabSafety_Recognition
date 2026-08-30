using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum AppLanguage
{
    English,
    Chinese
}

public class LocalizationManager : MonoBehaviour
{
    private const string PlayerPrefsKey = "LabSafety.Language";
    private static LocalizationManager instance;
    private static TMP_FontAsset cjkFallbackFont;
    private static TMP_FontAsset chineseTmpFont;
    private static TMP_FontAsset englishTmpFont;
    private static Font chineseUiFont;
    private static Font englishUiFont;

    public static event Action LanguageChanged;
    public AppLanguage currentLanguage = AppLanguage.English;

    public static bool IsChinese => EnsureInstance().currentLanguage == AppLanguage.Chinese;
    public static AppLanguage CurrentLanguage => EnsureInstance().currentLanguage;

    private static readonly Dictionary<string, LocalizedEntry> Entries = new Dictionary<string, LocalizedEntry>
    {
        { "app.title", E("AR+AI Lab Safety Training", "AR+AI 实验室安全培训") },
        { "app.subtitle", E("Recognize equipment, complete training, and unlock certification.", "识别设备、完成培训、生成安全认证") },
        { "common.home", E("Home", "主页") },
        { "common.close", E("Close", "关闭") },
        { "common.back", E("Back", "返回") },
        { "common.cancel", E("Cancel", "取消") },
        { "common.completed", E("Completed", "已完成") },
        { "common.location", E("Location", "位置") },
        { "common.description", E("Description", "说明") },
        { "common.usageGuide", E("Usage Guide", "使用指南") },
        { "common.category", E("Category", "类别") },
        { "home.currentLab", E("Current Laboratory", "当前实验室") },
        { "home.onlyLab", E("Only One Lab", "当前仅一个实验室") },
        { "home.user", E("User", "用户") },
        { "home.guestMode", E("Guest Mode", "游客模式") },
        { "home.arTraining", E("Enter AR Training", "进入 AR 培训") },
        { "home.emergency", E("Emergency AR Navigation", "应急 AR 导航") },
        { "home.aiTutor", E("AI Safety Q&A", "AI 安全问答") },
        { "home.tutorHint", E("Examples", "问题示例") },
        { "home.progress", E("Training Progress", "培训进度") },
        { "home.certificate", E("View Certificate", "查看证书") },
        { "home.enterARExperience", E("AR Experience", "AR 体验") },
        { "home.generalSafetyExam", E("General Exam", "通识考试") },
        { "training.title", E("Lab Training", "实验室培训") },
        { "training.riskLevel", E("Risk Level", "风险等级") },
        { "training.scanBack", E("Back to Scan", "返回扫描") },
        { "module.overview", E("Equipment Basics", "设备认知") },
        { "module.risk", E("Risk Recognition", "风险识别") },
        { "module.operation", E("Workflow", "操作流程") },
        { "module.safetyRules", E("Safety Rules", "安全规则") },
        { "module.precautions", E("Precautions", "注意事项") },
        { "module.emergency", E("Emergency Response", "应急处置") },
        { "module.materials", E("Materials", "资料说明") },
        { "module.sources", E("Source Library", "原始资料") },
        { "module.quiz", E("Quiz", "安全考核") },
        { "module.aiTutor", E("Ask AI", "AI 问答") },
        { "ai.mainRisk", E("What is the main risk?", "主要风险是什么？") },
        { "ai.emergency", E("Emergency?", "如何应急？") },
        { "ai.safeUse", E("Use safely?", "如何安全使用？") },
        { "ai.ask", E("Ask AI about this equipment.", "围绕当前设备向 AI 提问。") },
        { "ai.send", E("Send", "发送") },
        { "module.scroll", E("Scroll to the bottom to unlock completion.", "滑动到内容底部后可完成本项。") },
        { "module.scrollFirst", E("Scroll to Bottom First", "请先滑动到底部") },
        { "module.complete", E("Complete This Item", "完成本项") },
        { "quiz.start", E("I Understand - Start Quiz", "我已了解，开始答题") },
        { "quiz.submit", E("Submit", "提交") },
        { "quiz.next", E("Next Question", "下一题") },
        { "quiz.retry", E("Retry Quiz", "重新答题") },
        { "quiz.backModules", E("Back to Modules", "返回模块") },
        { "quiz.leave", E("Leave", "离开") },
        { "quiz.continue", E("Continue", "继续答题") },
        { "quiz.selectFirst", E("Please select an answer first.", "请先选择一个答案。") },
        { "quiz.noQuiz", E("No quiz available for this equipment yet.", "该设备暂未配置考核题目。") },
        { "navigation.title", E("Emergency Navigation", "应急导航") },
        { "navigation.escape", E("Escape", "逃生") },
        { "navigation.tool", E("Navigate to Emergency Facility", "导航至应急设施") },
        { "navigation.extinguisherRoute", E("Fire\nExtinguisher", "灭火器") },
        { "navigation.emergencyKitRoute", E("First Aid", "急救箱") },
        { "navigation.stopEscape", E("Stop Escape", "停止逃生") },
        { "navigation.stopExtinguisher", E("Stop\nExtinguisher", "停止灭火") },
        { "navigation.stopEmergencyKit", E("Stop First Aid", "停止急救") },
        { "navigation.ready", E("Select a destination", "请选择导航目标") },
        { "navigation.waitingLocalization", E("Waiting for BLE or map localization.", "等待蓝牙或地图定位。") },
        { "navigation.noRoute", E("No safe route available.", "当前无安全路线。") },
        { "navigation.routeUpdated", E("Safe route updated.", "安全路线已更新。") },
        { "navigation.routeGuidance", E("Route Guidance", "路线指引") },
        { "navigation.distance", E("Distance", "距离") },
        { "navigation.target", E("Target", "目标") },
        { "navigation.position", E("Position", "位置") },
        { "navigation.localization", E("Localization", "定位") },
        { "navigation.confidence", E("Confidence", "置信度") },
        { "navigation.arrived", E("Arrived", "已到达") },
        { "navigation.forward", E("Forward", "向前") },
        { "navigation.left", E("Turn Left", "左转") },
        { "navigation.right", E("Turn Right", "右转") },
        { "navigation.around", E("Turn Around", "掉头") },
        { "navigation.calibrate", E("Calibrate Direction", "校准朝向") },
        { "navigation.rotateHeading", E("Rotate 45°", "旋转45°") },
        { "navigation.pickOnMap", E("Pick on Map", "地图选点") },
        { "navigation.calibrationRequired", E("Please calibrate direction first.", "请先校准朝向。") },
        { "navigation.calibrated", E("Direction calibrated.", "朝向已校准。") },
        { "navigation.detectingGround", E("Move phone to detect floor.", "请移动手机以检测地面。") },
        { "navigation.groundReady", E("Ground route ready.", "地面路径已就绪。") },
        { "navigation.fallback", E("Visual guidance · Detecting floor", "视觉指引中 · 正在识别地面") },
        { "navigation.nextStep", E("Next step", "下一步") },
        { "navigation.nextWaypoint", E("Next waypoint", "下一节点") },
        { "navigation.mockLocation", E("Test Position", "测试定位") },
        { "navigation.noMockLocation", E("No manual position", "暂无手动位置") },
        { "map.title", E("Lab Map", "实验室地图") },
        { "map.expand", E("Open Map", "展开地图") },
        { "map.legend", E("Legend", "图例") },
        { "map.markHazard", E("Mark Hazard", "标注危险源") },
        { "map.setPosition", E("Set Position", "设置位置") },
        { "map.tapPosition", E("Tap the map to set the current position.", "请点击地图设置当前位置。") },
        { "map.positionAdjusted", E("Position adjusted to nearest walkable area.", "位置已调整到最近可通行区域。") },
        { "map.tapFacility", E("Tap an emergency marker or facility row to start a route.", "点击应急标记或设施列表即可开始导航。") },
        { "map.tapHazard", E("Tap the map to place one hazard.", "请点击地图放置一个危险源。") },
        { "map.hazardAdded", E("Hazard added", "已添加危险源") },
        { "map.clearHazards", E("Clear Hazards", "清除危险源") },
        { "map.hazardsCleared", E("Hazards cleared", "已清除危险源") },
        { "map.user", E("User", "用户") },
        { "map.exit", E("Exit", "出口") },
        { "map.extinguisher", E("Fire Extinguisher", "灭火器") },
        { "map.firstAid", E("First Aid Kit", "急救箱") },
        { "map.facilities", E("Facilities", "应急设施") },
        { "map.hazard", E("Hazard", "危险源") },
        { "map.beaconAnchor", E("Beacon Anchor", "蓝牙信标点") },
        { "map.currentTarget", E("Target", "目标") },
        { "map.activeHazards", E("Active Hazards", "当前危险源") },
        { "map.routeAvoidsHazards", E("route avoids marked zones", "路线已避开标注区域") },
        { "map.scale", E("Scale", "比例尺") },
        { "map.routeSummary", E("Route Summary", "路线摘要") },
        { "map.routeSteps", E("Route Steps", "路线步骤") },
        { "map.drawerFacilities", E("Facilities", "设施") },
        { "map.drawerLegend", E("Legend", "图例") },
        { "map.drawerTools", E("Tools", "工具") },
        { "map.noFacilities", E("No emergency facilities available.", "暂无应急设施。") },
        { "map.unreachable", E("Unavailable", "暂不可达") },
        { "map.startRoute", E("Start Route", "开始路线") },
        { "map.noActiveRoute", E("No active route. Select an emergency target to preview the path.", "暂无激活路线。请选择应急目标以预览路径。") },
        { "map.routeEscape", E("Escape route", "逃生路线") },
        { "map.routeFireExtinguisher", E("Fire extinguisher route", "灭火器路线") },
        { "map.routeFirstAid", E("First-aid route", "急救路线") },
        { "facility.verifiedMapPoint", E("Verified measured map point", "实测地图确认点位") },
        { "debug.location", E("Debug Location", "调试位置") },
        { "debug.nextNode", E("Next Node", "下一节点") },
        { "debug.heading", E("Rotate 45 degrees", "旋转 45 度") },
        { "localization.manual", E("Manual", "手动") },
        { "localization.waiting", E("Waiting for localization", "等待定位") },
        { "localization.manualMap", E("Manual Map Selection", "地图手动选择") },
        { "localization.beacon", E("Beacon", "蓝牙信标") },
        { "localization.beaconRssi", E("Beacon RSSI", "蓝牙信标 RSSI") },
        { "localization.strongestBeacon", E("Strongest", "最强信标") },
        { "localization.mapAnchors", E("Map Anchors", "地图信标点") },
        { "localization.activeAnchors", E("Active Anchors", "已加载信标点") },
        { "certificate.title", E("Training Completion Certificate", "培训完成证书") },
        { "certificate.completion", E("Completion: 100%", "完成度：100%") },
        { "certificate.placeholder", E("QR Code Placeholder\nNot scannable", "二维码占位图\n不可扫描") },
        { "certificate.qrGenerating", E("Generating QR code...", "正在生成二维码…") },
        { "certificate.qrError", E("QR code generation failed.", "二维码生成失败。") },
        { "certificate.qrScan", E("Scan to verify this certificate record.", "扫描二维码核验证书记录。") },
        { "certificate.qrLocal", E("Local verification record · Online verification is not connected.", "本地核验记录 · 尚未连接在线核验平台。") },
        { "certificate.locked", E("Complete required training to unlock.", "完成必修培训后解锁") }
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    public static LocalizationManager EnsureInstance()
    {
        if (instance != null)
        {
            return instance;
        }

        instance = FindObjectOfType<LocalizationManager>();
        if (instance == null)
        {
            GameObject managerObject = new GameObject("LocalizationManager");
            instance = managerObject.AddComponent<LocalizationManager>();
        }

        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        currentLanguage = (AppLanguage)PlayerPrefs.GetInt(PlayerPrefsKey, (int)AppLanguage.English);
        EnsureCjkFontFallback();
    }

    public void ToggleLanguage()
    {
        SetLanguage(currentLanguage == AppLanguage.English ? AppLanguage.Chinese : AppLanguage.English);
    }

    public void SetLanguage(AppLanguage language)
    {
        if (currentLanguage == language)
        {
            return;
        }

        currentLanguage = language;
        PlayerPrefs.SetInt(PlayerPrefsKey, (int)language);
        PlayerPrefs.Save();
        EnsureCjkFontFallback();
        LanguageChanged?.Invoke();
        ApplyCurrentFontToScene();
    }

    public static string T(string key)
    {
        if (!Entries.TryGetValue(key, out LocalizedEntry entry))
        {
            return key;
        }

        return IsChinese ? entry.chinese : entry.english;
    }

    public static string Choose(string english, string chinese)
    {
        if (IsChinese && !string.IsNullOrWhiteSpace(chinese))
        {
            return chinese;
        }

        return !string.IsNullOrWhiteSpace(english) ? english : chinese ?? string.Empty;
    }

    public static void ApplyCurrentFont(TMP_Text text)
    {
        if (text == null)
        {
            return;
        }

        TMP_FontAsset fontAsset = GetCurrentTmpFont();
        if (fontAsset != null)
        {
            text.font = fontAsset;
        }
    }

    public static void ApplyCurrentFont(Text text)
    {
        if (text == null)
        {
            return;
        }

        Font font = GetCurrentUiFont();
        if (font != null)
        {
            text.font = font;
        }
    }

    public static void ApplyCurrentFontToScene()
    {
        foreach (TMP_Text text in FindObjectsOfType<TMP_Text>(true))
        {
            ApplyCurrentFont(text);
        }

        foreach (Text text in FindObjectsOfType<Text>(true))
        {
            ApplyCurrentFont(text);
        }
    }

    private static TMP_FontAsset GetCurrentTmpFont()
    {
        EnsureInstance();
        return IsChinese ? GetChineseTmpFont() : GetEnglishTmpFont();
    }

    private static Font GetCurrentUiFont()
    {
        EnsureInstance();
        return IsChinese ? GetChineseUiFont() : GetEnglishUiFont();
    }

    private static TMP_FontAsset GetChineseTmpFont()
    {
        if (chineseTmpFont == null)
        {
            chineseTmpFont = CreateTmpFontAsset(GetChineseFontNames(), "LabSafety Songti TMP", true);
        }

        return chineseTmpFont;
    }

    private static TMP_FontAsset GetEnglishTmpFont()
    {
        if (englishTmpFont == null)
        {
            englishTmpFont = CreateTmpFontAsset(GetEnglishFontNames(), "LabSafety English TMP", false);
        }

        return englishTmpFont;
    }

    private static Font GetChineseUiFont()
    {
        if (chineseUiFont == null)
        {
            chineseUiFont = LoadBundledSongtiFont();
            if (chineseUiFont == null)
            {
                chineseUiFont = LoadSongtiFontFromFile();
            }

            if (chineseUiFont == null)
            {
                chineseUiFont = Font.CreateDynamicFontFromOSFont(GetChineseFontNames(), 32);
            }
        }

        return chineseUiFont;
    }

    private static Font GetEnglishUiFont()
    {
        if (englishUiFont == null)
        {
            englishUiFont = Font.CreateDynamicFontFromOSFont(GetEnglishFontNames(), 32);
        }

        return englishUiFont;
    }

    private static TMP_FontAsset CreateTmpFontAsset(string[] fontNames, string assetName, bool useSongti)
    {
        Font font = useSongti ? LoadBundledSongtiFont() : null;
        if (font == null && useSongti)
        {
            font = LoadSongtiFontFromFile();
        }

        if (font == null)
        {
            font = Font.CreateDynamicFontFromOSFont(fontNames, 64);
        }

        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        if (font == null)
        {
            return TMP_Settings.defaultFontAsset;
        }

        try
        {
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(font);
            if (fontAsset == null)
            {
                return TMP_Settings.defaultFontAsset;
            }

            fontAsset.name = assetName;
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            return fontAsset;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"LabSafety font fallback: failed to create TMP font asset for {assetName}. {exception.Message}");
            return TMP_Settings.defaultFontAsset;
        }
    }

    private static string[] GetChineseFontNames()
    {
        return new[] { "Songti SC", "STSong", "SimSun", "NSimSun", "Songti TC" };
    }

    private static string[] GetEnglishFontNames()
    {
        return new[] { "Arial", "Times New Roman", "Times" };
    }

    private static void EnsureCjkFontFallback()
    {
        if (cjkFallbackFont != null)
        {
            return;
        }

        cjkFallbackFont = CreateTmpFontAsset(GetChineseFontNames(), "LabSafety Songti Fallback", true);
        if (TMP_Settings.fallbackFontAssets != null && !TMP_Settings.fallbackFontAssets.Contains(cjkFallbackFont))
        {
            TMP_Settings.fallbackFontAssets.Add(cjkFallbackFont);
        }
    }

    private static Font LoadSongtiFontFromFile()
    {
        string[] paths =
        {
            "/System/Library/Fonts/Supplemental/Songti.ttc",
            "/System/Library/Fonts/STSong.ttf",
            "C:/Windows/Fonts/simsun.ttc",
            "C:/Windows/Fonts/nsimsun.ttf"
        };

        foreach (string path in paths)
        {
            if (!File.Exists(path))
            {
                continue;
            }

            Font font = new Font(path);
            if (font != null)
            {
                return font;
            }
        }

        return null;
    }

    private static Font LoadBundledSongtiFont()
    {
        return Resources.Load<Font>("Fonts/NotoSerifCJKsc-Regular");
    }

    private static LocalizedEntry E(string english, string chinese)
    {
        return new LocalizedEntry { english = english, chinese = chinese };
    }

    private struct LocalizedEntry
    {
        public string english;
        public string chinese;
    }
}
