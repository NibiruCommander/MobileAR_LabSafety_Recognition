using System;
using System.Runtime.InteropServices;
using UnityEngine;

public static class SecureSessionTokenStore
{
    private const string Service = "com.gabriella.labsafetyar.session";
    private const string Account = "active-user";
    private const string EditorKey = "LabSafety.DevSessionToken";

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern bool _LabSafetyKeychainSet(string service, string account, string value);

    [DllImport("__Internal")]
    private static extern IntPtr _LabSafetyKeychainGet(string service, string account);

    [DllImport("__Internal")]
    private static extern bool _LabSafetyKeychainDelete(string service, string account);

    [DllImport("__Internal")]
    private static extern void _LabSafetyKeychainFree(IntPtr value);
#endif

    public static void Save(string token)
    {
#if UNITY_IOS && !UNITY_EDITOR
        _LabSafetyKeychainSet(Service, Account, token ?? string.Empty);
#else
        PlayerPrefs.SetString(EditorKey, token ?? string.Empty);
        PlayerPrefs.Save();
#endif
    }

    public static string Load()
    {
#if UNITY_IOS && !UNITY_EDITOR
        IntPtr pointer = _LabSafetyKeychainGet(Service, Account);
        if (pointer == IntPtr.Zero)
        {
            return string.Empty;
        }

        try
        {
            return Marshal.PtrToStringAnsi(pointer) ?? string.Empty;
        }
        finally
        {
            _LabSafetyKeychainFree(pointer);
        }
#else
        return PlayerPrefs.GetString(EditorKey, string.Empty);
#endif
    }

    public static void Clear()
    {
#if UNITY_IOS && !UNITY_EDITOR
        _LabSafetyKeychainDelete(Service, Account);
#else
        PlayerPrefs.DeleteKey(EditorKey);
        PlayerPrefs.Save();
#endif
    }
}
