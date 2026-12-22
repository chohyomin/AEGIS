using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

// Presentation only. GameManager remains responsible for validation and blocking.
public sealed class SecurityMonitorUI : MonoBehaviour
{
    public GameManager manager;
    public Button earnButton;
    public Text trustedGoldText;
    public Text observedGoldText;
    public Text securityStateText;
    public Text eventCountText;
    public Text inputStatusText;
    public Text recentEventText;
    public Text storageStatusText;

    private static readonly Color Good = new Color(0.30f, 0.85f, 0.60f);
    private static readonly Color Alert = new Color(1f, 0.38f, 0.40f);
    private static readonly Color Amber = new Color(1f, 0.75f, 0.32f);

    private void Update() => Refresh();

    public void Refresh()
    {
        if (manager == null)
        {
            if (earnButton != null) earnButton.interactable = false;
            Set(trustedGoldText, "UNVERIFIED");
            Set(observedGoldText, "--");
            Set(securityStateText, "UNAVAILABLE");
            Set(inputStatusText, "BLOCKED");
            return;
        }

        bool verified = manager.TryGetTrustedGold(out int trusted);
        bool allowed = manager.State == GameManager.SecurityState.NORMAL && verified;
        if (earnButton != null) earnButton.interactable = allowed;
        Set(trustedGoldText, verified ? trusted.ToString("N0", CultureInfo.InvariantCulture) : "UNVERIFIED");
        Set(observedGoldText, manager.fakeGold_Trap.ToString("N0", CultureInfo.InvariantCulture));
        Set(securityStateText, manager.State.ToString());
        if (securityStateText != null) securityStateText.color = allowed ? Good : Alert;
        Set(inputStatusText, allowed ? "ALLOWED" : "BLOCKED");
        if (inputStatusText != null) inputStatusText.color = allowed ? Good : Alert;
        Set(eventCountText, SecurityEvent.SessionEventCount.ToString(CultureInfo.InvariantCulture));

        var recent = SecurityEvent.LatestEvent;
        if (recent == null)
        {
            Set(recentEventText, "No security events in this session.");
            Set(storageStatusText, "LOG  /  NO EVENTS YET");
            if (storageStatusText != null) storageStatusText.color = Amber;
            return;
        }

        string trustedEvent = recent.TrustedGold.HasValue
            ? recent.TrustedGold.Value.ToString(CultureInfo.InvariantCulture) : "UNVERIFIED";
        Set(recentEventText, recent.EventType + "  /  " + recent.Severity + "\n"
            + "UTC  " + recent.UtcTimestamp + "\n"
            + "Trusted  " + trustedEvent + "     Observed  " + recent.ObservedGold.ToString(CultureInfo.InvariantCulture) + "\n"
            + "Action  " + recent.Action + "\n"
            + "Event ID  " + recent.EventId);
        bool saved = SecurityEvent.LatestWriteSucceeded == true;
        Set(storageStatusText, saved ? "LOG  /  LAST EVENT SAVED" : "LOG  /  LAST WRITE FAILED");
        if (storageStatusText != null) storageStatusText.color = saved ? Good : Alert;
    }

    private static void Set(Text target, string value)
    {
        if (target != null) target.text = value;
    }
}
