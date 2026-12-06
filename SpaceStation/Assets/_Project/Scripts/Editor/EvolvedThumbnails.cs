using System.IO;
using SpaceStation.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 12-12 자유 건설 (사용자 결정 2026-11-29 — 진화 모듈을 건설 메뉴에 바로): 진화 모듈 (합성 결과) 썸네일 = 건설 버튼 아이콘 (ModuleData.Icon).
    /// 기본 모듈 썸네일 (<see cref="HudArtBuilder"/>)과 같은 크기 · 각도 · 빛, 단 미리보기 장면에서 찍음 (열린 씬을 건드리지 않음).
    /// 메뉴 SpaceStation/UI/Build Evolved Thumbnails — 아이콘이 없는 진화 모듈만 (force = 모두).
    /// </summary>
    public static class EvolvedThumbnails
    {
        private const string ThumbDir = "Assets/_Project/Art/UI/Thumbs";
        private const string EvolvedFolder = "Assets/_Project/Data/Modules/Evolved";

        private const string ModulesFolder = "Assets/_Project/Data/Modules";

        [MenuItem("SpaceStation/UI/Build Evolved Thumbnails")]
        public static void BuildMissing() => Build(false);

        /// <summary>
        /// 2026-11-30 사용자 "늦게 만든 기본 모듈들 건설 칸에 그림이 없음": 기본 모듈 (Data/Modules, 하위 진화 폴더 포함) 가운데 아이콘이 빈 것만 같은 크기 · 각도 · 빛으로 찍음
        /// (옛 <see cref="HudArtBuilder"/>는 썸네일을 처음 한 번에 만든 뒤로 다시 돌리지 않아, 그 뒤에 만든 기본 모듈 14종이 비어 있었음 — 시험 ModuleIconTests가 다시 비지 않게 지킴).
        /// </summary>
        [MenuItem("SpaceStation/UI/Build Missing Module Thumbnails")]
        public static void BuildMissingAll() => Build(false, ModulesFolder);

        public static int Build(bool force) => Build(force, EvolvedFolder);

        public static int Build(bool force, string folder)
        {
            const int size = 160;
            var scene = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("ThumbCam");
            var lightGo = new GameObject("ThumbFill");
            SceneManager.MoveGameObjectToScene(camGo, scene);
            SceneManager.MoveGameObjectToScene(lightGo, scene);
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            int made = 0;
            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.fieldOfView = 24f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 200f;
                cam.targetTexture = rt;
                var urp = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                urp.renderPostProcessing = false;
                // 기본 썸네일은 씬의 태양 + 채움 빛이었음 → 미리보기 장면엔 태양이 없어 둘 다 둠
                var fill = lightGo.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.intensity = 0.6f;
                fill.color = new Color(0.75f, 0.85f, 1f);
                lightGo.transform.rotation = Quaternion.Euler(25f, 140f, 0f);
                var sunGo = new GameObject("ThumbSun");
                SceneManager.MoveGameObjectToScene(sunGo, scene);
                var sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.1f;
                sunGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

                Directory.CreateDirectory(ThumbDir);
                foreach (var guid in AssetDatabase.FindAssets("t:ModuleData", new[] { folder }))
                {
                    var data = AssetDatabase.LoadAssetAtPath<ModuleData>(AssetDatabase.GUIDToAssetPath(guid));
                    if (data == null || data.Prefab == null || (!force && data.Icon != null))
                        continue;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(data.Prefab, scene);
                    try
                    {
                        var renderers = inst.GetComponentsInChildren<Renderer>();
                        if (renderers.Length == 0)
                            continue;
                        var b = renderers[0].bounds;
                        foreach (var r in renderers)
                            b.Encapsulate(r.bounds);
                        var dir = new Vector3(0.75f, 0.62f, 1f).normalized; // 기본 썸네일과 같은 앞(+Z) · 오른쪽 위
                        float radius = b.extents.magnitude;
                        float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
                        camGo.transform.position = b.center + dir * dist;
                        camGo.transform.LookAt(b.center);
                        cam.farClipPlane = dist + radius * 2f + 10f;
                        cam.Render();

                        RenderTexture.active = rt;
                        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        string path = $"{ThumbDir}/TH_{data.name.Replace("MD_", "")}.png";
                        File.WriteAllBytes(path, tex.EncodeToPNG());
                        Object.DestroyImmediate(tex);
                        AssetDatabase.ImportAsset(path);
                        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                        ti.textureType = TextureImporterType.Sprite;
                        ti.alphaIsTransparency = true;
                        ti.mipmapEnabled = false;
                        ti.SaveAndReimport();
                        var so = new SerializedObject(data);
                        so.FindProperty("_icon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(data);
                        made++;
                    }
                    finally
                    {
                        Object.DestroyImmediate(inst);
                    }
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                RenderTexture.active = null;
                if (camGo != null && camGo.TryGetComponent<Camera>(out var c))
                    c.targetTexture = null; // 카메라가 쥔 채로 풀면 오류
                rt.Release();
                Object.DestroyImmediate(rt);
                EditorSceneManager.ClosePreviewScene(scene);
            }
            Debug.Log($"[EvolvedThumbnails] 모듈 썸네일 {made}개 ({folder})");
            return made;
        }
    }
}
