using System;
using System.Globalization;
using System.Threading;
using UnityEngine;

// Local diagnostic records do not provide tamper-resistant storage.
public sealed class SecurityEvent
{
    private static string sessionId = Guid.NewGuid().ToString("N");
    private static long sequence;
    public static long SessionEventCount { get; private set; }
    public static SecurityEvent LatestEvent { get; private set; }
    public static bool? LatestWriteSucceeded { get; private set; }

    public readonly string EventId;
    public readonly string UtcTimestamp;
    public readonly string SessionId;
    public readonly string EventType;
    public readonly string Severity;
    public readonly int? TrustedGold;
    public readonly int ObservedGold;
    public readonly string SecurityState;
    public readonly string Action;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StartSession()
    {
        sessionId = Guid.NewGuid().ToString("N");
        Interlocked.Exchange(ref sequence, 0);
        SessionEventCount = 0;
        LatestEvent = null;
        LatestWriteSucceeded = null;
    }

    internal static void RecordOutcome(SecurityEvent entry, bool written)
    {
        SessionEventCount++;
        LatestEvent = entry;
        LatestWriteSucceeded = written;
    }

    public SecurityEvent(string type, string severity, int? trustedGold, int observedGold, string state, string action)
    {
        SessionId = sessionId;
        EventId = SessionId + "-" + Interlocked.Increment(ref sequence).ToString(CultureInfo.InvariantCulture);
        UtcTimestamp = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        EventType = type;
        Severity = severity;
        TrustedGold = trustedGold;
        ObservedGold = observedGold;
        SecurityState = state;
        Action = action;
    }
}
