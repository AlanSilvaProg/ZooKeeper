using UnityEngine;

/// <summary>
/// Caps the frame rate at 60 FPS before the first scene loads.
/// </summary>
public static class FrameRateLimiter
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
    }
}
