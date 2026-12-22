using System;
using System.Reflection;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class Phase1Tests
{
    private static readonly Type Safe = Type.GetType("SafeInt, Assembly-CSharp", true);
    private static readonly Type Manager = Type.GetType("GameManager, Assembly-CSharp", true);
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject obj;
    private GameObject label;
    private Component manager;
    private string logDirectory;

    private static object NewSafe(int n) => Activator.CreateInstance(Safe, n);
    private static bool Read(object s, out int value)
    {
        object[] args = { 0 };
        bool ok = (bool)Safe.GetMethod("TryGetValue").Invoke(s, args);
        value = (int)args[0];
        return ok;
    }
    private static void Corrupt(object s) => Safe.GetField("checksum", Private).SetValue(s, -1L);
    private void Invoke(string method) => Manager.GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(manager, null);
    private void Real(object s) => Manager.GetField("realGold", Private).SetValue(manager, s);
    private int Fake { get => (int)Manager.GetField("fakeGold_Trap").GetValue(manager); set => Manager.GetField("fakeGold_Trap").SetValue(manager, value); }
    private string State => Manager.GetProperty("State").GetValue(manager).ToString();
    private void Expect(string state) => LogAssert.Expect(LogType.Error, "Gold security event: " + state);

    [SetUp] public void Setup()
    {
        obj = new GameObject("test manager");
        manager = obj.AddComponent(Manager);
        logDirectory = Path.Combine(Path.GetTempPath(), "unity-phase1-test-" + Guid.NewGuid().ToString("N"));
        var loggerType = Type.GetType("SecurityEventLogger, Assembly-CSharp", true);
        var logger = Activator.CreateInstance(loggerType, BindingFlags.Instance | BindingFlags.NonPublic, null,
            new object[] { Path.Combine(logDirectory, "events.jsonl") }, null);
        Manager.GetField("eventLogger", Private).SetValue(manager, logger);
        label = new GameObject("test label");
        Manager.GetField("goldText").SetValue(manager, label.AddComponent<Text>());
        Invoke("Start");
    }
    [TearDown] public void Cleanup()
    {
        UnityEngine.Object.DestroyImmediate(obj);
        UnityEngine.Object.DestroyImmediate(label);
        if (Directory.Exists(logDirectory)) Directory.Delete(logDirectory, true);
    }

    [Test] public void SafeInt_ZeroAndBoundaries()
    {
        foreach (int n in new[] { 0, 1, int.MaxValue }) { Assert.IsTrue(Read(NewSafe(n), out int got)); Assert.AreEqual(n, got); }
        Assert.IsFalse(Read(Activator.CreateInstance(Safe), out _));
        Assert.Throws<TargetInvocationException>(() => NewSafe(-1));
        object s = NewSafe(5);
        var ex = Assert.Throws<TargetInvocationException>(() => Safe.GetMethod("SetValue").Invoke(s, new object[] { -1 }));
        Assert.IsInstanceOf<ArgumentOutOfRangeException>(ex.InnerException);
        Assert.IsTrue(Read(s, out int unchanged)); Assert.AreEqual(5, unchanged);
        Safe.GetMethod("SetValue").Invoke(s, new object[] { int.MaxValue });
        Assert.IsTrue(Read(s, out int max)); Assert.AreEqual(int.MaxValue, max);
    }
    [Test] public void SafeInt_CorruptionFails()
    {
        object s = NewSafe(0); Corrupt(s);
        Assert.IsFalse(Read(s, out _));
    }
    [Test] public void InitialAndEarn()
    {
        Assert.AreEqual("NORMAL", State); Assert.AreEqual(0, Fake);
        Assert.IsTrue(Read(Manager.GetField("realGold", Private).GetValue(manager), out int initial)); Assert.AreEqual(0, initial);
        Invoke("OnClickEarn"); Assert.AreEqual(100, Fake);
        Assert.IsTrue(Read(Manager.GetField("realGold", Private).GetValue(manager), out int earned)); Assert.AreEqual(100, earned);
        Assert.AreEqual("Gold: 100", label.GetComponent<Text>().text);
    }
    [Test] public void OverflowLeavesBothValuesUnchanged()
    {
        Real(NewSafe(int.MaxValue - 99)); Fake = int.MaxValue - 99;
        Invoke("OnClickEarn"); Assert.AreEqual(int.MaxValue - 99, Fake);
        Assert.IsTrue(Read(Manager.GetField("realGold", Private).GetValue(manager), out int got)); Assert.AreEqual(int.MaxValue - 99, got);
        Assert.AreEqual("NORMAL", State);
    }
    [Test] public void TrapMismatchBlocksInputAndLogsOnce()
    {
        Fake = 500; Expect("TAMPER_DETECTED"); Invoke("OnClickEarn");
        Assert.AreEqual("TAMPER_DETECTED", State); Assert.AreEqual(0, Fake);
        Invoke("OnClickEarn"); Invoke("Update"); Invoke("Update");
        Assert.AreEqual(0, Fake); Assert.AreEqual("HACKED!!!", label.GetComponent<Text>().text);
        LogAssert.NoUnexpectedReceived();
    }
    [Test] public void IntegrityFailureDoesNotRepairOrEarnAndLogsOnce()
    {
        object s = NewSafe(0); Corrupt(s); Real(s); Fake = 42;
        Expect("INTEGRITY_FAILED"); Invoke("OnClickEarn");
        Assert.AreEqual("INTEGRITY_FAILED", State); Assert.AreEqual(42, Fake);
        Invoke("OnClickEarn"); Invoke("Update"); Invoke("Update");
        Assert.IsFalse(Read(Manager.GetField("realGold", Private).GetValue(manager), out _));
        Assert.AreEqual(42, Fake); Assert.AreEqual("HACKED!!!", label.GetComponent<Text>().text);
        LogAssert.NoUnexpectedReceived();
    }
    [Test] public void FrameDetectsTrapMismatch()
    {
        Fake = 1; Expect("TAMPER_DETECTED"); Invoke("Update");
        Assert.AreEqual("TAMPER_DETECTED", State); Assert.AreEqual(0, Fake);
    }
}
