using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CraftManager : MonoBehaviour
{
    [SerializeField] private CardSpawner spawner;
    private class Req
    {
        public System.Func<int> CurrentCount { get; }
        public int Need { get; }
        public int RemoveIndex { get; }

        public Req(System.Func<int> currnetCount, int need, int removeIndex)
        {
            CurrentCount = currnetCount;
            Need = need;
            RemoveIndex = removeIndex;
        }
    }

    private class ReservedMaterial
    {
        public GameObject Card { get; }
        public int RemoveIndex { get; }

        public ReservedMaterial(GameObject card, int removeIndex)
        {
            Card = card;
            RemoveIndex = removeIndex;
        }
    }

    private class CraftRecipe
    {
        public int WorkerCost { get; }
        public float Duration { get; }
        public CardId OutputCardId { get; }
        public System.Action OnSuccess { get; }
        public IReadOnlyList<Req> Requirements => _reqs;
        private readonly List<Req> _reqs;

        public CraftRecipe(int workerCost, float duration, CardId outputCardId,
            System.Action onSuccess,
            List<Req> requirements)
        {
            WorkerCost = workerCost;
            Duration = duration;
            OutputCardId = outputCardId;
            OnSuccess = onSuccess;
            _reqs = requirements;
        }

        public bool CanCraft()
        {
            for (int i = 0; i < _reqs.Count; i++)
                if (_reqs[i].CurrentCount() < _reqs[i].Need)
                    return false;
            return true;
        }

        public List<ReservedMaterial> ReserveMaterials(CardManager cardManager)
        {
            var reserved = new List<ReservedMaterial>();

            for (int i = 0; i < _reqs.Count; i++)
            {
                List<GameObject> cards = cardManager.FindAvailableCardsByIndex(
                    _reqs[i].RemoveIndex,
                    _reqs[i].Need);

                if (cards.Count < _reqs[i].Need)
                    return null;

                for (int u = 0; u < cards.Count; u++)
                    reserved.Add(new ReservedMaterial(cards[u], _reqs[i].RemoveIndex));
            }

            return reserved;
        }

        public void ConsumeMaterials(
            CardManager cardManager,
            List<ReservedMaterial> reserved)
        {
            for (int i = 0; i < reserved.Count; i++)
                cardManager.RemoveSpecificCard(
                    reserved[i].Card,
                    reserved[i].RemoveIndex);
        }
    }


    [Header("Legacy Prefabs")]
    [SerializeField, HideInInspector] private GameObject[] CraftCardSet = new GameObject[4];

    [Header("UI")]
    [SerializeField] private GameObject ErrorUi;
    [SerializeField] private GameObject CraftUI;

    [SerializeField] private GameObject CraftList;
    [SerializeField] private GameObject HouseCraftUI;
    [SerializeField] private GameObject ForgeCraftUi;
    [SerializeField] private GameObject TimberCraftUi;
    [SerializeField] private GameObject MineCraftUi;
    [SerializeField] private GameObject ArmoryCraftUi;

    [Header("Dependency")]
    [SerializeField] private CardManager _cardManager; //인스펙터 연결

    private Dictionary<string, CraftRecipe> _recipes;
    private Dictionary<string, GameObject> _categoryPanels;

    private void Awake()
    {
        var gd = DataController.instance.gameData;

        if (spawner == null)
            spawner = FindObjectOfType<CardSpawner>();

        if (_cardManager == null)
            _cardManager = FindObjectOfType<CardManager>();

        EnsureCraftingUiReferences();

        _categoryPanels = new Dictionary<string, GameObject> //추후 카드 추가시 여기에 추가
        {
            {"House", HouseCraftUI },
            { "Forge", ForgeCraftUi },
            { "Timber", TimberCraftUi },
            { "Mine",  MineCraftUi },
            { "Armory", ArmoryCraftUi },
        };

        _recipes = new Dictionary<string, CraftRecipe> // 제작 카드 레시피
        {
            {"HouseCraft", new CraftRecipe(
                workerCost: 1,
                duration: 60f,
                outputCardId: CardId.House,
                onSuccess: () => gd.Add(GameData.CardType.House, 1),
                requirements: new List<Req>
                {
                    new Req(() => DataController.instance.gameData.PanelCard, 3, removeIndex: 14),
                    new Req(() => DataController.instance.gameData.BrickCard, 3, removeIndex: 13),
                })
             },

             { "MineCraft", new CraftRecipe(
                  workerCost: 1,
                  duration: 15f,
                  outputCardId: CardId.Mine,
                  onSuccess: () => gd.Add(GameData.CardType.Mine, 1),
                  requirements: new List<Req>
                  {
                    new Req(() => DataController.instance.gameData.WoodCard, 1, removeIndex: 0),
                    new Req(() => DataController.instance.gameData.StoneCard, 3, removeIndex: 1),
                  })
            },

            // ForgeCraft: Branch 1 + Brick 2, 30초 후 CraftCardSet[1], ForgeCard++
            {
            "ForgeCraft", new CraftRecipe(
              workerCost: 1,
              duration: 30f,
              outputCardId: CardId.Forge,
              onSuccess: () => gd.Add(GameData.CardType.Forge, 1),
              requirements: new List<Req>
              {
                    new Req(() => DataController.instance.gameData.BranchCard, 1, removeIndex: 10),
                    new Req(() => DataController.instance.gameData.BrickCard, 2, removeIndex: 13),
              })
            },

            // TimberCraft: Wood 3 + Stone 1, 15초 후 CraftCardSet[2], TimberCard++
            {
            "TimberCraft", new CraftRecipe(
              workerCost: 1,
              duration: 15f,
              outputCardId: CardId.Timber,
              onSuccess: () => gd.Add(GameData.CardType.Timber, 1),
              requirements: new List<Req>
              {
                    new Req(() => DataController.instance.gameData.WoodCard, 3, removeIndex: 0),
                    new Req(() => DataController.instance.gameData.StoneCard, 1, removeIndex: 1),
              })
            },
            {
            "ArmoryCraft", new CraftRecipe(
              workerCost: 1,
              duration: 45f,
              outputCardId: CardId.Armory,
              onSuccess: () => gd.Add(GameData.CardType.Armory, 1),
              requirements: new List<Req>
              {
                    new Req(() => DataController.instance.gameData.BrickCard, 2, removeIndex: 13),
                    new Req(() => DataController.instance.gameData.PanelCard, 2, removeIndex: 14),
                    new Req(() => DataController.instance.gameData.IronIngotCard, 1, removeIndex: 11),
              })
            },
        };

    }

    public void CardCraft()
    {
        if (!GameTimeController.CanStartWork)
        {
            SetActiveIfExists(ErrorUi, true);
            return;
        }

        var gd = DataController.instance.gameData;

        GameObject selected = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        if (selected == null)
            return;

        string btnt = selected.name;

        if (btnt == "Kitchen")
        {
            TryCraftKitchenInstant();
            return;
        }
        if (gd.Woker == 0)
        {
            SetActiveIfExists(ErrorUi, true);
            return;
        }

        if (_cardManager == null)
        {
            SetActiveIfExists(ErrorUi, true);
            return;
        }

        if (!_recipes.TryGetValue(btnt, out var recipe))
            return;

        if (!recipe.CanCraft())
        {
            SetActiveIfExists(ErrorUi, true);
            return;
        }

        List<ReservedMaterial> reserved = recipe.ReserveMaterials(_cardManager);
        if (reserved == null || reserved.Count == 0)
        {
            SetActiveIfExists(ErrorUi, true);
            return;
        }

        var workCards = new List<GameObject>();
        for (int i = 0; i < reserved.Count; i++)
            workCards.Add(reserved[i].Card);

        if (!CardWorkService.TryBeginWork(
            workCards,
            recipe.WorkerCost,
            recipe.Duration,
            out CardWorkService.WorkHandle workHandle))
        {
            SetActiveIfExists(ErrorUi, true);
            return;
        }

        Vector3 outputPosition = workHandle.AnchorPosition;

        StartCoroutine(CraftRoutine(
            recipe,
            reserved,
            outputPosition,
            workHandle));
    }

    public bool TryStartWorkFromStack(IList<GameObject> stackCards)
    {
        if (!GameTimeController.CanStartWork)
            return false;

        if (stackCards == null || stackCards.Count == 0)
            return false;

        if (_recipes == null)
            return false;

        var gd = DataController.instance.gameData;
        Dictionary<CardId, int> counts = CountCardsById(stackCards);
        List<GameObject> residents = FindCardsById(stackCards, CardId.Player);

        foreach (KeyValuePair<string, CraftRecipe> pair in _recipes)
        {
            CraftRecipe recipe = pair.Value;
            if (residents.Count != recipe.WorkerCost ||
                gd.Woker < recipe.WorkerCost ||
                !DoesStackExactlyMatchRecipe(counts, recipe))
            {
                continue;
            }

            if (!TryTakeRecipeMaterialsFromStack(
                stackCards,
                recipe,
                out List<ReservedMaterial> reserved,
                out List<GameObject> workCards))
            {
                continue;
            }

            Coroutine routine = null;
            CardWorkService.WorkHandle handle;
            System.Action onCancel = () =>
            {
                if (routine != null)
                    StopCoroutine(routine);

                gd.AddWorker(recipe.WorkerCost);
                RecalcSafe();
            };

            if (!CardWorkService.TryBeginStackWork(
                residents,
                workCards,
                recipe.Duration,
                canCancel: true,
                onCancel,
                out handle))
            {
                continue;
            }

            Vector3 outputPosition = handle.AnchorPosition;

            gd.AddWorker(-recipe.WorkerCost);
            routine = StartCoroutine(CraftRoutine(
                recipe,
                reserved,
                outputPosition,
                handle,
                workerAlreadyReserved: true));

            return true;
        }

        return _cardManager != null &&
            _cardManager.TryStartCommandFromStack(stackCards);
    }

    private IEnumerator CraftRoutine(
        CraftRecipe recipe,
        List<ReservedMaterial> reserved,
        Vector3 outputPosition,
        CardWorkService.WorkHandle workHandle,
        bool workerAlreadyReserved = false)
    {
        int version = GameplayEvents.SessionVersion;
        var gd = DataController.instance.gameData;

        if (!workerAlreadyReserved)
            gd.AddWorker(-recipe.WorkerCost);

        SetActiveIfExists(CraftUI, false);
        HideAllCategoryPanels();

        WorkExecution.Instance.BeginCraft(recipe.OutputCardId, recipe.Duration, workHandle,
            reserved.ConvertAll(item => item.Card));
        yield break;
    }

    public void CraftUi()
    {
        if (!GameplayAccess.CanStartDayAction) return;
        GameObject clickObject = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        if (clickObject == null)
            return;

        SetActiveIfExists(CraftList, false);
        HideAllCategoryPanels();

        if (_categoryPanels.TryGetValue(clickObject.name, out var panel) && panel != null)
            panel.SetActive(true);
    }

    public void backspaceBtn()
    {
        if (!GameplayAccess.CanStartDayAction) return;
        SetActiveIfExists(CraftList, true);
        HideAllCategoryPanels();
    }

    public void ErrorClose()
    {
        SetActiveIfExists(ErrorUi, false);
    }

    private void HideAllCategoryPanels()
    {
        SetActiveIfExists(HouseCraftUI, false);
        SetActiveIfExists(ForgeCraftUi, false);
        SetActiveIfExists(TimberCraftUi, false);
        SetActiveIfExists(MineCraftUi, false);
        SetActiveIfExists(ArmoryCraftUi, false);
    }

    private void EnsureCraftingUiReferences()
    {
        if (CraftUI == null) return;

        CraftList = ResolveCraftingUiReference(CraftList, "CraftList", "RecipeCraftList");
        HouseCraftUI = ResolveCraftingUiReference(HouseCraftUI, "HouseCraft");
        ForgeCraftUi = ResolveCraftingUiReference(ForgeCraftUi, "ForgeCraft");
        TimberCraftUi = ResolveCraftingUiReference(TimberCraftUi, "TimberCraft");
        MineCraftUi = ResolveCraftingUiReference(MineCraftUi, "MineCraft");
        ArmoryCraftUi = ResolveCraftingUiReference(ArmoryCraftUi, "ArmoryCraft");

        bool showArmoryFallback = CraftList == null && ArmoryCraftUi == null;

        if (ArmoryCraftUi == null)
            ArmoryCraftUi = CreateArmoryCraftFallbackPanel();

        WireCraftButton(ArmoryCraftUi, "ArmoryCraft");

        if (showArmoryFallback && ArmoryCraftUi != null)
            ArmoryCraftUi.SetActive(true);
    }

    private GameObject ResolveCraftingUiReference(
        GameObject current,
        params string[] names)
    {
        if (current != null)
            return current;

        for (int i = 0; i < names.Length; i++)
        {
            Transform found = FindDescendant(CraftUI.transform, names[i]);
            if (found != null)
                return found.gameObject;
        }

        return null;
    }

    private GameObject CreateArmoryCraftFallbackPanel()
    {
        Transform parent = ResolveCraftPanelParent();
        if (parent == null) return null;

        GameObject panel = new GameObject("ArmoryCraft", typeof(RectTransform), typeof(Image), typeof(Button));
        panel.transform.SetParent(parent, false);

        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(220f, 80f);

        Image image = panel.GetComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.85f);

        GameObject label = new GameObject("Label", typeof(RectTransform), typeof(Text));
        label.transform.SetParent(panel.transform, false);

        RectTransform labelRect = label.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        Text text = label.GetComponent<Text>();
        text.text = "Armory Craft";
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.black;
        text.fontSize = 24;
        text.raycastTarget = false;
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        PixelUITheme.Current.Style(panel.GetComponent<Button>());
        panel.SetActive(false);
        return panel;
    }

    private Transform ResolveCraftPanelParent()
    {
        if (ForgeCraftUi != null) return ForgeCraftUi.transform.parent;
        if (HouseCraftUI != null) return HouseCraftUI.transform.parent;
        if (TimberCraftUi != null) return TimberCraftUi.transform.parent;
        if (MineCraftUi != null) return MineCraftUi.transform.parent;
        return CraftUI != null ? CraftUI.transform : null;
    }

    private void WireCraftButton(GameObject panel, string buttonName)
    {
        if (panel == null) return;

        Button button = null;
        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].gameObject.name == buttonName)
            {
                button = buttons[i];
                break;
            }
        }

        if (button == null && buttons.Length > 0)
            button = buttons[0];

        if (button == null)
            button = panel.GetComponent<Button>();

        if (button == null) return;

        button.gameObject.name = buttonName;
        button.onClick.RemoveListener(CardCraft);
        button.onClick.AddListener(CardCraft);
    }

    private static Transform FindDescendant(Transform root, string childName)
    {
        if (root == null) return null;

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child != root && child.name == childName)
                return child;
        }

        return null;
    }

    private bool SpawnCraftOutput(CardId id, Vector3? preferredPosition = null)
    {
        var gd = DataController.instance.gameData;
        gd.EnsureRuntimeDefaults();

        if (spawner == null) return false;

        var go = spawner.Spawn((int)id);
        if (go == null) return false;

        Vector3 position = preferredPosition ?? GetRandomSpawnPos();
        position.z = 0f;
        go.transform.SetPositionAndRotation(position, Quaternion.identity);
        go.name = id.ToString();
        gd.Card.Add(go);
        RecalcSafe();
        return true;
    }

    private void SpawnCraftOutput(int prefabIndex)
    {
        var gd = DataController.instance.gameData;
        gd.EnsureRuntimeDefaults();

        if (prefabIndex < 0 || prefabIndex >= CraftCardSet.Length) return;
        if (spawner == null) return;

        Vector3 pos = GetRandomSpawnPos();

        //이름을 id로 변환해서 spawn
        //TODO 이름기반을 id기반으로 전부 변경하기
        var prefabName = CraftCardSet[prefabIndex] != null ? CraftCardSet[prefabIndex].name : null;
        if (string.IsNullOrEmpty(prefabName)) return;

        CardId id;
        switch (prefabName)
        {
            case "House": id = CardId.House; break;
            case "Forge": id = CardId.Forge; break;
            case "Timber": id = CardId.Timber; break;
            case "Mine": id = CardId.Mine; break;
            default:
                // 여기 걸리면 CraftCardSet 프리팹 이름이 enum이랑 다르다는 뜻
                Debug.LogError($"[CraftManager] Unknown craft output prefab name: {prefabName}");
                return;
        }

        var go = spawner.Spawn((int)id);
        if (go == null) return;

        go.transform.SetPositionAndRotation(pos, Quaternion.identity);
        go.name = prefabName;

        gd.Card.Add(go);
        RecalcSafe();
    }

    private Vector3 GetRandomSpawnPos()
    {
        var gd = DataController.instance.gameData;
        gd.EnsureRuntimeDefaults();
        return CardSpawnPositionFinder.FindAvailablePosition(gd.Card);
    }

    private void TryCraftKitchenInstant()
    {
        var gd = DataController.instance.gameData;

        if(gd.WoodCard >= 2 && gd.StoneCard >= 2 && gd.IronIngotCard >= 2)
        {
            var materials = new List<GameObject>();
            foreach (int index in new[] { 0, 1, 11 })
            {
                var available = _cardManager.FindAvailableCardsByIndex(index, 2);
                if (available.Count < 2) { SetActiveIfExists(ErrorUi, true); return; }
                materials.AddRange(available);
            }
            if (!_cardManager.TrySpawnInventoryCard(CardId.Kitchen)) return;
            foreach (var material in materials)
                if (_cardManager.TryGetCardIndexForCard(material, out int index)) _cardManager.RemoveSpecificCard(material, index);
            RecalcSafe();
            GameplayEvents.RaiseWorkCompleted(new WorkResult("Craft:Kitchen", new[] { CardId.Kitchen }));
        }
        else
        {
            SetActiveIfExists(ErrorUi, true);
        }
    }

    private void RecalcSafe()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.RecalculateTotals();
    }

    private bool TryTakeRecipeMaterialsFromStack(
        IList<GameObject> stackCards,
        CraftRecipe recipe,
        out List<ReservedMaterial> reserved,
        out List<GameObject> workCards)
    {
        reserved = new List<ReservedMaterial>();
        workCards = new List<GameObject>();

        for (int i = 0; i < recipe.Requirements.Count; i++)
        {
            Req requirement = recipe.Requirements[i];
            CardId id = IndexToCardId(requirement.RemoveIndex);
            int taken = 0;

            for (int u = 0; u < stackCards.Count && taken < requirement.Need; u++)
            {
                GameObject card = stackCards[u];
                if (card == null ||
                    reserved.Exists(material => material.Card == card) ||
                    !DoesCardMatch(card, id))
                {
                    continue;
                }

                reserved.Add(new ReservedMaterial(card, requirement.RemoveIndex));
                workCards.Add(card);
                taken++;
            }

            if (taken < requirement.Need)
                return false;
        }

        return true;
    }

    private static Dictionary<CardId, int> CountCardsById(IList<GameObject> cards)
    {
        var counts = new Dictionary<CardId, int>();

        for (int i = 0; i < cards.Count; i++)
        {
            GameObject card = cards[i];
            if (card == null ||
                !card.activeInHierarchy ||
                !card.TryGetComponent(out CardIdentity identity))
            {
                continue;
            }

            if (!counts.ContainsKey(identity.cardId))
                counts[identity.cardId] = 0;

            counts[identity.cardId]++;
        }

        return counts;
    }

    private static List<GameObject> FindCardsById(
        IList<GameObject> cards,
        CardId id)
    {
        var result = new List<GameObject>();

        for (int i = 0; i < cards.Count; i++)
        {
            GameObject card = cards[i];
            if (card != null &&
                card.activeInHierarchy &&
                card.TryGetComponent(out CardIdentity identity) &&
                identity.cardId == id)
            {
                result.Add(card);
            }
        }

        return result;
    }

    private static bool DoesStackExactlyMatchRecipe(
        Dictionary<CardId, int> actual,
        CraftRecipe recipe)
    {
        var expected = new Dictionary<CardId, int>
        {
            { CardId.Player, recipe.WorkerCost }
        };

        for (int i = 0; i < recipe.Requirements.Count; i++)
        {
            Req requirement = recipe.Requirements[i];
            CardId id = IndexToCardId(requirement.RemoveIndex);
            if (!expected.ContainsKey(id))
                expected[id] = 0;

            expected[id] += requirement.Need;
        }

        if (actual.Count != expected.Count)
            return false;

        foreach (KeyValuePair<CardId, int> pair in expected)
        {
            if (!actual.TryGetValue(pair.Key, out int count) ||
                count != pair.Value)
            {
                return false;
            }
        }

        return true;
    }

    private static bool DoesCardMatch(GameObject card, CardId id)
    {
        return card != null &&
            card.TryGetComponent(out CardIdentity identity) &&
            identity.cardId == id;
    }

    private static CardId IndexToCardId(int index)
    {
        switch (index)
        {
            case 0: return CardId.Wood;
            case 1: return CardId.Stone;
            case 2: return CardId.Tree;
            case 3: return CardId.Rock;
            case 4: return CardId.BananaTree;
            case 5: return CardId.Banana;
            case 6: return CardId.StrawBerry;
            case 7: return CardId.StrawBerryTree;
            case 8: return CardId.Iron;
            case 9: return CardId.Gold;
            case 10: return CardId.Branch;
            case 11: return CardId.IronIngot;
            case 12: return CardId.GoldIngot;
            case 13: return CardId.Brick;
            case 14: return CardId.Panel;
            case 15: return CardId.House;
            case 16: return CardId.Forge;
            case 17: return CardId.Timber;
            case 18: return CardId.Mine;
            case 19: return CardId.Kitchen;
            case 20: return CardId.Player;
            case 21: return CardId.Armory;
            default: return CardId.Wood;
        }
    }

    private static void SetActiveIfExists(GameObject target, bool active)
    {
        if (target != null)
            target.SetActive(active);
    }
}
