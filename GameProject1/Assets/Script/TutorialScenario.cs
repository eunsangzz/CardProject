using System;
using UnityEngine;

public enum TutorialStep
{
    Welcome, BuyTree, GatherWood, SellWood, BuyFood, GatherFood,
    GatherMaterials, CraftTimber, SurviveNight, WinBattle, Complete
}

public enum TutorialRequirement { Confirm, Purchase, Sale, Work, Materials, Night, Battle }
public enum TutorialTarget { None, Resident, Buy, Tree, Wood, Sell, BananaTree, Food, Materials, Craft, Timer, CardLimit, Enemies }

[Serializable]
public sealed class TutorialLesson
{
    public TutorialStep Step;
    public string Title;
    [TextArea(2, 6)] public string Body;
    public TutorialTarget Target;
    public TutorialRequirement Requirement;
    public CardId Card;
    public string ActionId;
}

[CreateAssetMenu(menuName = "Game/First Play Tutorial")]
public sealed class TutorialScenario : ScriptableObject
{
    public int Version = 1;
    public TMPro.TMP_FontAsset Font;
    public CardId[] GuidedPurchases = { CardId.Tree, CardId.BananaTree, CardId.Tree, CardId.Rock };
    public TutorialLesson[] Lessons = Array.Empty<TutorialLesson>();
    [TextArea] public string FirstNightTitle = "첫 번째 밤";
    [TextArea] public string FirstNightBody = "주민 {players}명에게 음식이 필요합니다.\n보유 음식 {food}개 / 필요 {players}개\n소비 후 음식 {remaining}개, 부족한 음식 {shortage}개\n부족한 만큼 주민이 사망합니다.";
    [TextArea] public string FirstEnemyTitle = "첫 번째 적이 나타났습니다";
    [TextArea] public string FirstEnemyBody = "적이 주민에게 닿으면 자동으로 번갈아 공격합니다.\n공격력만큼 피해를 주지만 빗나갈 수도 있습니다. 체력이 0이면 사망합니다.";
    public WeaponType FirstBattleWeapon = WeaponType.WoodSword;
    [TextArea] public string FirstBattleGiftBody = "{weapon} 1개 무료 지급 · 주민 1명 자동 장착\n공격력 {before} → {after} (+{bonus})\n안내 종료 후에도 무기는 유지됩니다.";
    [TextArea] public string FirstBattleContinueBody = "확인을 누르면 적 접근과 전투가 재개됩니다.";
    [TextArea] public string SaleBody = "보유 카드가 제한을 넘었습니다.\n강조된 판매 상태에서 필요 없는 카드를 팔아 제한을 맞추세요.\n이번 밤에 먹을 음식은 남겨두세요.";
}
