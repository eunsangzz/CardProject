using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// This scene only reads the save slot. A run starts after an explicit button action.
public sealed class StartMenuController : MonoBehaviour
{
    [SerializeField] private Button continueButton;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private TMP_Text summaryText;
    [SerializeField] private TMP_Text cardsText;
    [SerializeField] private GameObject detailsPanel;
    [SerializeField] private ScrollRect cardScroll;

    private void Start()
    {
        gameObject.AddComponent<EndingUI>();
        RefreshSaveInfo();
        if (GameSaveController.Status.StartsWith("불러오기 실패"))
            SaveMenuOverlay.ShowMessage(GameSaveController.Status);
    }
    private void OnApplicationFocus(bool focused) { if (focused && continueButton != null) RefreshSaveInfo(); }
    public void NewGame() => GameSessionLauncher.StartNewGame(false);
    public void ContinueGame() => GameSessionLauncher.ContinueGame();
    public void GuidedNewGame() => GameSessionLauncher.StartNewGame(true);
    public void Quit() => Application.Quit();
    public void ShowSaveDetails()
    {
        RefreshSaveInfo();
        detailsPanel.SetActive(true);
        Canvas.ForceUpdateCanvases();
        cardsText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, cardsText.preferredHeight + 24);
        cardScroll.verticalNormalizedPosition = 1;
    }
    public void CloseSaveDetails() => detailsPanel.SetActive(false);
    public void RefreshSaveInfo()
    {
        bool available = GameSaveController.ReadContinueInfo(out var save, out var message);
        continueButton.interactable = available;
        statusText.text = available ? (string.IsNullOrEmpty(message) ? "이어갈 수 있는 여정" : "백업에서 이어갈 수 있습니다")
            : save?.defeated == true ? "마무리된 여정" : "이어할 진행이 없습니다";
        if (save == null)
        {
            summaryText.text = GameSaveController.Store.Exists ? "저장 내용을 확인할 수 없습니다.\n\n" + message :
                "아직 이어갈 여정이 없습니다.\n처음부터 시작해 나만의 마을을 만들어 보세요.";
            cardsText.text = message;
            return;
        }
        string tutorial = "안내 없음";
        if (save.hasTutorial)
        {
            var scenario = Resources.Load<TutorialScenario>("Tutorial/FirstPlay");
            var progress = new TutorialProgress(); progress.RestoreState(save.tutorial.history);
            bool compatible = scenario != null && scenario.Version == save.tutorial.version;
            tutorial = compatible && progress.Current(scenario) == null ? "완료" : "건너뜀";
            if (save.tutorial.running)
            {
                tutorial = compatible
                    ? progress.Current(scenario)?.Title ?? "마지막 결과 확인" : "이전 버전 안내";
            }
        }
        string phase = save.defeated ? "게임 종료" : save.battle.running ? "전투 중" :
            save.day.phase == GamePhase.Daytime ? $"낮 · 남은 시간 {Math.Ceiling(save.day.remaining)}초" :
            save.day.phase == GamePhase.AwaitingSale ? "밤 · 카드 정리 중" : "밤 · 하루 정산 중";
        double minutes = Math.Floor(save.elapsedSeconds / 60);
        summaryText.text = $"{save.economy.Day}일 · {phase}\n\n" +
            $"골드  {save.economy.gold}       주민  {save.cards.Count(c => c.kind == CardId.Player)}명\n" +
            $"보유 카드  {save.cards.Count}장       진행 중 작업  {save.works.Count}개\n" +
            $"진행 시간  {Math.Floor(minutes / 60):0}시간 {minutes % 60:0}분\n" +
            $"튜토리얼  {tutorial}\n\n" +
            $"마지막 저장  {new DateTime(save.savedUtcTicks, DateTimeKind.Utc).ToLocalTime():yyyy.MM.dd  HH:mm}\n" +
            (available ? "이어하기는 일시정지 상태로 시작합니다." : message);
        if (available && !string.IsNullOrEmpty(message)) summaryText.text += "\n" + message;
        cardsText.text = $"보유 카드 · 총 {save.cards.Count}장\n\n" + string.Join("\n", save.cards.GroupBy(c => c.kind)
            .OrderBy(g => (int)g.Key).Select(g => $"{CardName(g.Key)}  × {g.Count()}")) +
            $"\n\n생존 적  {save.enemies.Count}명\n카드 묶음  {save.stacks.Count}개\n\n저장 파일\n{GameSaveController.Store.Path}";
    }
    private static string CardName(CardId id)
    {
        switch (id)
        {
            case CardId.Wood: return "목재"; case CardId.Stone: return "석재";
            case CardId.Iron: return "철광석"; case CardId.Gold: return "금광석";
            case CardId.Tree: return "나무"; case CardId.BananaTree: return "바나나나무";
            case CardId.Banana: return "바나나"; case CardId.StrawBerryTree: return "딸기나무";
            case CardId.StrawBerry: return "딸기"; case CardId.House: return "집";
            case CardId.Forge: return "용광로"; case CardId.Timber: return "제재소";
            case CardId.Mine: return "광산"; case CardId.Rock: return "바위";
            case CardId.Panel: return "판자"; case CardId.Brick: return "벽돌";
            case CardId.IronIngot: return "철괴"; case CardId.GoldIngot: return "금괴";
            case CardId.Branch: return "나뭇가지"; case CardId.Kitchen: return "주방";
            case CardId.Armory: return "무기고"; case CardId.Player: return "주민";
            case CardId.WoodShield: return "나무 방어구"; case CardId.IronShield: return "철 방어구";
            case CardId.WoodSword: return "목검"; case CardId.IronSword: return "철검";
            default: return EndingCatalog.Name(id);
        }
    }
}
