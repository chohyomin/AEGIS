using UnityEngine;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    public enum SecurityState { NORMAL, TAMPER_DETECTED, INTEGRITY_FAILED }

    public Text goldText;
    private SafeInt realGold;
    private SecurityEventLogger eventLogger = new SecurityEventLogger();
    public int fakeGold_Trap = 0;
    public SecurityState State { get; private set; } = SecurityState.NORMAL;

    public bool TryGetTrustedGold(out int value)
    {
        if (State == SecurityState.INTEGRITY_FAILED)
        {
            value = 0;
            return false;
        }
        return realGold.TryGetValue(out value);
    }

    void Start()
    {
        realGold = new SafeInt(0);
        fakeGold_Trap = 0;
        UpdateUI();
    }

    public void OnClickEarn()
    {
        if (State != SecurityState.NORMAL || !ValidateGold(out int current)) return;
        if (current > int.MaxValue - 100)
        {
            RecordEvent("OVERFLOW_BLOCKED", "WARNING", current, fakeGold_Trap, "EARN_BLOCKED");
            return;
        }

        int next = current + 100;
        realGold = new SafeInt(next);
        fakeGold_Trap = next;
        UpdateUI();
    }

    void Update()
    {
        if (State == SecurityState.NORMAL) ValidateGold(out _);
    }

    private bool ValidateGold(out int current)
    {
        if (!realGold.TryGetValue(out current))
        {
            EnterSecurityState(SecurityState.INTEGRITY_FAILED, null, fakeGold_Trap);
            return false;
        }
        if (current != fakeGold_Trap)
        {
            int observed = fakeGold_Trap;
            fakeGold_Trap = current;
            EnterSecurityState(SecurityState.TAMPER_DETECTED, current, observed);
            return false;
        }
        return true;
    }

    private void EnterSecurityState(SecurityState next, int? trusted, int observed)
    {
        if (State != SecurityState.NORMAL) return;
        State = next;
        Debug.LogError("Gold security event: " + next);
        UpdateUI();
        RecordEvent(next.ToString(), "ERROR", trusted, observed,
            next == SecurityState.TAMPER_DETECTED ? "TRAP_RESTORED_AND_INPUT_BLOCKED" : "INPUT_BLOCKED");
    }

    private void RecordEvent(string type, string severity, int? trusted, int observed, string action)
    {
        // Recording must never change the game security decision.
        try
        {
            var entry = new SecurityEvent(type, severity, trusted, observed, State.ToString(), action);
            bool written = false;
            try { written = eventLogger != null && eventLogger.TryWrite(entry); }
            catch (System.Exception) { }
            SecurityEvent.RecordOutcome(entry, written);
        }
        catch (System.Exception) { }
    }

    private void UpdateUI()
    {
        if (goldText == null) return;
        if (State != SecurityState.NORMAL)
        {
            goldText.text = "HACKED!!!";
            goldText.color = Color.red;
            return;
        }
        goldText.text = "Gold: " + fakeGold_Trap;
        goldText.color = Color.black;
    }
}
