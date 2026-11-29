using System.Collections.Generic;
using SpaceStation.Building;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 외부 위협 X1c 함선 모델 (BlenderWork/RaidFleet/raidfleet_builder.py -- --parts → Art/Models/Raid/SM_Raid_{Class}_{Faction}.fbx):
    /// 세력 · 슬롯마다 URP Lit 재질 (빌더 팔레트 그대로, 발광 = Glow · Eye · Nav) · FBX 가져오기 설정 (계층 = bakeAxisConversion, 재질 이름으로 연결) ·
    /// 연기 재질 (알파 섞기 입자). 씬 연결은 판마다 (엔드리스 = TycoonSetup.SetupRaidFleet).
    /// </summary>
    public static class RaidFleetArtSetup
    {
        public const string ModelDir = "Assets/_Project/Art/Models/Raid";
        private const string MatDir = ModelDir + "/Materials";
        private const string FxDir = "Assets/_Project/Art/Materials/FX";
        private static readonly string[] Slots = { "Hull", "Plate", "Trim", "Accent", "Glow", "Eye", "Nav", "Gun", "Dark" };
        private static readonly Dictionary<string, float> Emit = new Dictionary<string, float> { { "Glow", 4.5f }, { "Eye", 3f }, { "Nav", 5f } };
        private static readonly string[] Factions = { "Outlaw", "Merchant", "Scholar" };

        // 빌더 PAL과 같은 값 (선형 색, 거칠기, 금속성)
        private static readonly Dictionary<string, Dictionary<string, (Color c, float rough, float metal)>> Pal = new Dictionary<string, Dictionary<string, (Color, float, float)>>
        {
            { "Outlaw", new Dictionary<string, (Color, float, float)> {
                { "Hull", (new Color(0.045f, 0.047f, 0.055f), 0.55f, 0.1f) }, { "Plate", (new Color(0.12f, 0.05f, 0.045f), 0.6f, 0.05f) }, { "Trim", (new Color(0.16f, 0.16f, 0.17f), 0.5f, 0.2f) },
                { "Accent", (new Color(0.80f, 0.12f, 0.04f), 0.5f, 0f) }, { "Glow", (new Color(1f, 0.25f, 0.06f), 0.5f, 0f) }, { "Eye", (new Color(1f, 0.18f, 0.08f), 0.5f, 0f) },
                { "Nav", (new Color(1f, 0.10f, 0.05f), 0.5f, 0f) }, { "Gun", (new Color(0.09f, 0.09f, 0.10f), 0.45f, 0.3f) }, { "Dark", (new Color(0.015f, 0.015f, 0.018f), 0.8f, 0f) } } },
            { "Merchant", new Dictionary<string, (Color, float, float)> {
                { "Hull", (new Color(0.06f, 0.10f, 0.12f), 0.5f, 0.1f) }, { "Plate", (new Color(0.16f, 0.17f, 0.19f), 0.55f, 0.15f) }, { "Trim", (new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.2f) },
                { "Accent", (new Color(0.85f, 0.55f, 0.12f), 0.4f, 0.5f) }, { "Glow", (new Color(1f, 0.62f, 0.18f), 0.5f, 0f) }, { "Eye", (new Color(1f, 0.72f, 0.30f), 0.5f, 0f) },
                { "Nav", (new Color(1f, 0.10f, 0.05f), 0.5f, 0f) }, { "Gun", (new Color(0.10f, 0.10f, 0.11f), 0.45f, 0.3f) }, { "Dark", (new Color(0.015f, 0.015f, 0.018f), 0.8f, 0f) } } },
            { "Scholar", new Dictionary<string, (Color, float, float)> {
                { "Hull", (new Color(0.48f, 0.54f, 0.66f), 0.5f, 0.05f) }, { "Plate", (new Color(0.06f, 0.10f, 0.24f), 0.5f, 0.1f) }, { "Trim", (new Color(0.20f, 0.22f, 0.28f), 0.5f, 0.2f) },
                { "Accent", (new Color(0.15f, 0.45f, 1f), 0.45f, 0f) }, { "Glow", (new Color(0.30f, 0.90f, 1f), 0.5f, 0f) }, { "Eye", (new Color(0.50f, 0.95f, 1f), 0.5f, 0f) },
                { "Nav", (new Color(1f, 0.10f, 0.05f), 0.5f, 0f) }, { "Gun", (new Color(0.12f, 0.13f, 0.16f), 0.45f, 0.3f) }, { "Dark", (new Color(0.015f, 0.015f, 0.018f), 0.8f, 0f) } } },
        };

        [MenuItem("SpaceStation/Raid/Setup Fleet Art")]
        public static void SetupMenu() => Setup();

        /// <summary>재질 · FBX 설정. 반환 = (함선 종류, 세력, 모델) 목록 (FBX가 없으면 빠짐).</summary>
        public static List<RaidFleetView.Model> Setup()
        {
            System.IO.Directory.CreateDirectory(MatDir);
            AssetDatabase.Refresh();
            var mats = new Dictionary<string, Material>();
            foreach (var fac in Factions)
                foreach (var slot in Slots)
                    mats[$"RF_{fac}_{slot}"] = MakeMaterial(fac, slot);
            AssetDatabase.SaveAssets();
            var models = new List<RaidFleetView.Model>();
            foreach (var fac in Factions)
            {
                foreach (var cls in new[] { RaidShipClass.Scout, RaidShipClass.Escort, RaidShipClass.Flagship })
                {
                    string path = $"{ModelDir}/SM_Raid_{cls}_{fac}.fbx";
                    var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (importer == null)
                    {
                        Debug.LogWarning($"[RaidFleetArt] 모델 없음: {path} (빌더 -- --parts)");
                        continue;
                    }
                    importer.bakeAxisConversion = true;   // 계층 FBX (bake False로 내보냄)
                    importer.importAnimation = false;
                    importer.animationType = ModelImporterAnimationType.None;
                    importer.importCameras = false;
                    importer.importLights = false;
                    importer.addCollider = false;
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    foreach (var slot in Slots)
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), $"RF_{fac}_{slot}"), mats[$"RF_{fac}_{slot}"]);
                    importer.SaveAndReimport();
                    models.Add(new RaidFleetView.Model
                    {
                        Class = cls,
                        Faction = (ContactFaction)System.Enum.Parse(typeof(ContactFaction), fac),
                        Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path),
                    });
                }
            }
            Debug.Log($"[RaidFleetArt] 재질 {mats.Count} · 모델 {models.Count}");
            return models;
        }

        private static Material MakeMaterial(string fac, string slot)
        {
            string path = $"{MatDir}/M_Raid_{fac}_{slot}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            var (c, rough, metal) = Pal[fac][slot];
            var srgb = c.gamma; // 빌더 값은 선형 → 재질 색은 sRGB로 넣음
            mat.SetColor("_BaseColor", srgb);
            mat.SetFloat("_Smoothness", 1f - rough);
            mat.SetFloat("_Metallic", metal);
            bool emit = Emit.TryGetValue(slot, out float e);
            mat.SetKeyword(new LocalKeyword(mat.shader, "_EMISSION"), emit);
            if (emit)
            {
                // Blender 발광 세기 (4.5 · 3 · 5) → 게임 Bloom에 맞춰 낮춤 (창 · 빛 띠가 세력 색으로 보이게)
                mat.SetColor("_EmissionColor", srgb * (e * 0.45f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>연기 입자 재질 (알파 섞기 — 운석 먼지 재질은 더하기라 어두운 연기가 안 보임): 폭포 안개 재질을 복사해 부드러운 구름 그림.</summary>
        public static Material SmokeMaterial()
        {
            string path = $"{FxDir}/M_RaidSmoke.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                AssetDatabase.CopyAsset("Assets/_Project/Art/Materials/Interior/M_InteriorFallsMist.mat", path);
                mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FxDir}/T_SoftCloud.png");
            if (tex != null)
                mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        public static Material Fx(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{FxDir}/M_{name}.mat");
    }
}
