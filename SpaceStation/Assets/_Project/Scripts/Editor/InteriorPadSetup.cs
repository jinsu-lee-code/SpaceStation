using System.Collections.Generic;
using SpaceStation.Data;
using SpaceStation.Interior;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 11-12 휴대 패드 연결 (메뉴 SpaceStation/Interior/Wire Pad): Blender `BlenderWork/Pad/pad_builder.py`가 내보낸
    /// `SM_InteriorPad.fbx`(재질 = FBX 색 그대로 URP Lit)를 InteriorMode의 패드 설정에 넣고 Main 씬 저장.
    /// 11-13: 홀로그램 모형용 모듈 메시(<see cref="PadHoloSet"/> — 면 + 각진 모서리 선) 굽기, 홀로그램 재질(URP Particles/Unlit 가산),
    /// 홀로그램 테마 아트(<see cref="HoloArtBuilder"/>)도 함께 만들어 연결.
    /// </summary>
    public static class InteriorPadSetup
    {
        private const string GameScene = "Assets/_Project/Scenes/Main.unity";
        private const string ModelPath = "Assets/_Project/Art/Models/Interior/SM_InteriorPad.fbx";
        private const string HoloSetPath = "Assets/_Project/Art/Models/Interior/PadHoloSet.asset";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/Interior";
        private const float SharpAngle = 38f;
        private const float MinEdge = 0.035f; // 칸 = 1 기준. 볼트 · 작은 홈은 작은 모형에서 잡음
        private const int HoloQueueOffset = 50; // 홀로그램 재질 = Transparent+50 (URP 오프셋 최대, 글자 재질 3100보다 앞)

        [MenuItem("SpaceStation/Interior/Wire Pad")]
        public static void Wire()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[InteriorPadSetup] 플레이 모드에서는 실행하지 않음");
                return;
            }
            var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (imp == null)
            {
                Debug.LogError("[InteriorPadSetup] 모델 없음: " + ModelPath);
                return;
            }
            if (imp.importAnimation || imp.animationType != ModelImporterAnimationType.None)
            {
                imp.importAnimation = false;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importCameras = false;
                imp.importLights = false;
                imp.SaveAndReimport();
            }
            var holoSet = BakeHoloSet(out string bakeLog);
            var fill = HoloMaterial("M_PadHoloFill", additive: true);
            var line = HoloMaterial("M_PadHoloLine", additive: false); // 가산이면 밝은 방 벽 앞에서 하얗게 타서 분류 색이 안 보임
            var art = HoloArtBuilder.Build();

            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != GameScene)
                scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var mode = Object.FindFirstObjectByType<InteriorMode>(FindObjectsInactive.Include);
            if (mode == null)
            {
                Debug.LogError("[InteriorPadSetup] InteriorMode 없음");
                return;
            }
            var so = new SerializedObject(mode);
            var tuning = so.FindProperty("_padTuning");
            tuning.FindPropertyRelative("Model").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            tuning.FindPropertyRelative("Holo").objectReferenceValue = holoSet;
            tuning.FindPropertyRelative("HoloFill").objectReferenceValue = fill;
            tuning.FindPropertyRelative("HoloLine").objectReferenceValue = line;
            var font = so.FindProperty("_font").objectReferenceValue as TMPro.TMP_FontAsset;
            if (font != null && art.Font != font)
            {
                art.Font = font;
                EditorUtility.SetDirty(art);
                AssetDatabase.SaveAssets();
            }
            so.FindProperty("_holoArt").objectReferenceValue = art;
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[InteriorPadSetup] 패드 모델 · 홀로그램 모형 · 테마 아트 연결\n" + bakeLog);
        }

        /// <summary>모듈마다 프리팹 메시를 원점 기준 한 메시(면)로 합치고 각진 모서리 선 메시를 만들어 한 에셋에 묶는다.</summary>
        public static PadHoloSet BakeHoloSet(out string log)
        {
            var set = AssetDatabase.LoadAssetAtPath<PadHoloSet>(HoloSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<PadHoloSet>();
                AssetDatabase.CreateAsset(set, HoloSetPath);
            }
            foreach (var sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(HoloSetPath))
            {
                if (sub is Mesh)
                    Object.DestroyImmediate(sub, true);
            }
            var entries = new List<PadHoloSet.Entry>();
            var lines = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:ModuleData", new[] { "Assets/_Project/Data/Modules" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<ModuleData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null || data.Prefab == null)
                    continue;
                var root = data.Prefab.transform;
                var segments = new List<Vector3>();
                // 2026-12-01: 모든 부품을 모듈 원점 기준 한 목록으로 (꺼진 부품 = 빼기), 삼각형이 한도를 넘으면 (진화 모듈) 격자로 묶어 줄임
                var allVerts = new List<Vector3>();
                var allTris = new List<int>();
                var parts = new List<(Mesh mesh, Matrix4x4 m)>();
                foreach (var mf in data.Prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = mf.sharedMesh;
                    if (mesh == null || mf.GetComponent<MeshRenderer>() == null || !ActiveInPrefab(mf.transform, root))
                        continue;
                    var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    int baseIndex = allVerts.Count;
                    foreach (var v in mesh.vertices)
                        allVerts.Add(m.MultiplyPoint3x4(v));
                    foreach (int i in mesh.triangles)
                        allTris.Add(baseIndex + i);
                    parts.Add((mesh, m));
                }
                if (parts.Count == 0)
                    continue;
                int budget = HoloDecimate.BudgetFor(data.CellOffsets != null ? data.CellOffsets.Count : 1);
                var fillVerts = new List<Vector3>();
                var fillTris = new List<int>();
                float clusterCell = HoloDecimate.Simplify(allVerts, allTris, budget, fillVerts, fillTris);
                if (clusterCell <= 0f)
                {
                    // 한도 안 = 전처럼 부품마다 각진 모서리 (부품 사이 맞닿은 가장자리도 선으로 남음)
                    foreach (var (mesh, m) in parts)
                    {
                        var local = new List<Vector3>();
                        HoloEdges.Extract(mesh.vertices, mesh.triangles, SharpAngle, MinEdge, local);
                        foreach (var p in local)
                            segments.Add(m.MultiplyPoint3x4(p));
                    }
                }
                else
                {
                    // 줄인 모형 = 줄인 면에서 선을 뽑음 (묶인 칸보다 짧은 선은 버림), 선이 너무 많으면 꺾임 기준을 올림
                    float minEdge = Mathf.Max(MinEdge, clusterCell * 1.5f);
                    int maxSegments = budget * 3 / 5;
                    for (float angle = SharpAngle; ; angle += 7f)
                    {
                        segments.Clear();
                        HoloEdges.Extract(fillVerts, fillTris, angle, minEdge, segments);
                        if (segments.Count / 2 <= maxSegments || angle >= 80f)
                            break;
                    }
                }
                string key = data.name.Replace("MD_", "");
                var fill = new Mesh { name = "HoloFill_" + key, indexFormat = fillVerts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                fill.SetVertices(fillVerts);
                fill.SetTriangles(fillTris, 0);
                fill.RecalculateBounds();
                Tint(fill);
                var edge = new Mesh { name = "HoloLines_" + key, indexFormat = segments.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                edge.SetVertices(segments);
                var idx = new int[segments.Count];
                for (int i = 0; i < idx.Length; i++)
                    idx[i] = i;
                edge.SetIndices(idx, MeshTopology.Lines, 0);
                Tint(edge);
                edge.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(fill, set);
                AssetDatabase.AddObjectToAsset(edge, set);
                entries.Add(new PadHoloSet.Entry { Module = data, Fill = fill, Lines = edge });
                lines.Add($"{key}: 삼각형 {allTris.Count / 3} → {fillTris.Count / 3} · 면 정점 {fill.vertexCount} · 선 {segments.Count / 2}"
                    + (clusterCell > 0f ? $" (묶음 칸 {clusterCell:0.000})" : ""));
            }
            set.EditorSet(entries);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            log = string.Join("\n", lines);
            return set;
        }

        /// <summary>
        /// 정점 색 = 흰색, 알파는 아래 0.55 → 위 1 (투사기에서 멀수록 밝은 홀로그램). 원래 정점 색(FBX)은 무시.
        /// 2026-12-01: 색은 바이트 넷 (Color32) · 노멀 · 탄젠트 · UV 없음 (재질 = 빛 안 받는 Particles/Unlit) — 모듈 85종을 굽어도 에셋이 커지지 않게.
        /// </summary>
        private static void Tint(Mesh mesh)
        {
            var v = mesh.vertices;
            var b = mesh.bounds;
            var colors = new Color32[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float h = b.size.y > 1e-4f ? (v[i].y - b.min.y) / b.size.y : 1f;
                colors[i] = new Color(1f, 1f, 1f, Mathf.Lerp(0.55f, 1f, h));
            }
            mesh.colors32 = colors;
            mesh.uv = null;
            mesh.uv2 = null;
            mesh.normals = null;
            mesh.tangents = null;
        }

        /// <summary>프리팹 안에서 꺼진 부품 (자신 · 조상 가운데 하나라도 꺼짐)은 홀로그램에서 뺌 (궤도 항만의 숨은 부품 등).</summary>
        private static bool ActiveInPrefab(Transform t, Transform root)
        {
            for (var x = t; x != null; x = x.parent)
            {
                if (!x.gameObject.activeSelf)
                    return false;
                if (x == root)
                    break;
            }
            return true;
        }

        /// <summary>
        /// 홀로그램 재질: URP Particles/Unlit 투명(깊이 안 씀 · 양면) — 면 = 가산(겹칠수록 밝음), 선 · 배경판 = 반투명 섞기.
        /// 색 · 세기는 렌더러마다 MaterialPropertyBlock(_BaseColor), 정점 색(알파)과 곱해짐.
        /// </summary>
        private static Material HoloMaterial(string name, bool additive)
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Art/Materials", "Interior");
            string path = $"{MaterialFolder}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", null);
            m.SetFloat("_Surface", 1f);   // Transparent
            m.SetFloat("_Blend", additive ? 2f : 0f); // Additive · Alpha
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetKeyword(new LocalKeyword(m.shader, "_SURFACE_TYPE_TRANSPARENT"), true);
            // 방 유리 · 연기 · 폭포 (WaterFalls = Transparent+10)보다 나중 (패드 위에 뜸). 2026-12-01: renderQueue만 바꾸면 URP 재질 정리가
            // Transparent + _QueueOffset (0)으로 되돌려 3000이 되어, 궤도 도시 폭포가 홀로그램 위에 회색 판처럼 덮였음 → 오프셋으로 줌
            m.SetFloat("_QueueOffset", HoloQueueOffset);
            m.renderQueue = (int)RenderQueue.Transparent + HoloQueueOffset;
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetColor("_BaseColor", new Color(0.31f, 0.85f, 1f, 0.5f));
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
