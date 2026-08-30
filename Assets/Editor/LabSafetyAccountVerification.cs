using System;
using UnityEditor;
using UnityEngine;
using ZXing;

public static class LabSafetyAccountVerification
{
    private const string PreviewAccountKey = "LabSafety.PreviewAccountScreen";

    [InitializeOnLoadMethod]
    private static void RegisterPlayModePreview()
    {
        EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
    }

    [MenuItem("Lab Safety/Preview Full-Screen Account")]
    public static void PreviewFullScreenAccount()
    {
        StartAccountPreview("welcome");
    }

    [MenuItem("Lab Safety/Preview Full-Screen Login")]
    public static void PreviewFullScreenLogin()
    {
        StartAccountPreview("login");
    }

    [MenuItem("Lab Safety/Preview Full-Screen Registration")]
    public static void PreviewFullScreenRegistration()
    {
        StartAccountPreview("register");
    }

    private static void StartAccountPreview(string screen)
    {
        if (EditorApplication.isPlaying)
        {
            ShowPreviewScreen(screen);
            return;
        }

        EditorPrefs.SetString(PreviewAccountKey, screen);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Lab Safety/Verify Account and Certificate Core")]
    public static void Run()
    {
        VerifyAccountDtos();
        VerifyQrPayloadRoundTrip();
        VerifyGuestCertificateBoundary();
        Debug.Log("LabSafetyAccountVerification passed: account DTOs, guest boundary, and verification URL QR round-trip are valid.");
    }

    private static void VerifyAccountDtos()
    {
        AuthResponse source = new AuthResponse
        {
            user = new UserProfile
            {
                userId = Guid.NewGuid().ToString(),
                displayName = "Test Student",
                email = "student@example.com",
                schoolPersonId = "S0001",
                accountType = "student"
            },
            sessionToken = "test-session-token",
            expiresAt = DateTime.UtcNow.AddDays(30).ToString("o")
        };
        AuthResponse decoded = JsonUtility.FromJson<AuthResponse>(JsonUtility.ToJson(source));
        Require(decoded != null && decoded.user != null, "Auth response JSON must round-trip.");
        Require(decoded.user.userId == source.user.userId, "The internal UUID must survive JSON serialization.");
        Require(decoded.user.schoolPersonId == "S0001", "The school identifier must survive JSON serialization.");
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        string screen = EditorPrefs.GetString(PreviewAccountKey, string.Empty);
        if (state != PlayModeStateChange.EnteredPlayMode || string.IsNullOrEmpty(screen))
        {
            return;
        }

        EditorPrefs.DeleteKey(PreviewAccountKey);
        EditorApplication.delayCall += () => ShowPreviewScreen(screen);
    }

    private static void ShowPreviewScreen(string screen)
    {
        AccountAccessUI ui = AccountAccessUI.EnsureInstance();
        if (screen == "login") ui.ShowLoginScreen();
        else if (screen == "register") ui.ShowRegisterScreen();
        else ui.ShowWelcomeScreen();
    }

    private static void VerifyQrPayloadRoundTrip()
    {
        const string verificationUrl = "https://labsafety.example.edu/verify/test-public-token";
        Texture2D texture = QRCodeTextureGenerator.Generate(verificationUrl, 256);
        try
        {
            BarcodeReaderGeneric reader = new BarcodeReaderGeneric();
            Result result = reader.Decode(
                texture.GetRawTextureData(),
                texture.width,
                texture.height,
                RGBLuminanceSource.BitmapFormat.RGBA32);
            Require(result != null, "The generated certificate QR code must be decodable.");
            Require(result.Text == verificationUrl, "The QR code must contain only the public verification URL.");
            Require(!result.Text.Contains("student="), "The QR code must not contain embedded student identity fields.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    private static void VerifyGuestCertificateBoundary()
    {
        CertificateSummary pending = new CertificateSummary
        {
            certificateId = "SMARTLAB-TEST",
            status = "pending",
            verificationUrl = string.Empty
        };
        Require(!pending.IsActive, "A pending or local-only certificate must not unlock the QR panel.");

        CertificateSummary active = new CertificateSummary
        {
            certificateId = "SMARTLAB-TEST",
            status = "active",
            verificationUrl = "https://labsafety.example.edu/verify/token"
        };
        Require(active.IsActive, "An active server certificate with a verification URL must unlock the QR panel.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
