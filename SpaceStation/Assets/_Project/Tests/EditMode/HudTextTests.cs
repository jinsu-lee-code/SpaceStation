using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Data;
using SpaceStation.UI;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 휴대 패드의 자원 아이콘 키우기 (<see cref="HudText.BigIcons"/>, 2026-10-20),
    /// 건설 메뉴 툴팁 = 아이콘 + 짧은 값 칩 (<see cref="HudText.ModuleTooltip"/>, 피드백 "글이 너무 많다" 2026-11-29).
    /// </summary>
    public class HudTextTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        /// <summary>수경 농장 꼴: 1줄 = 이름 · 칸 · 비용 · 전력 수요, 2줄 = 생산 → 소비 · 식단 (예전 6줄 문장 → 2줄).</summary>
        [Test]
        public void ModuleTooltip_FarmLike_TwoChipLines()
        {
            var data = ScriptableObject.CreateInstance<ModuleData>();
            _created.Add(data);
            var so = new SerializedObject(data);
            so.FindProperty("_displayName").stringValue = "농장";
            var cells = so.FindProperty("_cellOffsets");
            cells.arraySize = 2;
            cells.GetArrayElementAtIndex(0).vector3IntValue = Vector3Int.zero;
            cells.GetArrayElementAtIndex(1).vector3IntValue = Vector3Int.right;
            SetAmounts(so.FindProperty("_buildCost"), (ResourceType.Metal, 60f));
            SetAmounts(so.FindProperty("_production"), (ResourceType.Food, 2f));
            SetAmounts(so.FindProperty("_consumption"), (ResourceType.Power, 5f), (ResourceType.Water, 1f));
            so.FindProperty("_foodKinds").intValue = (int)FoodKind.Vegetable;
            so.ApplyModifiedPropertiesWithoutUndo();

            string gap = HudText.ChipGap;
            Assert.AreEqual(
                $"<b>농장</b>  <color={HudText.Muted}>2칸</color>{gap}<sprite name=metal> 60{gap}<sprite name=power> -5\n"
                + $"<sprite name=food> +2/s{gap}<sprite name=water> -1/s{gap}<sprite name=need_diet> 채소",
                HudText.ModuleTooltip(data));
        }

        /// <summary>게임의 모든 모듈 (기본 · 진화 전부): 글꼴에 없는 "−" · "×" · "—" · "≈"가 없고, 긴 설명 괄호 문장이 없음 (줄마다 칩 4개 이하 · 줄 수 상한).</summary>
        [Test]
        public void ModuleTooltip_AllModules_ShortChipsOnly()
        {
            int checkedCount = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:ModuleData", new[] { "Assets/_Project/Data/Modules" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<ModuleData>(AssetDatabase.GUIDToAssetPath(guid));
                string text = HudText.ModuleTooltip(data);
                Assert.IsFalse(text.Contains("−") || text.Contains("×") || text.Contains("—") || text.Contains("≈"), $"{data.name}: '{text}'");
                Assert.IsFalse(text.Contains("비용:") || text.Contains("생산:") || text.Contains("소비:"), $"{data.name}: 예전 문장 머리말");
                string[] lines = text.Split('\n');
                Assert.LessOrEqual(lines.Length, 6, $"{data.name}: '{text}'");
                for (int i = 1; i < lines.Length; i++)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(lines[i]), data.name);
                    Assert.LessOrEqual(lines[i].Split(new[] { HudText.ChipGap }, System.StringSplitOptions.None).Length, 4, $"{data.name}: '{lines[i]}'");
                }
                checkedCount++;
            }
            Assert.Greater(checkedCount, 0);
        }

        private static void SetAmounts(SerializedProperty list, params (ResourceType Type, float Amount)[] amounts)
        {
            list.arraySize = amounts.Length;
            for (int i = 0; i < amounts.Length; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("Type").enumValueIndex = (int)amounts[i].Type;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("Amount").floatValue = amounts[i].Amount;
            }
        }

        [Test]
        public void BigIcons_WrapsEverySpriteOnly()
        {
            Assert.AreEqual("<size=150%><sprite name=metal></size> 20  <size=150%><sprite name=water></size> 5",
                HudText.BigIcons("<sprite name=metal> 20  <sprite name=water> 5"));
            Assert.AreEqual("<color=#FF5A5A><size=140%><sprite name=metal></size> 30</color>",
                HudText.BigIcons("<color=#FF5A5A><sprite name=metal> 30</color>", 140));
            Assert.AreEqual("무료", HudText.BigIcons("무료"));
            Assert.AreEqual("", HudText.BigIcons(""));
            Assert.IsNull(HudText.BigIcons(null));
            Assert.AreEqual("깨진 <sprite", HudText.BigIcons("깨진 <sprite")); // 닫는 > 없음 = 그대로
        }

        [Test]
        public void Amount_ShortensFromHundredThousand()
        {
            Assert.AreEqual("0", HudText.Amount(0f));
            Assert.AreEqual("350", HudText.Amount(349.6f));
            Assert.AreEqual("99999", HudText.Amount(99999f));
            Assert.AreEqual("100k", HudText.Amount(100000f));
            Assert.AreEqual("123k", HudText.Amount(123999f), "올림하면 실제보다 많아 보임");
            Assert.AreEqual("1234k", HudText.Amount(1234567f));
        }

        [Test]
        public void PlacementReason_ZoneReasonOnlyForOutsideZone()
        {
            var zone = new Zone { Reason = "파편 띠" };
            Assert.AreEqual("파편 띠", HudText.PlacementReason(Core.PlacementResult.OutsideZone, zone), "M-53 칸을 정하는 쪽 사유");
            Assert.AreEqual(HudText.PlacementReason(Core.PlacementResult.Occupied), HudText.PlacementReason(Core.PlacementResult.Occupied, zone));
            zone.Reason = "";
            Assert.AreEqual(HudText.PlacementReason(Core.PlacementResult.OutsideZone), HudText.PlacementReason(Core.PlacementResult.OutsideZone, zone), "사유가 비면 기본");
            Assert.AreEqual(HudText.PlacementReason(Core.PlacementResult.OutsideZone), HudText.PlacementReason(Core.PlacementResult.OutsideZone, null));
        }

        private sealed class Zone : Core.IBuildZone
        {
            public bool Allows(UnityEngine.Vector3Int cell) => false;
            public string Reason { get; set; }
        }
    }
}
