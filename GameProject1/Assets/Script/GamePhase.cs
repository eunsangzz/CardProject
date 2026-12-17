public enum GamePhase
{
    Daytime,
    NightStarting,
    AwaitingSale,
    Feeding,
    StartingNextDay,
    GameOver
}

// Shared entry-point guards. Player pause deliberately permits arranging cards.
public static class GameplayAccess
{
    public static bool IsGameOver =>
        DayNightManager.Instance != null && DayNightManager.Instance.Phase == GamePhase.GameOver;
    public static bool CanInteract => (IsDaytime || DayNightManager.Instance.Phase == GamePhase.AwaitingSale) &&
        !GameSaveController.IsRestoring && !GameTimeController.IsModalPaused &&
        (GameManager.Instance == null || !GameManager.Instance.IsResetting);
    public static bool IsDaytime => DayNightManager.Instance == null ||
        DayNightManager.Instance.Phase == GamePhase.Daytime;
    public static bool CanStartDayAction => CanInteract && IsDaytime && !FinalBattleController.FreezesVillage;
}
