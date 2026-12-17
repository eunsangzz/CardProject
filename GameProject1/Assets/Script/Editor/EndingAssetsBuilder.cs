using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Bake the same world-space artwork for the scene factory, Resources and enemy spawns.
// Sort each face as a unit so overlapping cards cannot interleave their decorations or labels.
public static class EndingAssetsBuilder
{
    const string Pack = "Assets/ClassicPixelRPGUI/Artwok/";
    const string Cards = "Assets/Resources/EndingCards";
    const string Enemies = "Assets/Resources/EnemyFaces";
    const string Front = "Card_Alt1_Front";

    [MenuItem("Tools/Card Project/Build Ending Card Assets")]
    public static void Build()
    {
        Directory.CreateDirectory(Cards);
        Directory.CreateDirectory(Enemies);
        AssetDatabase.Refresh();
        foreach (CardId id in Enum.GetValues(typeof(CardId)))
        {
            if (!EndingCatalog.IsExpansion(id) && !EndingCatalog.IsEquipment(id)) continue;
            string path = $"{Cards}/{id}.prefab";
            if (!File.Exists(path)) CreateCard(id, path);
        }
        foreach (string file in Directory.GetFiles("Assets/Prefab", "*.prefab", SearchOption.AllDirectories)
                     .Concat(Directory.GetFiles(Cards, "*.prefab")))
        {
            string path = file.Replace('\\', '/');
            string key = Path.GetFileNameWithoutExtension(path);
            if (key == "woodshiled") key = nameof(CardId.WoodShield);
            if (!Enum.TryParse(key, out CardId id) && key != "RatEnemy" && key != "SnakeEnemy") continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool enemy = key == "RatEnemy" || key == "SnakeEnemy";
                if (enemy) Enemy(root, key, key == "RatEnemy" ? "쥐" : "뱀");
                else ApplyCard(root, id);
                if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException(path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        BuildEnemyFaces();
        AssetDatabase.SaveAssets();
    }

    public static void BuildEnemyFaces()
    {
        Directory.CreateDirectory(Enemies);
        AssetDatabase.Refresh();
        BuildEnemyFace("BatEnemy", "박쥐", 5, 2);
        BuildEnemyFace("BoarEnemy", "멧돼지", 10, 1);
        BuildEnemyFace("WolfEnemy", "늑대", 6, 3);
        BuildEnemyFace("DefaultEnemy", "약탈자", 8, 2);
        BuildEnemyFace(FinalEnemyView.GuardKind, "호위병", 20, 4);
        BuildEnemyFace(FinalEnemyView.BossKind, "약탈자 대장", 200, 12);
    }

    static void BuildEnemyFace(string kind, string title, int health, int attack)
    {
        string path = $"{Enemies}/{kind}.prefab";
        bool existing = File.Exists(path);
        var root = existing ? PrefabUtility.LoadPrefabContents(path)
            : new GameObject(kind, typeof(EnemyCombatStats), typeof(EnemyCardStatView));
        try
        {
            root.transform.localScale = Vector3.one * (kind == FinalEnemyView.BossKind ? 1.55f : 1.36f);
            if (!FinalEnemyView.IsFinalKind(kind))
            {
                if (!root.TryGetComponent<BoxCollider>(out var collider)) collider = root.AddComponent<BoxCollider>();
                collider.size = new Vector3(1, 1.36f, 1);
                if (!root.GetComponent<EnemyAI>()) root.AddComponent<EnemyAI>();
            }
            root.GetComponent<EnemyCombatStats>().Configure(health, attack);
            Enemy(root, kind, title);
            if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException(path);
        }
        finally
        {
            if (existing) PrefabUtility.UnloadPrefabContents(root);
            else Object.DestroyImmediate(root);
        }
    }

    static void CreateCard(CardId id, string path)
    {
        var card = PrefabUtility.LoadPrefabContents("Assets/Prefab/Prefab/Brick.prefab");
        try
        {
            card.name = id.ToString();
            card.tag = "Untagged";
            card.GetComponent<CardIdentity>().InitializeNew(id);
            ApplyCard(card, id);
            if (!PrefabUtility.SaveAsPrefabAsset(card, path)) throw new IOException(path);
        }
        finally { PrefabUtility.UnloadPrefabContents(card); }
    }

    static Color32 Plate(CardId id)
    {
        if (CardPackCatalog.Find(id) != null) return new Color32(28, 117, 117, 255);
        if (EndingCatalog.IsEquipment(id)) return new Color32(155, 71, 67, 255);
        switch (id)
        {
            case CardId.House: case CardId.Forge: case CardId.Timber: case CardId.Mine:
            case CardId.Kitchen: case CardId.Armory: case CardId.Farm: case CardId.Warehouse:
            case CardId.LoggingCamp: case CardId.Quarry:
            case CardId.CharcoalKiln: case CardId.Infirmary: case CardId.Beacon:
                return new Color32(52, 102, 148, 255);
            case CardId.Banana: case CardId.StrawBerry: case CardId.Bread: case CardId.Grain: case CardId.Medicine:
                return new Color32(65, 122, 69, 255);
            case CardId.Player: return new Color32(103, 76, 148, 255);
            default: return new Color32(163, 103, 40, 255);
        }
    }

    static Sprite Load(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path + ".png");
        if (!sprite) throw new FileNotFoundException(path);
        return sprite;
    }

    static Sprite CardFrame()
    {
        const string path = "Assets/CardArt/RoundedCardFrame.asset";
        var frame = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (frame) return frame;

        // Use the UI artwork at card scale without changing the canvas or card dimensions.
        var ui = PixelUITheme.Current.FrameSprite;
        frame = Sprite.Create(ui.texture, ui.rect, ui.pivot / ui.rect.size, 160f, 0, SpriteMeshType.FullRect, ui.border);
        frame.name = "RoundedCardFrame";
        AssetDatabase.CreateAsset(frame, path);
        return frame;
    }

    static Sprite Icon(CardId id)
    {
        switch (id)
        {
            case CardId.Mine: return Load("Assets/CardArt/BrickFactory");
            case CardId.Wood: return Load(Pack + "Icons/34_wood");
            case CardId.Stone: return Load(Pack + "Icons/33_stone");
            case CardId.IronIngot: return Load(Pack + "Icons/54_silverbar");
            case CardId.Herb: return Load(Pack + "Icons/37_leaf");
            case CardId.Medicine: return Load(Pack + "Icons/61_potion");
            case CardId.IronSword: return Load(Pack + "Icons/38_sword");
            case CardId.SteelSword: return Load(Pack + "Icons/39_sword");
            case CardId.WoodShield: return Load(Pack + "Icons/42_shield");
            case CardId.IronShield: return Load(Pack + "Icons/43_shield");
            case CardId.SteelArmor: return Load(Pack + "Icons/05_chest");
            default: return Load("Assets/CardArt/" + id);
        }
    }

    public static void ApplyCard(GameObject root, CardId id)
    {
        if (root.TryGetComponent<CardIdentity>(out var identity)) identity.cardId = id;
        float size = CardPackCatalog.Find(id) != null ? .79f : id == CardId.Medicine ? .60f : id == CardId.SteelArmor ? .64f : .65f;
        bool resident = id == CardId.Player;
        Face(root, EndingCatalog.Name(id), Icon(id), Plate(id), size, resident, false, false);
        // Legacy equipment colliders covered several neighbouring cards.
        if (root.TryGetComponent<BoxCollider>(out var collider) && collider.size.x > 2f)
        {
            collider.center = Vector3.zero;
            collider.size = new Vector3(1, 1.36f, 1);
        }
    }

    static void Enemy(GameObject root, string kind, string title)
    {
        if (root.transform.localScale.x < 1f)
        {
            var collider = root.GetComponent<BoxCollider>();
            var footprint = Vector3.Scale(collider.size, root.transform.localScale);
            root.transform.localScale = Vector3.one * 1.32f;
            collider.size = footprint / 1.32f;
        }
        Sprite sprite = Load("Assets/CardArt/" + kind);
        Face(root, title, sprite, new Color32(151, 41, 68, 255), .62f, true, true, kind == FinalEnemyView.BossKind);
    }

    static void Face(GameObject root, string title, Sprite icon, Color color, float size, bool stats, bool enemy, bool boss)
    {
        foreach (string legacy in new[] { "Ending icon", "Ending card name" })
        {
            Transform old = root.transform.Find(legacy);
            if (old) Object.DestroyImmediate(old.gameObject);
        }
        if (root.TryGetComponent<SpriteRenderer>(out var oldFace)) Object.DestroyImmediate(oldFace);
        var front = root.transform.Find(Front);
        if (!front)
        {
            front = new GameObject(Front, typeof(RectTransform), typeof(SpriteRenderer)).GetComponent<RectTransform>();
            front.SetParent(root.transform, false);
        }
        // A legacy strawberry prefab stored its label and illustration directly in the face.
        foreach (var old in new[] { "Square", "GameObject" })
        {
            var child = front.Find(old);
            if (child) Object.DestroyImmediate(child.gameObject);
        }
        var cardSize = new Vector2(1, 1.36f);
        if (front is RectTransform rect) rect.sizeDelta = cardSize;
        front.localPosition = Vector3.zero;
        var frame = front.GetComponent<SpriteRenderer>();
        frame.sprite = CardFrame();
        frame.drawMode = SpriteDrawMode.Sliced;
        frame.size = cardSize;
        frame.color = Color.white;
        front.localScale = Vector3.one;
        front.localRotation = Quaternion.identity;

        float y = boss ? .304f : stats ? .243f : .157f;
        if (stats) size = boss ? .409f : .51f;
        Layer(front, "Illustration well", Load(Pack + "UI/Icon_Frame"), .847f, stats ? .633f : .82f, 0, stats ? .237f : .144f, .0005f);
        Vector2 dim = icon.bounds.size;
        dim *= size / Mathf.Max(dim.x, dim.y);
        Layer(front, "Icon shade", icon, dim.x, dim.y, .018f, y - .036f, .001f).color = new Color(0, 0, 0, .65f);
        Layer(front, "Item", icon, dim.x, dim.y, 0, y, .0015f);
        if (stats && !enemy)
        {
            // Match the portrait's pixel grid. Equipment extends beyond the shoulders.
            foreach (var gear in EquipmentCatalog.All)
            {
                var overlay = Load("Assets/CardArt/Resident" + gear.Card);
                Vector2 overlaySize = (Vector2)overlay.bounds.size * (dim.y / icon.bounds.size.y);
                var layer = Layer(front, gear.Card.ToString(), overlay, overlaySize.x, overlaySize.y,
                    0, y, gear.Armor != ArmorType.None ? .0016f : .0017f);
                layer.enabled = false;
            }
        }
        var plate = Layer(front, "Nameplate", Load(Pack + "UI/Title_frame_0m"), .95f, .319f, 0, -.421f, .002f);
        Layer(plate.transform, "Enamel", Load("Assets/CardArt/Enamel"), 1.01f, .19f, 0, -.025f, .00025f).color = color;
        Layer(front, "Crown", Load(Pack + "UI/Frame_title_dots"), .086f, .096f, 0, .587f, .0025f);
        Label(front, "Card name", title, 0, -.436f, .742f, .24f, 1.7f);
        if (stats)
        {
            Layer(front, "Health icon", Load("Assets/CardArt/Heart"), .125f, .125f, -.362f, -.185f, .002f);
            Layer(front, "Attack icon", Load(Pack + "Icons/39_sword"), .139f, .139f, .151f, -.185f, .002f);
            Label(front, "Health", "0", -.111f, -.18f, .378f, .196f, 1.45f);
            Label(front, "Attack", "0", .324f, -.18f, .196f, .196f, 1.45f);
            if (boss) Label(front, "Warning", "3회째 강타", 0, .043f, .717f, .14f, 1.12f);
            if (root.name == FinalEnemyView.GuardKind || boss)
            {
                Layer(front, "Health track", Load(Pack + "UI/Hp_frame_Empty"), .68f, .052f, 0, -.596f, .002f);
                Layer(front, "Health fill", Load(Pack + "UI/Hp_red_FIlled"), .68f, .052f, 0, -.596f, .0025f);
            }
        }
        if (!front.TryGetComponent<UnityEngine.Rendering.SortingGroup>(out var group))
            group = front.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
        group.sortingOrder = enemy ? 50 : 0;
        frame.sortingOrder = 0;
    }

    static SpriteRenderer Layer(Transform parent, string name, Sprite sprite, float w, float h, float x, float y, float depth)
    {
        var child = parent.Find(name);
        if (!child)
        {
            child = new GameObject(name, typeof(SpriteRenderer)).transform;
            child.SetParent(parent, false);
        }
        var renderer = child.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = Mathf.RoundToInt(depth * 10000f) + (parent.name == "Nameplate" ? 20 : 0);
        renderer.color = Color.white;
        child.localPosition = new Vector3(x, y, -depth);
        child.localScale = new Vector3(w / sprite.bounds.size.x, h / sprite.bounds.size.y, 1);
        return renderer;
    }

    static void Label(Transform parent, string name, string value, float x, float y, float w, float h, float maxSize)
    {
        var child = parent.Find(name);
        if (!child)
        {
            child = new GameObject(name, typeof(RectTransform), typeof(TextMeshPro)).transform;
            child.SetParent(parent, false);
        }
        var text = child.GetComponent<TextMeshPro>();
        text.rectTransform.anchoredPosition3D = new Vector3(x, y, -.003f);
        text.rectTransform.sizeDelta = new Vector2(w, h);
        text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/CookieRunFont_TTF/Regular SDF.asset");
        text.text = value;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1, .949f, .79f);
        text.enableWordWrapping = false;
        text.enableAutoSizing = true;
        text.fontSizeMin = .75f;
        text.fontSizeMax = text.fontSize = maxSize;
        text.ForceMeshUpdate(true);
        text.GetComponent<Renderer>().sortingOrder = 30;
    }
}
