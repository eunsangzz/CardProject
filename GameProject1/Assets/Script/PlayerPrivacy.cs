#if !UNITY_EDITOR
using UnityEngine;
using UnityEngine.Analytics;
using UnityEngine.CrashReportHandler;

internal static class PlayerPrivacy
{
    // Unity 2021 can report automatic startup enabled even with cloud services disabled.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void DisableTelemetry()
    {
        Analytics.initializeOnStartup = false;
        Analytics.enabled = false;
        Analytics.deviceStatsEnabled = false;
        Analytics.limitUserTracking = true;
        CrashReportHandler.enableCaptureExceptions = false;
        CrashReportHandler.logBufferSize = 0;
    }
}
#endif
