using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

// Reproducible editor test entry point; results stay outside source control.
[InitializeOnLoad]
public static class SaveValidationRunner
{
    private const string DirectoryPath = "Library/SaveImplementation";
    private static readonly TestRunnerApi Api;
    static SaveValidationRunner()
    {
        Api = ScriptableObject.CreateInstance<TestRunnerApi>();
        Api.RegisterCallbacks(new Callbacks());
    }
    [MenuItem("Tools/Card Project/Validate Save and Continue")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(DirectoryPath);
        SessionState.SetBool("SaveValidationRunning", true);
        Api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode,
            testNames = new[] { "DayNightSystemTests", "TutorialProgressTests", "GameSaveStoreTests", "SaveContinueTests" } }));
    }
    private sealed class Callbacks : ICallbacks
    {
        public void RunStarted(ITestAdaptor testsToRun) { }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result)
        {
            if (!SessionState.GetBool("SaveValidationRunning", false) || result.Test.IsSuite) return;
            File.AppendAllText(DirectoryPath + "/progress.log", result.Test.FullName + ": " + result.ResultState + "\n" + result.Message + "\n");
        }
        public void RunFinished(ITestResultAdaptor result)
        {
            if (!SessionState.GetBool("SaveValidationRunning", false)) return;
            File.WriteAllText(DirectoryPath + "/results.xml", result.ToXml().OuterXml);
            SessionState.SetBool("SaveValidationRunning", false);
            Debug.Log($"Save validation: {result.PassCount} passed, {result.FailCount} failed. Results: {DirectoryPath}/results.xml");
        }
    }
}
