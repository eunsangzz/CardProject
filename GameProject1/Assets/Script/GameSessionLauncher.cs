using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameSessionLauncher
{
    public const string PlayScene = "Tuto";
    public const string StartScene = "StartScene";
    private static bool _forceTutorial;
    public static void StartNewGame(bool withTutorial)
    {
        if (GameSaveController.HasAnySave)
        {
            SaveMenuOverlay.Confirm("새 게임을 시작하면 기존 진행을 덮어씁니다.", () => BeginNew(withTutorial));
            return;
        }
        BeginNew(withTutorial);
    }
    private static void BeginNew(bool withTutorial)
    {
        _forceTutorial = withTutorial;
        GameSaveController.PrepareNew();
        SceneManager.LoadScene(PlayScene);
    }
    public static void ContinueGame()
    {
        if (GameSaveController.PrepareContinue()) SceneManager.LoadScene(PlayScene);
        else SaveMenuOverlay.ShowMessage(GameSaveController.Status);
    }
    public static void RetryFinalBattle()
    {
        if (GameSaveController.PrepareFinalRetry()) SceneManager.LoadScene(PlayScene);
        else SaveMenuOverlay.ShowMessage(GameSaveController.Status);
    }
    public static bool ConsumeTutorialRequest()
    {
        bool requested = _forceTutorial;
        _forceTutorial = false;
        return requested;
    }
    public static void ReturnToMenu()
    {
        if (GameSaveController.Instance != null)
            GameSaveController.Instance.SaveThen(() => SceneManager.LoadScene(StartScene));
        else SceneManager.LoadScene(StartScene);
    }
}

public static class TutorialPreferences
{
    public static string Key(int version) => "FirstPlayTutorial.v" + version + ".Status";
    public static bool ShouldAutoStart(int version) => PlayerPrefs.GetInt(Key(version), 0) == 0;
    public static void Finish(int version, bool skipped)
    {
        PlayerPrefs.SetInt(Key(version), skipped ? 2 : 1);
        PlayerPrefs.Save();
    }
}
