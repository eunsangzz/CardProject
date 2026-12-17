using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

public class TurnBattleManager : MonoBehaviour
{
    private const float ResidentHitChance = 0.8f;
    private const float EnemyHitChance = 0.6f;

    private static TurnBattleManager _instance;

    [SerializeField] private float cardSpacing = 1.65f;
    [SerializeField] private float rowDistance = 2.22f;
    [SerializeField] private float attackMoveDuration = 0.18f;
    [SerializeField] private float knockbackDistance = 0.25f;
    [SerializeField] private float turnDelay = 0.35f;
    [SerializeField] private float damagePopupDuration = 0.75f;
    [SerializeField] private float damagePopupRiseDistance = 0.4f;

    public static bool IsBattleRunning { get; private set; }

    public static TurnBattleManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<TurnBattleManager>();
                if (_instance == null)
                    _instance = new GameObject("TurnBattleManager")
                        .AddComponent<TurnBattleManager>();
            }

            return _instance;
        }
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
    }

    public static void ResetSession()
    {
        if (_instance != null)
        {
            _instance.StopAllCoroutines();
            _instance._state = new SavedBattle();
            SetResidentDragging(GetLivingResidents(), true);
            foreach (var enemy in GetLivingEnemies())
                enemy.GetComponent<EnemyAI>()?.LeaveBattle();
        }
        IsBattleRunning = false;
    }

    private void OnDestroy()
    {
        if (_instance != this) return;
        _instance = null;
        IsBattleRunning = false;
    }

    private SavedBattle _state = new SavedBattle();
    private Vector3 _attackerOrigin, _targetOrigin;
    public SavedBattle CaptureState() => SaveCopy.Of(_state);
    public void RestoreState(SavedBattle state)
    {
        StopAllCoroutines();
        _state = SaveCopy.Of(state);
        IsBattleRunning = state.running;
        if (!state.running) return;
        ArrangeForBattle(GetLivingResidents(), GetLivingEnemies());
        SetResidentDragging(GetLivingResidents(), false);
        CaptureAttackOrigins();
    }
    public void StartBattle()
    {
        if (IsBattleRunning || GameTimeController.IsSimulationPaused || GameplayAccess.IsGameOver || GameSaveController.IsRestoring) return;
        var residents = GetLivingResidents(); var enemies = GetLivingEnemies();
        if (residents.Count == 0 || enemies.Count == 0) return;
        _state = new SavedBattle { running = true,
            residents = residents.Select(r => r.GetComponent<CardIdentity>().UniqueId).ToList(),
            enemies = enemies.Select(e => e.SaveId).ToList() };
        IsBattleRunning = true;
        SetResidentDragging(residents, false);
        ArrangeForBattle(residents, enemies);
        GameSaveController.RequestSave();
    }
    private ResidentCombatStats Resident(string id) => GetLivingResidents().Find(r => r.GetComponent<CardIdentity>().UniqueId == id);
    private EnemyCombatStats Enemy(string id) => GetLivingEnemies().Find(e => e.SaveId == id);
    private Transform Actor(string id)
    {
        var resident = Resident(id); if (resident != null) return resident.transform;
        var enemy = Enemy(id); return enemy != null ? enemy.transform : null;
    }
    private void CaptureAttackOrigins()
    {
        var attacker = Actor(_state.attacker); var target = Actor(_state.target);
        if (attacker != null) _attackerOrigin = attacker.position;
        if (target != null) _targetOrigin = target.position;
    }
    private void Update() => Tick(Time.deltaTime, true);

    // The same turn state machine can advance without presentation for deterministic balance checks.
    internal void Tick(float elapsed, bool present)
    {
        if (!IsBattleRunning) return;
        if (GameplayAccess.IsGameOver) { EndBattle(GetLivingEnemies()); return; }
        if (!GameplayAccess.IsDaytime || GameTimeController.IsSimulationPaused || GameSaveController.IsRestoring) return;
        var residents = GetLivingResidents(); var enemies = GetLivingEnemies();
        if (residents.Count == 0 || enemies.Count == 0) { EndBattle(enemies); return; }
        if (_state.stage == 0)
        {
            var roster = _state.enemyTurn ? _state.enemies : _state.residents;
            if (_state.index >= roster.Count)
            {
                _state.enemyTurn = !_state.enemyTurn; _state.index = 0;
                if (!_state.enemyTurn)
                {
                    _state.residents = residents.Select(r => r.GetComponent<CardIdentity>().UniqueId).ToList();
                    _state.enemies = enemies.Select(e => e.SaveId).ToList();
                }
                return;
            }
            _state.attacker = roster[_state.index];
            if (Actor(_state.attacker) == null) { _state.index++; return; }
            if (_state.enemyTurn)
            {
                var target = residents[GameplayRandom.Range(0, residents.Count)];
                _state.target = target.GetComponent<CardIdentity>().UniqueId;
                _state.damage = Enemy(_state.attacker).NextAttackDamage();
            }
            else
            {
                _state.target = FindLowestHealthEnemy(enemies).SaveId;
                _state.damage = Resident(_state.attacker).AttackPower;
            }
            _state.hit = GameplayRandom.Value <= (_state.enemyTurn ? EnemyHitChance : ResidentHitChance);
            _state.stage = 1; _state.remaining = attackMoveDuration;
            CaptureAttackOrigins();
            GameSaveController.RequestSave();
            return;
        }
        _state.remaining = Mathf.Max(0, _state.remaining - elapsed);
        var actor = Actor(_state.attacker);
        if (present && actor != null && _state.stage == 1)
            actor.position = Vector3.Lerp(_attackerOrigin, _targetOrigin, 0.65f * (1 - _state.remaining / attackMoveDuration));
        if (present && _state.stage == 2)
        {
            float progress = 1 - _state.remaining / attackMoveDuration;
            if (actor != null) actor.position = Vector3.Lerp(Vector3.Lerp(_attackerOrigin, _targetOrigin, 0.65f), _attackerOrigin, progress);
            var target = Actor(_state.target);
            if (_state.hit && target != null)
                target.position = _targetOrigin + (_targetOrigin - _attackerOrigin).normalized * knockbackDistance * (1 - progress);
        }
        if (_state.remaining > 0) return;
        if (_state.stage == 1)
        {
            // Commit the damage and stage together, before another snapshot can be taken.
            _state.stage = 2; _state.remaining = attackMoveDuration;
            if (_state.hit)
            {
                var target = Actor(_state.target);
                if (_state.enemyTurn) Resident(_state.target)?.TakeDamage(_state.damage);
                else Enemy(_state.target)?.TakeDamage(_state.damage);
                if (present && target != null) ShowDamagePopup(target, _state.damage);
            }
            RemoveDeadEnemies(enemies); RemoveDeadResidents(residents);
            GameSaveController.RequestSave();
        }
        else if (_state.stage == 2)
        {
            if (actor != null) actor.position = _attackerOrigin;
            _state.stage = 3; _state.remaining = turnDelay;
        }
        else
        {
            _state.index++; _state.stage = 0;
        }
    }

    private void ArrangeForBattle(
        List<ResidentCombatStats> residents,
        List<EnemyCombatStats> enemies)
    {
        Vector3 center = Vector3.zero;
        for (int i = 0; i < residents.Count; i++)
            center += residents[i].transform.position;
        for (int i = 0; i < enemies.Count; i++)
            center += enemies[i].transform.position;
        center /= residents.Count + enemies.Count;

        PositionRow(enemies, center + Vector3.up * (rowDistance * 0.5f));
        PositionRow(residents, center + Vector3.down * (rowDistance * 0.5f));
    }

    private void PositionRow<T>(List<T> stats, Vector3 rowCenter)
        where T : Component
    {
        float startX = rowCenter.x - (stats.Count - 1) * cardSpacing * 0.5f;

        for (int i = 0; i < stats.Count; i++)
        {
            Transform card = stats[i].transform;
            card.position = new Vector3(startX + cardSpacing * i, rowCenter.y, card.position.z);

            var face = card.GetComponentInChildren<SortingGroup>();
            if (face) face.sortingOrder = 30 + i;
        }
    }

    private void ShowDamagePopup(Transform defender, int damage)
    {
        if (defender == null || damage <= 0)
            return;

        SpriteRenderer cardRenderer = GetCardSpriteRenderer(defender);
        Bounds cardBounds = cardRenderer != null
            ? cardRenderer.bounds
            : new Bounds(defender.position, Vector3.one);

        GameObject popupObject = new GameObject(
            "DamagePopup",
            typeof(RectTransform),
            typeof(TextMeshPro));

        TextMeshPro popupText = popupObject.GetComponent<TextMeshPro>();
        popupText.text = "-" + damage;
        popupText.fontStyle = FontStyles.Bold;
        popupText.alignment = TextAlignmentOptions.Center;
        popupText.color = new Color(0.95f, 0.12f, 0.08f, 1f);
        popupText.outlineColor = new Color32(255, 255, 255, 255);
        popupText.outlineWidth = 0.2f;
        popupText.fontSize = Mathf.Max(0.6f, cardBounds.size.y * 0.38f);
        popupText.enableWordWrapping = false;
        popupText.raycastTarget = false;
        popupText.rectTransform.sizeDelta = new Vector2(
            Mathf.Max(1.2f, cardBounds.size.x),
            Mathf.Max(0.7f, cardBounds.size.y * 0.35f));

        float popupZ = cardRenderer != null
            ? cardRenderer.transform.position.z - 0.35f
            : defender.position.z - 0.35f;
        popupObject.transform.position = new Vector3(
            cardBounds.center.x,
            cardBounds.center.y + cardBounds.size.y * 0.12f,
            popupZ);

        Renderer popupRenderer = popupObject.GetComponent<Renderer>();
        if (popupRenderer != null && cardRenderer != null)
        {
            popupRenderer.sortingLayerID = cardRenderer.sortingLayerID;
            popupRenderer.sortingOrder = cardRenderer.sortingOrder + 500;
        }

        StartCoroutine(AnimateDamagePopup(popupText));
    }

    private IEnumerator AnimateDamagePopup(TextMeshPro popupText)
    {
        if (popupText == null)
            yield break;

        Transform popupTransform = popupText.transform;
        Vector3 start = popupTransform.position;
        Vector3 end = start + Vector3.up * damagePopupRiseDistance;
        float duration = Mathf.Max(0.05f, damagePopupDuration);
        float elapsed = 0f;

        while (elapsed < duration && popupText != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            popupTransform.position = Vector3.Lerp(start, end, t);

            Color color = popupText.color;
            color.a = 1f - t;
            popupText.color = color;
            yield return null;
        }

        if (popupText != null)
            Destroy(popupText.gameObject);
    }

    private static SpriteRenderer GetCardSpriteRenderer(Transform card)
    {
        if (card == null)
            return null;

        SpriteRenderer[] renderers = card.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer spriteRenderer = renderers[i];
            if (spriteRenderer == null || spriteRenderer.sprite == null)
                continue;

            if (spriteRenderer.gameObject.name == "Shadow")
                continue;

            return spriteRenderer;
        }

        return null;
    }

    private static IEnumerator MoveTransform(
        Transform target,
        Vector3 from,
        Vector3 to,
        float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            target.position = Vector3.Lerp(from, to, t);
            yield return null;
        }

        target.position = to;
    }

    private static EnemyCombatStats FindLowestHealthEnemy(
        List<EnemyCombatStats> enemies)
    {
        EnemyCombatStats target = null;
        int lowestHealth = int.MaxValue;

        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyCombatStats enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;

            if (enemy.CurrentHealth < lowestHealth)
            {
                lowestHealth = enemy.CurrentHealth;
                target = enemy;
            }
        }

        return target;
    }

    private static List<ResidentCombatStats> GetLivingResidents()
    {
        var result = new List<ResidentCombatStats>();
        ResidentCombatStats[] residents = FindObjectsOfType<ResidentCombatStats>();
        for (int i = 0; i < residents.Length; i++)
        {
            if (residents[i] != null &&
                !residents[i].IsDead &&
                residents[i].gameObject.activeInHierarchy)
            {
                result.Add(residents[i]);
            }
        }

        return result.OrderBy(r => r.GetComponent<CardIdentity>().UniqueId).ToList();
    }

    private static List<EnemyCombatStats> GetLivingEnemies()
    {
        var result = new List<EnemyCombatStats>();
        EnemyCombatStats[] enemies = FindObjectsOfType<EnemyCombatStats>();
        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i] != null &&
                !enemies[i].IsDead &&
                enemies[i].gameObject.activeInHierarchy)
            {
                result.Add(enemies[i]);
            }
        }

        return result.OrderBy(e => e.SaveId).ToList();
    }

    private void RemoveDeadEnemies(List<EnemyCombatStats> enemies)
    {
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            EnemyCombatStats enemy = enemies[i];
            if (enemy == null || !enemy.IsDead) continue;

            enemies.RemoveAt(i);
            FinalBattleController.Ensure().State.enemiesDefeated++;
            GameData gd = DataController.instance.gameData;
            gd.EnemyCount = Mathf.Max(0, gd.EnemyCount - 1);
            Destroy(enemy.gameObject);
        }
    }

    private void RemoveDeadResidents(List<ResidentCombatStats> residents)
    {
        CardManager cardManager = FindObjectOfType<CardManager>();

        for (int i = residents.Count - 1; i >= 0; i--)
        {
            ResidentCombatStats resident = residents[i];
            if (resident == null || !resident.IsDead) continue;

            residents.RemoveAt(i);
            if (cardManager != null)
                cardManager.RemoveSpecificCard(resident.gameObject, 20);
            else
                resident.gameObject.SetActive(false);
        }
    }

    private void EndBattle(List<EnemyCombatStats> enemies)
    {
        if (!IsBattleRunning) return;
        SetResidentDragging(GetLivingResidents(), true);

        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyAI ai = enemies[i] != null
                ? enemies[i].GetComponent<EnemyAI>()
                : null;
            if (ai != null)
                ai.LeaveBattle();
        }

        IsBattleRunning = false;
        _state.running = false;

        if (GameManager.Instance != null)
            GameManager.Instance.RecalculateTotals();
        int residentsAlive = GetLivingResidents().Count;
        int enemiesAlive = GetLivingEnemies().Count;
        GameplayEvents.RaiseBattleFinished(new BattleResult(
            !GameplayAccess.IsGameOver && residentsAlive > 0 && enemiesAlive == 0,
            residentsAlive, enemiesAlive));
    }

    private static void SetResidentDragging(
        List<ResidentCombatStats> residents,
        bool enabled)
    {
        for (int i = 0; i < residents.Count; i++)
        {
            MouseDrag drag = residents[i] != null
                ? residents[i].GetComponent<MouseDrag>()
                : null;
            if (drag != null)
                drag.enabled = enabled;
            if (enabled && residents[i] != null)
            {
                var face = residents[i].GetComponentInChildren<SortingGroup>();
                if (face) face.sortingOrder = 0;
            }
        }
    }
}
