using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A single workshop/expedition surface; all buttons call the same guarded gameplay APIs as tests.
public sealed class EndingUI : MonoBehaviour
{
    private RectTransform _canvas, _panel, _body;
    private GameObject _backdrop;
    private TMP_FontAsset _font;
    private TextMeshProUGUI _message, _heading;
    private readonly List<Action> _bindings = new List<Action>();
    private ResidentCombatStats _resident;
    private int _page;
    private FinalBattlePhase _lastPhase = (FinalBattlePhase)(-1);
    private bool _menu, _wasEnding;
    private float _nextRefresh, _endingAt;
    private Button _entry;
    private readonly Button[] _tabs = new Button[5];
    private const int RepairPage = 3;

    private void OnEnable() => GameplayEvents.WorkCompleted += RefreshArmorList;
    private void OnDisable() => GameplayEvents.WorkCompleted -= RefreshArmorList;
    private void RefreshArmorList(WorkResult result)
    {
        if (!_backdrop || !_backdrop.activeSelf || _page != RepairPage) return;
        if (result.ActionId == nameof(WoodArmorCommand) || result.ActionId == nameof(IronArmorCommand) ||
            result.Outputs.Any(id => EquipmentCatalog.Find(id) is EquipmentDefinition gear && gear.Armor != ArmorType.None))
            Open(RepairPage);
    }

    private void Start()
    {
        _menu = FindObjectOfType<GameManager>() == null;
        _font = Resources.Load<TutorialScenario>("Tutorial/FirstPlay")?.Font;
        var root = new GameObject("Village and Expedition", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false); _canvas = root.GetComponent<RectTransform>();
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; root.GetComponent<Canvas>().sortingOrder = 32400;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        _entry = Button(_canvas, _menu ? "최종전 이전 저장 불러오기" : "마을 공방 · 최종전", 0, 0, 330, 54,
            () => { if (_menu) GameSessionLauncher.RetryFinalBattle(); else Open(0); });
        var er = _entry.GetComponent<RectTransform>(); er.anchorMin = er.anchorMax = er.pivot = new Vector2(1, 0); er.anchoredPosition = new Vector2(-36, 26);
        if (_menu) return;
        _backdrop = Panel(_canvas, "Workshop backdrop", Color.clear).gameObject;
        Stretch(_backdrop.GetComponent<RectTransform>());
        _panel = Panel(_backdrop.transform, "Workshop", new Color(.065f,.105f,.115f,.99f));
        _panel.anchorMin = _panel.anchorMax = _panel.pivot = Vector2.one * .5f; _panel.sizeDelta = new Vector2(1180, 860);
        PixelUITheme.Current.Frame(_panel, 1f);
        _heading = Label(_panel, "마을 공방", 30, 32, 24, 1000, 50);
        string[] tabs = { "건설", "생산 · 장비 제작", "주민 장비 · 치료", "방어구 수리", "봉화대 · 최종전" };
        for (int i = 0; i < tabs.Length; i++) { int page = i; _tabs[i] = Button(_panel, tabs[i], 32 + i * 225, 90, 215, 46, () => Open(page)); }
        Button(_panel, "닫기", 1040, 25, 108, 44, Close);
        _body = Panel(_panel, "Content", new Color(.09f,.14f,.15f)); Place(_body, 32, 154, 1116, 614);
        PixelUITheme.Current.Inset(_body);
        _heading.color = PixelUITheme.Gold;
        _message = Label(_panel, "", 18, 32, 786, 1116, 56);
        _backdrop.SetActive(false);
    }
    private void Update()
    {
        if (_entry == null) return;
        if (_menu) {
            if (Time.unscaledTime >= _nextRefresh) { _nextRefresh = Time.unscaledTime + 1; _entry.gameObject.SetActive(GameSaveController.CanRetryFinal(out _)); }
            return;
        }
        var final = FinalBattleController.Ensure();
        if (final.State.phase != _lastPhase) {
            _lastPhase = final.State.phase;
            if (_lastPhase == FinalBattlePhase.Intermission || _lastPhase == FinalBattlePhase.Defeated || (_lastPhase == FinalBattlePhase.Completed && !final.State.endingSeen)) Open(_lastPhase == FinalBattlePhase.Intermission ? 2 : 4);
            else if (_lastPhase == FinalBattlePhase.Guards || _lastPhase == FinalBattlePhase.Boss) _backdrop.SetActive(false);
        }
        bool ending = final.State.phase == FinalBattlePhase.Completed && !final.State.endingSeen;
        if (ending && !_wasEnding) { _endingAt = Time.unscaledTime; Open(4); }
        _wasEnding = ending;
        if (_backdrop.activeSelf && Time.unscaledTime >= _nextRefresh) {
            _nextRefresh = Time.unscaledTime + .25f;
            foreach (var binding in _bindings) binding();
        }
        _entry.interactable = !TurnBattleManager.IsBattleRunning && (!GameplayAccess.IsGameOver || final.State.phase == FinalBattlePhase.Defeated);
        _backdrop.GetComponent<Image>().color = ending ? Color.Lerp(new Color(0,0,0,.85f), new Color(.85f,.76f,.45f,.22f), Mathf.Clamp01((Time.unscaledTime-_endingAt)/2)) : new Color(0,0,0,.65f);
    }
    public void Open(int page)
    {
        if (_backdrop == null) return;
        _page = page; _backdrop.SetActive(true); _message.text = "";
        for (int i = 0; i < _tabs.Length; i++) PixelUITheme.Current.SetAccent(_tabs[i], i == page);
        _bindings.Clear();
        foreach (Transform child in _body) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        _heading.text = FinalBattleController.IsIntermission ? "호위대를 물리쳤습니다 · 출전 전 정비" : "작은 마을, 마지막 결전";
        if (page <= 1) Recipes(page == 0);
        else if (page == 2) Residents();
        else if (page == RepairPage) Repairs();
        else Expedition();
        foreach (var binding in _bindings) binding();
    }
    private void Close()
    {
        if (FinalBattleController.Instance.State.phase == FinalBattlePhase.Completed && !FinalBattleController.Instance.State.endingSeen) {
            if (!FinalBattleController.Instance.FinishEnding(false)) return;
        }
        _backdrop.SetActive(false);
    }
    private RectTransform ScrollContent(int height)
    {
        var viewport = Panel(_body, "Viewport", Color.clear); Stretch(viewport); viewport.gameObject.AddComponent<RectMask2D>();
        var content = Panel(viewport, "Rows", Color.clear); Place(content, 0, 0, 1090, height);
        var scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content;
        scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped;
        return content;
    }
    private void Recipes(bool buildings)
    {
        var recipes = EndingCatalog.Recipes.Where(r => r.IsBuilding == buildings).ToArray();
        var content = ScrollContent(recipes.Length * 100 + 70);
        Label(content, buildings ? "지원 건물은 선택입니다. 봉화대만 최종전 진입에 필요합니다." : "같은 작업장은 한 번에 하나의 작업을 진행합니다. 작업 카드의 취소 버튼으로 중단할 수 있습니다.", 18, 20, 8, 1040, 45);
        for (int i=0; i<recipes.Length; i++) {
            var r=recipes[i]; float y=65+i*100;
            var gear=EquipmentCatalog.Find(r.Output);
            var title=Label(content, EndingCatalog.Name(r.Output),22,20,y,800,32);
            Label(content,r.Description+(r.Station.HasValue?" · "+EndingCatalog.Name(r.Station.Value):""),17,20,y+34,810,52);
            var action=Button(content,"제작",854,y,210,76,()=>{ if(!EndingInventory.TryStart(r,out var reason)) _message.text=reason; else _message.text=EndingCatalog.Name(r.Output)+" 작업을 시작했습니다."; });
            _bindings.Add(()=>{ bool available=EndingInventory.CanStart(r,out var reason); action.interactable=available;
                action.GetComponentInChildren<TextMeshProUGUI>().text=available?"제작 시작":reason;
                title.text=EndingCatalog.Name(r.Output)+"  · 보유 "+EndingInventory.Count(r.Output)+(gear == null ? "" : "  · "+gear.Effect); });
        }
    }
    private void Residents()
    {
        var residents=EndingInventory.Cards(CardId.Player).Select(c=>c.GetComponent<ResidentCombatStats>()).Where(r=>r!=null&&!r.IsDead).ToArray();
        if (_resident==null || !residents.Contains(_resident)) _resident=residents.FirstOrDefault();
        var items = new[] { CardId.Medicine }.Concat(EquipmentCatalog.All.Select(gear => gear.Card)).ToArray();
        const int rowHeight = 43;
        int afterItems = 65 + items.Length * rowHeight + 10;
        var content=ScrollContent(Mathf.Max(614, residents.Length*85+90, afterItems+80));
        Label(content,"장비 카드를 주민 위에 놓거나 여기서 장착하세요. 기존 장비는 카드로 돌아옵니다.",20,20,12,1060,40);
        for(int i=0;i<residents.Length;i++) {
            var resident=residents[i]; int number=i+1;
            var button=Button(content,"",20,65+i*85,470,76,()=>{_resident=resident;});
            _bindings.Add(()=>{if(resident==null)return; PixelUITheme.Current.SetAccent(button, _resident==resident); button.GetComponentInChildren<TextMeshProUGUI>().text=
                (_resident==resident?"▶ ":"")+$"{resident.RoleName} {number} · 체력 {resident.CurrentHealth}/{resident.MaxHealth} · 공격 {resident.AttackPower}\n{ResidentCombatStats.GetWeaponName(resident.WeaponType)} · {EndingInventory.ArmorDescription(resident)}";});
        }
        for(int i=0;i<items.Length;i++) {
            var item=items[i];
            var gear = EquipmentCatalog.Find(item);
            var button=Button(content,"",520,65+i*rowHeight,550,rowHeight-3,()=>{
                if(!EndingInventory.TryUse(item,_resident,out var reason))_message.text=reason;else _message.text=EndingCatalog.Name(item)+" 사용 완료";});
            _bindings.Add(()=>{
                int count = EndingInventory.Count(item);
                var available = count > 0 ? EndingInventory.AvailableCard(item) : null;
                button.interactable = available != null && _resident != null;
                if (available && EndingInventory.TryGetArmor(available, out var armor) && armor.Remaining == 0)
                    button.interactable = false;
                var effect = gear == null ? "체력 12 회복" : EndingInventory.EquipmentEffect(gear, available);
                button.GetComponentInChildren<TextMeshProUGUI>().text=EndingCatalog.Name(item)+$" × {count} · {effect}";});
        }
        if(FinalBattleController.IsIntermission) {
            Button(content,"우두머리전 시작",520,afterItems,330,56,()=>FinalBattleController.Instance.StartBoss());
            Button(content,"전투 전으로",865,afterItems,205,56,ConfirmRetry);
        }
    }
    private void Repairs()
    {
        var targets = new List<(GameObject card, int number)>();
        int number = 0;
        foreach (var card in EndingInventory.Cards(CardId.Player))
        {
            number++;
            if (EndingInventory.TryGetArmor(card, out _)) targets.Add((card, number));
        }
        foreach (var gear in EquipmentCatalog.All.Where(g => g.Armor != ArmorType.None))
        {
            number = 0;
            foreach (var card in EndingInventory.Cards(gear.Card)) targets.Add((card, ++number));
        }

        var content = ScrollContent(Mathf.Max(614, 92 + targets.Count * 100));
        Label(content, "잃은 내구도 1~4마다 1골드가 듭니다. 파손된 방어구도 완전히 수리할 수 있습니다.", 19, 28, 10, 865, 48);
        var wallet = Label(content, "", 21, 875, 10, 188, 48);
        wallet.color = PixelUITheme.Gold;
        wallet.alignment = TextAlignmentOptions.MidlineRight;
        _bindings.Add(() => wallet.text = $"보유 {DataController.instance.gameData.gold}골드");
        var divider = Panel(content, "Divider", Color.white);
        Place(divider, 24, 63, 1042, 7);
        PixelUITheme.Current.Divider(divider.GetComponent<Image>());
        if (targets.Count == 0)
        {
            var empty = Label(content, "수리할 방어구가 없습니다.\n무기고에서 방어구를 제작해 보세요.", 23, 28, 210, 1040, 120);
            empty.alignment = TextAlignmentOptions.Center;
            return;
        }

        var factory = FindObjectOfType<CardFactory>();
        for (int i = 0; i < targets.Count; i++)
        {
            var (target, index) = targets[i];
            var resident = target.GetComponent<ResidentCombatStats>();
            var identity = target.GetComponent<CardIdentity>();
            var id = identity.UniqueId;
            EndingInventory.TryGetArmor(target, out var armor);
            var row = Panel(content, "Armor", new Color(1f, .85f, .65f, i % 2 == 0 ? .06f : .015f));
            Place(row, 24, 83 + i * 100, 1042, 94);
            var icon = Panel(row, "Icon", Color.white).GetComponent<Image>();
            Place(icon.rectTransform, 17, 14, 66, 66);
            icon.sprite = factory.GetPrefab((int)armor.Gear.Card).transform.Find("Card_Alt1_Front/Item").GetComponent<SpriteRenderer>().sprite;
            icon.preserveAspect = true;
            var title = Label(row, armor.Name, 23, 106, 8, 275, 40);
            title.color = PixelUITheme.Gold;
            var owner = Label(row, "", 18, 106, 47, 275, 36);
            var value = Label(row, "", 19, 379, 9, 340, 34);
            var track = Panel(row, "Durability", Color.white);
            Place(track, 379, 51, 337, 17);
            var fill = Panel(track, "Remaining", Color.white);
            Stretch(fill);
            PixelUITheme.Current.Progress(track.GetComponent<Image>(), fill.GetComponent<Image>());
            var action = Button(row, "수리", 753, 16, 266, 62, () =>
            {
                if (!target || identity.UniqueId != id || !EndingInventory.TryGetArmor(target, out var latest) ||
                    latest.Gear != armor.Gear || latest.Cost != armor.Cost) return;
                EndingInventory.TryRepair(target, out var message);
                _message.text = message;
                foreach (var refresh in _bindings) refresh();
            });
            var caption = action.GetComponentInChildren<TextMeshProUGUI>();
            _bindings.Add(() =>
            {
                if (!target || !target.activeInHierarchy || identity.UniqueId != id)
                { row.gameObject.SetActive(false); return; }
                action.interactable = EndingInventory.CanRepair(target, out var current, out var reason);
                armor = current;
                owner.text = resident ? $"착용 중  ·  {resident.RoleName} {index}" : $"보관 카드 {index}";
                value.text = $"내구도  {current.Remaining} / {current.Maximum}" + (current.Remaining == 0 ? "   ·   파손" : "");
                value.color = current.Remaining == 0 ? new Color(1, .55f, .4f) : PixelUITheme.Ink;
                fill.anchorMax = new Vector2(current.Maximum > 0 ? (float)current.Remaining / current.Maximum : 0, 1);
                caption.text = action.interactable ? $"수리  ·  {current.Cost}골드" : reason;
                PixelUITheme.Current.SetAccent(action, action.interactable);
            });
        }
    }

    private void Expedition()
    {
        var final=FinalBattleController.Ensure(); var state=final.State;
        var text=Label(_body,"",23,30,24,1055,370);
        if(state.phase==FinalBattlePhase.Completed) {
            text.text="우두머리가 쓰러지고, 마을에 아침이 찾아왔습니다.\n\n당신이 모은 작은 것들이, 모두를 지켜냈습니다.\n앞으로도 쉽지만은 않겠지만, 이제 우리는 함께입니다.\n\n"+
                $"클리어 {state.clearDay}일  ·  생존 주민 {state.clearResidents}명  ·  처치한 적 {state.clearKills}명\n\n마을은 계속됩니다. 일반 습격에 대비하세요.";
            Button(_body,"마을 계속하기",30,450,500,60,()=>{if(final.FinishEnding(false))Close();});
            Button(_body,"메인 메뉴",560,450,500,60,()=>final.FinishEnding(true)); return;
        }
        if(state.phase==FinalBattlePhase.Defeated) {
            text.text="마지막 전투에서 패배했습니다.\n\n전투 전의 주민·장비·재료는 안전하게 보관되어 있습니다.\n저장한 지점부터 다시 준비해 보세요.";
            var retry=Button(_body,"전투 전 저장부터 다시 시작",30,450,500,60,GameSessionLauncher.RetryFinalBattle);
            _bindings.Add(()=>{retry.interactable=GameSaveController.CanRetryFinal(out var message);if(!retry.interactable)_message.text=message;});
            Button(_body,"메인 메뉴",560,450,500,60,GameSessionLauncher.ReturnToMenu);return;
        }
        if(FinalBattleController.IsIntermission) {
            text.text="호위대를 물리쳤습니다.\n\n마을의 시간은 멈춰 있습니다.\n주민의 체력과 방어구 손상은 다음 전투까지 유지됩니다.\n치료약과 장비를 사용하거나 방어구 수리 탭에서 수리하세요.\n\n보스전에서 패배하면 호위전 시작 전으로 돌아갑니다.";
            Button(_body,"장비 · 치료",30,450,330,60,()=>Open(2));
            Button(_body,"우두머리전 시작",390,450,330,60,()=>final.StartBoss());
            Button(_body,"전투 전으로",750,450,330,60,ConfirmRetry);return;
        }
        _bindings.Add(()=>text.text="마을을 위협하는 약탈자 대장을 쓰러뜨리세요.\n\n"+
            $"봉화대 {EndingInventory.Count(CardId.Beacon)}/1 · 주민 {EndingInventory.Count(CardId.Player)}명 · 치료약 {EndingInventory.Count(CardId.Medicine)}개\n\n"+
            "권장: 건강한 주민 3~4명, 철·강철 장비, 치료약 2개\n호위병 3명을 물리친 뒤 정비하고 우두머리에게 도전합니다.\n\n출전 직전 자동 저장됩니다. 진행 중인 작업은 먼저 완료하거나 취소하세요.");
        var start=Button(_body,"최종전 시작",30,450,500,60,()=>{if(!final.TryStart(out var reason))_message.text=reason;else _backdrop.SetActive(false);});
        _bindings.Add(()=>{start.interactable=final.CanStart(out var reason);if(!start.interactable)_message.text=reason;});
        Button(_body,"주민 준비 확인",560,450,500,60,()=>Open(2));
        Button(_body,"상점 업그레이드",30,530,500,52,()=>{_message.text=EndingInventory.TryUpgradeShop()?"상점 업그레이드 완료":"1단계 30골드 · 2단계 60골드가 필요합니다.";});
    }
    private void ConfirmRetry() => SaveMenuOverlay.Confirm("현재 최종전 진행을 포기하고 출전 전 저장으로 돌아갑니다.",GameSessionLauncher.RetryFinalBattle,"전투 전으로");
    private RectTransform Panel(Transform parent,string name,Color color)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);go.GetComponent<Image>().color=color;return go.GetComponent<RectTransform>();
    }
    private TextMeshProUGUI Label(Transform parent,string text,int size,float x,float y,float w,float h)
    {
        var go=new GameObject("Text",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(parent,false);
        var label=go.GetComponent<TextMeshProUGUI>();label.text=text;label.font=_font;label.fontSize=size;label.color=PixelUITheme.Ink;label.raycastTarget=false;
        Place(label.rectTransform,x,y,w,h);return label;
    }
    private Button Button(Transform parent,string title,float x,float y,float w,float h,Action click)
    {
        var rect=Panel(parent,title,new Color(.22f,.29f,.25f));Place(rect,x,y,w,h);
        var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=rect.GetComponent<Image>();button.onClick.AddListener(()=>click());
        var text=Label(rect,title,19,9,4,w-18,h-8);text.alignment=TextAlignmentOptions.Center;text.enableAutoSizing=true;text.fontSizeMin=13;text.fontSizeMax=19;
        PixelUITheme.Current.Style(button, parent == _canvas || title == "최종전 시작" || title == "우두머리전 시작" || title == "마을 계속하기");
        return button;
    }
    private static void Place(RectTransform rect,float x,float y,float w,float h) {rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);}
    private static void Stretch(RectTransform rect) {rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;}
}
