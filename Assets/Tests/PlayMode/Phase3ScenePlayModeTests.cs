#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class Phase3ScenePlayModeTests
{
    private string dir;
    [TearDown] public void Cleanup() { if (dir != null && Directory.Exists(dir)) Directory.Delete(dir, true); }

    [UnityTest] public IEnumerator SceneConnectsRealManagerButtonAndMonitor()
    {
        var operation = EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/SecurityMonitorScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return operation;
        yield return null;
        var managerType = Type.GetType("GameManager, Assembly-CSharp", true);
        var uiType = Type.GetType("SecurityMonitorUI, Assembly-CSharp", true);
        var loggerType = Type.GetType("SecurityEventLogger, Assembly-CSharp", true);
        var manager = UnityEngine.Object.FindFirstObjectByType(managerType);
        var ui = UnityEngine.Object.FindFirstObjectByType(uiType);
        Assert.IsNotNull(manager); Assert.IsNotNull(ui);
        Assert.AreSame(manager, uiType.GetField("manager").GetValue(ui));
        var button = (Button)uiType.GetField("earnButton").GetValue(ui);
        Assert.IsNotNull(button); Assert.AreEqual(1, button.onClick.GetPersistentEventCount());
        Assert.AreEqual("OnClickEarn", button.onClick.GetPersistentMethodName(0));
        Assert.IsTrue(button.interactable);
        dir = Path.Combine(Path.GetTempPath(), "unity-phase3-play-" + Guid.NewGuid().ToString("N"));
        object logger = Activator.CreateInstance(loggerType, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { Path.Combine(dir,"event.jsonl") }, null);
        managerType.GetField("eventLogger", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(manager, logger);
        button.onClick.Invoke(); button.onClick.Invoke(); button.onClick.Invoke();
        yield return null;
        var trusted = (Text)uiType.GetField("trustedGoldText").GetValue(ui);
        var observed = (Text)uiType.GetField("observedGoldText").GetValue(ui);
        var state = (Text)uiType.GetField("securityStateText").GetValue(ui);
        var details = (Text)uiType.GetField("recentEventText").GetValue(ui);
        Assert.AreEqual("300", trusted.text); Assert.AreEqual("300", observed.text); Assert.AreEqual("NORMAL", state.text);
        managerType.GetField("fakeGold_Trap").SetValue(manager,9999);
        LogAssert.Expect(LogType.Error,"Gold security event: TAMPER_DETECTED");
        yield return null; yield return null;
        Assert.AreEqual("TAMPER_DETECTED",state.text); Assert.IsFalse(button.interactable);
        Assert.AreEqual("300",trusted.text); Assert.AreEqual("300",observed.text);
        StringAssert.Contains("Observed  9999",details.text);
        managerType.GetMethod("OnClickEarn").Invoke(manager,null);
        Assert.AreEqual(300,managerType.GetField("fakeGold_Trap").GetValue(manager));
        Assert.IsTrue(File.Exists(Path.Combine(dir,"event.jsonl")));
        Assert.AreEqual(1,File.ReadAllLines(Path.Combine(dir,"event.jsonl")).Length);
    }
}
#endif
