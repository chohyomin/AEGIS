using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class Phase2Tests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Type Manager = Type.GetType("GameManager, Assembly-CSharp", true);
    private static readonly Type Safe = Type.GetType("SafeInt, Assembly-CSharp", true);
    private static readonly Type Logger = Type.GetType("SecurityEventLogger, Assembly-CSharp", true);
    private static readonly Type Event = Type.GetType("SecurityEvent, Assembly-CSharp", true);
    private GameObject obj;
    private Component manager;
    private string directory;
    private string log;

    [Serializable] private class Record
    {
        public string eventId, utcTimestamp, sessionId, eventType, severity, securityState, action;
        public int trustedGold, observedGold;
    }

    [SetUp] public void Setup()
    {
        directory = Path.Combine(Path.GetTempPath(), "unity-phase2-test-" + Guid.NewGuid().ToString("N"));
        log = Path.Combine(directory, "events.jsonl");
        obj = new GameObject("phase 2 manager");
        manager = obj.AddComponent(Manager);
        UsePath(log);
        Invoke("Start");
    }
    [TearDown] public void Cleanup()
    {
        UnityEngine.Object.DestroyImmediate(obj);
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
    private void UsePath(string path)
    {
        object logger = Activator.CreateInstance(Logger, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { path }, null);
        Manager.GetField("eventLogger", Private).SetValue(manager, logger);
    }
    private void Invoke(string name) => Manager.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(manager, null);
    private int Fake { get => (int)Manager.GetField("fakeGold_Trap").GetValue(manager); set => Manager.GetField("fakeGold_Trap").SetValue(manager, value); }
    private string State => Manager.GetProperty("State").GetValue(manager).ToString();
    private void SetReal(object value) => Manager.GetField("realGold", Private).SetValue(manager, value);
    private static object NewSafe(int value) => Activator.CreateInstance(Safe, value);
    private void Expect(string state) => LogAssert.Expect(LogType.Error, "Gold security event: " + state);
    private Record OneRecord(out string json)
    {
        string[] lines = File.ReadAllLines(log);
        Assert.AreEqual(1, lines.Length);
        json = lines[0];
        return JsonUtility.FromJson<Record>(json);
    }
    private static void Common(Record r, string type, string severity, string state, string action)
    {
        Assert.AreEqual(type, r.eventType); Assert.AreEqual(severity, r.severity);
        Assert.AreEqual(state, r.securityState); Assert.AreEqual(action, r.action);
        Assert.IsTrue(Guid.TryParseExact(r.sessionId, "N", out _));
        Assert.IsTrue(r.eventId.StartsWith(r.sessionId + "-"));
        Assert.IsTrue(DateTimeOffset.TryParse(r.utcTimestamp, out var time));
        Assert.AreEqual(TimeSpan.Zero, time.Offset);
    }
    [Test] public void TamperCapturesBeforeRecoveryAndWritesOnce()
    {
        Invoke("OnClickEarn"); Fake = 9999; Expect("TAMPER_DETECTED"); Invoke("Update");
        Assert.AreEqual(100, Fake); Invoke("Update"); Invoke("OnClickEarn");
        Record r = OneRecord(out string json);
        Common(r, "TAMPER_DETECTED", "ERROR", "TAMPER_DETECTED", "TRAP_RESTORED_AND_INPUT_BLOCKED");
        Assert.AreEqual(100, r.trustedGold); Assert.AreEqual(9999, r.observedGold);
        Assert.IsTrue(json.Contains("\"trustedGold\":100")); LogAssert.NoUnexpectedReceived();
    }
    [Test] public void IntegrityFailureUsesNullAndPreservesObservation()
    {
        object safe = NewSafe(0); Safe.GetField("checksum", Private).SetValue(safe, -1L); SetReal(safe); Fake = 42;
        Expect("INTEGRITY_FAILED"); Invoke("OnClickEarn"); Invoke("Update"); Invoke("OnClickEarn");
        Record r = OneRecord(out string json);
        Common(r, "INTEGRITY_FAILED", "ERROR", "INTEGRITY_FAILED", "INPUT_BLOCKED");
        Assert.IsTrue(json.Contains("\"trustedGold\":null")); Assert.AreEqual(42, r.observedGold);
        Assert.AreEqual(42, Fake); Assert.AreEqual("INTEGRITY_FAILED", State); LogAssert.NoUnexpectedReceived();
    }
    [Test] public void OverflowRecordsEachBlockedClickWithDistinctIds()
    {
        int value = int.MaxValue - 99; SetReal(NewSafe(value)); Fake = value;
        Invoke("OnClickEarn"); Invoke("OnClickEarn");
        string[] lines = File.ReadAllLines(log); Assert.AreEqual(2, lines.Length);
        Record a = JsonUtility.FromJson<Record>(lines[0]); Record b = JsonUtility.FromJson<Record>(lines[1]);
        Common(a, "OVERFLOW_BLOCKED", "WARNING", "NORMAL", "EARN_BLOCKED");
        Assert.AreEqual(value, a.trustedGold); Assert.AreEqual(value, a.observedGold);
        Assert.AreEqual(a.sessionId, b.sessionId); Assert.AreNotEqual(a.eventId, b.eventId);
        Assert.AreEqual(value, Fake); Assert.AreEqual("NORMAL", State);
    }
    [Test] public void StorageFailureCannotUndoTamperBlock()
    {
        Directory.CreateDirectory(directory); UsePath(directory); Fake = 9999;
        Expect("TAMPER_DETECTED"); Invoke("OnClickEarn"); Invoke("OnClickEarn"); Invoke("Update");
        Assert.AreEqual("TAMPER_DETECTED", State); Assert.AreEqual(0, Fake); LogAssert.NoUnexpectedReceived();
    }
    [Test] public void StorageFailureCannotUndoIntegrityBlock()
    {
        Directory.CreateDirectory(directory); UsePath(directory);
        object safe = NewSafe(0); Safe.GetField("checksum", Private).SetValue(safe, -1L); SetReal(safe); Fake = 42;
        Expect("INTEGRITY_FAILED"); Invoke("OnClickEarn"); Invoke("OnClickEarn");
        Assert.AreEqual("INTEGRITY_FAILED", State); Assert.AreEqual(42, Fake); LogAssert.NoUnexpectedReceived();
    }
    [Test] public void LoggerEscapesStringsAsJson()
    {
        object logger = Activator.CreateInstance(Logger, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { log }, null);
        object entry = Activator.CreateInstance(Event, new object[] { "quote\"\nline", "WARNING", null, 3, "NORMAL", "slash\\tab\t" });
        Assert.IsTrue((bool)Logger.GetMethod("TryWrite").Invoke(logger, new[] { entry }));
        Record r = OneRecord(out string json);
        Assert.AreEqual("quote\"\nline", r.eventType); Assert.AreEqual("slash\\tab\t", r.action);
        Assert.IsTrue(json.Contains("\"trustedGold\":null"));
    }
    [Test] public void TrapChangesAfterBlockRemainBlockedWithoutAnotherRecord()
    {
        Fake = 9999; Expect("TAMPER_DETECTED"); Invoke("Update");
        Fake = 777; Invoke("Update"); Invoke("OnClickEarn");
        Assert.AreEqual("TAMPER_DETECTED", State); Assert.AreEqual(777, Fake);
        OneRecord(out _); LogAssert.NoUnexpectedReceived();
    }
}
