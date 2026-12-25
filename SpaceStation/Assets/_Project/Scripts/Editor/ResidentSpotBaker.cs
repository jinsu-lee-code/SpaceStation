using System.Collections.Generic;
using SpaceStation.Data;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>
    /// 11-11 템플릿마다 주민 자리를 정해 IT_*.asset에 저장한다 (메뉴 SpaceStation/Interior/Bake Resident Spots).
    /// 템플릿 프리팹을 멀리 임시로 놓고 모든 메시에 MeshCollider를 붙여 실제 모델 모양으로 찾는다:
    /// - 앉기: 바닥 위 0.35~0.65m의 위를 향한 면(침대 · 소파 · 벤치 · 의자 · 상자) + 머리 위 · 다리 앞 공간이 빈 곳. 등받이(벽 · 등판)가 있는 쪽을 등지게
    /// - 작업: 빈 바닥에서 손 높이(1.1m) 0.3~0.75m 앞에 화면 · 장비(Screen · Device 재질)가 있는 곳, 그쪽을 바라봄
    /// - 서기: 빈 바닥 (머리까지 빈 곳), 방 가운데를 바라봄
    /// 문 자리 · 해치 · 들어오는 곳 근처는 비운다. 서로 0.9m 이상 떨어지게 고르고(가장 먼 점 우선), 앉기를 먼저 채운다.
    /// 일터 특성 · 여가 방 표는 아래 <see cref="WorkTraits"/> · <see cref="LeisureRooms"/>.
    /// 템플릿 모양이 바뀌면(Build Templates) 이 메뉴도 다시 실행한다.
    /// </summary>
    public static partial class ResidentSpotBaker
    {
        static ResidentSpotBaker()
        {
            RegisterEditionRooms();
        }

        /// <summary>판 전용 방의 주민 표 (타이쿤판 항성 프리즘 — ResidentSpotBaker.StellarPrism.cs). 구현이 없는 판 (main)에서는 아무것도 안 함.</summary>
        static partial void RegisterEditionRooms();

        private const string DataFolder = "Assets/_Project/Data/Interior/";
        private static readonly Vector3 Far = new Vector3(20000f, 0f, 20000f);
        private const float Step = 0.4f;
        private const float MinSpacing = 0.9f;
        private const float Floor = Interior.InteriorGeometry.FloorOffset;

        /// <summary>낮에 이 방에서 일하는 특성 (템플릿 이름 → 특성).</summary>
        private static readonly Dictionary<string, ResidentTrait[]> WorkTraits = new Dictionary<string, ResidentTrait[]>
        {
            { "MaintenanceBay", new[] { ResidentTrait.Technician, ResidentTrait.Mechanic } },
            { "DamageControl", new[] { ResidentTrait.Technician } },
            { "ArmorBulkhead", new[] { ResidentTrait.Technician } },
            { "Battery", new[] { ResidentTrait.Technician } },
            { "Solar", new[] { ResidentTrait.Technician } },
            { "FuelCell", new[] { ResidentTrait.Technician } },
            { "Turret", new[] { ResidentTrait.Technician } },
            { "Refinery", new[] { ResidentTrait.Mechanic } },
            { "MiningDock", new[] { ResidentTrait.Mechanic } },
            { "CargoTerminal", new[] { ResidentTrait.Mechanic } },
            { "Storage", new[] { ResidentTrait.Mechanic } },
            { "ResearchLab", new[] { ResidentTrait.Scientist } },
            { "FusionReactor", new[] { ResidentTrait.Scientist } },
            { "Shield", new[] { ResidentTrait.Scientist } },
            { "Medical", new[] { ResidentTrait.Scientist } },
            { "Farm", new[] { ResidentTrait.Gardener } },
            { "Oxygen", new[] { ResidentTrait.Gardener } },
            { "WaterRecycler", new[] { ResidentTrait.Gardener } },
            // 12-5 새 기본 모듈 (기존 비슷한 방과 같은 특성)
            { "Sensor", new[] { ResidentTrait.Technician } },
            { "DataCenter", new[] { ResidentTrait.Scientist } },
            { "Quarantine", new[] { ResidentTrait.Scientist } },
            { "School", new[] { ResidentTrait.Scientist } },
            { "Protein", new[] { ResidentTrait.Gardener } },
            { "WaterEx", new[] { ResidentTrait.Gardener } },
            { "Radiator", new[] { ResidentTrait.Technician } },   // 사용자 결정 2026-10-22: 배터리 · 태양광 · 연료전지와 같은 기술자
            { "CommRelay", new[] { ResidentTrait.Scientist } },   // 사용자 결정 2026-10-22: 신호 해독 = 연구원 (연구소 · 데이터 센터와 같음)
            // 진화 모듈 (재료 모듈과 같은 특성)
            { "EvoResearch", new[] { ResidentTrait.Scientist } }, // 연구 단지 = 연구소 ×2
            { "EvoEco", new[] { ResidentTrait.Gardener } },       // 생태 모듈 = 농장 · 산소 · 물 재활용 (모두 정원사)
            { "EvoPowerBank", new[] { ResidentTrait.Technician } }, // 축전 뱅크 = 배터리 ×3 (기술자)
            { "EvoWelfare", new[] { ResidentTrait.Scientist } },    // 복지 센터 = 의무실 (연구원) + 휴게실 (쉬는 방 — LeisureRooms)
            { "EvoCulture", new[] { ResidentTrait.Scientist } },    // 문화 센터 = 학교 (연구원 = 선생님) + 휴게실 (쉬는 방)
            { "EvoSolar", new[] { ResidentTrait.Technician } },     // 태양광 어레이 = 태양광 ×4 (기술자)
            { "EvoFusion", new[] { ResidentTrait.Scientist } },     // 융합 발전소 = 핵융합로 (연구원) + 물 재활용기
            { "EvoHydrogen", new[] { ResidentTrait.Technician, ResidentTrait.Gardener } },   // 수소 플랜트 = 연료전지 (기술자) + 물 재활용기 · 산소 (정원사)
            { "EvoFarm", new[] { ResidentTrait.Gardener } },        // 수직 농장 = 수경 농장 ×2 + 단백질 배양조 (모두 정원사)
            { "EvoMineral", new[] { ResidentTrait.Mechanic } },     // 광물 처리 단지 = 채굴 도킹 + 제련소 (모두 정비공)
            { "EvoShield", new[] { ResidentTrait.Scientist } },     // 실드 매트릭스 = 실드 발생기 ×3 (연구원)
            { "EvoDefense", new[] { ResidentTrait.Technician } },   // 방어 포대 = 포탑 ×2 + 장갑 격벽 (모두 기술자)
            { "EvoArmor", new[] { ResidentTrait.Technician } },     // 장갑 외벽 = 장갑 격벽 ×3 (기술자)
            { "EvoWorks", new[] { ResidentTrait.Technician, ResidentTrait.Mechanic } },   // 정비 공창 = 정비 베이 ×3 (기술자 · 정비공)
            { "EvoEmergency", new[] { ResidentTrait.Technician, ResidentTrait.Mechanic } },   // 비상 대응 센터 = 손상 통제실 + 정비 베이 (기술자 · 정비공)
            { "EvoReclaim", new[] { ResidentTrait.Technician, ResidentTrait.Mechanic } },     // 자재 재생 플랜트 = 정비 베이 + 제련소 (기술자 · 정비공)
            { "EvoLogistics", new[] { ResidentTrait.Mechanic } },     // 물류 허브 = 화물 터미널 + 창고 (정비공)
            { "EvoStorage", new[] { ResidentTrait.Mechanic } },       // 대형 창고 = 창고 ×4 (정비공)
            { "EvoShipyard", new[] { ResidentTrait.Technician, ResidentTrait.Mechanic } },   // 조선소 = 화물 터미널 + 제련소 (정비공) + 정비 베이 (기술자 · 정비공)
            { "EvoAutomation", new[] { ResidentTrait.Scientist, ResidentTrait.Technician, ResidentTrait.Mechanic } },   // 자동화 센터 = 연구소 (연구원) + 정비 베이 (기술자 · 정비공)
            { "EvoSecurity", new[] { ResidentTrait.Technician } },   // 보안청 = 행정 관제소 (특성 없음 — 창구는 OpenWork) + 포탑 (기술자)
            { "EvoGridHub", new[] { ResidentTrait.Technician } },    // 그리드 허브 = 축전 뱅크 ×2 + 배터리 ×2 (기술자)
            { "EvoOrbitalMirror", new[] { ResidentTrait.Technician } },    // 궤도 미러 = 태양광 어레이 ×3 (기술자)
            { "EvoFusionPlant", new[] { ResidentTrait.Scientist, ResidentTrait.Technician, ResidentTrait.Gardener } },   // 융합 플랜트 = 융합 발전소 (연구원) + 수소 플랜트 (기술자 · 정원사)
            { "EvoCivicHall", new[] { ResidentTrait.Scientist } },   // 시민 회관 = 복지 센터 · 문화 센터 (의무실 · 학교 = 연구원) + 쉬는 방
            { "EvoSecurityHQ", new[] { ResidentTrait.Technician } },   // 치안 본부 = 보안청 (창구는 OpenWork) + 레이더 관제 (기술자)
            { "EvoBiodome", new[] { ResidentTrait.Gardener } },        // 바이오돔 = 바이오스피어 · 수경 농장 (정원사)
            { "EvoFoodFactory", new[] { ResidentTrait.Gardener, ResidentTrait.Technician } },   // 식량 공장 = 수직 농장 둘 (정원사) + 가공 라인 (기술자)
            { "EvoRefineryCombine", new[] { ResidentTrait.Mechanic } },   // 정련 콤비나트 = 광물 처리 단지 둘 (정비공)
            { "EvoShieldDome", new[] { ResidentTrait.Scientist, ResidentTrait.Technician } },   // 실드 돔 = 실드 발생기 (과학자) + 센서 (기술자)
            { "EvoFortress", new[] { ResidentTrait.Technician } },   // 요새 포대 = 방어 포대 둘 (기술자)
            { "EvoRadiationWall", new[] { ResidentTrait.Technician } },   // 방사선 차폐벽 = 장갑 외벽 (기술자) + 차폐실
            { "EvoDroneDepot", new[] { ResidentTrait.Mechanic, ResidentTrait.Technician } },   // 드론 정비창 = 수리 칸 (정비공) + 관제 (기술자)
            { "EvoCargoTransfer", new[] { ResidentTrait.Mechanic } },   // 화물 환적장 = 물류 허브 둘 (정비공) — 후룸 관제 · 운행
            { "EvoStorageComplex", new[] { ResidentTrait.Mechanic } },  // 저장 단지 = 대형 창고 둘 (정비공) — 캡슐 내리는 자리 · 매표소
            { "EvoResearchInstitute", new[] { ResidentTrait.Scientist } },   // 연구원 = 연구 단지 + 데이터 센터 (연구원) — 연구실 책상
        };

        /// <summary>낮에 일터가 없는 주민이 쉬러 오는 방 (12-5 행정 관제소 = 민원인 · 여객 도킹 포트 = 대합실에서 창밖 구경).</summary>
        private static readonly HashSet<string> LeisureRooms = new HashSet<string> { "Recreation", "RotatingRing", "Core", "Commerce", "Admin", "Passenger", "EvoWelfare", "EvoCulture", "EvoGravity", "EvoSecurity", "EvoGridHub", "EvoOrbitalMirror", "EvoFusionPlant", "EvoArcology", "EvoGrandTorus", "EvoCivicHall", "EvoSecurityHQ", "EvoBiodome", "EvoFoodFactory", "EvoRefineryCombine", "EvoShieldDome", "EvoFortress", "EvoRadiationWall", "EvoDroneDepot", "EvoCargoTransfer", "EvoStorageComplex", "EvoResearchInstitute", "EvoOrbitalCity", "EvoBiosphere", "EvoStellarGrid", "EvoOrbitalDefense", "EvoRepairCommand", "EvoOrbitalPort", "EvoAICore", "EvoDeepSpaceComm" };

        /// <summary>12-5 일하는 자리를 일터가 없는 주민도 쓰는 방 (사용자 결정 2026-10-20: 행정 관제소 창구 직원 · 2026-10-21: 방사선 차폐실 비축 물자 관리 ·
        /// 여객 도킹 포트 안내 직원 · 2026-10-31 보안청 창구 직원).</summary>
        private static readonly HashSet<string> OpenWorkRooms = new HashSet<string> { "Admin", "Shelter", "Passenger", "EvoSecurity", "EvoSecurityHQ", "EvoRadiationWall", "EvoDroneDepot" };

        /// <summary>12-5 쉬러 온 사람 상태 글.</summary>
        private static readonly Dictionary<string, string> VisitStatus = new Dictionary<string, string> { { "Admin", "민원 보는 중" }, { "Passenger", "우주 구경 중" }, { "EvoSecurity", "민원 보는 중" }, { "EvoGridHub", "정원 구경 중" }, { "EvoOrbitalMirror", "정원 구경 중" }, { "EvoFusionPlant", "정원 구경 중" }, { "EvoArcology", "섬 도시 구경 중" }, { "EvoGrandTorus", "은하철도 구경 중" }, { "EvoCivicHall", "별 구경 중" }, { "EvoSecurityHQ", "민원 보는 중" }, { "EvoBiodome", "정원 구경 중" }, { "EvoFoodFactory", "관람차 구경 중" }, { "EvoRefineryCombine", "제철소 구경 중" }, { "EvoShieldDome", "등대 구경 중" }, { "EvoFortress", "불꽃 구경 중" }, { "EvoRadiationWall", "별자리 구경 중" }, { "EvoDroneDepot", "드론 쇼 구경 중" }, { "EvoCargoTransfer", "후룸 구경 중" }, { "EvoStorageComplex", "회전목마 구경 중" }, { "EvoResearchInstitute", "미로 구경 중" }, { "EvoOrbitalCity", "정원 섬 구경 중" }, { "EvoBiosphere", "계단 밭 구경 중" }, { "EvoStellarGrid", "꿀벌 정원 구경 중" }, { "EvoOrbitalDefense", "바닷가 구경 중" }, { "EvoRepairCommand", "고목 정원 구경 중" }, { "EvoOrbitalPort", "진주 항구 구경 중" }, { "EvoAICore", "미로 정원 구경 중" }, { "EvoDeepSpaceComm", "별 관측 중" } };

        /// <summary>12-5 일하는 사람 상태 글 (없으면 "일하는 중").</summary>
        private static readonly Dictionary<string, string> WorkStatus = new Dictionary<string, string> { { "Shelter", "물자 관리 중" }, { "Passenger", "여객 안내 중" }, { "EvoBiodome", "정원 돌보는 중" }, { "EvoFoodFactory", "식품 만드는 중" }, { "EvoRefineryCombine", "광석 나르는 중" }, { "EvoShieldDome", "운석 살피는 중" }, { "EvoFortress", "포대 살피는 중" }, { "EvoRadiationWall", "피난처 살피는 중" }, { "EvoDroneDepot", "드론 고치는 중" }, { "EvoCargoTransfer", "후룸 운행 중" }, { "EvoStorageComplex", "캡슐 정리 중" }, { "EvoResearchInstitute", "데이터 연구 중" } };

        /// <summary>
        /// 12-5 자리를 직접 정한 방 (찾아낸 자리로는 안 되는 방). 행정 관제소: 주민이 정해진 길로 발권기 · 창구를 오가므로
        /// (<see cref="Interior.InteriorQueueBoard"/>) 일하는 자리 = 창구 1 · 2 · 3 직원 의자 → 관제 콘솔 4, 쉬는 자리 = 대기 의자 8 (admin_builder ANCHORS).
        /// </summary>
        private static readonly Dictionary<string, System.Func<List<ResidentSpot>>> FixedSpots = new Dictionary<string, System.Func<List<ResidentSpot>>>
        {
            { "Admin", AdminSpots },
            { "Shelter", ShelterSpots },
            { "Passenger", PassengerSpots },
            { "Radiator", RadiatorSpots },
            { "CommRelay", CommRelaySpots },
            { "EvoResearch", EvoResearchSpots },
            { "EvoTower", EvoTowerSpots },
            { "EvoEco", EvoEcoSpots },
            { "EvoPowerBank", EvoPowerBankSpots },
            { "EvoWelfare", EvoWelfareSpots },
            { "EvoCulture", EvoCultureSpots },
            { "EvoSolar", EvoSolarSpots },
            { "EvoFusion", EvoFusionSpots },
            { "EvoHydrogen", EvoHydrogenSpots },
            { "EvoGravity", EvoGravitySpots },
            { "EvoFarm", EvoFarmSpots },
            { "EvoMineral", EvoMineralSpots },
            { "EvoShield", EvoShieldSpots },
            { "EvoDefense", EvoDefenseSpots },
            { "EvoArmor", EvoArmorSpots },
            { "EvoWorks", EvoWorksSpots },
            { "EvoEmergency", EvoEmergencySpots },
            { "EvoReclaim", EvoReclaimSpots },
            { "EvoLogistics", EvoLogisticsSpots },
            { "EvoStorage", EvoStorageSpots },
            { "EvoShipyard", EvoShipyardSpots },
            { "EvoAutomation", EvoAutomationSpots },
            { "EvoSecurity", EvoSecuritySpots },
            { "EvoGridHub", EvoGridHubSpots },
            { "EvoOrbitalMirror", EvoOrbitalMirrorSpots },
            { "EvoFusionPlant", EvoFusionPlantSpots },
            { "EvoArcology", EvoArcologySpots },
            { "EvoGrandTorus", EvoGrandTorusSpots },
            { "EvoCivicHall", EvoCivicHallSpots },
            { "EvoSecurityHQ", EvoSecurityHQSpots },
            { "EvoBiodome", EvoBiodomeSpots },
            { "EvoFoodFactory", EvoFoodFactorySpots },
            { "EvoRefineryCombine", EvoRefineryCombineSpots },
            { "EvoShieldDome", EvoShieldDomeSpots },
            { "EvoFortress", EvoFortressSpots },
            { "EvoRadiationWall", EvoRadiationWallSpots },
            { "EvoDroneDepot", EvoDroneDepotSpots },
            { "EvoCargoTransfer", EvoCargoTransferSpots },
            { "EvoStorageComplex", EvoStorageComplexSpots },
            { "EvoResearchInstitute", EvoResearchInstituteSpots },
            { "EvoOrbitalCity", EvoOrbitalCitySpots },
            { "EvoBiosphere", EvoBiosphereSpots },
            { "EvoStellarGrid", EvoStellarGridSpots },
            { "EvoOrbitalDefense", EvoOrbitalDefenseSpots },
            { "EvoRepairCommand", EvoRepairCommandSpots },
            { "EvoOrbitalPort", EvoOrbitalPortSpots },
            { "EvoAICore", EvoAICoreSpots },
            { "EvoDeepSpaceComm", EvoDeepSpaceCommSpots },
        };

        /// <summary>
        /// 주민이 덜 붐비게 뺀 자리 (사용자 2026-11-17 "주민들이 모듈에 너무 많아서 걸어다니기 조금 불편" → 2026-11-18 방마다 골라 뺀 시안 승인):
        /// 고정 자리 표 (빌더 SPOTS 그대로)를 만든 뒤 여기 자리 (템플릿 좌표, 3 cm 안)를 굽기 때 뺌. 고른 기준 = 양옆 벽 · 난간 사이 1.9 m 안 길목에 선 자리 +
        /// 걷는 넓이 100 m²당 쉬는 자리 9 넘는 방은 쉬는 자리 약 25% (서는 자리 → 바짝 붙은 자리, 벤치는 한 칸 건너 — 서 있는 주민은 서는 자리 사이를 걷고 앉은 주민도 가끔 일어나 걸음).
        /// 일하는 자리 · 놀이기구 좌석 (식량 공장 관람차 곤돌라 · 화물 환적장 보트)은 그대로. 정련 콤비나트 · 심우주 통신기지 착지 원판 자리는 표 자체에서 뺐음.
        /// </summary>
        public static readonly Dictionary<string, Vector3[]> TrimmedSpots = new Dictionary<string, Vector3[]>
        {
            {
                "Admin", new[]   // 15 → 13
                {
                    new Vector3(0.5f, -0.87f, 0.75f), new Vector3(0.5f, -0.87f, -0.75f)
                }
            },
            {
                "EvoArcology", new[]   // 31 → 23
                {
                    new Vector3(1.11f, 11.33f, 4.05f), new Vector3(3.059f, 11.33f, 1.267f), new Vector3(5.229f, 19.13f, 4.86f), new Vector3(3.14f, 19.13f, 5.229f),
                    new Vector3(5.578f, 10.92f, 7.236f), new Vector3(1.41f, 10.92f, 6.501f), new Vector3(0.821f, 10.92f, 2.31f), new Vector3(4.625f, 10.92f, 0.455f)
                }
            },
            {
                "EvoBiodome", new[]   // 51 → 40
                {
                    new Vector3(12.25f, -1.3f, 4.4f), new Vector3(8.7f, -1.3f, 3.0f), new Vector3(11.4f, -1.3f, 1.95f), new Vector3(13.4f, -1.3f, 7.15f),
                    new Vector3(15.1f, -1.3f, 3.4f), new Vector3(-1.04f, -1.3f, 3.08f), new Vector3(0.58f, -1.3f, 6.54f), new Vector3(23.4f, -1.3f, 1.6f),
                    new Vector3(21.7f, -1.3f, 2.15f), new Vector3(25.4f, -1.3f, 3.3f), new Vector3(4.0f, -1.3f, -1.6f)
                }
            },
            {
                "EvoCargoTransfer", new[]   // 24 → 20
                {
                    new Vector3(1.71f, -0.88f, 3.92f), new Vector3(6.45f, -0.88f, 5.22f), new Vector3(10.1f, -1.3f, 2.4f), new Vector3(2.95f, -1.3f, 4.35f)
                }
            },
            {
                "EvoCivicHall", new[]   // 67 → 51
                {
                    new Vector3(-3.207f, -0.87f, -2.726f), new Vector3(-3.031f, -0.87f, -3.031f), new Vector3(-3.031f, -0.87f, 11.031f), new Vector3(18.925f, -0.87f, -2.9f),
                    new Vector3(12.2f, -1.3f, 1.42f), new Vector3(12.0f, -1.3f, -1.3f), new Vector3(17.5f, -1.3f, -1.8f), new Vector3(16.2f, -1.3f, 10.6f),
                    new Vector3(10.2f, -1.3f, 10.4f), new Vector3(21.3f, -1.3f, 1.7f), new Vector3(26.3f, -1.3f, -2.3f), new Vector3(9.356f, -1.3f, 5.95f),
                    new Vector3(-1.356f, -1.3f, 5.95f), new Vector3(2.05f, -1.3f, -1.356f), new Vector3(9.356f, -1.3f, 2.05f), new Vector3(1.5f, -1.3f, 11.0f)
                }
            },
            {
                "EvoCulture", new[]   // 28 → 21
                {
                    new Vector3(5.167f, -0.85f, 5.167f), new Vector3(2.833f, -0.85f, 5.167f), new Vector3(2.833f, -0.85f, 2.833f), new Vector3(5.167f, -0.85f, 2.833f),
                    new Vector3(5.803f, -0.85f, 5.803f), new Vector3(2.197f, -0.85f, 5.803f), new Vector3(4.0f, -1.3f, 9.6f)
                }
            },
            {
                "EvoFoodFactory", new[]   // 47 → 37
                {
                    new Vector3(13.6f, -1.3f, -1.75f), new Vector3(18.4f, -1.3f, 1.75f), new Vector3(19.4f, -1.3f, -1.75f), new Vector3(-3.2f, -1.3f, 1.8f),
                    new Vector3(-1.6f, -1.3f, 2.9f), new Vector3(11.0f, -1.3f, -3.2f), new Vector3(21.0f, -1.3f, -3.2f), new Vector3(33.6f, -1.3f, 2.9f),
                    new Vector3(35.2f, -1.3f, -1.8f), new Vector3(9.8f, -1.3f, 3.2f)
                }
            },
            {
                "EvoFusionPlant", new[]   // 25 → 20
                {
                    new Vector3(0.15f, -1.3f, 4.0f), new Vector3(11.2f, -1.3f, 1.45f), new Vector3(11.2f, -1.3f, 6.55f), new Vector3(18.55f, -1.3f, 3.3f),
                    new Vector3(18.55f, -1.3f, 4.7f)
                }
            },
            {
                "EvoGridHub", new[]   // 34 → 27
                {
                    new Vector3(-2.438f, -0.87f, -2.036f), new Vector3(-2.281f, -0.87f, -2.281f), new Vector3(18.036f, -0.87f, -2.438f), new Vector3(18.281f, -0.87f, -2.281f),
                    new Vector3(-2.036f, -0.87f, 10.438f), new Vector3(-2.281f, -0.87f, 10.281f), new Vector3(18.281f, -0.87f, 10.281f)
                }
            },
            {
                "EvoOrbitalMirror", new[]   // 38 → 30
                {
                    new Vector3(-2.438f, -0.87f, -2.036f), new Vector3(-2.281f, -0.87f, -2.281f), new Vector3(26.036f, -0.87f, -2.438f), new Vector3(26.281f, -0.87f, -2.281f),
                    new Vector3(-2.036f, -0.87f, 10.438f), new Vector3(-2.281f, -0.87f, 10.281f), new Vector3(26.281f, -0.87f, 10.281f), new Vector3(5.9f, -1.3f, -1.7f)
                }
            },
            {
                "EvoRadiationWall", new[]   // 25 → 19
                {
                    new Vector3(0.5f, -1.3f, -1.42f), new Vector3(15.5f, -1.3f, -1.42f), new Vector3(-3.1f, -1.3f, 3.9f), new Vector3(18.9f, -1.3f, 2.7f),
                    new Vector3(-0.05f, -1.3f, 0.35f), new Vector3(9.25f, -1.3f, 0.35f)
                }
            },
            {
                "EvoRefineryCombine", new[]   // 26 → 20
                {
                    new Vector3(10.82f, -0.3f, 4.5f), new Vector3(5.18f, -0.3f, 4.5f), new Vector3(2.74f, -0.3f, 2.585f), new Vector3(13.26f, -0.3f, 2.585f),
                    new Vector3(13.26f, -0.3f, 6.415f), new Vector3(2.74f, -0.3f, 6.415f)
                }
            },
            {
                "EvoRepairCommand", new[]   // 23 → 20 (셋째 = 왼쪽 가운데 칸 옆문 바로 안 — 문 계단 자리, 2026-11-19)
                {
                    new Vector3(4.523f, -1.63f, 3.112f), new Vector3(10.303f, -1.63f, 1.831f), new Vector3(-2.8f, -2.08f, 8.4f)
                }
            },
            {
                "EvoResearchInstitute", new[]   // 9 → 4
                {
                    new Vector3(0.6f, -1.3f, -3.35f), new Vector3(8.2f, -1.3f, -3.35f), new Vector3(4.0f, -1.3f, 11.25f), new Vector3(4.0f, -1.3f, 6.55f),
                    new Vector3(6.55f, -1.3f, 4.0f)
                }
            },
            {
                "EvoSecurity", new[]   // 20 → 17
                {
                    new Vector3(4.9f, -0.87f, -0.95f), new Vector3(2.55f, -0.87f, -0.95f), new Vector3(5.45f, -0.87f, -0.95f)
                }
            },
            {
                "EvoSecurityHQ", new[]   // 26 → 21
                {
                    new Vector3(-2.75f, -0.87f, 4.43f), new Vector3(1.9f, -1.3f, -0.4f), new Vector3(-1.4f, -1.3f, -0.6f), new Vector3(-1.9f, -1.3f, 6.5f),
                    new Vector3(2.9f, -1.3f, 6.35f)
                }
            },
            {
                "EvoShieldDome", new[]   // 20 → 15
                {
                    new Vector3(9.25f, -0.82f, -1.44f), new Vector3(6.41f, -0.87f, -1.05f), new Vector3(-1.6f, -1.3f, -2.9f), new Vector3(2.2f, -1.3f, 10.6f),
                    new Vector3(5.812f, 6.1f, 5.751f)
                }
            },
            {
                "EvoStorageComplex", new[]   // 17 → 15
                {
                    new Vector3(0.56f, -1.3f, 3.0f), new Vector3(23.44f, -1.3f, 3.0f)
                }
            },
            {
                "EvoWelfare", new[]   // 18 → 14
                {
                    new Vector3(-2.05f, -0.86f, 5.05f), new Vector3(2.05f, -0.86f, 5.05f), new Vector3(0.0f, -1.3f, 4.35f), new Vector3(0.0f, -1.3f, 6.05f)
                }
            },
            {
                "Passenger", new[]   // 17 → 13
                {
                    new Vector3(5.65f, -0.87f, 1.55f), new Vector3(6.25f, -0.87f, 1.55f), new Vector3(9.15f, -0.87f, 1.55f), new Vector3(9.75f, -0.87f, 1.55f)
                }
            },
        };

        /// <summary>
        /// 진화 2단계 치안 본부 (sh_builder SPOTS): 일하는 자리 = 창구 직원 의자 셋 (가운데부터, 일터 없는 주민도 — OpenWork) · 상황실 레이더 곁 둘 · 안내 데스크,
        /// 쉬는 자리 = 광장 벤치 6 (민원인, 번호표 뽑고 창구로 — <see cref="Interior.InteriorQueueBoard"/>) · 청사 안 벤치 4 (앉음) + 돌아다니는 자리 (광장은 우주복).
        /// </summary>
        /// <summary>
        /// 진화 2단계 드론 정비창 (dd_builder SPOTS): 일하는 자리 = 수리 칸 여섯 공구 선반 앞 · 옥상 이착륙장 곁 둘 (서서, 일터 없는 주민도 — OpenWork),
        /// 쉬는 자리 = 뚫린 홀 원형 벤치 4 · 1층 벤치 2 · 관제 의자 2 · 2층 벤치 2 · 관람석 앞줄 6 (앉아서 쇼 봄 — 위 줄은 일어나면 아래 줄 위에 서게 되어 플레이어 자리로만) · 뒤 갑판 벤치 2
        /// + 서는 자리 (뚫린 홀 난간 · 비행장 앞 · 옥상). 옥상 · 갑판 = 우주복.
        /// </summary>
        /// <summary>
        /// 진화 2단계 화물 환적장 (ct_builder SPOTS): 탄 자리 = 보트마다 뒷줄 둘 (주민을 보트로 옮겨 태움 — <see cref="Interior.InteriorFlumeRide"/>, 먼저 채움),
        /// 일하는 자리 = 관제 책상 · 코스 모형 · 정차장 운행원 (서서), 쉬는 자리 = 관람석 1줄 셋 · 서쪽 광장 벤치 둘 · 남서 귀퉁이 둘 · 라운지 넷 (앉음, 나머지는 플레이어 몫)
        /// + 서는 자리 (사진 · 낙하 · 나무 · 출발 구경). 광장 · 부두 = 우주복, 산 속 홀 = 실내.
        /// </summary>
        private static List<ResidentSpot> EvoCargoTransferSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var seat in InteriorTemplateBuilder.CargoRiderSeats())
                list.Add(new ResidentSpot(seat, 90f, ResidentPose.Sit));
            foreach (var (x, z, yaw) in new[] { (13.05f, 4.32f, 90f), (11.05f, 4.25f, -90f), (12.70f, 7.35f, 0f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand, work: true));
            // 엉덩이 = 방석 앞 끝 − 0.07 (주민 종아리가 방석을 뚫지 않게)
            foreach (var (x, y, z, yaw) in new[]
            {
                (11.77f, -0.88f, -2.125f, -90f), (11.77f, -0.88f, -1.575f, -90f), (11.77f, -0.88f, -1.025f, -90f),   // 관람석 1줄
                (2.89f, -0.88f, -0.30f, 90f), (2.89f, -0.88f, 0.30f, 90f),                                            // 서쪽 광장 벤치
                (-1.003f, -0.87f, -0.814f, 62.5f), (-0.714f, -0.87f, -1.103f, 27.5f),                                 // 남서 귀퉁이
                (1.71f, -0.88f, 3.92f, 90f), (1.71f, -0.88f, 4.28f, 90f), (5.95f, -0.88f, 5.22f, 180f), (6.45f, -0.88f, 5.22f, 180f),   // 라운지
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Sit));
            foreach (var (x, z, yaw) in new[] { (6.20f, 1.80f, 35f), (10.10f, 2.40f, -72f), (2.95f, 4.35f, 9f), (15.45f, 7.05f, 60f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 저장 단지 (sc_builder SPOTS): 탄 자리 = 안 줄 캡슐 셋 안장 (주민을 캡슐로 옮겨 태움 — <see cref="Interior.InteriorCarousel"/>, 먼저 채움),
        /// 일하는 자리 = 창고 둘 캡슐 내리는 자리 · 매표소 곁 (서서), 쉬는 자리 = 창고 진열창 벤치 둘 · 광장 벤치 둘 (한 자리씩, 나머지는 플레이어 몫)
        /// + 서는 자리 (회전목마 구경 · 선반 통로). 갑판 · 회전목마 = 우주복, 창고 = 실내.
        /// </summary>
        private static List<ResidentSpot> EvoStorageComplexSpots()
        {
            var list = new List<ResidentSpot>();
            var seats = InteriorTemplateBuilder.StorageRiderSeats(out var yaws);
            for (int i = 0; i < seats.Length; i++)
                list.Add(new ResidentSpot(seats[i], yaws[i], ResidentPose.Sit));
            foreach (var (x, z, yaw) in new[] { (4.98f, 5.7f, 90f), (19.02f, 5.7f, -90f), (12.9f, -2.1f, -30f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand, work: true));
            // 엉덩이 = 방석 앞 끝 − 0.07
            foreach (var (x, z, yaw) in new[] { (1.36f, -1.27f, 180f), (21.84f, -1.27f, 180f), (8.85f, -0.47f, 0f), (14.45f, -0.47f, 0f) })
                list.Add(new ResidentSpot(new Vector3(x, -0.88f, z), yaw, ResidentPose.Sit));
            foreach (var (x, z, yaw) in new[] { (10.2f, 10.9f, 165f), (13.8f, 10.9f, -165f), (12f, 11f, 180f), (7.2f, 1.2f, 60f), (16.8f, 6.8f, -120f), (0.56f, 3f, 90f), (23.44f, 3f, -90f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 연구원 (mz_builder SPOTS): 일하는 자리 = 연구실 책상 셋 (서서, 화면을 봄), 쉬는 자리 = 연구실 벤치 한 자리 (나머지는 플레이어 몫)
        /// + 서는 자리 (미로 밖 갑판 · 연구실 둘레 — 미로 길 안에는 두지 않음: 길 폭 1.4 ~ 1.5라 선 주민이 길을 막음, 사용자 2026-11-10).
        /// 입구 앞 자리는 걸어 다녀도 (0.8 ~ 1.4 m) 아치 · 길잡이 화면에 닿지 않는 거리. 미로 · 갑판 = 우주복, 연구실 = 실내.
        /// </summary>
        private static List<ResidentSpot> EvoResearchInstituteSpots()
        {
            var list = new List<ResidentSpot>();
            var c = Interior.ResearchMaze.Center;
            foreach (var a in new[] { 0f, 90f, 270f })
            {
                float r = a * Mathf.Deg2Rad;
                list.Add(new ResidentSpot(new Vector3(c.x + 1.12f * Mathf.Cos(r), Floor, c.z + 1.12f * Mathf.Sin(r)), Mathf.Atan2(Mathf.Cos(r), Mathf.Sin(r)) * Mathf.Rad2Deg, ResidentPose.Stand, work: true));
            }
            var seat = InteriorTemplateBuilder.MazeBenchSeat(InteriorTemplateBuilder.MazeBenchAngles[0]);
            list.Add(new ResidentSpot(new Vector3(seat.x, seat.y, seat.z), seat.w, ResidentPose.Sit));
            foreach (var (x, z, yaw) in new[] { (0.6f, -3.35f, 20f), (8.2f, -3.35f, -20f), (4.0f, 11.25f, 180f), (4.0f, 6.55f, 180f), (6.55f, 4.0f, -90f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 3단계 궤도 도시 (oc_builder 자리 — 3단계 = 맨몸, 우주복 없음): 사는 방 (일하는 자리 없음).
        /// 앉는 자리 = 역 승강장 벤치 둘 (선로를 봄), 서는 자리 = 승강장 · 호숫가 정자 · 다리 넷 (강을 따라 봄) · 언덕 아래 · 위 단 · 꼭대기 광장 · 뿌리 홀 ·
        /// 기둥 테라스 넷 (대각선 화단 쪽, 난간 안쪽 길 폭 0.76 m를 남김) · 강 바깥 잔디. 계단 · 다리 가운데 · 엘리베이터 문 · 문 쪽 다리는 비킴.
        /// </summary>
        private static List<ResidentSpot> EvoOrbitalCitySpots()
        {
            var list = new List<ResidentSpot>();
            Vector3 P(float r, float deg, float y) => Interior.OrbitalCity.Polar(r, deg, y);
            float Out(float deg) => Interior.OrbitalCity.OutwardYaw(deg);
            float yp = Interior.OrbitalCity.PlatformTop;
            foreach (float d in new[] { Interior.OrbitalCity.StationAngle - 8f, Interior.OrbitalCity.StationAngle + 8f })
            {
                foreach (float t in new[] { -0.3f, 0.3f })
                    list.Add(new ResidentSpot(P(Interior.OrbitalCity.TrackRadius + 2.2f, d + t / (Interior.OrbitalCity.TrackRadius + 2.2f) * Mathf.Rad2Deg, yp + 0.45f), Out(d) + 180f, ResidentPose.Sit));
            }
            list.Add(new ResidentSpot(P(18.5f, Interior.OrbitalCity.StationAngle, yp), Out(Interior.OrbitalCity.StationAngle) + 180f, ResidentPose.Stand));
            list.Add(new ResidentSpot(P(18.7f, Interior.OrbitalCity.StationAngle - 13f, yp), Out(Interior.OrbitalCity.StationAngle - 13f) + 180f, ResidentPose.Stand));
            var pond = P(19f, 225f, Floor);
            var pav = P(19.3f, 235.5f, Floor + 0.18f);
            list.Add(new ResidentSpot(pav, Mathf.Atan2(pond.x - pav.x, pond.z - pav.z) * Mathf.Rad2Deg, ResidentPose.Stand));   // 정자에서 연꽃 호수를 봄
            foreach (float d in new[] { 45f, 135f, 225f, 315f })
            {
                float a = d * Mathf.Deg2Rad;
                var side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.75f;
                list.Add(new ResidentSpot(P(12.8f, d, Floor + 0.61f) + side, Interior.OrbitalCity.ForwardYaw(d), ResidentPose.Stand));   // 다리 위 한쪽 (강을 따라)
            }
            list.Add(new ResidentSpot(P(9.1f, 280f, Floor + 2.8f), Out(280f), ResidentPose.Stand));    // 아래 단 (폭포 옆) — 단 가장자리 난간 (가장자리 안 0.32) 안
            list.Add(new ResidentSpot(P(9.1f, 0f, Floor + 2.8f), Out(0f), ResidentPose.Stand));
            list.Add(new ResidentSpot(P(6.8f, 300f, Floor + 5.2f), Out(300f), ResidentPose.Stand));    // 위 단
            list.Add(new ResidentSpot(P(3.6f, 250f, Floor + 8f), Out(250f), ResidentPose.Stand));      // 꼭대기 광장 (폭포 쪽 내려다봄)
            list.Add(new ResidentSpot(P(3.6f, 80f, Floor + 8f), Out(80f), ResidentPose.Stand));
            list.Add(new ResidentSpot(P(2.0f, 135f, Floor), Out(135f) + 180f, ResidentPose.Stand));    // 뿌리 홀
            list.Add(new ResidentSpot(P(2.0f, 315f, Floor), Out(315f) + 180f, ResidentPose.Stand));
            float roof = Interior.OrbitalCity.LiftStops[Interior.OrbitalCity.LiftStops.Length - 1];   // 옥상 전망대 (가운데 층 테라스는 없앰, 2026-11-11) — 화단 (45° + 90°) 사이 문 다리 쪽
            list.Add(new ResidentSpot(P(2.6f, 0f, roof), Out(0f), ResidentPose.Stand));
            list.Add(new ResidentSpot(P(2.6f, 180f, roof), Out(180f), ResidentPose.Stand));
            list.Add(new ResidentSpot(P(15.7f, 10f, Floor), Out(10f) + 180f, ResidentPose.Stand));      // 강 바깥 잔디 (강을 봄)
            list.Add(new ResidentSpot(P(15.7f, 190f, Floor), Out(190f) + 180f, ResidentPose.Stand));
            return list;
        }

        /// <summary>바이오스피어: 능선 산책길 (계단 밭 · 호수를 내려다봄) · 물가 길 · 선착장 · 하늘 정원 · 네 모서리 · 고리 산책길 (문 · 아치 · 샘 · 계단 비킴).</summary>
        private static List<ResidentSpot> EvoBiosphereSpots()
        {
            var list = new List<ResidentSpot>();
            Vector3 P(float r, float deg, float y) => Interior.Biosphere.Polar(r, deg, y);
            float Out(float deg) => Interior.Biosphere.OutwardYaw(deg);
            float ridge = (Interior.Biosphere.RidgeInner + Interior.Biosphere.RidgeOuter) / 2f;
            foreach (float d in new[] { 60f, 120f, 240f, 300f, 180f + 20f, 20f })
                list.Add(new ResidentSpot(P(ridge, d, Interior.Biosphere.RidgeTop), Out(d) + 180f, ResidentPose.Stand));   // 능선 (안쪽을 봄)
            foreach (float d in new[] { 60f, 120f, 300f })
                list.Add(new ResidentSpot(P(3.2f, d, Floor), Out(d) + 180f, ResidentPose.Stand));                       // 물가 길 (호수 · 폭포 기둥을 봄)
            list.Add(new ResidentSpot(P(1.9f, Interior.Biosphere.PierAngle, Floor), Out(Interior.Biosphere.PierAngle) + 180f, ResidentPose.Stand));   // 선착장 끝
            foreach (float d in new[] { 0f, 120f, 240f })
                list.Add(new ResidentSpot(P(2.8f, d + 60f, Interior.Biosphere.SkyTop), Out(d + 60f), ResidentPose.Stand));   // 하늘 정원 (바깥을 내려다봄)
            list.Add(new ResidentSpot(P(14.9f, 225f, Floor + 0.15f), Out(225f) + 180f, ResidentPose.Stand));        // 정자 가운데 (bio3_builder PAV_R)
            list.Add(new ResidentSpot(P(12.4f, 300f, Floor), Out(300f) + 135f, ResidentPose.Stand));                // 연못가
            list.Add(new ResidentSpot(P(13.0f, 125f, Floor), Out(125f), ResidentPose.Stand));                       // 과수원
            list.Add(new ResidentSpot(P(12.9f, 37f, Floor), Out(37f), ResidentPose.Stand));                         // 반딧불이 숲
            foreach (float d in new[] { 25f, 128f, 205f, 318f })
                list.Add(new ResidentSpot(P(10.7f, d, Floor), Out(d) + 180f, ResidentPose.Stand));                   // 고리 산책길 (옹벽 쪽 비탈을 봄)
            return list;
        }

        private static List<ResidentSpot> EvoStellarGridSpots()
        {
            var list = new List<ResidentSpot>();
            var pc = Interior.StellarGrid.PavilionCenter;
            float Yaw(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
            // 정자 진주 벤치 (꽃 고리 안, 꿀 샘 · 떠 있는 수정을 봄 — sg3_builder BENCHES, 그네 자리는 벤치 없음)
            foreach (var (a0, a1) in new[] { (145f, 225f), (255f, 335f), (16f, 42f) })
            {
                int n = Mathf.Max(2, (int)((a1 - a0) / 14f));
                for (int k = 0; k < n; k++)
                {
                    float d = (a0 + (a1 - a0) * (k + 0.5f) / n) * Mathf.Deg2Rad;
                    var at = new Vector3(pc.x + 3.3f * Mathf.Cos(d), Floor + 0.45f, pc.z + 3.3f * Mathf.Sin(d));
                    list.Add(new ResidentSpot(at, Yaw(at, pc), ResidentPose.Sit));
                }
            }
            foreach (var (at, look) in new[]
            {
                (new Vector3(22.1f, Floor, -2.3f), new Vector3(23.6f, Floor, 0.2f)),        // 앞 산책길 → 해바라기 (해치 (3, 0) 옆)
                (new Vector3(18.2f, Floor, -2.5f), new Vector3(12f, Floor, 4f)),            // 앞 산책길 → 정자
                (new Vector3(26.4f, Floor, 10.4f), new Vector3(29f, Floor, 7.8f)),          // 뒤 산책길 → 연못
                (new Vector3(33.7f, Floor, 10.4f), new Vector3(29f, Floor, 7.8f)),     // 해치 (4, 1) 옆
                (new Vector3(44.9f, Floor, 5.8f), new Vector3(50f, Floor, 5.8f)),           // 라벤더 이랑 앞
                (new Vector3(4.1f, Floor, 5.4f), new Vector3(0f, Floor, 4.2f)),              // 꽃나무 숲 가장자리 (숲을 봄)
                (new Vector3(38.3f, Floor + 0.03f, 5.8f), new Vector3(40f, Floor, 4.6f)),   // 벌집 홀 (꿀 저장 기둥을 봄)
                (new Vector3(41.7f, Floor + 0.03f, 3.6f), new Vector3(40f, Floor, 4.6f)),
                (new Vector3(43.0f, Floor, -2.9f), new Vector3(42f, Floor, 2f)),            // 꿀 언덕 앞 (올려다봄)
                (new Vector3(23.9f, Interior.StellarGrid.Lookout.y, 7.4f), new Vector3(12f, Floor, 4f)),   // 전망대 (정원을 내려다봄)
            })
                list.Add(new ResidentSpot(at, Yaw(at, look), ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 궤도 방어망 "등대 곶 해안" (od3_builder SPOTS): 등대 발코니 · 하늘 다리 · 곶 윗면 (오두막 앞 · 망원경 · 벤치 둘) · 해변 (유목 · 선베드 셋) ·
        /// 방파제 (벤치 둘 · 끝 등불대 참) · 동굴 · 곶 둘레 자갈 해안.
        /// </summary>
        private static List<ResidentSpot> EvoOrbitalDefenseSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (at, yaw, pose, lie) in new[]
            {
                (new Vector3(4.512f, 8.6f, 3.861f), 96.3f, ResidentPose.Stand, false),
                (new Vector3(-0.762f, 6.7f, 7.931f), 300.0f, ResidentPose.Stand, false),
                (new Vector3(8.685f, 6.7f, 8.153f), 250.0f, ResidentPose.Stand, false),
                (new Vector3(2.05f, 3.76f, 2.0f), 180.0f, ResidentPose.Stand, false),
                (new Vector3(6.65f, 3.76f, 3.6f), 60.0f, ResidentPose.Stand, false),
                (new Vector3(3.2f, 4.22f, 0.0f), 186.6f, ResidentPose.Sit, false),
                (new Vector3(13.2f, -1.02f, -2.95f), 180.0f, ResidentPose.Sit, false),
                (new Vector3(25.4f, -0.935f, -2.7f), 0.0f, ResidentPose.Sit, true),
                (new Vector3(27.4f, -0.935f, -2.7f), 0.0f, ResidentPose.Sit, true),
                (new Vector3(29.4f, -0.935f, -2.7f), 0.0f, ResidentPose.Sit, true),
                (new Vector3(33.1f, -1.18f, 4.2f), 200.0f, ResidentPose.Stand, false),
                (new Vector3(17.94f, -0.72f, 9.891f), 181.8f, ResidentPose.Sit, false),
                (new Vector3(26.73f, -0.72f, 8.829f), 195.7f, ResidentPose.Sit, false),
                (new Vector3(12.209f, -1.18f, 10.701f), 270.0f, ResidentPose.Stand, false),
                (new Vector3(21.501f, -1.18f, 10.448f), 270.0f, ResidentPose.Stand, false),
                (new Vector3(28.904f, -1.18f, 8.862f), 270.0f, ResidentPose.Stand, false),
                (new Vector3(7.816f, -1.3f, 2.361f), 0.0f, ResidentPose.Stand, false),
                (new Vector3(12.0f, -1.3f, -1.5f), 0.0f, ResidentPose.Stand, false),
                (new Vector3(16.5f, -1.3f, -1.5f), 20.0f, ResidentPose.Stand, false),
                (new Vector3(22.5f, -1.3f, -1.6f), 340.0f, ResidentPose.Stand, false),
                (new Vector3(-2.7f, -1.3f, 6.0f), 90.0f, ResidentPose.Stand, false),
                (new Vector3(-2.6f, -1.3f, 2.4f), 90.0f, ResidentPose.Stand, false),
                (new Vector3(2.2f, -1.3f, 11.0f), 0.0f, ResidentPose.Stand, false),
                (new Vector3(6.6f, -1.3f, -2.4f), 0.0f, ResidentPose.Stand, false),
            })
                list.Add(new ResidentSpot(at, yaw, pose, lie: lie));   // 선베드 = 누운 자리 (앉은 채 눕고 옆으로 일어섬, 2026-11-13)
            return list;
        }

        /// <summary>
        /// 수리 사령부 "반딧불 고목 치유소" (rc3_builder SPOTS): 공방 둘 (작업대 앞) · 연못가 벤치 · 꼭대기 관측대 다섯 (바깥을 봄) · 앞 빈터 · 언덕 둘레 (고목을 봄).
        /// 나무집 마루 고리는 폭 1.08 m라 서는 자리 없음 (체크리스트 36).
        /// </summary>
        private static List<ResidentSpot> EvoRepairCommandSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (at, yaw, pose, lie) in new[]
            {
                (new Vector3(4.523f, -1.63f, 3.112f), 65.0f, ResidentPose.Stand, false),
                (new Vector3(10.303f, -1.63f, 1.831f), 330.0f, ResidentPose.Stand, false),
                (new Vector3(8.0f, -1.62f, 18.4f), 117.3f, ResidentPose.Sit, false),
                (new Vector3(10.858f, 9.2f, 6.77f), 60.0f, ResidentPose.Stand, false),
                (new Vector3(8.0f, 9.2f, 8.42f), 0.0f, ResidentPose.Stand, false),
                (new Vector3(5.142f, 9.2f, 6.77f), 300.0f, ResidentPose.Stand, false),
                (new Vector3(5.472f, 9.2f, 2.999f), 230.0f, ResidentPose.Stand, false),
                (new Vector3(11.188f, 9.2f, 4.266f), 105.0f, ResidentPose.Stand, false),
                (new Vector3(-2.8f, -2.08f, 8.4f), 106.9f, ResidentPose.Stand, false),
                (new Vector3(17.9f, -2.08f, 17.1f), 219.6f, ResidentPose.Stand, false),
                (new Vector3(-3.0f, -2.08f, 18.4f), 140.4f, ResidentPose.Stand, false),
                (new Vector3(12.4f, -2.08f, -2.6f), 330.3f, ResidentPose.Stand, false),
                (new Vector3(7.3f, -2.08f, 16.6f), 176.5f, ResidentPose.Stand, false),
                (new Vector3(9.8f, -2.08f, 18.6f), 187.6f, ResidentPose.Stand, false),
                (new Vector3(15.6f, -2.08f, 18.4f), 209.8f, ResidentPose.Stand, false),
                (new Vector3(16.2f, -2.08f, 14.2f), 222.1f, ResidentPose.Stand, false),
                (new Vector3(12.7f, -1.63f, 8.7f), 232.7f, ResidentPose.Stand, false),
                (new Vector3(-1.4f, -2.08f, 11.5f), 124.2f, ResidentPose.Stand, false),
                (new Vector3(4.6f, -2.08f, 13.4f), 157.7f, ResidentPose.Stand, false),
                (new Vector3(1.8f, -1.63f, 5.6f), 94.4f, ResidentPose.Stand, false),
                (new Vector3(1.8f, -2.08f, -1.6f), 42.7f, ResidentPose.Stand, false),
                (new Vector3(14.2f, -2.049f, 0.4f), 307.3f, ResidentPose.Stand, false),
                (new Vector3(18.3f, -2.08f, 11.5f), 238.2f, ResidentPose.Stand, false),
            })
                list.Add(new ResidentSpot(at, yaw, pose, lie: lie));
            return list;
        }

        /// <summary>
        /// 궤도 항만 "진주 조개 항구" (op3_builder SPOTS — 바닥 7 × 2칸 25자리): 해변 벤치 셋 (앉음) · 해변 · 분수 마당 · 산호 섬 풀밭 · 궁전 안 · 방파제 · 진주 잔교 · 잔교 끝 ·
        /// 모래톱 (조개 잡기 단 · 앵무조개 · 등대 옆) · 전망대 원판 둘 (섬 첨탑 · 등대 — 바다를 봄). 선착장 마루 · 좁은 잔교 끝 참엔 서는 자리 없음 (체크리스트 36).
        /// </summary>
        private static List<ResidentSpot> EvoOrbitalPortSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (at, yaw, pose, lie) in new[]
            {
                (new Vector3(18.0f, -0.84f, -2.85f), 360.0f, ResidentPose.Sit, false),
                (new Vector3(30.0f, -0.84f, -2.85f), 360.0f, ResidentPose.Sit, false),
                (new Vector3(39.8f, -0.84f, -3.1f), 360.0f, ResidentPose.Sit, false),
                (new Vector3(13.161f, -1.3f, -2.0f), 0.0f, ResidentPose.Stand, false),
                (new Vector3(26.4f, -1.3f, -2.5f), 340.0f, ResidentPose.Stand, false),
                (new Vector3(33.4f, -1.3f, -2.6f), 0.0f, ResidentPose.Stand, false),
                (new Vector3(12.8f, -1.3f, -1.693f), 200.0f, ResidentPose.Stand, false),
                (new Vector3(6.8f, -1.3f, -1.561f), 90.0f, ResidentPose.Stand, false),
                (new Vector3(2.6f, -1.282f, 1.8f), 30.0f, ResidentPose.Stand, false),
                (new Vector3(-0.4f, -1.3f, 6.561f), 330.0f, ResidentPose.Stand, false),
                (new Vector3(7.8f, -1.282f, 2.161f), 0.0f, ResidentPose.Stand, false),
                (new Vector3(4.8f, -0.7f, 4.2f), 0.0f, ResidentPose.Stand, false),
                (new Vector3(14.6f, -1.3f, 10.746f), 270.0f, ResidentPose.Stand, false),
                (new Vector3(21.0f, -1.3f, 10.3f), 270.0f, ResidentPose.Stand, false),
                (new Vector3(28.0f, -1.3f, 10.4f), 270.0f, ResidentPose.Stand, false),
                (new Vector3(35.4f, -1.24f, 9.6f), 300.0f, ResidentPose.Stand, false),
                (new Vector3(47.2f, -1.24f, 10.6f), 270.0f, ResidentPose.Stand, false),
                (new Vector3(50.4f, -1.24f, 6.6f), 180.0f, ResidentPose.Stand, false),
                (new Vector3(37.0f, -1.3f, 1.0f), 120.0f, ResidentPose.Stand, false),
                (new Vector3(42.0f, -1.3f, 3.3f), 90.0f, ResidentPose.Stand, false),
                (new Vector3(50.2f, -1.3f, -1.4f), 150.0f, ResidentPose.Stand, false),
                (new Vector3(44.0f, -1.3f, -2.946f), 90.0f, ResidentPose.Stand, false),
                (new Vector3(18.0f, -1.3f, 10.4f), 270.0f, ResidentPose.Stand, false),
                (new Vector3(9.214f, 0.75f, 7.148f), 100.0f, ResidentPose.Stand, false),
                (new Vector3(47.495f, 0.75f, 1.929f), 200.0f, ResidentPose.Stand, false),
            })
                list.Add(new ResidentSpot(at, yaw, pose, lie: lie));
            return list;
        }

        /// <summary>
        /// AI 중추 "수정 뇌 미로 정원" (ai3_builder SPOTS — 바닥 L자 일곱 칸 21자리): 빈터 벤치 둘 (앉음, 정자를 봄) · 빈터 둘레 길 (폭 2.07 — 해치 · 벤치 · 미로 틈 비킴) ·
        /// 앞마당 둘 (해치 틀 · 미로 입구 틈 비킴) · 드론 마당 풀밭. 벽 앞 길 (1.33 m) · 미로 길 (1.34 m)엔 서는 자리 없음 (체크리스트 36).
        /// </summary>
        private static List<ResidentSpot> EvoAICoreSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (at, yaw, pose, lie) in new[]
            {
                (new Vector3(4.147f, -1.585f, 5.402f), 110.0f, ResidentPose.Sit, false),
                (new Vector3(4.147f, -1.585f, 2.598f), 70.0f, ResidentPose.Sit, false),
                (new Vector3(6.451f, -2.045f, 6.914f), 152.0f, ResidentPose.Stand, false),
                (new Vector3(5.548f, -2.045f, 6.208f), 132.0f, ResidentPose.Stand, false),
                (new Vector3(5.548f, -2.045f, 1.792f), 48.0f, ResidentPose.Stand, false),
                (new Vector3(6.451f, -2.045f, 1.086f), 28.0f, ResidentPose.Stand, false),
                (new Vector3(9.549f, -2.045f, 6.914f), 208.0f, ResidentPose.Stand, false),
                (new Vector3(9.549f, -2.045f, 1.086f), 332.0f, ResidentPose.Stand, false),
                (new Vector3(0.114f, -2.045f, 5.114f), 225.0f, ResidentPose.Stand, false),
                (new Vector3(-2.714f, -2.045f, 5.414f), 135.0f, ResidentPose.Stand, false),
                (new Vector3(-2.714f, -2.045f, 2.586f), 45.0f, ResidentPose.Stand, false),
                (new Vector3(0.264f, -2.045f, 2.846f), 315.0f, ResidentPose.Stand, false),
                (new Vector3(18.714f, -2.045f, 5.414f), 225.0f, ResidentPose.Stand, false),
                (new Vector3(15.586f, -2.045f, 4.895f), 135.0f, ResidentPose.Stand, false),
                (new Vector3(15.886f, -2.045f, 2.886f), 45.0f, ResidentPose.Stand, false),
                (new Vector3(18.714f, -2.045f, 2.586f), 315.0f, ResidentPose.Stand, false),
                (new Vector3(21.0f, -2.08f, 0.1f), 90.0f, ResidentPose.Stand, false),   // 둥지 구석 다시 짬 (모든 면 연결 2026-11-19 — 온실 · 탑 옮김, 20.08 · 21.761 자리 뺌)
                (new Vector3(26.2f, -2.08f, 3.2f), 200.0f, ResidentPose.Stand, false),
                (new Vector3(20.54f, -2.08f, 0.25f), 0.0f, ResidentPose.Stand, false),
            })
                list.Add(new ResidentSpot(at, yaw, pose, lie: lie));
            return list;
        }

        /// <summary>
        /// 진화 4단계 심우주 통신기지 (ds4_builder SPOTS — 칸마다 다섯, 걸어서 닿는 풀밭 · 강 · 돔 · 접시를 봄): 앉는 자리 = 초승달 벤치 (강 · 돔을 봄),
        /// 서는 자리 = 다리 앞 · 옆 돔 문 앞 · 접시 조작반 옆 · 별자리 광장 곁 · 가운데 관측실 옆 · 뒤 강가 (해치 틀 · 문 앞 · 길 · 물가 비움).
        /// 승강판 착지 원판 옆 셋은 뺌 (2026-11-17 — 주민이 덜 붐비게, 15 → 12, 빌더 DROP_SPOTS).
        /// </summary>
        private static List<ResidentSpot> EvoDeepSpaceCommSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (at, yaw, pose) in new[]
            {
                (new Vector3(12.6f, -0.8f, -3.26f), 0.0f, ResidentPose.Sit),
                (new Vector3(-0.95f, -1.299f, -0.75f), 140.4f, ResidentPose.Stand),
                (new Vector3(2.0f, -1.296f, -2.95f), 297.7f, ResidentPose.Stand),
                (new Vector3(1.633f, -1.301f, 2.325f), 234.3f, ResidentPose.Stand),
                (new Vector3(4.0f, -1.274f, 1.35f), 325.5f, ResidentPose.Stand),
                (new Vector3(5.45f, -1.298f, -0.55f), 205.3f, ResidentPose.Stand),
                (new Vector3(10.35f, -1.3f, -0.35f), 271.2f, ResidentPose.Stand),
                (new Vector3(6.0f, -1.298f, 2.95f), 114.2f, ResidentPose.Stand),
                (new Vector3(11.975f, -1.296f, -1.567f), 160.2f, ResidentPose.Stand),
                (new Vector3(6.3f, -1.299f, -1.95f), 116.6f, ResidentPose.Stand),
                (new Vector3(17.075f, -1.301f, -0.533f), 218.2f, ResidentPose.Stand),
                (new Vector3(11.75f, -1.305f, 1.7f), 47.2f, ResidentPose.Stand),
            })
                list.Add(new ResidentSpot(at, yaw, pose));
            return list;
        }

        private static List<ResidentSpot> EvoDroneDepotSpots()
        {
            const float L1 = 3.64f, Roof = 8.37f;
            var list = new List<ResidentSpot>();
            foreach (var (x, y, z, yaw) in new[]
            {
                (2.14f, Floor, 2.55f, 0f), (2.14f, L1, 2.55f, 0f), (10.08f, Floor, 2.55f, 0f), (10.08f, L1, 2.55f, 0f), (16.94f, Floor, 2.55f, 0f), (16.94f, L1, 2.55f, 0f),   // 선반 앞 (드론 둘레 길을 막지 않게)
                (2.9f, Roof, 3.4f, -130f), (13.1f, Roof, 3.4f, 130f),
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Stand, work: true));
            foreach (var (x, y, z, yaw) in new[]
            {
                (5.466f, -0.83f, 8.141f, 45f), (4.334f, -0.83f, 8.141f, -45f), (4.334f, -0.83f, 7.009f, -135f), (5.466f, -0.83f, 7.009f, 135f),   // 원형 벤치
                (-0.4f, -0.86f, 9.05f, 180f), (7.7f, -0.86f, 9.05f, 180f),                                                                       // 1층 벤치
                (15.6f, 4.08f, 6.4f, 0f), (16.6f, 4.08f, 6.4f, 0f),                                                                              // 관제 의자
                (-0.35f, 4.08f, 9.1f, 180f), (10.2f, 4.08f, 9.1f, 180f),                                                                         // 2층 벤치
                (3.1f, 8.82f, 6.04f, 180f), (4.05f, 8.82f, 6.04f, 180f), (7.5f, 8.82f, 6.04f, 180f),   // 관람석 앞줄 (양 끝 = 승강판 착지 자리로 비움, 2026-11-18 — 0.25 · 9.4 · 10.35 뺌)
                (4f, -0.86f, 11.3f, 180f), (12.3f, -0.86f, 11.3f, 180f),                                                                         // 뒤 갑판
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Sit));
            foreach (var (x, y, z, yaw) in new[]
            {
                (3f, L1, 5.35f, 0f), (6f, L1, 5.35f, 0f),                 // 뚫린 홀 난간
                (15.2f, Floor, 5.25f, 0f),                                // 비행장 앞
                (2.6f, Roof, 4.5f, 20f),                                  // 옥상 (서쪽 착지 원판 옆에서 2 m 동쪽으로, 2026-11-18)
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 방사선 차폐벽 (rw_builder SPOTS): 일하는 자리 = 강 아래 회랑 방사선 경보판 앞 · 찻집 (서서, 일터 없는 주민도 — OpenWork), 쉬는 자리 = 찻집 귀퉁이 벤치 4 · 북쪽 벤치 2 · 돌 벤치 2 · 병풍 앞 벤치 4 (앉음, 나머지 벤치는 플레이어 몫 — 자리가 44면 43명이 들어와 길을 막음)
        /// + 서는 자리 (병풍 앞 · 마당 · 갑판 = 우주복, 강둑 회랑 = 난간에 붙어, 전시 회랑 · 찻집 = 실내).
        /// </summary>
        private static List<ResidentSpot> EvoRadiationWallSpots()
        {
            var list = new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(16.5f, Floor, 1.35f), 0f, ResidentPose.Stand, work: true),
                new ResidentSpot(new Vector3(5.1f, Floor, 9.2f), -80f, ResidentPose.Stand, work: true),
            };
            foreach (var (x, y, z, yaw) in new[]
            {
                (-0.91f, -0.87f, 6.672f, 22.5f), (9.278f, -0.87f, 7.04f, -67.5f), (8.91f, -0.87f, 9.328f, -157.5f), (-1.278f, -0.87f, 8.96f, 112.5f),
                (1.775f, -0.86f, 9.5f, 180f), (6.225f, -0.86f, 9.5f, 180f),
                (-0.3f, -0.86f, 2.3f, 0f), (2.1f, -0.86f, 2.3f, 0f),
                (2.575f, -0.86f, -3.1f, 0f), (4.475f, -0.86f, -3.1f, 0f), (11.525f, -0.86f, -3.1f, 0f), (13.425f, -0.86f, -3.1f, 0f),
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Sit));
            foreach (var (x, y, z, yaw) in new[]
            {
                (0.5f, Floor, -1.42f, 0f), (15.5f, Floor, -1.42f, 0f),                                                    // 병풍 앞
                (-3.1f, Floor, 3.9f, 80f), (18.9f, Floor, 2.7f, -80f), (2.6f, Floor, 4.75f, 180f),                        // 마당 · 갑판
                (1.5f, 1.15f, 3.05f, 0f), (15.8f, 1.15f, 3.05f, 0f),                                                      // 강둑 회랑 난간
                (-0.05f, Floor, 0.35f, 90f), (9.25f, Floor, 0.35f, 80f),                                                  // 전시 회랑
                (2f, Floor, 7.6f, 60f), (6f, Floor, 7.6f, -60f),                                                          // 찻집
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 요새 포대 (fo_builder SPOTS): 일하는 자리 = 본성 레이더 상황판 곁 둘 (서서), 쉬는 자리 = 관람석 앞줄 (앉아서 불꽃 봄 — 위 줄은 일어나면 아래 줄 위에 서게 되어 플레이어 자리로만)
        /// + 서는 자리 (성벽 위 난간 · 연병장 · 갑판 = 우주복, 성벽 위 길은 폭이 좁아 난간에 붙어).
        /// </summary>
        private static List<ResidentSpot> EvoFortressSpots()
        {
            var list = new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(7.05f, Floor, 4.7f), 90f, ResidentPose.Stand, work: true),
                new ResidentSpot(new Vector3(8.95f, Floor, 4.7f), -90f, ResidentPose.Stand, work: true),
            };
            foreach (var (x, y, z) in new[]
            {
                (3.206f, -0.88f, 1.52f), (3.919f, -0.88f, 1.52f), (4.631f, -0.88f, 1.52f), (5.344f, -0.88f, 1.52f),
                (10.656f, -0.88f, 1.52f), (11.369f, -0.88f, 1.52f), (12.081f, -0.88f, 1.52f), (12.794f, -0.88f, 1.52f),
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), 0f, ResidentPose.Sit));
            foreach (var (x, y, z, yaw) in new[]
            {
                (-0.62f, 0.5f, 2.4f, -90f), (16.62f, 0.5f, 5.6f, 90f), (5f, 0.5f, 8.45f, 0f), (11f, 0.5f, 8.45f, 0f), (4.4f, 0.5f, -0.55f, 180f), (11.6f, 0.5f, -0.55f, 180f),   // 성벽 위 난간
                (3f, Floor, 3.2f, 40f), (13f, Floor, 3.2f, -40f), (3.1f, Floor, 5f, 120f), (12.9f, Floor, 5f, -120f),                                                               // 연병장
                (3.5f, Floor, -3.15f, 20f), (12.5f, Floor, -3.15f, -20f), (4.5f, Floor, 10.75f, 150f), (11.5f, Floor, 10.75f, -150f), (18.95f, Floor, 4f, -80f),                     // 갑판
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 실드 돔 (sd_builder SPOTS): 일하는 자리 = 집 레이더 상황판 곁 둘 (서서), 쉬는 자리 = 집 안 탁자 의자 둘 · 긴 의자 둘 · 갑판 모서리 벤치 여섯 (앉음)
        /// + 서는 자리 (갑판 · 전망대 = 우주복, 전망대는 폭이 좁아 난간에 붙어).
        /// </summary>
        private static List<ResidentSpot> EvoShieldDomeSpots()
        {
            var list = new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(8f, Floor, 0.95f), 90f, ResidentPose.Stand, work: true),
                new ResidentSpot(new Vector3(8.9f, Floor, 0.05f), 0f, ResidentPose.Stand, work: true),
            };
            foreach (var (x, y, z, yaw) in new[]
            {
                (9.25f, -0.82f, -0.26f, 180f), (9.25f, -0.82f, -1.44f, 0f),                                   // 탁자 의자
                (6.41f, -0.87f, -1.05f, 90f), (6.41f, -0.87f, -0.35f, 90f),                                   // 긴 의자
                (-3.178f, -0.87f, -2.81f, 67.5f), (-2.81f, -0.87f, -3.178f, 22.5f),                           // 갑판 모서리 벤치
                (11.178f, -0.87f, 10.81f, -112.5f), (10.81f, -0.87f, 11.178f, -157.5f),
                (-2.81f, -0.87f, 11.178f, 157.5f), (-3.178f, -0.87f, 10.81f, 112.5f),
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Sit));
            foreach (var (x, y, z, yaw) in new[]
            {
                (-1.6f, Floor, -2.9f, 20f), (2.2f, Floor, 10.6f, 150f), (10.3f, Floor, 7f, -70f), (9.3f, Floor, 4f, -50f), (-3f, Floor, 3.6f, 70f),   // 갑판
                (2.717f, 6.1f, 7.538f, -10f), (0.462f, 6.1f, 4.317f, -100f), (5.812f, 6.1f, 5.751f, 70f),                                             // 전망대 난간
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 정련 콤비나트 (rf_builder SPOTS): 일하는 자리 = 격납고 제어대 앞 넷 (책상이 낮아 서서), 쉬는 자리 = 돔 안 갤러리 벤치 여덟 (해를 봄) · 북쪽 빈터 벤치 넷 (앉음)
        /// + 서는 자리 (돔 갤러리 · 격납고 도크 = 실내, 산책로 = 우주복). 갑판 서는 자리 여섯은 뺌 (2026-11-17 승강판 착지 자리 · 옮긴 북쪽 벤치 — 사용자 "주민들이 모듈에 너무 많아서 걸어다니기 조금 불편", 32 → 26).
        /// </summary>
        private static List<ResidentSpot> EvoRefineryCombineSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (x, z) in new[] { (-1.6f, 2.15f), (-0.5f, 2.15f), (17.6f, 2.15f), (16.5f, 2.15f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), 0f, ResidentPose.Stand, work: true));
            foreach (var (x, y, z, yaw) in new[]
            {
                (11.07f, 0.13f, 6.856f, -127.5f), (10.356f, 0.13f, 7.57f, -142.5f), (5.644f, 0.13f, 7.57f, 142.5f), (4.93f, 0.13f, 6.856f, 127.5f),
                (4.93f, 0.13f, 2.144f, 52.5f), (5.644f, 0.13f, 1.43f, 37.5f), (10.356f, 0.13f, 1.43f, -37.5f), (11.07f, 0.13f, 2.144f, -52.5f),
                (12.783f, -0.87f, 8.585f, 49.5f), (11.741f, -0.87f, 9.556f, 36.5f), (4.259f, -0.87f, 9.556f, -36.5f), (3.217f, -0.87f, 8.585f, -49.5f),   // 북쪽 벤치 (az 47 · 133)
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Sit));
            foreach (var (x, y, z, yaw) in new[]
            {
                // 폭 1.3m 길 가운데는 비움 (주민이 막으면 못 지나감): 갤러리 = 안쪽 난간에 붙어, 산책로 = 바깥 난간에 붙어
                (10.82f, -0.3f, 4.5f, -90f), (5.18f, -0.3f, 4.5f, 90f),                                                                       // 돔 갤러리
                (-1.15f, Floor, 9.2f, 0f), (17.15f, Floor, 9.2f, 0f), (-0.8f, Floor, 1.25f, 0f), (16.8f, Floor, 1.25f, 0f),                   // 격납고 도크 (난간 안)
                (2.74f, -0.3f, 2.585f, -110f), (13.26f, -0.3f, 2.585f, 110f), (13.26f, -0.3f, 6.415f, 70f), (2.74f, -0.3f, 6.415f, -70f),     // 산책로
            })
                list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 식량 공장 (ff_builder SPOTS): 곤돌라 벤치 여섯 (앞에 두어 먼저 참 — InteriorFerrisWheel이 곤돌라로 옮겨 태움) · 일하는 자리 = 포장기 앞 둘 (책상 없음, 서서) ·
        /// 2층 카페 · 양 끝 마당 벤치 (앉음) + 서는 자리 (공장 1층 · 갑판, 갑판 주민은 우주복).
        /// </summary>
        private static List<ResidentSpot> EvoFoodFactorySpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (x, z, yaw) in new[] { (14.7f, -1.1f, 0f), (17.3f, 1.1f, 180f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand, work: true));
            foreach (float wheel in new[] { InteriorTemplateBuilder.FoodWheelA, InteriorTemplateBuilder.FoodWheelB })
            {
                foreach (var seat in InteriorTemplateBuilder.FoodRiderSeats(wheel))
                    list.Add(new ResidentSpot(seat, 180f, ResidentPose.Sit));
            }
            // 의자 앞쪽 끝 가까이에 앉힘: 주민 무릎 · 발이 엉덩이보다 0.14m 앞이라, 의자 가운데면 종아리가 방석을 뚫음 (의자 앞 끝 = 엉덩이 + 0.07m)
            void Seats(float forward, params (float x, float y, float z, float yaw)[] seats)
            {
                foreach (var (x, y, z, yaw) in seats)
                {
                    float a = yaw * Mathf.Deg2Rad;
                    list.Add(new ResidentSpot(new Vector3(x + Mathf.Sin(a) * forward, y, z + Mathf.Cos(a) * forward), yaw, ResidentPose.Sit));
                }
            }
            Seats(0.1f, (15.4f, 5.13f, -0.92f, 0f), (15.4f, 5.13f, 0.92f, 180f), (16.6f, 5.13f, -0.92f, 0f), (16.6f, 5.13f, 0.92f, 180f),
                (12.48f, 4.91f, -1.75f, 90f), (13.92f, 4.91f, -1.75f, -90f), (18.08f, 4.91f, -1.75f, 90f), (19.52f, 4.91f, -1.75f, -90f), (18.68f, 4.91f, 1.6f, 90f), (20.12f, 4.91f, 1.6f, -90f));
            Seats(0.06f, (20.18f, 4.86f, -0.64f, 90f), (20.18f, 4.86f, -1.36f, 90f), (11.82f, 4.86f, -1.36f, -90f), (11.82f, 4.86f, -0.64f, -90f));   // 양 끝 창 벤치 (공장 남쪽 둥근 귀퉁이 때문에 0.3 m 북쪽, 2026-11-18)
            // 양 끝 화단 (ff_builder PLANTER_X −1.6 · 33.6): 관람차 쪽을 보고 앉음 (2026-11-19 — 예전 문 쪽 자리는 새 끝 문 길)
            Seats(0.15f, (-0.57f, -0.87f, 0f, 90f), (-1.085f, -0.87f, 0.892f, 30f), (-1.085f, -0.87f, -0.892f, 150f), (32.57f, -0.87f, 0f, -90f), (33.085f, -0.87f, 0.892f, -30f), (33.085f, -0.87f, -0.892f, -150f));
            Seats(0.16f, (-3.178f, -0.87f, -2.81f, 67.5f), (-2.81f, -0.87f, -3.178f, 22.5f), (34.81f, -0.87f, -3.178f, -22.5f), (35.178f, -0.87f, -2.81f, -67.5f),
                (-2.81f, -0.87f, 3.178f, 157.5f), (-3.178f, -0.87f, 2.81f, 112.5f), (35.178f, -0.87f, 2.81f, -112.5f), (34.81f, -0.87f, 3.178f, -157.5f));
            foreach (var (x, z, yaw) in new[]
            {
                (13.6f, -1.75f, 0f), (18.4f, 1.75f, 180f), (19.4f, -1.75f, 0f),                                             // 공장 1층 통로
                (-3.2f, 1.8f, 120f), (-1.6f, 2.9f, 170f), (11f, -3.2f, 10f), (21f, -3.2f, -10f), (33.6f, 2.9f, -170f), (35.2f, -1.8f, -60f), (9.8f, 3.2f, 170f), (22.2f, 3.2f, -170f),   // 갑판
            })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        private static List<ResidentSpot> EvoBiodomeSpots()
        {
            var list = new List<ResidentSpot>();
            // 정원 돌보는 자리: 책상이 없으니 발판 없이 서서 (Work 자세면 텃밭 흙 위에 발판을 놓고 올라감)
            foreach (var (x, z, yaw) in new[] { (3.706f, 6.206f, 45f), (-0.706f, 6.206f, -45f), (-0.706f, 1.794f, -135f), (3.706f, 1.794f, 135f), (23.9f, 2.75f, -25f), (24.75f, 5.15f, -130f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand, work: true));
            foreach (var (x, z, yaw) in new[]
            {
                (10.24f, 1.35f, 0f), (10.96f, 1.35f, 0f), (12.113f, 6.145f, -100f), (11.987f, 6.855f, -100f), (-1.7f, 4.36f, 90f), (-1.7f, 3.64f, 90f), (25.255f, 2.355f, -45f), (24.745f, 1.845f, -45f),
                (5.158f, -0.515f, -120f), (6.05f, -1.03f, 180f), (6.942f, -0.515f, 120f), (17.058f, -0.515f, -120f), (17.95f, -1.03f, 180f), (18.842f, -0.515f, 120f),
                (6.942f, 8.515f, 60f), (6.05f, 9.03f, 0f), (5.158f, 8.515f, -60f), (18.842f, 8.515f, 60f), (17.95f, 9.03f, 0f), (17.058f, 8.515f, -60f),
                (-3.178f, -2.81f, 67.5f), (-2.81f, -3.178f, 22.5f), (26.81f, -3.178f, -22.5f), (27.178f, -2.81f, -67.5f), (-2.81f, 11.178f, 157.5f), (-3.178f, 10.81f, 112.5f), (27.178f, 10.81f, -112.5f), (26.81f, 11.178f, -157.5f),
            })
                list.Add(new ResidentSpot(new Vector3(x, Floor + 0.43f, z), yaw, ResidentPose.Sit));
            foreach (var (x, z, yaw) in new[]
            {
                (12.25f, 4.4f, -90f), (8.7f, 3f, 70f), (11.4f, 1.95f, -10f), (13.4f, 7.15f, -120f), (15.1f, 3.4f, -80f),   // 큰 돔
                (-1.04f, 3.08f, 70f), (0.58f, 6.54f, 160f),                                                                 // 텃밭 (고리 길 바깥쪽)
                (23.4f, 1.6f, -15f), (21.7f, 2.15f, 35f), (25.4f, 3.3f, -100f),                                             // 습지 잔디 (전망 데크는 비워 둠, 폭 1.4라 주민이 서면 못 지나감)
                (4f, -1.6f, 20f), (10.2f, -2.6f, 15f), (13.8f, -2.6f, -20f), (20f, -1.6f, -25f), (4f, 9.6f, 160f), (13.8f, 10.6f, 170f), (20f, 9.6f, -160f),   // 갑판 (문 · 해치 · 출입구 비킴)
            })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        private static List<ResidentSpot> EvoSecurityHQSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (float z in new[] { 0.6f, -0.9f, 2.1f })
                list.Add(new ResidentSpot(new Vector3(5.94f, Floor + 0.49f, z), -90f, ResidentPose.Sit, work: true));
            foreach (var (x, z, yaw) in new[] { (-0.7f, 8.05f, 90f), (1.9f, 8.05f, -90f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor + 0.012f, z), yaw, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(4f, Floor, 10.97f), 180f, ResidentPose.Work, work: true));
            foreach (var (x, z, yaw) in new[] { (-1.85f, 4.43f, 180f), (-0.55f, 4.43f, 180f), (0.35f, 4.43f, 180f), (-2.75f, 4.43f, 180f), (-3.2f, 2.875f, 90f), (-3.2f, 2.125f, 90f), (-1.85f, 5.55f, 180f), (-2.75f, 5.55f, 180f), (3.95f, 5.55f, 180f), (3.05f, 5.55f, 180f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor + 0.43f, z), yaw, ResidentPose.Sit));
            foreach (var (x, z, yaw) in new[] { (1.9f, -0.4f, 90f), (-1.4f, -0.6f, 45f), (2.3f, 1f, -135f), (-0.8f, 1.5f, 90f), (9.7f, 3.15f, 90f), (7.4f, -1.5f, 90f), (-1.9f, 6.5f, 120f), (2.9f, 6.35f, -90f), (6f, 4.1f, -135f), (5f, 6.7f, 180f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 시민 회관 (civ_builder SPOTS, 돔 객석은 칸 바닥보다 아래 — 서기 자리는 바닥층에만): 일하는 자리 = 창구 · 돌봄 캡슐 곁 · 별 지도판 앞, 쉬는 자리 = 객석 20 · 교실 책상 · 벤치 · 라운지 소파 (앉음) + 돌아다니는 자리 (갑판은 우주복).
        /// </summary>
        private static List<ResidentSpot> EvoCivicHallSpots()
        {
            var list = new List<ResidentSpot>();
            void Seats(float y, (float x, float z, float yaw)[] seats)
            {
                foreach (var (x, z, yaw) in seats)
                    list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Sit));
            }
            Seats(-1.18f, new[] { (7.984f, 2.55f, -70f), (8.23f, 4.296f, -94f), (7.744f, 5.991f, -118f), (5.45f, 7.984f, -160f), (3.704f, 8.23f, 176f), (2.009f, 7.744f, 152f), (0.016f, 5.45f, 110f), (-0.23f, 3.704f, 86f), (0.256f, 2.009f, 62f), (2.55f, 0.016f, 20f), (4.296f, -0.23f, -4f), (5.991f, 0.256f, -28f) });
            Seats(-1.53f, new[] { (6.97f, 3.148f, -74f), (6.97f, 4.852f, -106f), (4.852f, 6.97f, -164f), (3.148f, 6.97f, 164f), (1.03f, 4.852f, 106f), (1.03f, 3.148f, 74f), (3.148f, 1.03f, 16f), (4.852f, 1.03f, -16f) });
            Seats(-0.87f, new[] { (-3.207f, -2.726f, 75f), (-3.031f, -3.031f, 45f), (-2.726f, -3.207f, 15f), (-2.726f, 11.207f, 165f), (-3.031f, 11.031f, 135f), (-3.207f, 10.726f, 105f), (11.55f, -2.9f, 0f), (12.45f, -2.9f, 0f), (18.275f, -2.9f, 0f), (18.925f, -2.9f, 0f) });
            Seats(-0.96f, new[] { (11.7f, 3.39f, -90f), (11.7f, 3.91f, -90f), (11.7f, 5.04f, -90f), (11.7f, 5.56f, -90f), (11.7f, 6.69f, -90f), (11.7f, 7.21f, -90f), (12.8f, 3.39f, -90f), (12.8f, 3.91f, -90f), (12.8f, 5.04f, -90f), (12.8f, 5.56f, -90f), (12.8f, 6.69f, -90f), (12.8f, 7.21f, -90f) });
            Seats(-0.86f, new[] { (23.689f, -1.159f, 15f), (24.41f, -1.128f, -20f), (24.983f, -0.688f, -55f), (25.2f, 0f, -90f), (24.983f, 0.688f, -125f), (24.41f, 1.128f, -160f), (23.689f, 1.159f, 165f) });
            foreach (var (x, z, yaw) in new[] { (12f, 2.76f, 180f), (16.95f, 2.15f, 90f), (16.95f, 4.95f, 90f), (16.95f, 10.6f, 90f), (10.9f, 5.3f, 90f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Work, true));
            foreach (var (x, z, yaw) in new[] { (12.2f, 1.42f, 0f), (12f, -1.3f, 180f), (17.5f, -1.8f, 90f), (16.2f, 10.6f, 90f), (10.2f, 10.4f, -160f), (21.3f, 1.7f, 110f), (26.3f, -2.3f, -60f), (9.356f, 5.95f, -110f), (-1.356f, 5.95f, 110f), (2.05f, -1.356f, 20f), (9.356f, 2.05f, -70f), (-3f, 1f, 90f), (1.5f, 11f, 180f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 대형 토러스 (gt_builder SPOTS, 층마다 바닥 높이 다름): 일하는 자리 없음 (거주), 쉬는 자리 = 아치 집 안락의자 8 → 회랑 벤치 · 마당 벤치 · 허브 벤치 → 승강장 벤치 16 (앉음, 시계탑 방은 좁아 벤치 없음)
        /// + 동네 구경 자리 16 (서서 돌아다님 — 서기 자리를 바닥층에만 두어 층을 넘어 걷지 않음). 전부 유리 지붕 안이라 우주복 없음.
        /// </summary>
        private static List<ResidentSpot> EvoGrandTorusSpots()
        {
            var list = new List<ResidentSpot>();
            void Seats(float y, (float x, float z, float yaw)[] seats)
            {
                foreach (var (x, z, yaw) in seats)
                    list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Sit));
            }
            Seats(-0.88f, new[] { (30.006f, 28.31f, 141.8f), (28.31f, 30.006f, -51.8f), (3.69f, 30.006f, 51.8f), (1.994f, 28.31f, -141.8f), (1.994f, 3.69f, -38.2f), (3.69f, 1.994f, 128.2f), (28.31f, 1.994f, -128.2f), (30.006f, 3.69f, 38.2f) });
            Seats(-0.87f, new[] { (11.203f, -2.416f, 14.6f), (6.342f, -0.397f, 30.5f), (20.797f, -2.416f, -14.6f), (25.658f, -0.397f, -30.5f), (25.595f, 5.839f, -45f), (26.161f, 6.405f, -45f), (-2.416f, 20.797f, 104.6f), (-0.397f, 25.658f, 120.5f), (-2.416f, 11.203f, 75.4f), (-0.397f, 6.342f, 59.5f), (5.839f, 6.405f, 45f), (6.405f, 5.839f, 45f), (20.797f, 34.416f, -165.4f), (25.658f, 32.397f, -149.5f), (11.203f, 34.416f, 165.4f), (6.342f, 32.397f, 149.5f), (6.405f, 26.161f, 135f), (5.839f, 25.595f, 135f), (34.416f, 11.203f, -75.4f), (32.397f, 6.342f, -59.5f), (34.416f, 20.797f, -104.6f), (32.397f, 25.658f, -120.5f), (26.161f, 25.595f, -135f), (25.595f, 26.161f, -135f), (18.781f, 18.058f, -126.5f), (18.058f, 18.781f, -143.5f), (13.942f, 18.781f, 143.5f), (13.219f, 18.058f, 126.5f), (13.219f, 13.942f, 53.5f), (13.942f, 13.219f, 36.5f), (18.058f, 13.219f, -36.5f), (18.781f, 13.942f, -53.5f) });
            Seats(1.93f, new[] { (13.314f, 0.79f, -168.5f), (12.53f, 0.95f, -168.5f), (19.47f, 0.95f, 168.5f), (18.686f, 0.79f, 168.5f), (0.79f, 18.686f, -78.5f), (0.95f, 19.47f, -78.5f), (0.95f, 12.53f, -101.5f), (0.79f, 13.314f, -101.5f), (18.686f, 31.21f, 11.5f), (19.47f, 31.05f, 11.5f), (12.53f, 31.05f, -11.5f), (13.314f, 31.21f, -11.5f), (31.21f, 13.314f, 101.5f), (31.05f, 12.53f, 101.5f), (31.05f, 19.47f, 78.5f), (31.21f, 18.686f, 78.5f) });
            foreach (var (x, z, yaw) in new[] { (6.456f, 4.298f, -140.8f), (13.051f, -2.618f, 9f), (25.544f, 4.298f, 140.8f), (18.949f, -2.618f, -9f), (4.298f, 25.544f, -50.8f), (-2.618f, 18.949f, 99f), (4.298f, 6.456f, -129.2f), (-2.618f, 13.051f, 81f), (25.544f, 27.702f, 39.2f), (18.949f, 34.618f, -171f), (6.456f, 27.702f, -39.2f), (13.051f, 34.618f, 171f), (27.702f, 6.456f, 129.2f), (34.618f, 13.051f, -81f), (27.702f, 25.544f, 50.8f), (34.618f, 18.949f, -99f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 아콜로지 (ar_builder SPOTS, 층마다 바닥 높이 다름): 일하는 자리 없음 (거주 — 재료 거주 타워도 없음),
        /// 쉬는 자리 = 섬 도시 작은 벤치 10 → 뿌리 층 안락의자 6 → 전망대 벤치 4 → 결정실 벤치 6 (앉음) + 섬 도시 잔디 구경 자리 5 (서서 돌아다님 — 서기 자리를 섬에만 두어 층을 넘어 걷지 않음).
        /// </summary>
        private static List<ResidentSpot> EvoArcologySpots()
        {
            var list = new List<ResidentSpot>();
            void Seats(float y, (float x, float z, float yaw)[] seats)
            {
                foreach (var (x, z, yaw) in seats)
                    list.Add(new ResidentSpot(new Vector3(x, y, z), yaw, ResidentPose.Sit));
            }
            Seats(11.33f, new[] { (6.367f, 5.658f, -125f), (6.879f, 4.252f, -95f), (3.155f, 6.764f, 163f), (4.65f, 6.816f, -167f), (1.11f, 4.05f, 91f), (1.523f, 5.488f, 121f), (3.059f, 1.267f, 19f), (1.819f, 2.104f, 49f), (6.308f, 2.261f, -53f), (5.129f, 1.34f, -23f) });
            Seats(6.97f, new[] { (7.546f, 2.779f, -71f), (6.83f, 6.46f, -131f), (3.284f, 7.681f, 169f), (0.454f, 5.221f, 109f), (1.17f, 1.54f, 49f), (4.716f, 0.319f, -11f) });
            Seats(19.13f, new[] { (5.229f, 4.86f, 55f), (4.86f, 5.229f, 35f), (3.14f, 5.229f, -35f), (2.771f, 4.86f, -55f) });
            Seats(2.78f, new[] { (6.669f, 4.971f, -110f), (6.176f, 5.826f, -130f), (1.824f, 5.826f, 130f), (1.331f, 4.971f, 110f), (4.493f, 6.797f, -170f), (3.507f, 6.797f, 170f) });
            foreach (var (x, z, yaw) in new[] { (5.578f, 7.236f, -154f), (1.41f, 6.501f, 134f), (0.821f, 2.31f, 62f), (4.625f, 0.455f, -10f), (7.565f, 3.499f, -82f) })
                list.Add(new ResidentSpot(new Vector3(x, 10.92f, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 융합 플랜트 (fp_builder SPOTS): 일하는 자리 = 돔 받침 패널 넷 → 물 캡슐 열 교환 콘솔 둘,
        /// 쉬는 자리 = 둥근 화단 벤치 10 · 귀퉁이 벤치 3 (앉음) + 구경 자리 6 (서서 돌아다님 — 돔 밖 주민은 우주복, <see cref="Interior.InteriorOpenAir"/>).
        /// </summary>
        private static List<ResidentSpot> EvoFusionPlantSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (x, z, yaw) in new[] { (1.278f, 1.278f, 45f), (1.278f, 6.722f, 135f), (6.722f, 1.278f, -45f), (6.722f, 6.722f, -135f), (14.2f, 3f, 180f), (14.2f, 5f, 0f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Work, work: true));
            foreach (var (x, z, yaw) in new[]
            {
                (11.868f, -0.048f, 70f), (10.9f, 0.63f, 0f), (9.932f, -0.048f, -70f), (10.238f, -1.189f, -140f), (11.415f, -1.292f, 150f),
                (11.868f, 8.048f, 110f), (10.9f, 7.37f, 180f), (9.932f, 8.048f, -110f), (10.238f, 9.189f, -40f), (11.415f, 9.292f, 30f),
                (18.036f, -2.438f, -20.3f), (18.281f, -2.281f, -45f), (18.438f, -2.036f, -69.7f),
            })
                list.Add(new ResidentSpot(new Vector3(x, Floor + 0.43f, z), yaw, ResidentPose.Sit));
            foreach (var (x, z, yaw) in new[] { (0.15f, 4f, 90f), (11.2f, 1.45f, -40f), (11.2f, 6.55f, -140f), (17.35f, 9.1f, 40f), (18.55f, 3.3f, -90f), (18.55f, 4.7f, -90f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 궤도 미러 (om_builder SPOTS): 일하는 자리 = 전시관 콘솔 넷 → 해바라기 점검 단말 둘 (기술자),
        /// 쉬는 자리 = 귀퉁이 벤치 12 · 길가 벤치 8 · 전시관 벤치 4 (앉음) + 갑판 산책 자리 8 (서서 돌아다님 — 바깥 주민은 우주복, <see cref="Interior.InteriorOpenAir"/>).
        /// </summary>
        private static List<ResidentSpot> EvoOrbitalMirrorSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (x, z, yaw) in new[] { (13.855f, 5.921f, 44f), (10.145f, 5.921f, -44f), (12.913f, 6.509f, 20f), (11.087f, 6.509f, -20f), (6.68f, 0.9f, -90f), (17.32f, 0.9f, 90f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Work, work: true));
            foreach (var (x, z, yaw) in new[]
            {
                (-2.438f, -2.036f, 69.7f), (-2.281f, -2.281f, 45f), (-2.036f, -2.438f, 20.3f), (26.036f, -2.438f, -20.3f), (26.281f, -2.281f, -45f), (26.438f, -2.036f, -69.7f),
                (-2.036f, 10.438f, 159.7f), (-2.281f, 10.281f, 135f), (-2.438f, 10.036f, 110.3f), (26.438f, 10.036f, -110.3f), (26.281f, 10.281f, -135f), (26.036f, 10.438f, -159.7f),
                (4.64f, 2.62f, 0f), (5.36f, 2.62f, 0f), (4.64f, 5.38f, 180f), (5.36f, 5.38f, 180f), (18.64f, 2.62f, 0f), (19.36f, 2.62f, 0f), (18.64f, 5.38f, 180f), (19.36f, 5.38f, 180f),
                (9.382f, 1.991f, 52.5f), (9.991f, 1.382f, 37.5f), (14.009f, 1.382f, -37.5f), (14.618f, 1.991f, -52.5f),
            })
                list.Add(new ResidentSpot(new Vector3(x, Floor + 0.43f, z), yaw, ResidentPose.Sit));
            foreach (var (x, z, yaw) in new[] { (5.9f, -1.7f, 60f), (18.1f, -1.7f, -60f), (5.9f, 9.7f, 120f), (18.1f, 9.7f, -120f), (6.5f, 8.5f, 120f), (17.5f, 8.5f, -120f), (9.6f, -2.4f, 30f), (14.7f, -2.4f, -30f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 2단계 그리드 허브 (gd_builder SPOTS): 일하는 자리 = 전시관 배전 콘솔 넷 → 옆 칸 나무 점검 단말 둘 (기술자),
        /// 쉬는 자리 = 귀퉁이 벤치 12 · 전시관 벤치 8 (앉음) + 정원 산책 자리 8 (서서 돌아다님 — 바깥 주민은 우주복, <see cref="Interior.InteriorOpenAir"/>).
        /// </summary>
        private static List<ResidentSpot> EvoGridHubSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (x, z, yaw) in new[] { (10.241f, 3.483f, 103f), (5.759f, 4.517f, -77f), (10.241f, 4.517f, 77f), (5.759f, 3.483f, -103f), (-1.37f, 4f, 90f), (17.37f, 4f, -90f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Work, work: true));
            foreach (var (x, z, yaw) in new[]
            {
                (-2.438f, -2.036f, 69.7f), (-2.281f, -2.281f, 45f), (-2.036f, -2.438f, 20.3f), (18.036f, -2.438f, -20.3f), (18.281f, -2.281f, -45f), (18.438f, -2.036f, -69.7f),
                (-2.036f, 10.438f, 159.7f), (-2.281f, 10.281f, 135f), (-2.438f, 10.036f, 110.3f), (18.438f, 10.036f, -110.3f), (18.281f, 10.281f, -135f), (18.036f, 10.438f, -159.7f),
                (10.253f, 5.857f, -129.5f), (9.857f, 6.253f, -140.5f), (6.143f, 6.253f, 140.5f), (5.747f, 5.857f, 129.5f), (5.747f, 2.143f, 50.5f), (6.143f, 1.747f, 39.5f), (9.857f, 1.747f, -39.5f), (10.253f, 2.143f, -50.5f),
            })
                list.Add(new ResidentSpot(new Vector3(x, Floor + 0.43f, z), yaw, ResidentPose.Sit));
            foreach (var (x, z, yaw) in new[] { (4f, 2.4f, 70f), (12f, 5.6f, -110f), (2.1f, -1.65f, 180f), (13.9f, 9.65f, 0f), (2.2f, 9.9f, 110f), (13.8f, -1.9f, -70f), (3.4f, 5.6f, 110f), (12.6f, 2.4f, -70f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, z), yaw, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 1단계 보안청 (se_builder SEATS): 일하는 자리 = 창구 직원 의자 셋 먼저 (행정 관제소처럼 — 일하는 주민이 적어도 창구가 열려 번호표가 돎,
        /// <see cref="Interior.InteriorQueueBoard"/>) → 레이더 상황판 서 · 동 · 남 → 북쪽 귀퉁이 관제 책상 둘, 쉬는 자리 = 대기 의자 두 줄 × 여섯 (창구 = +z를 봄).
        /// </summary>
        private static List<ResidentSpot> EvoSecuritySpots()
        {
            var list = new List<ResidentSpot>();
            foreach (float x in new[] { 4.0f, 2.2f, 5.8f })   // 가운데 창구부터
                list.Add(new ResidentSpot(new Vector3(x, Floor + 0.49f, 1.95f), 180f, ResidentPose.Sit, work: true));
            list.Add(new ResidentSpot(new Vector3(0f, Floor, 3.9f), 0f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(-1.3f, Floor, 5.2f), 90f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(1.3f, Floor, 5.2f), -90f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(-1.9f, Floor, 9.7f), -45f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(1.9f, Floor, 9.7f), 45f, ResidentPose.Work, work: true));
            foreach (float z in new[] { -0.95f, -2.15f })   // 앞줄부터
            {
                foreach (float x in new[] { 3.1f, 4.9f, 2.55f, 5.45f, 2.0f, 6.0f })   // 가운데 통로 쪽부터
                    list.Add(new ResidentSpot(new Vector3(x, Floor + 0.43f, z), 0f, ResidentPose.Sit));
            }
            return list;
        }

        /// <summary>
        /// 진화 1단계 자동화 센터 (ac_builder SEATS): 연구원 · 기술자 · 정비공 — 학습 코어 책상 둘 (남서 · 북서 대각, 코어를 봄) ·
        /// 실습 베이 정비 콘솔 둘 (안쪽 북 벽) · 기록 연구실 귀퉁이 책상 둘 (북서 · 북동, 귀퉁이 창 쪽).
        /// </summary>
        private static List<ResidentSpot> EvoAutomationSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(-1.626f, Floor, -1.626f), 45f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-1.626f, Floor, 1.626f), 135f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(4.95f, Floor, 2.15f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(5.95f, Floor, 2.15f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-1.9f, Floor, 9.7f), -45f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(1.9f, Floor, 9.7f), 45f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 조선소 (sy_builder SEATS): 기술자 · 정비공 — 굽힘기 앞 (북을 봄) · 판 받침대 (서 벽) · 설계 홀로 탁자 남 · 북 쪽
        /// (서 · 남 문 복도 비킴, 플레이 걷기 검사 2026-10-31) · 출항 관제 콘솔 둘 (북 창) · 드론 검사 아치 앞 · 엔진 점검 지그 앞.
        /// </summary>
        private static List<ResidentSpot> EvoShipyardSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(2.8f, Floor, 9.1f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-1.7f, Floor, 4.0f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(1.5f, Floor, 2.85f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(1.5f, Floor, 5.15f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(14.3f, Floor, 9.9f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(15.7f, Floor, 9.9f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(13.5f, Floor, 4.0f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(12.5f, Floor, 3.1f), 180f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 대형 창고 (bs_builder SEATS): 정비공 — 크레인 조작 책상 둘 (남 창 쪽 화면을 봄) · 재고 카운터 둘 (북) · 입고 작업대 둘 (서).
        /// </summary>
        private static List<ResidentSpot> EvoStorageSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(3.3f, Floor, -1.9f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(4.7f, Floor, -1.9f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(3.3f, Floor, 9.9f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(4.7f, Floor, 9.9f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-1.95f, Floor, 3.3f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-1.95f, Floor, 4.7f), -90f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 물류 허브 (lh_builder SEATS): 정비공 — 창고 칸 앞 조작 단말 둘 (선반을 봄) · 배차 콘솔 둘 · 포장대 (북 창 쪽을 봄).
        /// </summary>
        private static List<ResidentSpot> EvoLogisticsSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(4f, Floor, -0.8f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(12f, Floor, -0.8f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-1f, Floor, 1.95f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(0.1f, Floor, 1.95f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(16.85f, Floor, 1.95f), 0f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 자재 재생 플랜트 (mr_builder SEATS): 기술자 · 정비공 — 벽 작업대 넷 앞에서 벽 쪽을 봄
        /// (남 선별대 · 동 주형 줄 · 북 분해 작업대 · 서 제어 콘솔).
        /// </summary>
        private static List<ResidentSpot> EvoReclaimSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(5.05f, Floor, -1.85f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(9.7f, Floor, 4f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(4f, Floor, 9.85f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-1.95f, Floor, 4f), -90f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 비상 대응 센터 (ec_builder SEATS): 기술자 · 정비공 — 상황 테이블 북서 · 남동 (테이블을 봄) · 발사 콘솔 둘 (발사관을 봄) ·
        /// 용접대 −x (보수판을 봄) · 보수판 선반 앞.
        /// </summary>
        private static List<ResidentSpot> EvoEmergencySpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(-1.1f, Floor, 1.1f), 135f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(1.1f, Floor, -1.1f), -45f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(5.8f, Floor, 2.35f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(9.4f, Floor, 2.35f), 180f, ResidentPose.Work, work: true),   // 콘솔 B는 관에서 +0.8 (뒤 벽 옆문 앞 길, 2026-11-19)
                new ResidentSpot(new Vector3(-2.05f, Floor, 7f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-2.2f, Floor, 4.5f), -90f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 정비 공창 (mw_builder SEATS): 기술자 · 정비공 — 수리 패드 넷 (진단 콘솔 너머 패드를 봄, 홀 가운데 쪽) · 작업대 둘 (창고 띠 쪽에서 봄) ·
        /// 부품 선반 원통 둘 (건널목 쪽에서 봄).
        /// </summary>
        private static List<ResidentSpot> EvoWorksSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(2.5f, Floor, -0.4f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(13.5f, Floor, -0.4f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(2.5f, Floor, 8.4f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(13.5f, Floor, 8.4f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(8f, Floor, 1.15f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(8f, Floor, 6.85f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(3.6f, Floor, 4f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(12.4f, Floor, 4f), 90f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 장갑 외벽 (aw_builder SEATS): 기술자 — 수리대 양 끝 둘 (수리대를 봄) · 양 끝 감시실 육각 상황판 홀 쪽 둘 (상황판을 봄) ·
        /// 바깥 모서리 감시 콘솔 넷 (콘솔을 봄, 문 자리 가로 ±1.75 밖). 수리대 · 상황판 옆길 1.3m 이상.
        /// </summary>
        private static List<ResidentSpot> EvoArmorSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(6.85f, Floor, 0f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(9.15f, Floor, 0f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(1.35f, Floor, 0f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(14.65f, Floor, 0f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-2.057f, Floor, -2.057f), -135f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-2.057f, Floor, 2.057f), -45f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(18.057f, Floor, -2.057f), 135f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(18.057f, Floor, 2.057f), 45f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 방어 포대 (db_builder SEATS): 기술자 — 포탑실 바깥 모서리 사수 콘솔 넷 (콘솔을 봄, 문 자리 가로 ±1.75 밖) ·
        /// 레이더 상황판 양 끝 둘 (상황판을 봄) · 벙커 틈 창 아래 책상 넷 (책상을 봄). 상황판 옆길 (z ±0.65 ~ 1.67) 1.3m 이상.
        /// </summary>
        private static List<ResidentSpot> EvoDefenseSpots()
        {
            var list = new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(-2.057f, Floor, -2.057f), -135f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-2.057f, Floor, 2.057f), -45f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(18.057f, Floor, -2.057f), 135f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(18.057f, Floor, 2.057f), 45f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(6.55f, Floor, 0f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(9.45f, Floor, 0f), -90f, ResidentPose.Work, work: true),
            };
            foreach (float x in new[] { 5.55f, 10.45f })
            {
                list.Add(new ResidentSpot(new Vector3(x, Floor, -1.97f), 180f, ResidentPose.Work, work: true));
                list.Add(new ResidentSpot(new Vector3(x, Floor, 1.97f), 0f, ResidentPose.Work, work: true));
            }
            return list;
        }

        /// <summary>
        /// 진화 1단계 실드 매트릭스 (sm_builder SEATS): 연구원 — 두 팔 벽쪽 관제 콘솔 넷 (콘솔을 봄, 사이 통로 3.4m) · 팔 끝 발생 노드 관리 둘 (노드 바깥쪽, 끝 문 자리 앞 밖).
        /// </summary>
        private static List<ResidentSpot> EvoShieldSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(5.2f, Floor, -2.03f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(5.2f, Floor, 2.03f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-2.03f, Floor, 5.2f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(2.03f, Floor, 5.2f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(9.15f, Floor, 0f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(0f, Floor, 9.15f), 180f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 광물 처리 단지 (mc_builder SEATS): 정비공 — 용광로 틈 창 앞 둘 (용광로를 봄) · 분쇄기 양옆 둘 (분쇄기를 봄) ·
        /// 하역장 관제 책상 둘 (−z 서쪽 · +z 동쪽, 문 자리 밖). 모두 가운데 줄 · 책상 앞이라 양옆 길 1.7m 이상 남김.
        /// </summary>
        private static List<ResidentSpot> EvoMineralSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(1.85f, Floor, 0f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(14.15f, Floor, 0f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(6.35f, Floor, 0f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(9.65f, Floor, 0f), -90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(5.0f, Floor, -1.97f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(11.0f, Floor, 1.97f), 0f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 수직 농장 (vf_builder SEATS): 정원사 — 1층 3단 선반 양쪽 여섯 (선반을 봄, 창가 길 안쪽 가장자리) ·
        /// 2층 창가 모종 선반 앞 넷 (기둥 받침과 사이 1.3m 남김) · 꼭대기 관제 책상 의자 (앉아서 일함).
        /// </summary>
        private static List<ResidentSpot> EvoFarmSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (float x in new[] { 3.8f, 6.15f, 8.5f })
            {
                list.Add(new ResidentSpot(new Vector3(x, Floor, -1.25f), 0f, ResidentPose.Work, work: true));
                list.Add(new ResidentSpot(new Vector3(x, Floor, 1.25f), 180f, ResidentPose.Work, work: true));
            }
            foreach (float x in new[] { 3.9f, 5.5f })   // 모종 선반 x 3 ~ 6.4 (2026-11-19 — +x 칸 ±z 옆문 자리)
            {
                list.Add(new ResidentSpot(new Vector3(x, 8f + Floor, -2.1f), 180f, ResidentPose.Work, work: true));
                list.Add(new ResidentSpot(new Vector3(x, 8f + Floor, 2.1f), 0f, ResidentPose.Work, work: true));
            }
            list.Add(new ResidentSpot(new Vector3(-1.95f, 16f + Floor + 0.5f, -1.95f), -135f, ResidentPose.Sit, work: true));
            return list;
        }

        /// <summary>
        /// 진화 1단계 중력 거주구 (gh_builder SEATS): 사는 사람 · 쉬러 온 사람 (회전 링 = 쉬는 방) — 탑 둘레 벤치 일곱 (바깥을 봄) ·
        /// 원형 통로 창가 벤치 열여섯 (창을 봄) · 골목 집 앞 이웃 넷 (집을 봄) · 둥근 탁자 의자 넷 (탁자를 봄) · 전망실 창가 둘 (바깥을 봄 — 탑 둘레 길 1.5m 남김).
        /// 곡면 벤치 · 둥근 탁자는 찾아낸 자리로 잘 안 잡혀 고정 자리로.
        /// </summary>
        private static List<ResidentSpot> EvoGravitySpots()
        {
            var c = new Vector3(8f, 0f, 8f);
            var list = new List<ResidentSpot>();
            void Ring(float r, float deg, float y, ResidentPose pose)
            {
                float a = deg * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                list.Add(new ResidentSpot(c + d * r + Vector3.up * y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, pose));
            }
            foreach (var (a0, a1) in new[] { (-40f, 26f), (34f, 106f), (114f, 220f) })
            {
                int n = a1 - a0 < 80f ? 2 : 3;
                for (int j = 0; j < n; j++)
                    Ring(1.8f, a0 + (a1 - a0) * (j + 0.5f) / n, Floor + 0.45f, ResidentPose.Sit);
            }
            for (int q = 0; q < 4; q++)
            {
                foreach (var (b0, b1) in new[] { (16f, 37f), (53f, 74f) })
                {
                    foreach (float t in new[] { 0.3f, 0.7f })
                        Ring(6.93f, q * 90f + b0 + (b1 - b0) * t, Floor + 0.45f, ResidentPose.Sit);
                }
            }
            foreach (float z in new[] { 26.95f, 29.05f })
            {
                list.Add(new ResidentSpot(new Vector3(6.75f, Floor, z), -90f, ResidentPose.Stand));
                list.Add(new ResidentSpot(new Vector3(9.25f, Floor, z), 90f, ResidentPose.Stand));
            }
            var table = new Vector3(8f, 0f, 21f);
            foreach (float deg in new[] { 45f, 135f, 225f, 315f })
            {
                float a = deg * Mathf.Deg2Rad;
                var p = new Vector3(table.x + Mathf.Cos(a) * 0.95f, Floor + 0.45f, table.z + Mathf.Sin(a) * 0.95f);
                list.Add(new ResidentSpot(p, Mathf.Atan2(table.x - p.x, table.z - p.z) * Mathf.Rad2Deg, ResidentPose.Sit));
            }
            foreach (float deg in new[] { 200f, 340f })
                Ring(3.0f, deg, Floor + 2.9f, ResidentPose.Stand);   // 전망실 (엘리베이터 문 270° · 망원경 90°를 비킴)
            return list;
        }

        /// <summary>
        /// 진화 1단계 수소 플랜트 (hp_builder): 기술자 · 정원사 — 전기분해조 대각선 둘 (통을 봄) · 연료전지 더미 양옆 둘 (빛 고리 자리 x 8.15를 비킴) ·
        /// 출력 장 앞 · 흐름 제어대 앞 · 물 구체 뒤 · 산소 구체 압력계 앞. 걸어 다닐 길 (1.6m 이상) 밖.
        /// </summary>
        private static List<ResidentSpot> EvoHydrogenSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(1.3f, Floor, 1.3f), -135f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-1.3f, Floor, -1.3f), 45f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(7.2f, Floor, 1.3f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(9.2f, Floor, -1.3f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(5.2f, Floor, -2.05f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(5.4f, Floor, 1.85f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(-1.75f, Floor, 6.55f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(1.75f, Floor, 3.95f), 0f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 진화 1단계 융합 발전소 (fs_builder): 연구원 — 제어대 의자 셋 (창 쪽 화면을 봄 — 앉아서 일함) · 냉각수 펌프 앞 둘 · 자석 전원 장 앞 둘 ·
        /// 남는 물 탱크 앞 · 서쪽 구체와 융합로 사이 가운데 (융합로를 봄 — 동쪽 사이는 아래 해치, 2026-11-18). 사용자 2026-10-29 "길을 지나다닐 수가 없네": 주민은 충돌체가 있어
        /// 융합로 옆 길 (폭 1.3m) · 구체 옆 길에는 자리를 두지 않음. 모서리 정수 필터는 문 자리 사이라 자리 없음.
        /// </summary>
        private static List<ResidentSpot> EvoFusionSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (float x in new[] { 4.05f, 4.9f, 5.75f })
                list.Add(new ResidentSpot(new Vector3(x, Floor + 0.45f, -1.85f), 180f, ResidentPose.Sit, work: true));
            list.Add(new ResidentSpot(new Vector3(4.25f, Floor, 1.75f), 0f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(5.6f, Floor, 1.75f), 0f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(10.45f, Floor, -2.05f), 180f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(11.8f, Floor, -2.05f), 180f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(10.4f, Floor, 1.5f), 0f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(5.15f, Floor, 0f), 90f, ResidentPose.Work, work: true));
            return list;
        }

        /// <summary>
        /// 진화 1단계 태양광 어레이 (sa_builder): 기술자 — 관제석 의자 셋 (곡면 책상 바깥, 추적 가대를 봄 — 앉아서 일함) ·
        /// 변환 장치 장 앞 둘 (창 쪽을 봄) · 패널 정비대 앞 (예비 패널을 봄) · 공구 수레 앞 · 해 추적 홀로 탁자 양쪽 둘.
        /// 곡면 책상 · 둥근 탁자는 찾아낸 자리로 잘 안 잡혀 고정 자리로.
        /// </summary>
        private static List<ResidentSpot> EvoSolarSpots()
        {
            var c = new Vector3(4f, 0f, 4f);
            var list = new List<ResidentSpot>();
            foreach (float deg in new[] { 260f, 270f, 280f })
            {
                float a = deg * Mathf.Deg2Rad;
                var p = new Vector3(c.x + Mathf.Cos(a) * 5.6f, Floor + 0.45f, c.z + Mathf.Sin(a) * 5.6f);
                list.Add(new ResidentSpot(p, Mathf.Atan2(c.x - p.x, c.z - p.z) * Mathf.Rad2Deg, ResidentPose.Sit, work: true));
            }
            list.Add(new ResidentSpot(new Vector3(10.15f, Floor, 3.05f), 90f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(10.15f, Floor, 4.95f), 90f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(3.6f, Floor, 8.3f), 0f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(2.3f, Floor, 9.0f), 0f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(-0.6f, Floor, 3.15f), 0f, ResidentPose.Work, work: true));
            list.Add(new ResidentSpot(new Vector3(-0.6f, Floor, 4.85f), 180f, ResidentPose.Work, work: true));
            return list;
        }

        /// <summary>
        /// 진화 1단계 문화 센터 (cc_builder): 일하는 자리 = 연구원 (선생님) — 칠판 앞 (칠판을 봄) · 투영기 옆 (투영기를 봄).
        /// 쉬는 자리 (쉬는 방) = 투영실 곡면 벤치 여덟 (안 · 바깥 겹 네 쪽, 투영기를 봄) · 책상 의자 여섯 (칠판을 봄) · 보드게임 의자 여섯 (탁자를 봄) ·
        /// 안락의자 둘 · 쉼터 벤치 둘 (창 · 투영실을 봄) + 서기 둘. 곡면 벤치 · 둥근 탁자 의자는 찾아낸 자리로 잘 안 잡혀 고정 자리로.
        /// </summary>
        private static List<ResidentSpot> EvoCultureSpots()
        {
            var c = new Vector3(4f, 0f, 4f);
            var list = new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(4f, Floor, -2.75f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(4f, Floor, 3.15f), 0f, ResidentPose.Work, work: true),
            };
            foreach (float r in new[] { 1.65f, 2.55f })
            {
                foreach (float deg in new[] { 45f, 135f, 225f, 315f })
                {
                    float a = deg * Mathf.Deg2Rad;
                    var p = new Vector3(c.x + Mathf.Cos(a) * r, Floor + 0.45f, c.z + Mathf.Sin(a) * r);
                    list.Add(new ResidentSpot(p, Mathf.Atan2(c.x - p.x, c.z - p.z) * Mathf.Rad2Deg, ResidentPose.Sit));
                }
            }
            foreach (float z in new[] { -2.1f, -0.85f })
            {
                foreach (float x in new[] { 2.3f, 4.0f, 5.7f })
                    list.Add(new ResidentSpot(new Vector3(x, Floor + 0.45f, z + 0.62f), 180f, ResidentPose.Sit));
            }
            foreach (var (gx, gz) in new[] { (2.4f, 9.6f), (5.6f, 9.6f) })
            {
                foreach (float deg in new[] { 90f, 210f, 330f })
                {
                    float a = deg * Mathf.Deg2Rad;
                    var p = new Vector3(gx + Mathf.Cos(a) * 0.82f, Floor + 0.42f, gz + Mathf.Sin(a) * 0.82f);
                    list.Add(new ResidentSpot(p, Mathf.Atan2(gx - p.x, gz - p.z) * Mathf.Rad2Deg, ResidentPose.Sit));
                }
            }
            list.Add(new ResidentSpot(new Vector3(9.55f, Floor + 0.42f, 3f), 90f, ResidentPose.Sit));
            list.Add(new ResidentSpot(new Vector3(9.55f, Floor + 0.42f, 5f), 90f, ResidentPose.Sit));
            list.Add(new ResidentSpot(new Vector3(-2.9f, Floor + 0.45f, 3.3f), 90f, ResidentPose.Sit));
            list.Add(new ResidentSpot(new Vector3(-2.9f, Floor + 0.45f, 4.7f), 90f, ResidentPose.Sit));
            list.Add(new ResidentSpot(new Vector3(4f, Floor, 9.6f), 0f, ResidentPose.Stand));
            list.Add(new ResidentSpot(new Vector3(10.1f, Floor, 6.6f), 90f, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 1단계 복지 센터 (wc_builder): 일하는 자리 = 연구원 — 스캔 침대 둘 통로 쪽 둘씩 (침대를 봄).
        /// 쉬는 자리 (쉬는 방) = 정자 원형 벤치 다섯 (방석 F + 0.45, 바깥 창을 봄) · 여가 날개 소파 넷 (창을 봄) · 끝 모서리 라운지 의자 둘 ·
        /// 홀로 탁자 둘레 서기 셋. 원형 벤치 · 곡면 의자는 찾아낸 자리로 잘 안 잡혀 고정 자리로.
        /// </summary>
        private static List<ResidentSpot> EvoWelfareSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in new[] { 4.5f, 5.75f })
                    list.Add(new ResidentSpot(new Vector3(x, Floor, s * 0.95f), s > 0f ? 0f : 180f, ResidentPose.Work, work: true));
            }
            foreach (float deg in new[] { 150f, 195f, 240f, 285f, 330f })
            {
                float a = deg * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                list.Add(new ResidentSpot(dir * 1.3f + Vector3.up * (Floor + 0.45f), Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, ResidentPose.Sit));
            }
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float z in new[] { 5.05f, 5.85f })
                    list.Add(new ResidentSpot(new Vector3(s * 2.05f, Floor + 0.44f, z), s * 90f, ResidentPose.Sit));
            }
            list.Add(new ResidentSpot(new Vector3(-1.9f, Floor + 0.42f, 10f), -45f, ResidentPose.Sit));
            list.Add(new ResidentSpot(new Vector3(1.9f, Floor + 0.42f, 10f), 45f, ResidentPose.Sit));
            list.Add(new ResidentSpot(new Vector3(0f, Floor, 4.35f), 0f, ResidentPose.Stand));
            list.Add(new ResidentSpot(new Vector3(0f, Floor, 6.05f), 180f, ResidentPose.Stand));
            list.Add(new ResidentSpot(new Vector3(-0.85f, Floor, 5.2f), 90f, ResidentPose.Stand));
            return list;
        }

        /// <summary>
        /// 진화 1단계 축전 뱅크 (pb_builder): 기술자 — 충 · 방전 제어대 둘 (x 4 · 12, 반지름 0.86) 둘레 셋씩 (제어대를 봄, 반지름 1.25) +
        /// 창 아래 예비 셀 선반 앞 넷 (선반을 봄, 엇갈린 벽). 둥근 제어대는 찾아낸 자리로 잘 안 잡혀 고정 자리로.
        /// </summary>
        private static List<ResidentSpot> EvoPowerBankSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (x, side) in new[] { (4f, 1f), (12f, -1f) })
            {
                list.Add(new ResidentSpot(new Vector3(x - 1.25f, Floor, 0f), 90f, ResidentPose.Work, work: true));
                list.Add(new ResidentSpot(new Vector3(x + 1.25f, Floor, 0f), -90f, ResidentPose.Work, work: true));
                list.Add(new ResidentSpot(new Vector3(x, Floor, side * 1.25f), side > 0f ? 180f : 0f, ResidentPose.Work, work: true));
            }
            foreach (var (x, side) in new[] { (2.95f, 1f), (5.05f, -1f), (10.95f, -1f), (13.05f, 1f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor, side * 2.25f), side > 0f ? 0f : 180f, ResidentPose.Work, work: true));
            return list;
        }

        /// <summary>
        /// 진화 1단계 생태 모듈 (eco_builder): 정원사 — 온실 가운데 통로에서 양쪽 재배대를 봄 (바닥 해치 x 8 · 16 비킴) 넷 + 순환 코어 물 구체 앞 하나.
        /// </summary>
        private static List<ResidentSpot> EvoEcoSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (float x in new[] { 5.6f, 12f })
            {
                list.Add(new ResidentSpot(new Vector3(x, Floor, 0.55f), 0f, ResidentPose.Work, work: true));
                list.Add(new ResidentSpot(new Vector3(x, Floor, -0.55f), 180f, ResidentPose.Work, work: true));
            }
            list.Add(new ResidentSpot(new Vector3(1.3f, Floor, 6.9f), Mathf.Atan2(-1.3f, 1.9f) * Mathf.Rad2Deg, ResidentPose.Work, work: true));
            return list;
        }

        /// <summary>
        /// 진화 1단계 거주 타워 (ht_builder): 사는 사람 쉬는 자리 — 1층 둥근 식탁 둘 의자 8 (식탁을 봄) · 3층 돔 라운지 곡면 소파 4 (아트리움을 봄).
        /// 곡면 소파 · 둥근 식탁은 찾아낸 자리로 잘 안 잡혀 고정 자리로.
        /// </summary>
        private static List<ResidentSpot> EvoTowerSpots()
        {
            var list = new List<ResidentSpot>();
            var center = new Vector3(4f, 0f, 4f);
            foreach (float tx in new[] { -0.4f, 8.4f })
            {
                for (int k = 0; k < 4; k++)
                {
                    float a = (45f + 90f * k) * Mathf.Deg2Rad;
                    var p = new Vector3(tx + Mathf.Cos(a) * 0.95f, Floor + 0.49f, 4f + Mathf.Sin(a) * 0.95f);
                    list.Add(new ResidentSpot(p, Mathf.Atan2(tx - p.x, 4f - p.z) * Mathf.Rad2Deg, ResidentPose.Sit));
                }
            }
            foreach (float deg in new[] { 322.5f, 45f, 135f, 222.5f })
            {
                float a = deg * Mathf.Deg2Rad;
                var p = new Vector3(center.x + Mathf.Cos(a) * 4.0f, 8f + Floor + 0.42f, center.z + Mathf.Sin(a) * 4.0f);
                list.Add(new ResidentSpot(p, Mathf.Atan2(center.x - p.x, center.z - p.z) * Mathf.Rad2Deg, ResidentPose.Sit));
            }
            return list;
        }

        /// <summary>
        /// 진화 1단계 연구 단지 (rc_builder): 연구원 — 네 모서리 곡면 책상 의자 (모서리를 봄, 앉음) · 관측 단 콘솔 앞 (단 위 F + 0.1, 기둥을 봄) ·
        /// 창 아래 계산 설비 장 앞 둘 (장을 봄). 찾아낸 자리는 곡면 책상 · 둥근 단을 잘 못 잡아 고정 자리로.
        /// </summary>
        private static List<ResidentSpot> EvoResearchSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(10.04f, Floor + 0.49f, 2.04f), 45f, ResidentPose.Sit, work: true),
                new ResidentSpot(new Vector3(-2.04f, Floor + 0.49f, 2.04f), -45f, ResidentPose.Sit, work: true),
                new ResidentSpot(new Vector3(-2.04f, Floor + 0.49f, -2.04f), -135f, ResidentPose.Sit, work: true),
                new ResidentSpot(new Vector3(10.04f, Floor + 0.49f, -2.04f), 135f, ResidentPose.Sit, work: true),
                new ResidentSpot(new Vector3(2.5f, Floor + 0.1f, 0f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(3.4f, Floor, 2.2f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(4.6f, Floor, -2.2f), 180f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 12-5 방열판 (radiator_builder ANCHORS["work"]): 기술자가 서서 일함 — 열교환기 조작반 (남쪽을 봄) · 열 감시판 (동쪽 벽을 봄) ·
        /// 동북 펌프 (펌프를 봄). 찾아낸 자리는 관 다발 사이 · 펌프 뒤로 잡혀 고정 자리로.
        /// </summary>
        private static List<ResidentSpot> RadiatorSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(0.6f, Floor, 1.28f), 180f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(2.35f, Floor, -2.45f), 90f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(1.55f, Floor, 1.6f), 47f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 12-5 통신 중계소 (comm_builder ANCHORS): 연구원 — 북동 해독 책상 (구석 화면 2를 봄, 앉음) · 북서 기록 책상 (기록계를 봄, 앉음) ·
        /// 남동 송수신기 함 앞 (서서 일함).
        /// </summary>
        private static List<ResidentSpot> CommRelaySpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(2.25f, Floor + 0.49f, 2.25f), 45f, ResidentPose.Sit, work: true),
                new ResidentSpot(new Vector3(-2.15f, Floor + 0.49f, 2.25f), -90f, ResidentPose.Sit, work: true),
                new ResidentSpot(new Vector3(2.1f, Floor, -2.5f), 90f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 12-5 방사선 차폐실 (shelter_builder ANCHORS): 평소 = 일터 없는 주민이 비축 물자 관리 — 선량계 게이트 콘솔(앉음) · 비상 물자 선반 ·
        /// 공기 정화기 제어판 (서서 일함). 샤워 부스는 일하는 자리가 아님 (사용자 결정). 침상 · 벤치는 대피 때 자리라 평소엔 비움.
        /// </summary>
        private static List<ResidentSpot> ShelterSpots()
        {
            return new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(1.3f, Floor + 0.49f, -2.38f), 0f, ResidentPose.Sit, work: true),
                new ResidentSpot(new Vector3(10.5f, Floor, 2.05f), 0f, ResidentPose.Work, work: true),
                new ResidentSpot(new Vector3(10.25f, Floor, -1.95f), 180f, ResidentPose.Work, work: true),
            };
        }

        /// <summary>
        /// 12-5 여객 도킹 포트 (passenger_builder ANCHORS): 안내 직원 = 일터 없는 주민 — 입국 심사 부스 2 (등을 맞대고 양옆 줄을 봄) ·
        /// 안내 데스크 (창 쪽을 봄). 쉬는 자리 = 대합실 공항 의자 14 (창밖 +z를 봄, 앞줄부터).
        /// </summary>
        private static List<ResidentSpot> PassengerSpots()
        {
            var list = new List<ResidentSpot>
            {
                new ResidentSpot(new Vector3(-0.3f, Floor + 0.49f, 1.0f), -90f, ResidentPose.Sit, work: true),
                new ResidentSpot(new Vector3(0.3f, Floor + 0.49f, 1.0f), 90f, ResidentPose.Sit, work: true),
                new ResidentSpot(new Vector3(5.8f, Floor + 0.49f, -2.55f), 0f, ResidentPose.Sit, work: true),
            };
            foreach (float z in new[] { 1.55f, 0.35f })
            {
                foreach (float x in new[] { 5.05f, 5.65f, 6.25f, 6.85f, 9.15f, 9.75f, 10.35f })
                    list.Add(new ResidentSpot(new Vector3(x, Floor + 0.43f, z), 0f, ResidentPose.Sit));
            }
            return list;
        }

        private static List<ResidentSpot> AdminSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (float z in new[] { 2.125f, 0.55f, -1.05f })   // 창구 1 · 2 · 3 (손님 쪽 −x를 봄)
                list.Add(new ResidentSpot(new Vector3(3.5f, Floor + 0.49f, z), -90f, ResidentPose.Sit, work: true));
            list.Add(new ResidentSpot(new Vector3(6.7172f, Floor + 0.49f, -1.4767f), -51.71f, ResidentPose.Sit, work: true));   // 관제 콘솔 (책상을 봄)
            list.Add(new ResidentSpot(new Vector3(7.15f, Floor + 0.49f, 0.55f), -90f, ResidentPose.Sit, work: true));
            list.Add(new ResidentSpot(new Vector3(6.4677f, Floor + 0.49f, 2.376f), -128.23f, ResidentPose.Sit, work: true));
            list.Add(new ResidentSpot(new Vector3(9.9f, Floor + 0.49f, 0.55f), -90f, ResidentPose.Sit, work: true));
            // 대기 의자 (+x 창구 쪽을 봄): 앞줄 통로 쪽부터
            foreach (var (x, z) in new[] { (0.5f, 0.75f), (0.5f, -0.75f), (0.5f, 1.15f), (0.5f, -1.15f), (-0.7f, 0.75f), (-0.7f, -0.75f), (0.5f, 1.55f), (0.5f, -1.55f) })
                list.Add(new ResidentSpot(new Vector3(x, Floor + 0.43f, z), 90f, ResidentPose.Sit));
            return list;
        }

        private struct Candidate
        {
            public Vector3 Local;
            public float Yaw;
            public ResidentPose Pose;
        }

        [MenuItem("SpaceStation/Interior/Bake Resident Spots")]
        public static void BakeAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[ResidentSpotBaker] 플레이 모드에서는 실행하지 않음");
                return;
            }
            var log = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:InteriorTemplate", new[] { DataFolder }))
            {
                var template = AssetDatabase.LoadAssetAtPath<InteriorTemplate>(AssetDatabase.GUIDToAssetPath(guid));
                if (template == null || template.Prefab == null || template.Module == null)
                    continue;
                log.Add(Bake(template));
                EditorUtility.SetDirty(template);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[ResidentSpotBaker] " + string.Join(" · ", log));
        }

        /// <summary>
        /// 이름이 prefix로 시작하는 템플릿만 굽기 (진화 모듈 내부 = "IT_Evo" — Build Evolved Templates가 부름).
        /// 전체 굽기는 찾아낸 자리가 실행마다 조금씩 달라지는 방(휴게실 등)까지 다시 써서 관계없는 변경이 생김.
        /// </summary>
        public static void BakeTemplates(string prefix)
        {
            var log = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:InteriorTemplate", new[] { DataFolder }))
            {
                var template = AssetDatabase.LoadAssetAtPath<InteriorTemplate>(AssetDatabase.GUIDToAssetPath(guid));
                if (template == null || template.Prefab == null || template.Module == null || !template.name.StartsWith(prefix))
                    continue;
                log.Add(Bake(template));
                EditorUtility.SetDirty(template);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[ResidentSpotBaker] " + string.Join(" · ", log));
        }

        /// <summary>템플릿 하나만 굽기 (위 · 아래 길이 주민 자리에 놓인 자동 주민 방 — InteriorSkyLiftSpots).</summary>
        public static string BakeOne(InteriorTemplate template)
        {
            string log = Bake(template);
            EditorUtility.SetDirty(template);
            return log;
        }

        /// <summary>고정 자리 표가 있는 방의 주민 자리 (템플릿 로컬, 붐빔 줄여 뺀 자리 빼고) — 자동 문 계단이 비킴 (InteriorAutoDoors). 표가 없으면 빈 목록.</summary>
        public static List<Vector3> FixedSpotPositions(string name)
        {
            var list = new List<Vector3>();
            if (FixedSpots.TryGetValue(name, out var spots))
            {
                TrimmedSpots.TryGetValue(name, out var cut);
                foreach (var s in spots())
                {
                    if (cut == null || System.Array.FindIndex(cut, c => (s.Position - c).sqrMagnitude < 0.03f * 0.03f) < 0)
                        list.Add(s.Position);
                }
            }
            return list;
        }

        private static string Bake(InteriorTemplate template)
        {
            string name = template.name.Replace("IT_", "");
            var module = template.Module;
            VisitStatus.TryGetValue(name, out var visitStatus);
            WorkStatus.TryGetValue(name, out var workStatus);
            template.EditorSetVisit(OpenWorkRooms.Contains(name), visitStatus, workStatus);
            if (FixedSpots.TryGetValue(name, out var fixedSpots))
            {
                var spots = fixedSpots();
                int trimmed = 0;
                if (TrimmedSpots.TryGetValue(name, out var cut))
                {
                    foreach (var c in cut)
                    {
                        int n = spots.RemoveAll(s => (s.Position - c).sqrMagnitude < 0.03f * 0.03f);
                        if (n == 0)
                            Debug.LogWarning($"[ResidentSpotBaker] {name}: 뺄 자리 {c}가 고정 자리 표에 없음 (표가 바뀌었으면 TrimmedSpots도 고칠 것)");
                        trimmed += n;
                    }
                }
                // 12-5 방열판: 고정 자리여도 일터 특성(기술자)은 그대로 — 일터 없는 주민 방(OpenWork)은 특성 없음
                var fixedTraits = WorkTraits.TryGetValue(name, out var ft) ? new List<ResidentTrait>(ft) : new List<ResidentTrait>();
                template.EditorSetResidents(spots, fixedTraits, LeisureRooms.Contains(name));
                return $"{name} 고정 자리 {spots.Count}" + (trimmed > 0 ? $" (붐빔 줄여 {trimmed} 뺌)" : "");
            }
            var instance = (GameObject)Object.Instantiate(template.Prefab, Far, Quaternion.identity);
            var added = new List<Component>();
            try
            {
                foreach (var filter in instance.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null)
                        continue;
                    added.Add(filter.gameObject.AddComponent<MeshCollider>());
                    ((MeshCollider)added[added.Count - 1]).sharedMesh = filter.sharedMesh;
                }
                Physics.SyncTransforms();

                var avoid = AvoidPoints(template);
                var sits = new List<Candidate>();
                var works = new List<Candidate>();
                var stands = new List<Candidate>();
                foreach (var cell in module.CellOffsets)
                    Scan(cell, avoid, sits, works, stands);

                WorkTraits.TryGetValue(name, out var traits);
                bool leisure = LeisureRooms.Contains(name);
                int cells = module.CellOffsets.Count;
                int housing = module.HousingCapacity;
                int restCount = housing > 0 || leisure ? Mathf.Min(8, Mathf.Max(housing, 3 * cells)) : 0;
                int workCount = traits != null ? Mathf.Min(4, 2 * cells) : 0;

                var chosen = new List<Vector3>();
                var spots = new List<ResidentSpot>();
                int workFound = 0;
                foreach (var c in Pick(works, workCount, chosen))
                {
                    spots.Add(new ResidentSpot(c.Local, c.Yaw, ResidentPose.Work, work: true));
                    workFound++;
                }
                // 작업대를 못 찾은 만큼은 서서 일하는 자리 (방 가운데를 봄) — 손상 통제실처럼 낮은 상황판만 있는 방
                foreach (var c in Pick(stands, workCount - workFound, chosen))
                    spots.Add(new ResidentSpot(c.Local, c.Yaw, ResidentPose.Stand, work: true));
                int sitCount = 0;
                foreach (var c in Pick(sits, restCount, chosen))
                {
                    spots.Add(new ResidentSpot(c.Local, c.Yaw, ResidentPose.Sit));
                    sitCount++;
                }
                foreach (var c in Pick(stands, restCount - sitCount, chosen))
                    spots.Add(new ResidentSpot(c.Local, c.Yaw, ResidentPose.Stand));

                template.EditorSetResidents(spots, traits != null ? new List<ResidentTrait>(traits) : new List<ResidentTrait>(), leisure);
                int w = 0, s = 0, st = 0;
                foreach (var sp in spots)
                {
                    if (sp.Work) w++;
                    else if (sp.Pose == ResidentPose.Sit) s++;
                    else st++;
                }
                return $"{name} 작업 {w}/{workCount} 앉기 {s} 서기 {st}/{restCount} (후보 {works.Count}/{sits.Count}/{stands.Count})";
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        /// <summary>문 자리 · 해치 · 들어오는 곳 (템플릿 로컬, 바닥 높이 무시).</summary>
        private static List<(Vector3 Point, float Radius)> AvoidPoints(InteriorTemplate template)
        {
            // 처음 값(문 반경 2.0, 들어오는 곳 1.6)은 6.4m 방 바닥을 거의 다 가렸음 → 문 앞 통로 폭만큼
            var list = new List<(Vector3, float)> { (template.Spawn, 1.0f) };
            foreach (var s in template.Sockets)
            {
                var c = (Vector3)s.Cell * Interior.InteriorGeometry.CellSize;
                if (s.Direction.y == 0)
                {
                    var dir = (Vector3)s.Direction;
                    list.Add((c + dir * (s.Depth - 0.4f), 1.1f));
                    list.Add((c + dir * (s.Depth - 1.4f), 0.9f));
                    if (s.DoorLift)
                        list.Add((c + s.Offset, 1.2f));   // 2층 높이 옆문 승강판 판
                    if (s.DoorSteps != 0)
                    {
                        foreach (var p in InteriorAutoDoors.StepsFootprint(c + dir * s.Depth, s.Direction, s.DoorSteps))
                            list.Add((p, 0.5f));   // 문 계단 자리 (문이 열릴 때만 놓임)
                    }
                }
                else
                    list.Add((c + s.Offset, 1.0f));
            }
            return list;
        }

        private static bool NearAvoid(Vector3 local, List<(Vector3 Point, float Radius)> avoid)
        {
            foreach (var (p, r) in avoid)
            {
                var d = local - p;
                d.y = 0f;
                if (d.sqrMagnitude < r * r)
                    return true;
            }
            return false;
        }

        private static void Scan(Vector3Int cell, List<(Vector3, float)> avoid, List<Candidate> sits, List<Candidate> works, List<Candidate> stands)
        {
            float size = Interior.InteriorGeometry.CellSize;
            var center = (Vector3)cell * size;
            float floor = center.y + Floor;
            for (float x = -3.4f; x <= 3.401f; x += Step)
            {
                for (float z = -3.4f; z <= 3.401f; z += Step)
                {
                    var local = center + new Vector3(x, 0f, z);
                    var top = Far + new Vector3(local.x, floor + 2.3f, local.z);
                    if (!Physics.Raycast(top, Vector3.down, out var hit, 3.2f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.9f)
                        continue;
                    float h = hit.point.y - (Far.y + floor);
                    var groundLocal = hit.point - Far;
                    if (NearAvoid(groundLocal, avoid))
                        continue;
                    var yawToCenter = YawTo(groundLocal, center);

                    if (Mathf.Abs(h) < 0.25f)
                    {
                        // 빈 바닥: 머리까지 비었는지
                        if (Physics.CheckCapsule(hit.point + Vector3.up * 0.35f, hit.point + Vector3.up * 1.75f, 0.28f, ~0, QueryTriggerInteraction.Ignore))
                            continue;
                        stands.Add(new Candidate { Local = groundLocal, Yaw = OpenYaw(hit.point, yawToCenter), Pose = ResidentPose.Stand });
                        if (TryWork(hit.point, out float workYaw))
                            works.Add(new Candidate { Local = groundLocal, Yaw = workYaw, Pose = ResidentPose.Work });
                    }
                    else if (h > 0.35f && h < 0.65f)
                    {
                        if (TrySit(hit.point, Far.y + floor, out float sitYaw))
                            sits.Add(new Candidate { Local = groundLocal, Yaw = sitYaw, Pose = ResidentPose.Sit });
                    }
                }
            }
        }

        /// <summary>앉을 자리: 위가 비었고, 다리를 내릴 방향이 있는지. 등받이가 있는 반대쪽을 바라봄.</summary>
        private static bool TrySit(Vector3 seat, float floorY, out float yaw)
        {
            yaw = 0f;
            if (Physics.CheckCapsule(seat + Vector3.up * 0.3f, seat + Vector3.up * 1.1f, 0.2f, ~0, QueryTriggerInteraction.Ignore))
                return false;
            float best = -1f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                // 무릎 · 발 자리 (앉은 자세: 무릎 0.44 앞, 발 0.48 앞, 바닥까지)
                var knee = seat + dir * 0.45f + Vector3.up * 0.05f;
                if (Physics.CheckSphere(knee, 0.1f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                var foot = new Vector3(knee.x, floorY + 0.3f, knee.z);
                if (Physics.CheckSphere(foot, 0.12f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                if (!Physics.Raycast(foot, Vector3.down, out var fh, 0.6f) || Mathf.Abs(fh.point.y - floorY) > 0.25f)
                    continue;
                // 등받이 (뒤쪽 0.7 안에 무언가) 점수
                float score = Physics.Raycast(seat + Vector3.up * 0.5f, -dir, 0.7f, ~0, QueryTriggerInteraction.Ignore) ? 1f : 0.5f;
                if (score > best)
                {
                    best = score;
                    yaw = a;
                }
            }
            return best > 0f;
        }

        /// <summary>작업 자리: 손 높이 앞 0.3~0.75m에 화면 · 장비가 있는 방향.</summary>
        private static bool TryWork(Vector3 ground, out float yaw)
        {
            yaw = 0f;
            float bestDist = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                foreach (float height in WorkHeights)
                {
                    if (!Physics.Raycast(ground + Vector3.up * height, dir, out var hit, 0.75f, ~0, QueryTriggerInteraction.Ignore) || hit.distance < 0.3f)
                        continue;
                    if (!IsWorkSurface(MaterialName(hit)))
                        continue;
                    if (hit.distance < bestDist)
                    {
                        bestDist = hit.distance;
                        yaw = a;
                    }
                }
            }
            return bestDist < float.MaxValue;
        }

        /// <summary>손 높이 (작업대 · 화면 · 높은 콘솔).</summary>
        private static readonly float[] WorkHeights = { 0.85f, 1.1f, 1.35f }; // 0.85: 상황판 테이블처럼 낮은 작업대 (0.95만 쓰면 손상 통제실이 0개)

        /// <summary>일하는 대상 재질: 화면 · 장비 · 의료 장비.</summary>
        private static bool IsWorkSurface(string material)
        {
            return material != null && (material.Contains("Screen") || material.Contains("Device") || material.Contains("Clinic"));
        }

        /// <summary>맞은 삼각형의 재질 이름 (MeshCollider만).</summary>
        private static string MaterialName(RaycastHit hit)
        {
            if (!(hit.collider is MeshCollider mc) || mc.sharedMesh == null || hit.triangleIndex < 0)
                return null;
            var mesh = mc.sharedMesh;
            var renderer = mc.GetComponent<Renderer>();
            if (renderer == null)
                return null;
            int index = hit.triangleIndex * 3;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var sub = mesh.GetSubMesh(s);
                if (index >= sub.indexStart && index < sub.indexStart + sub.indexCount)
                {
                    var mats = renderer.sharedMaterials;
                    return s < mats.Length && mats[s] != null ? mats[s].name : null;
                }
            }
            return null;
        }

        /// <summary>
        /// 서기 자리가 바라볼 방향: 눈높이에서 가장 멀리 트인 방향 (같으면 방 가운데 쪽).
        /// 방 가운데를 바라보게 했더니 코어에서는 가운데 유리 탑 벽을 코앞에서 보고 서 있었음.
        /// </summary>
        private static float OpenYaw(Vector3 ground, float towardCenter)
        {
            float bestYaw = towardCenter, best = -1f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                float d = Physics.Raycast(ground + Vector3.up * 1.5f, dir, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 6f;
                d += Mathf.Cos(Mathf.DeltaAngle(a, towardCenter) * Mathf.Deg2Rad) * 0.5f; // 가운데 쪽을 조금 더
                if (d > best)
                {
                    best = d;
                    bestYaw = a;
                }
            }
            return bestYaw;
        }

        private static float YawTo(Vector3 from, Vector3 to)
        {
            var d = to - from;
            d.y = 0f;
            return d.sqrMagnitude < 0.01f ? 0f : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>이미 고른 자리에서 가장 먼 후보부터 (간격 <see cref="MinSpacing"/> 이상).</summary>
        private static List<Candidate> Pick(List<Candidate> pool, int count, List<Vector3> chosen)
        {
            var result = new List<Candidate>();
            var left = new List<Candidate>(pool);
            while (result.Count < count && left.Count > 0)
            {
                int bestIndex = -1;
                float bestDist = float.MinValue;
                for (int i = 0; i < left.Count; i++)
                {
                    // 처음 하나는 칸 원점에 가장 가까운 후보, 그 뒤로는 고른 자리에서 가장 먼 후보
                    float d = chosen.Count == 0 ? -left[i].Local.sqrMagnitude : float.MaxValue;
                    foreach (var c in chosen)
                    {
                        var v = left[i].Local - c;
                        v.y = 0f;
                        d = Mathf.Min(d, v.sqrMagnitude);
                    }
                    if (chosen.Count > 0 && d < MinSpacing * MinSpacing)
                        continue;
                    if (d > bestDist)
                    {
                        bestDist = d;
                        bestIndex = i;
                    }
                }
                if (bestIndex < 0)
                    break;
                result.Add(left[bestIndex]);
                chosen.Add(left[bestIndex].Local);
                left.RemoveAt(bestIndex);
            }
            return result;
        }
    }
}
