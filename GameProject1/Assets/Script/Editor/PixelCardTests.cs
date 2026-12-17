using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

public class PixelCardTests
{
    [Test]
    public void AllCardFacesHaveLegibleNamesAndDistinctCategories()
    {
        var ui = PixelUITheme.Current.FrameSprite;
        var cardFrame = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CardArt/RoundedCardFrame.asset");
        Assert.IsNotNull(cardFrame);
        Assert.AreEqual(ui.texture, cardFrame.texture);
        Assert.AreEqual(ui.rect, cardFrame.rect);
        Assert.AreEqual(ui.border, cardFrame.border);
        Assert.AreEqual(160f, cardFrame.pixelsPerUnit);

        var enemyIcons = new HashSet<Sprite>();
        var names = new HashSet<string>();
        var colors = new Dictionary<string, Color>();
        var paths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefab", "Assets/Resources/EndingCards", "Assets/Resources/EnemyFaces" })
            .Select(AssetDatabase.GUIDToAssetPath).Where(p => !p.EndsWith("/Shadow.prefab"));
        foreach (var path in paths)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var face = prefab.transform.Find("Card_Alt1_Front");
            Assert.IsNotNull(face, path);
            var frame = face.GetComponent<SpriteRenderer>();
            Assert.AreEqual(cardFrame, frame.sprite, path);
            Assert.AreEqual(new Vector2(1f, 1.36f), frame.size, path);
            Assert.AreEqual(SpriteDrawMode.Sliced, frame.drawMode, path);
            Assert.AreEqual(Vector3.one, face.localScale, path);
            var icon = face.Find("Item").GetComponent<SpriteRenderer>();
            Assert.IsNotNull(icon.sprite, path);
            if (prefab.GetComponent<EnemyCombatStats>())
                Assert.IsTrue(enemyIcons.Add(icon.sprite), "Duplicate enemy art on " + path);
            var label = face.Find("Card name").GetComponent<TextMeshPro>();
            Assert.IsFalse(string.IsNullOrWhiteSpace(label.text), path);
            Assert.IsFalse(label.enableWordWrapping, path);
            var plate = face.Find("Nameplate/Enamel").GetComponent<SpriteRenderer>();
            Assert.IsNotNull(plate.sprite, path);
            if (prefab.TryGetComponent<CardIdentity>(out var identity))
                Assert.AreEqual(EndingCatalog.Name(identity.cardId), label.text, path);
            if (prefab.GetComponent<EnemyCombatStats>() || prefab.GetComponent<ResidentCombatStats>())
            {
                Assert.IsNotNull(face.Find("Health")?.GetComponent<TextMeshPro>(), path);
                Assert.IsNotNull(face.Find("Attack")?.GetComponent<TextMeshPro>(), path);
            }
            Assert.IsNotNull(face.GetComponent<UnityEngine.Rendering.SortingGroup>(), path);
            Assert.Greater(icon.sortingOrder, frame.sortingOrder, path);
            Assert.Greater(plate.sortingOrder, face.Find("Nameplate").GetComponent<SpriteRenderer>().sortingOrder, path);
            Assert.Greater(label.GetComponent<Renderer>().sortingOrder, plate.sortingOrder, path);
            if (colors.ContainsKey(label.text)) Assert.AreEqual(colors[label.text], plate.color, path);
            names.Add(label.text);
            colors[label.text] = plate.color;
        }
        foreach (CardId id in Enum.GetValues(typeof(CardId)))
            Assert.IsTrue(names.Contains(EndingCatalog.Name(id)), id.ToString());
        var categories = new[]
        {
            "목재 돌 철광맥 금광맥 철광석 금광석 철괴 금괴 강철 숯 벽돌 나무 바나나나무 딸기나무 바위 나뭇가지 판자 약초".Split(' '),
            "집 용광로 제재소 벽돌공장 주방 무기고 벌목장 채석장 농장 창고 숯가마 의무소 봉화대".Split(' '),
            "바나나 딸기 곡물 빵 치료약".Split(' '),
            new[] { "목검", "철검", "강철검", "창", "도끼", "전투 망치", "목재 방어구", "철 방어구", "강철 방어구" },
            CardPackCatalog.All.Select(p => p.Label).ToArray(),
            new[] { "주민" },
            new[] { "쥐", "뱀", "박쥐", "멧돼지", "늑대", "약탈자", "호위병", "약탈자 대장" }
        };
        foreach (var group in categories)
            Assert.AreEqual(1, group.Select(name => colors[name]).Distinct().Count(), group[0]);
        Assert.AreEqual(categories.Length, categories.Select(group => colors[group[0]]).Distinct().Count());
    }
}
