using UnityEngine;

/// <summary>
/// 진동/햅틱 호출을 한 곳에 모은다. 설정이 OFF거나 에디터·미지원 기기에서는 아무 일도 하지 않는다.
/// Android는 짧은 원샷 진동(API 26+ VibrationEffect, 그 이전 vibrate(ms)), iOS는 Handheld.Vibrate를 쓴다.
/// v4: 일반 광석 1개 파쇄에는 진동을 울리지 않는다. 호출은 희귀 광석 클로즈업 터치와
/// 폭탄·강력 스킬(폭발)·잭팟처럼 굵직한 순간에만 제한한다.
/// </summary>
public sealed class HapticsService
{
    private const float MinIntervalSeconds = 0.06f;
    private const long LightMilliseconds = 12;
    private const long MediumMilliseconds = 24;
    private const int LightAmplitude = 96;
    private const int MediumAmplitude = 160;

    private readonly SettingsService _settings;
    private float _lastPlayTime = float.NegativeInfinity;
#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject _vibrator;
    private int _androidSdk;
    private bool _vibratorReady;
#endif

    public HapticsService(SettingsService settings)
    {
        _settings = settings;
    }

    public void PlayLight() => Play(LightMilliseconds, LightAmplitude);

    public void PlayMedium() => Play(MediumMilliseconds, MediumAmplitude);

    private void Play(long milliseconds, int amplitude)
    {
        if (_settings == null || !_settings.IsHapticsEnabled)
        {
            return;
        }

        // 희귀 클로즈업 연타나 폭탄처럼 짧은 간격으로 겹칠 수 있는 순간에 진동이 촘촘히 울리지 않게 최소 간격을 둔다.
        float now = Time.unscaledTime;
        if (now - _lastPlayTime < MinIntervalSeconds)
        {
            return;
        }

        _lastPlayTime = now;
#if UNITY_ANDROID && !UNITY_EDITOR
        VibrateAndroid(milliseconds, amplitude);
#elif UNITY_IOS && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private void VibrateAndroid(long milliseconds, int amplitude)
    {
        if (!_vibratorReady)
        {
            _vibratorReady = true;
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using AndroidJavaObject context = activity.Call<AndroidJavaObject>("getApplicationContext");
                using var service = new AndroidJavaClass("android.content.Context");
                _vibrator = context.Call<AndroidJavaObject>("getSystemService", service.GetStatic<string>("VIBRATOR_SERVICE"));
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                _androidSdk = version.GetStatic<int>("SDK_INT");
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[Haptics] Android 진동 서비스를 준비하지 못했습니다. " + exception.Message);
                _vibrator = null;
                return;
            }
        }

        if (_vibrator == null)
        {
            return;
        }

        try
        {
            if (_androidSdk >= 26)
            {
                using var effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                using AndroidJavaObject effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, amplitude);
                _vibrator.Call("vibrate", effect);
            }
            else
            {
                _vibrator.Call("vibrate", milliseconds);
            }
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning("[Haptics] 진동을 실행하지 못했습니다. " + exception.Message);
        }
    }
#endif
}
