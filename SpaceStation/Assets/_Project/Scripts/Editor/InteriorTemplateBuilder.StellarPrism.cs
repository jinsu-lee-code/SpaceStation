using System.Collections.Generic;
using SpaceStation.Data;
using SpaceStation.Interior;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 타이쿤판 전용 방: 지구급 상징 모듈 항성 프리즘 "빛 꽃잎 연꽃" 내부 템플릿 (sp4_builder — BlenderWork/Symbol, 결과 블렌드 = BlenderWork/Interior_StellarPrism.blend).
    /// 공용 InteriorTemplateBuilder의 빈 훅 <c>BuildTycoonTemplates</c>를 이 판에서만 채움 (main엔 이 파일 · 모델이 없음 — 공용 파일은 두 판이 같게).
    /// 다시 짓기: <c>InteriorTemplateBuilder.BuildEvolvedRoom("StellarPrism")</c>.
    /// </summary>
    public static partial class InteriorTemplateBuilder
    {
        static partial void BuildTycoonTemplates()
        {
            BuildEvoStellarPrism();
        }

        private static void BuildEvoStellarPrism()
        {
            const string N = "INT_EvoStellarPrism_";
            const float F = StellarPrism.Floor;
            var sockets = new List<InteriorSocket>();
            foreach (var (cell, dir) in StellarPrism.Doors)
                sockets.Add(new InteriorSocket(cell, dir, StellarPrism.DoorDepth));
            var moon = new Color(0.82f, 0.86f, 1f);
            var violet = new Color(0.82f, 0.74f, 1f);
            var warm = new Color(1f, 0.88f, 0.7f);
            var lights = new List<LightSpec>();
            for (int k = 0; k < 8; k++)                                                                                   // 잔디 둘레 · 연못 (달빛)
            {
                float a = Mathf.Deg2Rad * (22.5f + 45f * k);
                lights.Add(LightSpec.Point(new Vector3(16f + 19.5f * Mathf.Cos(a), F + 4.2f, 16f + 19.5f * Mathf.Sin(a)), 10f, 0.75f, moon));
            }
            for (int k = 0; k < 4; k++)                                                                                   // 홀 (빛 꽃잎 아래 — 다리 들머리 사이)
            {
                float a = Mathf.Deg2Rad * (90f * k);
                lights.Add(LightSpec.Point(new Vector3(16f + 6.2f * Mathf.Cos(a), StellarPrism.HallY + 3.4f, 16f + 6.2f * Mathf.Sin(a)), 8f, 0.6f, violet));
            }
            foreach (var t in StellarPrism.Terraces)                                                                      // 정원 넷 (꽃잎 가운데 위)
            {
                var mid = Vector3.Lerp(new Vector3(16f, t.y, 16f), t, 0.62f);
                lights.Add(LightSpec.Point(new Vector3(mid.x, t.y + 3.2f, mid.z), 10f, 0.7f, moon));
            }
            lights.Add(LightSpec.Point(new Vector3(16f + 2.2f, StellarPrism.HallY + 2.2f, 16f + 1.2f), 4f, 0.8f, warm));      // 씨방 속 둥근 방 (퍼즐 판 앞 — 관 옆)
            lights.Add(LightSpec.Point(new Vector3(16f + 2.3f, StellarPrism.DeckY + 2.3f, 16f - 0.8f), 5f, 0.9f, warm));      // 해 전망대 (해 바로 아래를 비킴 — 체크리스트 43)
            EvoAccent("StellarPrism", "#FFE6B0");
            Ambiences["EvoStellarPrism"] = InteriorAmbience.Life;
            Build("EvoStellarPrism", "Evolved/MD_Evo_StellarPrism", sockets, StellarPrism.Spawn, StellarPrism.SpawnYaw, lights, showOwnInterior: true,
                configure: root =>
                {
                    var r = root.transform;
                    // 연못에 못 들어가는 벽 (sp4_builder LakeHit — 물가 테 안쪽 고리, 선착장 입구만 비움): 모양만 쓰고 보이지 않음
                    var lakeHit = Child(root, N + "LakeHit");
                    var lakeMesh = lakeHit.GetComponent<MeshFilter>().sharedMesh;
                    Object.DestroyImmediate(lakeHit.GetComponent<MeshRenderer>());
                    Object.DestroyImmediate(lakeHit.GetComponent<MeshFilter>());
                    lakeHit.gameObject.AddComponent<MeshCollider>().sharedMesh = lakeMesh;
                    // 해 전망대 승강기 (궤도 도시 틀): 칸 · 유리, 정류장마다 문 둘 · 호출 판, 칸 안 단추 둘
                    var stops = StellarPrism.LiftStops;
                    var car = Child(root, N + "LiftCar");
                    var carGlass = Child(root, N + "LiftCarGlass");
                    carGlass.SetParent(car, true);
                    foreach (var t in new[] { car, carGlass })
                        t.gameObject.AddComponent<MeshCollider>().sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
                    var lift = root.AddComponent<InteriorLift>();
                    var left = new Transform[stops.Length];
                    var right = new Transform[stops.Length];
                    var offsets = new float[stops.Length];
                    for (int k = 0; k < stops.Length; k++)
                    {
                        offsets[k] = stops[k] - stops[0];
                        left[k] = Child(root, $"{N}LiftDoor{k + 1}L");
                        right[k] = Child(root, $"{N}LiftDoor{k + 1}R");
                        BoxOf(left[k], 0f);
                        BoxOf(right[k], 0f);
                        BoxOf(Child(root, $"{N}LiftCall{k + 1}"), 0.06f).gameObject.AddComponent<InteriorLiftButton>().Configure(lift, k, true);
                        var button = Child(root, $"{N}LiftBtn{k + 1}");
                        button.SetParent(car, true);
                        BoxOf(button, 0.03f).gameObject.AddComponent<InteriorLiftButton>().Configure(lift, k, false);
                    }
                    lift.Configure(car, offsets, left, right, new Vector3(16f, stops[0] + 0.085f, 16f), Vector3.right, StellarPrism.CarRadius - 0.1f);
                    // 동물: 백조 둘 (연못 바깥 띠) · 토끼 둘 (별꽃 밭) · 사슴 가족 (숲 길옆) — 내부 전용 모델 (critter_builder, 미터)
                    var critterSrc = InteriorCritterModels();
                    CritterGroup(r, critterSrc, "Critters_Swan", 7f, CritterSpots(StellarPrism.Swans));
                    CritterGroup(r, critterSrc, "Critters_Bunny", 6f, CritterSpots(StellarPrism.Bunnies));
                    CritterGroup(r, critterSrc, "Critters_Deer", 13f, CritterSpots(StellarPrism.Deer));
                });
            var template = AssetDatabase.LoadAssetAtPath<InteriorTemplate>("Assets/_Project/Data/Interior/IT_EvoStellarPrism.asset");
            if (template != null)
            {
                // 위아래 이동 장치 = 손으로 고른 빈 잔디 (뒤 오른쪽 모서리 — 큰 진화 방은 도구가 휜 다리 · 꽃잎 사이에서 자리를 못 찾음, 체크리스트 265)
                template.EditorSetTransitSpot(true, StellarPrism.TransitSpot, StellarPrism.TransitYaw, StellarPrism.TransitScale, false, true);
                EditorUtility.SetDirty(template);
            }
        }
    }
}
