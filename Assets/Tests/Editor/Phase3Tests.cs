using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class Phase3Tests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Type Manager = Type.GetType("GameManager, Assembly-CSharp", true);
    private static readonly Type Monitor = Type.GetType("SecurityMonitorUI, Assembly-CSharp", true);
    private static readonly Type Safe = Type.GetType("SafeInt, Assembly-CSharp", true);
    private static readonly Type Logger = Type.GetType("SecurityEventLogger, Assembly-CSharp", true);
    private static readonly Type Event = Type.GetType("SecurityEvent, Assembly-CSharp", true);
    private GameObject root;
    private Component manager, ui;
    private Button button;
    private string dir;

    [SetUp] public void Setup()
    {
        Event.GetMethod("StartSession", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        dir = Path.Combine(Path.GetTempPath(), "unity-phase3-test-" + Guid.NewGuid().ToString("N"));
        root = new GameObject("phase3-test");
        manager = root.AddComponent(Manager); ui = root.AddComponent(Monitor);
        button = new GameObject("button").AddComponent<Button>(); button.transform.SetParent(root.transform);
        Monitor.GetField("manager").SetValue(ui, manager); Monitor.GetField("earnButton").SetValue(ui, button);
        foreach (string name in new[] { "trustedGoldText", "observedGoldText", "securityStateText", "eventCountText", "inputStatusText", "recentEventText", "storageStatusText" })
        {
            var text = new GameObject(name).AddComponent<Text>(); text.transform.SetParent(root.transform);
            Monitor.GetField(name).SetValue(ui, text);
        }
        UsePath(Path.Combine(dir, "events.jsonl")); Call("Start"); Refresh();
    }
    [TearDown] public void Cleanup() { UnityEngine.Object.DestroyImmediate(root); if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    private void UsePath(string path) => Manager.GetField("eventLogger", Private).SetValue(manager, Activator.CreateInstance(Logger, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { path }, null));
    private void Call(string name) => Manager.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(manager, null);
    private void Refresh() => Monitor.GetMethod("Refresh").Invoke(ui, null);
    private string T(string name) => ((Text)Monitor.GetField(name).GetValue(ui)).text;
    private int Fake { get => (int)Manager.GetField("fakeGold_Trap").GetValue(manager); set => Manager.GetField("fakeGold_Trap").SetValue(manager, value); }
    private void Real(object value) => Manager.GetField("realGold", Private).SetValue(manager, value);
    private static object NewSafe(int value) => Activator.CreateInstance(Safe, value);
    private void Expect(string state) => LogAssert.Expect(LogType.Error, "Gold security event: " + state);
    [Test] public void NormalShowsVerifiedZeroAndEarnedGold()
    {
        Assert.AreEqual("0",T("trustedGoldText")); Assert.AreEqual("0",T("observedGoldText"));
        Assert.AreEqual("NORMAL",T("securityStateText")); Assert.AreEqual("0",T("eventCountText"));
        Assert.AreEqual("ALLOWED",T("inputStatusText")); Assert.IsTrue(button.interactable);
        Assert.AreEqual("LOG  /  NO EVENTS YET",T("storageStatusText"));
        Call("OnClickEarn"); Refresh(); Assert.AreEqual("100",T("trustedGoldText")); Assert.AreEqual("100",T("observedGoldText"));
    }
    [Test] public void TamperShowsRealEventAndBlocksButton()
    {
        for(int i=0;i<3;i++) Call("OnClickEarn"); Fake=9999; Expect("TAMPER_DETECTED"); Call("Update"); Refresh();
        Assert.AreEqual("300",T("trustedGoldText")); Assert.AreEqual("300",T("observedGoldText"));
        Assert.AreEqual("TAMPER_DETECTED",T("securityStateText")); Assert.AreEqual("1",T("eventCountText"));
        Assert.AreEqual("BLOCKED",T("inputStatusText")); Assert.IsFalse(button.interactable);
        StringAssert.Contains("TAMPER_DETECTED",T("recentEventText")); StringAssert.Contains("Observed  9999",T("recentEventText"));
        Assert.AreEqual("LOG  /  LAST EVENT SAVED",T("storageStatusText")); Call("OnClickEarn"); Assert.AreEqual(300,Fake);
    }
    [Test] public void IntegrityFailureShowsUnverifiedAndStorageFailureSeparately()
    {
        Directory.CreateDirectory(dir); UsePath(dir);
        object s=NewSafe(0); Safe.GetField("checksum",Private).SetValue(s,-1L); Real(s); Fake=42;
        Expect("INTEGRITY_FAILED"); Call("Update"); Refresh();
        Assert.AreEqual("UNVERIFIED",T("trustedGoldText")); Assert.AreEqual("42",T("observedGoldText"));
        Assert.AreEqual("INTEGRITY_FAILED",T("securityStateText")); Assert.AreEqual("1",T("eventCountText"));
        Assert.IsFalse(button.interactable); Assert.AreEqual("BLOCKED",T("inputStatusText"));
        Assert.AreEqual("LOG  /  LAST WRITE FAILED",T("storageStatusText")); StringAssert.Contains("Trusted  UNVERIFIED",T("recentEventText"));
        Call("OnClickEarn"); Assert.AreEqual(42,Fake);
    }
    [Test] public void OverflowIsWarningAndDoesNotChangeSecurityState()
    {
        int n=int.MaxValue-99; Real(NewSafe(n)); Fake=n; Call("OnClickEarn"); Refresh();
        Assert.AreEqual("NORMAL",T("securityStateText")); Assert.IsTrue(button.interactable);
        Assert.AreEqual("ALLOWED",T("inputStatusText")); Assert.AreEqual("1",T("eventCountText"));
        StringAssert.Contains("OVERFLOW_BLOCKED  /  WARNING",T("recentEventText"));
    }
    [Test] public void MissingManagerDisablesInput()
    {
        Monitor.GetField("manager").SetValue(ui,null); Refresh();
        Assert.IsFalse(button.interactable); Assert.AreEqual("UNVERIFIED",T("trustedGoldText"));
        Assert.AreEqual("UNAVAILABLE",T("securityStateText")); Assert.AreEqual("BLOCKED",T("inputStatusText"));
    }
}
