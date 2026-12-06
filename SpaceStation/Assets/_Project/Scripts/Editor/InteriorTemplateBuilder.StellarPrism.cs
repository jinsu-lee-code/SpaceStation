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
                    var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Art/Fonts/Maplestory SDF.asset");
                    // 체험 ① 빛 모아 해 밝히기 (사용자 결정 2026-12-05): 렌즈 넷 (보고 F — 구 충돌체) → 렌즈 너비 빛줄기가 그 쪽 수정 팔 속까지 (렌즈마다 빛기둥 하나, 처음엔 꺼짐),
                    //  넷이 모이면 수정 구슬 위 → 해 밑으로 관을 타고 오르는 빛 · 해 타오름
                    var lenses = new Transform[4];
                    var lensBeams = new SpaceStation.Building.LightBeamFx[4];
                    var arms = new Renderer[4];
                    for (int k = 0; k < 4; k++)
                    {
                        lenses[k] = Child(root, N + "Lens" + k);
                        lenses[k].gameObject.AddComponent<SphereCollider>().radius = 0.55f;
                        var from = StellarPrism.Lenses[k];
                        var dir = (StellarPrism.BeamEnd(k) - from).normalized;
                        var beamGo = new GameObject("LensBeam" + k);
                        beamGo.transform.SetParent(r, false);
                        lensBeams[k] = AddLightShafts(beamGo, new[] { from }, new[] { StellarPrism.BeamEnd(k) }, new[] { StellarPrism.LensBeamDiameter }, new[] { dir }, StellarPrism.ArmBeamDiameter);
                        beamGo.SetActive(false);
                        arms[k] = Child(root, N + "Arm" + StellarPrism.ArmOfLens(k)).GetComponent<Renderer>();
                    }
                    var riseGo = new GameObject("CrystalRise");
                    riseGo.transform.SetParent(r, false);
                    var sunBottom = StellarPrism.Sun + Vector3.down * (StellarPrism.SunRadius - 0.4f);
                    var rise = AddLightShafts(riseGo, new[] { StellarPrism.CrystalTop }, new[] { sunBottom }, new[] { StellarPrism.RiseBeamDiameter }, new[] { Vector3.up }, StellarPrism.RiseBeamDiameter);
                    riseGo.SetActive(false);
                    var sunrise = root.AddComponent<InteriorPrismSunrise>();
                    sunrise.Configure(lenses, lensBeams, rise, arms, Child(root, N + "Crystal").GetComponent<Renderer>(), Child(root, N + "Sun").GetComponent<Renderer>(),
                        Child(root, N + "Petals").GetComponent<Renderer>(), font);
                    // 체험 ③ 연꽃 배 뱃놀이 + 미니게임 ② 연꽃 배 경주: 배 둘 (sp4_builder Boat{k}, 처음 자리에 구운 메시 · 원점 = 배 가운데 수면 · 앞 = 5° 앞 점을 향함)을
                    //  그 앞을 보는 피벗 아래로 옮겨 피벗이 배 길을 돎, 피벗마다 타는 상자 (배 속 — 선착장에서 내려다보며 겨누기 쉽게)
                    var boatPivots = new Transform[StellarPrism.Boats.Length];
                    var boatSeats = new Collider[boatPivots.Length];
                    Material padMaterial = null, flowerMaterial = null, glowMaterial = null;
                    for (int b = 0; b < boatPivots.Length; b++)
                    {
                        float start = StellarPrism.BoatStartS(b);
                        StellarPrism.CoursePose(start, 0f, out var at, out _);
                        StellarPrism.CoursePose(start + StellarPrism.LaneRadius * 5f * Mathf.Deg2Rad, 0f, out var ahead, out _);   // 빌더 boats(): fwd = 5° 앞 점 − 자리
                        var pivot = new GameObject($"Boat{b}_Pivot").transform;
                        pivot.SetParent(r, false);
                        pivot.localPosition = at;
                        pivot.localRotation = Quaternion.LookRotation(ahead - at);
                        var boat = Child(root, N + "Boat" + b);
                        boat.SetParent(pivot, true);
                        if (padMaterial == null)
                        {
                            // 연잎 배 재질을 떠다니는 연잎에 같이 씀: 몸 = 연잎 · 봉오리 꽃잎 = 라일락 · 봉오리 = 빛
                            foreach (var m in boat.GetComponent<Renderer>().sharedMaterials)
                            {
                                if (m == null)
                                    continue;
                                if (padMaterial == null && m.name.Contains("Leaf"))
                                    padMaterial = m;
                                else if (m.name.Contains("Lilac"))
                                    flowerMaterial = m;
                                else if (m.name.EndsWith("Light"))
                                    glowMaterial = m;
                            }
                        }
                        var seat = new GameObject("Seat");
                        seat.transform.SetParent(pivot, false);
                        var box = seat.AddComponent<BoxCollider>();
                        box.center = new Vector3(0f, 0.45f, -0.15f);
                        box.size = new Vector3(1.7f, 0.8f, 1.6f);
                        boatSeats[b] = box;
                        boatPivots[b] = pivot;
                    }
                    root.AddComponent<InteriorLotusBoats>().Configure(boatPivots, boatSeats, padMaterial, flowerMaterial, glowMaterial, font);
                    // 미니게임 ① 프리즘 빛길 퍼즐: 판을 덮는 시작 상자 (보고 F — 서 있는 동안 꺼짐)
                    var puzzleUse = new GameObject("PrismPuzzleUse");
                    puzzleUse.transform.SetParent(r, false);
                    puzzleUse.transform.localPosition = StellarPrism.PuzzleSurface;
                    puzzleUse.transform.localRotation = Quaternion.LookRotation(-StellarPrism.PuzzleNormal, StellarPrism.PuzzleUp);
                    var puzzleBox = puzzleUse.AddComponent<BoxCollider>();
                    puzzleBox.size = new Vector3(StellarPrism.PuzzleWidth + 0.05f, StellarPrism.PuzzleHeight + 0.05f, 0.08f);
                    root.AddComponent<InteriorPrismPuzzle>().Configure(puzzleBox, ModuleFxMaterials.Get("FireworkLine"), font, sunrise);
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
