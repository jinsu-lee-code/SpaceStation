using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Data;
using UnityEditor;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 건설 칸 그림 (2026-11-30 사용자: "늦게 만든 기본 모듈들 건설 칸에 그림이 없음" — 14종이 비어 있었음):
    /// 모델이 있는 모듈은 모두 아이콘이 있어야 함. 비면 메뉴 SpaceStation/UI/Build Missing Module Thumbnails.
    /// </summary>
    public class ModuleIconTests
    {
        [Test]
        public void EveryModuleWithPrefab_HasBuildIcon()
        {
            var missing = new List<string>();
            int checkedCount = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:ModuleData", new[] { "Assets/_Project/Data/Modules" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<ModuleData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null || data.Prefab == null)
                    continue;
                checkedCount++;
                if (data.Icon == null)
                    missing.Add(data.name);
            }
            Assert.Greater(checkedCount, 0, "모듈 데이터를 찾지 못함");
            Assert.IsEmpty(missing, "건설 칸 그림 없음 (메뉴 SpaceStation/UI/Build Missing Module Thumbnails): " + string.Join(", ", missing));
        }
    }
}
