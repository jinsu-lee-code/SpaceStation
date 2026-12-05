using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Building;
using SpaceStation.Data;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 지구급 상징 모듈 항성 프리즘 정식 외형 (2026-12-05, Blender BlenderWork/Symbol/prism_builder.py):
    /// 프리팹에 모델이 붙었는지 · 모든 꼭짓점이 자기 칸 안인지 (바깥 경계 0.45, 이웃 칸이 있으면 넘어가도 됨) ·
    /// 꼭대기 해에 빛무리 · 빛살 (SunHaloFx)이 재질과 함께 연결됐는지.
    /// </summary>
    public class StellarPrismModelTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Modules/Evolved/PF_Evo_StellarPrism.prefab";
        private const string DataPath = "Assets/_Project/Data/Modules/Evolved/MD_Evo_StellarPrism.asset";

        [Test]
        public void Model_IsAttachedAndStaysInsideCells()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var data = AssetDatabase.LoadAssetAtPath<ModuleData>(DataPath);
            Assert.IsNotNull(prefab, "프리팹 없음");
            Assert.IsNotNull(data, "모듈 데이터 없음");
            Assert.IsNotNull(prefab.transform.Find("Model"), "외형 모델이 붙지 않음 (그레이박스 그대로)");
            var cells = new HashSet<Vector3Int>(data.CellOffsets);
            Assert.AreEqual(83, cells.Count);
            var root = prefab.transform;
            int checkedVerts = 0;
            var bad = new List<string>();
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null)
                    continue;
                var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    checkedVerts++;
                    var c = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
                    if (!cells.Contains(c))
                    {
                        bad.Add($"{mf.name} {p}");
                        break;
                    }
                    for (int ax = 0; ax < 3; ax++)
                    {
                        float off = p[ax] - c[ax];
                        if (Mathf.Abs(off) <= 0.45f)
                            continue;
                        var nb = c;
                        nb[ax] += off > 0f ? 1 : -1;
                        if (!cells.Contains(nb))
                            bad.Add($"{mf.name} {p}");
                    }
                    if (bad.Count > 0)
                        break;
                }
            }
            Assert.Greater(checkedVerts, 10000, "모델 꼭짓점이 너무 적음 (그레이박스?)");
            CollectionAssert.IsEmpty(bad, "칸 밖 꼭짓점");
        }

        [Test]
        public void Sun_HasHaloAndRays()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab);
            var fx = prefab.GetComponentInChildren<SunHaloFx>(true);
            Assert.IsNotNull(fx, "해 빛 연출 (SunHaloFx) 없음");
            var so = new SerializedObject(fx);
            Assert.IsNotNull(so.FindProperty("_haloMaterial").objectReferenceValue, "빛무리 재질 없음");
            Assert.IsNotNull(so.FindProperty("_rayMaterial").objectReferenceValue, "빛살 재질 없음");
            Assert.That(Vector3.Distance(so.FindProperty("_center").vector3Value, new Vector3(2f, 6f, 2f)), Is.LessThan(0.01f), "해 자리 = 기둥 맨 위 칸 가운데");
        }
    }
}
