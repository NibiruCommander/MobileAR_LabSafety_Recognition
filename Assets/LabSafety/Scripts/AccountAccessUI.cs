using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class AccountAccessUI : MonoBehaviour
{
    private static AccountAccessUI instance;

    private Canvas canvas;
    private GameObject overlay;
    private GameObject card;
    private GameObject activeScreen;
    private GameObject brandHero;
    private TMP_Text titleText;
    private TMP_Text messageText;
    private TMP_Text statusText;
    private TMP_InputField emailInput;
    private TMP_InputField passwordInput;
    private TMP_InputField displayNameInput;
    private TMP_InputField schoolIdInput;
    private TMP_InputField confirmPasswordInput;
    private TMP_InputField currentPasswordInput;
    private TMP_InputField newPasswordInput;
    private TMP_InputField confirmNewPasswordInput;
    private string registrationAccountType = "student";
    private Button accountTypeButton;
    private Rect lastSafeArea;
    private RectTransform brandHeroContainer;

    public static AccountAccessUI EnsureInstance()
    {
        if (instance != null)
        {
            return instance;
        }

        instance = FindObjectOfType<AccountAccessUI>();
        if (instance != null)
        {
            return instance;
        }

        GameObject root = new GameObject("AccountAccessUI");
        instance = root.AddComponent<AccountAccessUI>();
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
        EnsureEventSystem();
        Build();
    }

    private void Update()
    {
        ApplySafeArea();
    }

    public void ShowStartupIfNeeded()
    {
        AppSessionManager session = AppSessionManager.EnsureInstance();
        if (session.IsAuthenticated)
        {
            Close();
            return;
        }

        if (!session.GuestModeChosen)
        {
            ShowWelcome();
        }
    }

    public void ShowAccount()
    {
        if (AppSessionManager.EnsureInstance().IsAuthenticated)
        {
            ShowAccountMenu();
        }
        else
        {
            ShowWelcome();
        }
    }

    public void ShowWelcomeScreen()
    {
        ShowWelcome();
    }

    public void ShowLoginScreen()
    {
        ShowLogin();
    }

    public void ShowRegisterScreen()
    {
        ShowRegister();
    }

    public void ShowAuthenticationRequired(string reason)
    {
        ShowBase(Localize("请先登录", "Login required"), string.IsNullOrWhiteSpace(reason)
            ? Localize("游客可以浏览和使用 AI；保存进度、考试、准入打卡和证书需要登录。", "Guests can browse and use AI. Saving progress, exams, admission check-ins, and certificates require an account.")
            : reason);
        Button login = CreateAction(activeScreen.transform, "RequiredLogin", Localize("登录", "Log in"), 0.47f, 0.54f, LabSafetyUIFactory.TechBlue, Color.white);
        login.onClick.AddListener(ShowLogin);
        Button cancel = CreateSecondaryAction(activeScreen.transform, "RequiredCancel", Localize("继续以游客使用", "Continue as guest"), 0.37f, 0.44f);
        cancel.onClick.AddListener(Close);
    }

    private void ShowWelcome()
    {
        ShowBase(Localize("选择进入方式", "Choose how to continue"), Localize(
            "登录后可保存培训进度并完成安全准入；游客可浏览培训内容。",
            "Log in to save training progress and complete safety admission. Guests can browse training content."));
        Button login = CreateAction(activeScreen.transform, "WelcomeLogin", Localize("登录", "Log in"), 0.49f, 0.56f, LabSafetyUIFactory.TechBlue, Color.white);
        login.onClick.AddListener(ShowLogin);
        Button register = CreateSecondaryAction(activeScreen.transform, "WelcomeRegister", Localize("注册账号", "Create account"), 0.39f, 0.46f);
        register.onClick.AddListener(ShowRegister);
        Button guest = CreateAction(activeScreen.transform, "WelcomeGuest", Localize("游客进入", "Continue as guest"), 0.29f, 0.36f, LabSafetyUIFactory.PaleBlue, LabSafetyUIFactory.Navy);
        guest.onClick.AddListener(() =>
        {
            AppSessionManager.EnsureInstance().EnterGuestMode();
            Close();
        });
        CreateLanguageButton();
    }

    private void ShowLogin()
    {
        ShowBase(Localize("账号登录", "Account login"), Localize("首次登录和切换账号需要联网。", "First login and account switching require a network connection."));
        CreateHeaderBack(ShowWelcome);
        emailInput = CreateInput(activeScreen.transform, "LoginEmail", Localize("邮箱", "Email"), 0.49f, 0.555f, TMP_InputField.ContentType.EmailAddress);
        passwordInput = CreateInput(activeScreen.transform, "LoginPassword", Localize("密码", "Password"), 0.40f, 0.465f, TMP_InputField.ContentType.Password);
        Button submit = CreateAction(activeScreen.transform, "LoginSubmit", Localize("登录", "Log in"), 0.29f, 0.36f, LabSafetyUIFactory.TechBlue, Color.white);
        submit.onClick.AddListener(() => SubmitLogin(submit));
        statusText.text = Localize("忘记密码请联系管理员生成一次性临时密码。", "Ask an administrator for a one-time temporary password if you forgot yours.");
        statusText.rectTransform.anchorMin = new Vector2(0.08f, 0.19f);
        statusText.rectTransform.anchorMax = new Vector2(0.92f, 0.27f);
    }

    private void ShowRegister()
    {
        ShowBase(Localize("注册账号", "Create account"), Localize("身份信息用于培训记录；学校统一身份认证将在正式接入后启用。", "Identity details are used for training records. School identity verification will be enabled after formal integration."));
        CreateHeaderBack(ShowWelcome);
        displayNameInput = CreateInput(activeScreen.transform, "RegisterName", Localize("姓名", "Display name"), 0.545f, 0.60f, TMP_InputField.ContentType.Standard);
        emailInput = CreateInput(activeScreen.transform, "RegisterEmail", Localize("邮箱", "Email"), 0.475f, 0.53f, TMP_InputField.ContentType.EmailAddress);
        schoolIdInput = CreateInput(activeScreen.transform, "RegisterSchoolId", Localize("学号 / 工号", "Student / staff ID"), 0.405f, 0.46f, TMP_InputField.ContentType.Standard);
        accountTypeButton = CreateSecondaryAction(activeScreen.transform, "RegisterType", AccountTypeLabel(), 0.335f, 0.39f);
        accountTypeButton.onClick.AddListener(() =>
        {
            registrationAccountType = registrationAccountType == "student" ? "staff" : "student";
            accountTypeButton.GetComponentInChildren<TMP_Text>().text = AccountTypeLabel();
        });
        passwordInput = CreateInput(activeScreen.transform, "RegisterPassword", Localize("密码（至少 12 位）", "Password (12+ characters)"), 0.265f, 0.32f, TMP_InputField.ContentType.Password);
        confirmPasswordInput = CreateInput(activeScreen.transform, "RegisterPasswordConfirm", Localize("确认密码", "Confirm password"), 0.195f, 0.25f, TMP_InputField.ContentType.Password);
        Button submit = CreateAction(activeScreen.transform, "RegisterSubmit", Localize("创建账号", "Create account"), 0.10f, 0.165f, LabSafetyUIFactory.TechBlue, Color.white);
        submit.onClick.AddListener(() => SubmitRegistration(submit));
    }

    private void ShowAccountMenu()
    {
        AppSessionManager session = AppSessionManager.EnsureInstance();
        UserProfile user = session.CurrentUser;
        ShowBase(Localize("账号", "Account"), user == null ? string.Empty : $"{user.displayName}\n{user.email}\n{user.schoolPersonId}\n{SyncLabel(session)}");
        messageText.rectTransform.anchorMin = new Vector2(0.08f, 0.53f);
        messageText.rectTransform.anchorMax = new Vector2(0.92f, 0.66f);
        CreateHeaderClose(Close);
        Button sync = CreateAction(activeScreen.transform, "AccountSync", Localize("立即同步", "Sync now"), 0.43f, 0.49f, LabSafetyUIFactory.TechBlue, Color.white);
        sync.onClick.AddListener(() => session.SynchronizeNow());
        Button password = CreateSecondaryAction(activeScreen.transform, "AccountPassword", Localize("修改密码", "Change password"), 0.35f, 0.41f);
        password.onClick.AddListener(ShowChangePassword);
        Button switching = CreateSecondaryAction(activeScreen.transform, "AccountSwitch", Localize("切换账号", "Switch account"), 0.27f, 0.33f);
        switching.onClick.AddListener(() =>
        {
            session.Logout(true);
            ShowLogin();
        });
        Button logout = CreateAction(activeScreen.transform, "AccountLogout", Localize("退出登录", "Log out"), 0.19f, 0.25f, LabSafetyUIFactory.Red, Color.white);
        logout.onClick.AddListener(() =>
        {
            session.Logout(false);
            ShowWelcome();
        });
    }

    private void ShowChangePassword()
    {
        ShowBase(Localize("修改密码", "Change password"), Localize("临时密码登录后必须在这里设置新密码。", "A temporary password must be replaced after login."));
        CreateHeaderBack(ShowAccountMenu);
        currentPasswordInput = CreateInput(activeScreen.transform, "CurrentPassword", Localize("当前密码 / 临时密码", "Current / temporary password"), 0.49f, 0.555f, TMP_InputField.ContentType.Password);
        newPasswordInput = CreateInput(activeScreen.transform, "NewPassword", Localize("新密码（至少 12 位）", "New password (12+ characters)"), 0.40f, 0.465f, TMP_InputField.ContentType.Password);
        confirmNewPasswordInput = CreateInput(activeScreen.transform, "NewPasswordConfirm", Localize("确认新密码", "Confirm new password"), 0.31f, 0.375f, TMP_InputField.ContentType.Password);
        Button submit = CreateAction(activeScreen.transform, "ChangePasswordSubmit", Localize("保存新密码", "Save new password"), 0.21f, 0.28f, LabSafetyUIFactory.TechBlue, Color.white);
        submit.onClick.AddListener(() => SubmitPasswordChange(submit));
    }

    private void ShowLegacyImport()
    {
        ShowBase(Localize("导入现有进度？", "Import existing progress?"), Localize(
            "此设备上检测到账号功能启用前保存的进度。只可选择一次是否将它绑定到当前账号。",
            "This device contains progress saved before accounts were enabled. You can choose once whether to attach it to this account."));
        Button import = CreateAction(activeScreen.transform, "LegacyImport", Localize("导入当前账号", "Import to this account"), 0.45f, 0.52f, LabSafetyUIFactory.TechBlue, Color.white);
        import.onClick.AddListener(() =>
        {
            AppSessionManager.EnsureInstance().ImportLegacyProgress();
            Close();
        });
        Button decline = CreateSecondaryAction(activeScreen.transform, "LegacyDecline", Localize("不导入", "Do not import"), 0.35f, 0.42f);
        decline.onClick.AddListener(() =>
        {
            AppSessionManager.EnsureInstance().DeclineLegacyProgress();
            Close();
        });
    }

    private void SubmitLogin(Button submit)
    {
        if (string.IsNullOrWhiteSpace(emailInput?.text) || string.IsNullOrWhiteSpace(passwordInput?.text))
        {
            SetStatus(Localize("请输入邮箱和密码。", "Enter your email and password."), true);
            return;
        }
        SetBusy(submit, true);
        AppSessionManager.EnsureInstance().Login(emailInput.text, passwordInput.text, error =>
        {
            SetBusy(submit, false);
            if (!string.IsNullOrWhiteSpace(error))
            {
                SetStatus(error, true);
                return;
            }
            AfterAuthentication();
        });
    }

    private void SubmitRegistration(Button submit)
    {
        if (string.IsNullOrWhiteSpace(displayNameInput?.text) || string.IsNullOrWhiteSpace(emailInput?.text) || string.IsNullOrWhiteSpace(schoolIdInput?.text))
        {
            SetStatus(Localize("请填写姓名、邮箱和学号/工号。", "Enter your name, email, and student/staff ID."), true);
            return;
        }
        if ((passwordInput?.text ?? string.Empty).Length < 12)
        {
            SetStatus(Localize("密码至少需要 12 位。", "Password must contain at least 12 characters."), true);
            return;
        }
        if (passwordInput.text != confirmPasswordInput?.text)
        {
            SetStatus(Localize("两次密码不一致。", "Passwords do not match."), true);
            return;
        }

        SetBusy(submit, true);
        RegisterAccountRequest request = new RegisterAccountRequest
        {
            displayName = displayNameInput.text.Trim(),
            email = emailInput.text.Trim(),
            schoolPersonId = schoolIdInput.text.Trim(),
            accountType = registrationAccountType,
            password = passwordInput.text
        };
        AppSessionManager.EnsureInstance().Register(request, error =>
        {
            SetBusy(submit, false);
            if (!string.IsNullOrWhiteSpace(error))
            {
                SetStatus(error, true);
                return;
            }
            AfterAuthentication();
        });
    }

    private void SubmitPasswordChange(Button submit)
    {
        string newPassword = newPasswordInput?.text ?? string.Empty;
        if (newPassword.Length < 12 || newPassword != confirmNewPasswordInput?.text)
        {
            SetStatus(Localize("新密码至少 12 位，且两次输入必须一致。", "New passwords must match and contain at least 12 characters."), true);
            return;
        }
        SetBusy(submit, true);
        AppSessionManager.EnsureInstance().ChangePassword(currentPasswordInput?.text, newPassword, error =>
        {
            SetBusy(submit, false);
            if (!string.IsNullOrWhiteSpace(error))
            {
                SetStatus(error, true);
                return;
            }
            ShowAccountMenu();
        });
    }

    private void AfterAuthentication()
    {
        AppSessionManager session = AppSessionManager.EnsureInstance();
        if (session.CurrentUser != null && session.CurrentUser.mustChangePassword)
        {
            ShowChangePassword();
        }
        else if (session.HasLegacyProgress)
        {
            ShowLegacyImport();
        }
        else
        {
            Close();
        }
    }

    private void ShowBase(string title, string message)
    {
        EnsureBuilt();
        if (activeScreen != null) Destroy(activeScreen);
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();
        ApplySafeArea(true);
        activeScreen = new GameObject("AccountScreen", typeof(RectTransform));
        activeScreen.transform.SetParent(card.transform, false);
        RectTransform rect = activeScreen.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        brandHero = CreateBrandHero(activeScreen.transform);
        titleText = LabSafetyUIFactory.Text(activeScreen.transform, "AccountTitle", LabSafetyTextRole.PageTitle, new Vector2(0.08f, 0.685f), new Vector2(0.92f, 0.75f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark, true);
        titleText.text = title;
        messageText = LabSafetyUIFactory.Text(activeScreen.transform, "AccountMessage", LabSafetyTextRole.ReadingBody, new Vector2(0.08f, 0.61f), new Vector2(0.92f, 0.675f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted, true);
        messageText.text = message;
        statusText = LabSafetyUIFactory.Text(activeScreen.transform, "AccountStatus", LabSafetyTextRole.Secondary, new Vector2(0.08f, 0.02f), new Vector2(0.92f, 0.085f), TextAlignmentOptions.Center, LabSafetyUIFactory.TextMuted, true);
        statusText.text = string.Empty;
    }

    private GameObject CreateBrandHero(Transform parent)
    {
        GameObject hero = LabSafetyUIFactory.PanelWithAlignedShadow(
            parent,
            "AccountBrandHero",
            new Vector2(0.06f, 0.76f),
            new Vector2(0.94f, 0.94f),
            LabSafetyUIFactory.Navy,
            new Vector2(0f, -4f),
            0.10f,
            out brandHeroContainer);
        AlignBrandHeroWithDashboard();
        Mask mask = hero.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        Sprite heroSprite = LabSafetyUIFactory.LoadBrandSprite(LabSafetyUIFactory.HomeHeroResource);
        if (heroSprite != null)
        {
            Image heroImage = LabSafetyUIFactory.CreateImage(hero.transform, "AccountHeroImage", Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.38f), heroSprite);
            heroImage.type = Image.Type.Simple;
            AspectRatioFitter fitter = heroImage.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = heroSprite.rect.width / heroSprite.rect.height;
            heroImage.transform.SetAsFirstSibling();
        }

        Sprite logoSprite = LabSafetyUIFactory.LoadBrandSprite(LabSafetyUIFactory.BrandLogoResource);
        GameObject logoBadge = LabSafetyUIFactory.Panel(hero.transform, "AccountBrandLogoBadge", new Vector2(0.05f, 0.58f), new Vector2(0.23f, 0.88f), LabSafetyUIFactory.CardWhite);
        if (logoSprite != null)
        {
            LabSafetyUIFactory.CreateImage(logoBadge.transform, "AccountBrandLogo", new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f), Color.white, logoSprite);
        }
        else
        {
            TMP_Text fallback = LabSafetyUIFactory.Text(logoBadge.transform, "AccountBrandLogoFallback", LabSafetyTextRole.Compact, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), TextAlignmentOptions.Center, LabSafetyUIFactory.Navy, true);
            fallback.text = "HKUST\n(GZ)";
        }

        TMP_Text productTitle = LabSafetyUIFactory.Text(hero.transform, "AccountProductTitle", LabSafetyTextRole.Display, new Vector2(0.24f, 0.30f), new Vector2(0.96f, 0.82f), TextAlignmentOptions.Center, Color.white, true);
        productTitle.text = Localize("AR+AI 实验室安全培训", "AR+AI Lab Safety Training");
        productTitle.enableWordWrapping = false;
        return hero;
    }

    private TMP_InputField CreateInput(Transform parent, string name, string placeholder, float minY, float maxY, TMP_InputField.ContentType contentType)
    {
        GameObject root = LabSafetyUIFactory.Panel(parent, name, new Vector2(0.10f, minY), new Vector2(0.90f, maxY), LabSafetyUIFactory.CardWhite);
        Outline outline = root.AddComponent<Outline>();
        outline.effectColor = new Color(0.12f, 0.44f, 0.86f, 0.34f);
        outline.effectDistance = new Vector2(1f, -1f);
        TMP_InputField input = root.AddComponent<TMP_InputField>();
        input.targetGraphic = root.GetComponent<Image>();
        input.contentType = contentType;
        input.lineType = TMP_InputField.LineType.SingleLine;
        TMP_Text text = LabSafetyUIFactory.Text(root.transform, "Text", LabSafetyTextRole.ReadingBody, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.92f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextDark, true);
        TMP_Text hint = LabSafetyUIFactory.Text(root.transform, "Placeholder", LabSafetyTextRole.ReadingBody, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.92f), TextAlignmentOptions.Left, LabSafetyUIFactory.TextMuted, true);
        hint.text = placeholder;
        input.textComponent = text;
        input.placeholder = hint;
        return input;
    }

    private Button CreateAction(Transform parent, string name, string label, float minY, float maxY, Color background, Color foreground)
    {
        return LabSafetyUIFactory.Button(parent, name, label, LabSafetyTextRole.FeatureTitle, new Vector2(0.10f, minY), new Vector2(0.90f, maxY), background, foreground, true);
    }

    private Button CreateSecondaryAction(Transform parent, string name, string label, float minY, float maxY)
    {
        Button button = CreateAction(parent, name, label, minY, maxY, LabSafetyUIFactory.CardWhite, LabSafetyUIFactory.Navy);
        Outline outline = button.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(LabSafetyUIFactory.TechBlue.r, LabSafetyUIFactory.TechBlue.g, LabSafetyUIFactory.TechBlue.b, 0.72f);
        outline.effectDistance = new Vector2(2f, -2f);
        return button;
    }

    private void CreateHeaderBack(UnityEngine.Events.UnityAction action)
    {
        titleText.rectTransform.anchorMin = new Vector2(0.16f, 0.685f);
        Button button = LabSafetyUIFactory.Button(activeScreen.transform, "AccountBack", "‹", 48, new Vector2(0.02f, 0.68f), new Vector2(0.14f, 0.755f), Color.clear, LabSafetyUIFactory.Navy);
        button.onClick.AddListener(action);
    }

    private void CreateHeaderClose(UnityEngine.Events.UnityAction action)
    {
        titleText.rectTransform.anchorMax = new Vector2(0.84f, 0.75f);
        Button button = LabSafetyUIFactory.Button(activeScreen.transform, "AccountClose", "×", 42, new Vector2(0.86f, 0.68f), new Vector2(0.98f, 0.755f), Color.clear, LabSafetyUIFactory.Navy);
        button.onClick.AddListener(action);
    }

    private void CreateLanguageButton()
    {
        string label = LocalizationManager.IsChinese ? "EN" : "CN";
        Button button = LabSafetyUIFactory.Button(brandHero.transform, "AccountLanguage", label, LabSafetyTextRole.Secondary, new Vector2(0.82f, 0.07f), new Vector2(0.96f, 0.25f), LabSafetyUIFactory.CardWhite, LabSafetyUIFactory.TechBlue, true);
        button.onClick.AddListener(() =>
        {
            LocalizationManager.EnsureInstance().ToggleLanguage();
            ShowWelcome();
        });
    }

    private void Build()
    {
        GameObject canvasObject = new GameObject("AccountAccessCanvas");
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        LabSafetyUIFactory.ConfigureMobileCanvasScaler(scaler);
        canvasObject.AddComponent<GraphicRaycaster>();
        overlay = LabSafetyUIFactory.Panel(canvasObject.transform, "AccountOverlay", Vector2.zero, Vector2.one, LabSafetyUIFactory.PageBackground);
        overlay.GetComponent<Image>().sprite = null;
        card = LabSafetyUIFactory.Panel(overlay.transform, "AccountPage", Vector2.zero, Vector2.one, Color.clear);
        card.GetComponent<Image>().sprite = null;
        ApplySafeArea(true);
        overlay.SetActive(false);
    }

    private void ApplySafeArea(bool force = false)
    {
        if (card == null || Screen.width <= 0 || Screen.height <= 0)
        {
            return;
        }

        Rect area = Screen.safeArea;
        if (!force && area == lastSafeArea)
        {
            return;
        }

        lastSafeArea = area;
        RectTransform rect = card.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        rect.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        AlignBrandHeroWithDashboard();
    }

    private void AlignBrandHeroWithDashboard()
    {
        if (brandHeroContainer == null || card == null)
        {
            return;
        }

        RectTransform cardRect = card.GetComponent<RectTransform>();
        Vector2 safeMin = cardRect.anchorMin;
        Vector2 safeMax = cardRect.anchorMax;
        Vector2 safeSize = safeMax - safeMin;
        if (safeSize.x <= 0.001f || safeSize.y <= 0.001f)
        {
            return;
        }

        Vector2 dashboardMin = new Vector2(0.06f, 0.76f);
        Vector2 dashboardMax = new Vector2(0.94f, 0.94f);
        brandHeroContainer.anchorMin = new Vector2(
            (dashboardMin.x - safeMin.x) / safeSize.x,
            (dashboardMin.y - safeMin.y) / safeSize.y);
        brandHeroContainer.anchorMax = new Vector2(
            (dashboardMax.x - safeMin.x) / safeSize.x,
            (dashboardMax.y - safeMin.y) / safeSize.y);
        brandHeroContainer.offsetMin = Vector2.zero;
        brandHeroContainer.offsetMax = Vector2.zero;
    }

    private void EnsureBuilt()
    {
        if (overlay == null) Build();
    }

    private void Close()
    {
        if (overlay != null) overlay.SetActive(false);
    }

    private void SetStatus(string message, bool error)
    {
        if (statusText == null) return;
        statusText.text = message ?? string.Empty;
        statusText.color = error ? LabSafetyUIFactory.Red : LabSafetyUIFactory.TextMuted;
    }

    private void SetBusy(Button button, bool busy)
    {
        if (button != null) button.interactable = !busy;
        SetStatus(busy ? Localize("正在连接…", "Connecting...") : string.Empty, false);
    }

    private string AccountTypeLabel()
    {
        return registrationAccountType == "student" ? Localize("身份：学生", "Type: Student") : Localize("身份：职工", "Type: Staff");
    }

    private static string SyncLabel(AppSessionManager session)
    {
        if (session.SyncState == AccountSyncState.Synced) return Localize("状态：已同步", "Status: Synced");
        if (session.SyncState == AccountSyncState.Syncing) return Localize("状态：同步中", "Status: Syncing");
        return Localize("状态：离线，数据将在联网后同步", "Status: Offline; data will sync when online");
    }

    private static string Localize(string chinese, string english)
    {
        return LocalizationManager.IsChinese ? chinese : english;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        GameObject eventSystem = new GameObject("AccountEventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<StandaloneInputModule>();
    }
}
