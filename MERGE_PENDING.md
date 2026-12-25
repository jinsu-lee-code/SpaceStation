# MERGE_PENDING.md — `main`으로 옮길 공통 바닥 커밋 (대기 목록)

> 임시 규칙 (사용자 결정 2026-11-24, SPLIT.md 3번): 엔드리스 PC가 `main`을 쓰는 동안 서사판 PC의 바닥 수정은 `narrative`에 **공통 파일만 담은 커밋**으로 쌓고, 여기 적은 뒤 모아서 한 번에 `main`으로 옮긴다.

## 옮기는 순서

1. `git fetch origin` → `origin/main`에서 새 브랜치 (예: `pending-to-main`)
2. 아래 표의 커밋을 번호 순서 (작은 번호 = 먼저 만든 것부터)로 `git cherry-pick` → 충돌 정리 (엔드리스 쪽 새 변경을 살림). 서사판 전용 파일 (예: `Data/SpeciesData.cs`)이 섞여 있으면 main 쪽에서 뺌
3. `main` 쪽에서 EditMode 시험 통과 · 봇 기준선 확인
4. 이때 **M 번호를 붙임** (그 시점 `main` 마지막 번호 다음) → MERGE_NOTES.md 체크리스트 · SPLIT.md 6번 고리 줄 · BALANCE
5. `main` push → `narrative`에 `main` 합침 (같은 내용이라 충돌이 거의 없음) → 이 표에서 옮긴 줄을 지우고 'M-번호로 옮김'으로 적음

## 커밋 규칙

- 한 커밋 = 공통 파일만 (스크립트 · 공통 데이터 · 공통 시험). 서사판 값(장 데이터 · 문구 · 6 · 7장 설정)은 따로 커밋
- 메시지 `MM.DD/공통 대기/요약`
- 새 고리는 서사판 · 엔드리스가 값만 채우게 (SPLIT 6번 방식)

## 대기 중

(1 ~ 16번은 `main`으로 옮김 — 아래 '옮김'. 지금 대기 없음)

| # | 커밋 | 내용 | 바뀐 공통 파일 | 새 고리 | 예상 충돌 · 해결 |
|---|---|---|---|---|---|
## 옮김 (2026-12-25, 서사판 플레이 확인 전 — `main` 8efc7abc → e306ff8d, `narrative`에 main 합침)

| # | narrative 커밋 | main | 비고 |
|---|---|---|---|
| 14 | `1f11935e` 판이 연구 · 등급 없이 여는 편의 | **M-473** `76784e16` | 충돌 없음 · SPLIT 6번 고리 줄 하나 |
| 15 | `553b7ea9` 봇 측정 고리 넷 | **M-474** `d1734b52` | 충돌 없음 |
| 16 | `611860f0` 봇 합성 상한 고리 | **M-475** `e306ff8d` | 충돌 없음 |

- 확인: `main` 워크트리 (scratchpad, 스크립트 · 시험만) 소스를 이 PC Unity의 컴파일 명령 (rsp)으로 — 게임 480 · 편집기 71 · 시험 137 파일, 세 어셈블리 오류 0. main의 EditMode는 돌리지 않음 (서사판 EditMode 1161 / 1161)
- `tycoon`은 아직 M-473 ~ M-475를 안 받음 (MERGE_NOTES 칸 열림)

## 옮김 (2026-12-01, 엔드리스 작업이 끝난 뒤 — `main` 3c480f3c → 207fdacf, `narrative`에 main 합침)

| # | narrative 커밋 | main | 비고 |
|---|---|---|---|
| 6 | `1f4d1976` 레시피 공개 레벨 시험 | **M-423** `b6ebec70` | 충돌 없음 |
| 7 | `8c84aa96` 종족 기술 통로 '요격 눈' | **M-424** `c7fc7428` | `Data/SpeciesData.cs` 한 줄은 뺌 — main에 그 파일이 없음 (서사판 종족) |
| 8 | `6e502716` '빈 정거장' 고리 | **M-425** `8d7b24dc` | 충돌 없음 |
| 9 | `f29f7de5` 안내 카드가 시간 잠금 동안 기다림 | **M-426** `7ab2d4e9` | 충돌 없음 |
| 10 | `3e2181b7` 내부 둘러보기 · 불러오는 동안 판정 안 함 | **M-427** `8eb873d2` | 충돌 없음 (main M-421 `InteriorMode` 탈것 기록과 자동 합침). 시험 `ChapterSevenTests`는 서사판 것이라 안 옮김 |
| 11 | `673b7960` 내부 '정전' 조명 모드 | **M-428** `40dda139` | 충돌 없음 |
| 12 | `040bd4a2` 내부 템플릿 조립 internal · modulePath | **M-429** `3772c37a` | 충돌 없음 |
| 13 | `b36355da` 판 고리 상태 칩 · 다리 숨김 | **M-430** `5812837a` | 충돌 없음 (main M-415 ~ M-422 `ResearchExpansionSystem`과 자동 합침) |
| - | (기록) | **M-431** `207fdacf` | MERGE_NOTES M-423 ~ M-430 · M-415 ~ M-422 서사판 확인 · M-364 · M-365 · M-367 ~ M-371 서사판 칸 체크 · SPLIT 6번 고리 줄 다섯 |

- 확인: `main` 워크트리 (scratchpad) 스크립트를 이 PC Unity의 컴파일 명령 (rsp)으로 — 소스 줄을 워크트리 파일 목록 (게임 467 · 편집기 71 · 시험 128)으로 바꿔 세 어셈블리 오류 0. 같은 코드의 시험은 서사판 EditMode 1089 통과. `main`에서 Unity 시험 · 봇은 못 돌림 → 엔드리스 PC가 받을 때 확인 (MERGE_NOTES 각 항목 `tycoon` 합칠 때)
- 함께 한 것: MERGE_NOTES M-364 · M-365 · M-367 ~ M-371의 `narrative 합칠 때` 칸 체크 (2026-11-30 서사판 씬 메뉴 셋) — M-364의 4장 위기 칸 제한 확인만 14-8 전체 플레이 때로 남김

## 옮김 (2026-11-24, 엔드리스 작업이 멈춘 사이 — `main` 5290d364 → 29abe175, `narrative`에 main 합침)

| # | narrative 커밋 | main | 비고 |
|---|---|---|---|
| 1 | `26f2af26` 주민 추방 공통 고리 | **M-336** `9025269a` | 충돌 없음 (StationSimulation 자동 합침) |
| 2 | `da1793a3` 탐사 틀 공통 고리 | **M-337** `7d11c980` | 파일째 가져옴 + `UI/OreVeinMesh.cs` (ExplorationView가 씀 — 처음 목록에서 빠졌던 것, main 컴파일에서 찾음) |
| 3 | `0952ee05` 외부 위협 1차 X1a | **M-338** `2fc6f3cb` | 충돌 없음 |
| 4 | `1eb15a99` 외부 위협 1차 X1b | **M-339** `2de6d286` | 충돌 없음 |
| 5 | `e9d78198` X1c 습격 함대 모델 시안 | **M-340** `4e62bb33` | BlenderWork만 |
| - | (기록) | **M-341** `29abe175` | MERGE_NOTES M-336 ~ M-340 · SPLIT 6번 고리 줄 셋 · BALANCE 공통 절 둘 |

- 확인: `main` 워크트리 스크립트를 이 PC Unity의 컴파일 명령 (`Library/Bee/…/*.rsp`, 소스만 바꿈)으로 — 게임 · 편집기 · 시험 세 어셈블리 오류 0. `main`에서 Unity 시험 · 봇은 못 돌림 (이 PC Unity = narrative) → 엔드리스 PC가 받을 때 EditMode · 봇 기준선 확인 (MERGE_NOTES 각 항목 `tycoon` 합칠 때)
- 다음에 옮길 때 같은 컴파일 확인: scratchpad `compile_main.ps1` 방식 (rsp의 `Assets/` 줄을 워크트리 파일로 · `-out` · 프로젝트 어셈블리 참조만 바꿔 `NetCoreRuntime/dotnet.exe exec DotNetSdkRoslyn/csc.dll @rsp`)

## 예전 대기 목록 (옮기기 전 기록, 참고용)

| # | 커밋 | 내용 | 바뀐 공통 파일 | 새 고리 (SPLIT 6번 줄 초안) | 예상 충돌 · 해결 |
|---|---|---|---|---|---|
| 1 | `26f2af26` | **주민 추방 공통 고리** (REVIEW_1115 5번, 사용자 결정 11-15 · 11-24) — `ExileSystem`(대가 = 만족도 이유 없음 5 · 문제 주민 1 × 같은 종류 최대 ×2 × 정책, 고른 주민이 떠남, 떠난 주민 기록 · 세이브 키 `exile`) · 정책 효과 7종 · 정책 4종(추방령 · 사면 · 이주 지원 · 귀환 허가) · 명단 [내보내기] · 시험 `ExileTests` 12 | `Data/StationRule.cs` · `Data/PolicyData.cs` (enum 끝에 7개 · Count 20) · `Data/PolicyConfig.cs` · `Data/Policies/PolicyConfig.asset` · `PO_ExileDecree` · `PO_Amnesty` · `PO_ResettlementAid` · `PO_ReturnPermit` (+meta) · `Simulation/ExileSystem.cs` (새) · `ResidentRoster.cs` · `PopulationSimulation.cs` · `ImmigrationSystem.cs` · `StationSimulation.cs` · `UI/RosterView.cs` · `RosterPanel.cs` · `ResidentText.cs` · `Interior/InteriorPad.cs` · `Editor/GradeRulesSetup.cs` · `Tests/EditMode/ExileTests.cs` (새) | 규칙 `StationRule.Exile`(판이 연다, 규칙을 정하는 쪽이 없으면 늘 열림) · `ExileSystem.Exiled`(판이 긴장도 · 코어 축 등 대가를 더함) · `ExileSystem.PreviewSuffix`(미리보기 문구) · `ExileSystem.Returned` · `Departed`(추모 · 연대기) · `ResidentRoster.ArrivalTemplate` · `TraitWeightScale` | ① `StationSimulation.cs`: `narrative`는 위쪽에 13-1 장 틀(`Chapters`) 줄이 더 있음 — 이 커밋은 정책 블록(`if (settings.Policies != null)`) 안 두 줄 + 속성 한 줄만이라 위치만 맞추면 됨 ② **엔드리스 해금 선택 규칙**(`IStationRules`)이 `Exile`을 모르면 닫힘 → 엔드리스는 늘 열리게 `Allows(StationRule.Exile)` = true로 (REVIEW: 개별 추방은 늘 가능) ③ 엔드리스 정책 창에 정책이 12종으로 늘어남 (`PolicyConfig` 공용) ④ `PolicyConfig.asset`에 `_expansionSlots: 1`이 새로 적힘 (기본값이라 동작 같음) ⑤ 명단 칸 너비가 줄어듦 (특성 176 · 집 180 · 보정 48) |
| 2 | `da1793a3` | **탐사 틀 공통 고리** (CONNECT_1121 M8 — 엔드리스 광맥이 씀) — 장 틀에서 떼어 냄: 신호를 정하는 쪽 `IExploreSignals`(묶음 번호 · 종류 · 거리 · 방향 · 이름) · 닿음 판정 `ReachRule` · 매장량 칸 `ExploreSite.Reserve` · 난파선 로그 `NextWreckLog()` · 시험 `ExplorationFrameTests` 1 | **`main`에 탐사 파일이 아예 없음** → cherry-pick이 아니라 이 커밋 기준으로 통째로 가져감 (`git checkout da1793a3 -- 파일` + 각 `.meta` — GUID 유지): `Data/ExplorationConfig.cs` · `Simulation/ExplorationSystem.cs` · `UI/ExplorationPanel.cs` · `UI/ExplorationView.cs` · `Tests/EditMode/ExplorationFrameTests.cs` | `ExplorationSystem.Signals`(판이 신호를 정함 — 서사판 `ChapterExploration` = 장, 엔드리스 = 광맥) · `ReachRule`(엔드리스 = 채굴 태그 모듈이 맞닿음) · `Revealed` · `Reached` 이벤트(판의 보상) · `ExploreSite.Reserve` · `IExploreSignals.Directions`(위아래 포함 가능) | ① `main`에서 붙이는 곳이 없음 — 엔드리스가 `AddSystem(new ExplorationSystem(...))` + 신호를 정하는 쪽을 붙여야 동작 ② `ExplorationPanel` · `ExplorationView`는 씬에 놓아야 보임 (서사판은 Main.unity에 있음) ③ 묶음마다 탐사선 하나 · 센서 = `ExplorationConfig.Sensor` 모듈 하나 (CONNECT R11 '감지 태그 모듈 전체'는 엔드리스가 고리를 넓힐 것) ④ 옮긴 뒤 `main`에서 컴파일 확인 (UI가 `main`에 없는 것을 쓰는지) |
| 3 | `0952ee05` | **외부 위협 1차 X1a — 단계형 습격** (REVIEW_1115 6번 · CONNECT X1 · X4) — `RaidFleetSystem` (정찰 → 함대 → 기함, 함선 체력, 포탑 격추 반격, 기함 꺾음 = 세력 습격 멈춤, 시간 안에 못 꺾으면 큰 포격) · `RaidFleetConfig` 가안 값 · 시험 `RaidFleetTests` 7 | `Data/RaidFleetConfig.cs` (새) · `Simulation/RaidFleetSystem.cs` (새) · `Data/ContactConfig.cs` (`_fleet`) · `Simulation/ContactSystem.cs` (`RaidOverride` · `BeginBoardingRaid`) · `Simulation/MeteorShowerSystem.cs` (`EndRaid` · `BeginRaid(toward)`) · `Data/StationRule.cs` (`FleetRaid = 2048`) · `Simulation/StationSimulation.cs` (`RaidFleet`) · `Tests/EditMode/RaidFleetTests.cs` (새) | 규칙 `StationRule.FleetRaid`(판이 열어야 넘겨받음 — 없으면 기존 포격 · 침입 그대로) · `ContactSystem.RaidOverride` · `RaidFleetSystem.Start`(판이 바로 부름 — 서사판 7장 위기) · `DamageShip` · `DamageFlagship`(포수 의자 · 비장의 카드) · `SizeScale`(엔드리스 성장 비례 위협이 바꿀 수 있음) · `Ended` · `ShipDestroyed` | ① `ContactConfig.asset`에 `_fleet`을 넣어야 시스템이 붙음 (아직 아무 판도 안 넣음) ② 엔드리스 해금 선택 규칙이 `FleetRaid`를 모르면 닫힘 = 지금 습격 그대로 — 엔드리스가 지구급에서 열지 정함 ③ `StationSimulation.cs`는 `narrative`에 장 틀 줄이 더 있음 — 방문 세력 줄 바로 아래 두 줄이라 위치만 맞춤 ④ `BeginRaid`에 인자 하나가 끝에 더해짐 (기본값이면 예전과 같은 난수) |
| 4 | `1eb15a99` | **외부 위협 1차 X1b — 비장의 카드** (방주 방패 · 궤도 포격, 함대 습격이 열릴 때 하나를 골라 한 판에 한 번) · 시험 5 | `Data/RaidFleetConfig.cs` · `Simulation/RaidFleetSystem.cs` · `Simulation/ContactSystem.cs` (특별한 침입 `BeginBoardingAt` · `BoardingTag` · `BoardingFinished`, 세이브에 `BoardingTag`, 코어 -2 복원) · `Simulation/MeteorShowerSystem.cs` (`RaidBlocker` · `RaidFocus` · `RaidFocusShare`) · `Tests/EditMode/RaidFleetTests.cs` | `RaidFleetSystem.TrumpChoicePending` · `ChooseTrump` · `UseArkShield` · `UseOrbitalStrike(발사대)` · `CanUseTrump` · `ContactSystem.BeginBoardingAt` · `MeteorShowerSystem.RaidBlocker` · `RaidFocus` | ① 3번 바로 뒤에 옮김 (같은 파일) ② 고르기 창 · [비장의 카드] 버튼 · 발사대 고르기는 X1c 화면 작업 |
| 5 | `e9d78198` | X1c 습격 함대 모델 시안 (빌더 · 시트 셋) | `BlenderWork/RaidFleet/` (새) | 없음 | 없음 |
| 6 | `1f4d1976` | **레시피 공개 레벨 시험이 서사판에서 실패** (M-390 시험) — 서사판 기록 연구 4갈래(`RC_Record*`, 4레벨)가 기본 분야 번호를 같이 써서, 에셋 읽는 순서에 따라 분야 최대 레벨이 4로 덮어써졌음 → 같은 분야 자료가 여럿이면 가장 높은 레벨 | `Tests/EditMode/SynthesisTests.cs` (`RecipeAssets_RevealLevelIsReachable` 한 줄) | 없음 | 없음 (main은 기록 연구가 없어 결과 같음) |
| 7 | `8c84aa96` | **종족 기술 통로 '요격 눈'** (서사판 7장 고양이, 사용자 결정 2026-11-30) — `ResidentTrait.Spotter` (끝에 추가) · `ResearchEffects.TraitInterceptMultiplier` → `TurretInterceptMultiplier`에 곱함 · 시험 1 | `Data/ResidentConfig.cs` · `Data/SpeciesData.cs` · `Simulation/ResearchEffects.cs` · `Simulation/StationSimulation.cs` · `Tests/EditMode/DefenseTests.cs` | `ResidentTrait.Spotter` (종족 기술 · 개인 특성에 쓸 수 있음) | 없음 (쓰는 판이 없으면 배율 1). `StationSimulation.ApplyResidentEffects` 한 줄 · `ResidentTrait` enum 끝이라 위치만 맞춤 |
| 8 | `6e502716` | **판이 정하는 '빈 정거장' 고리** (서사판 7장 위기 — 주민이 모두 떠나면 게임 오버가 아니라 결과 '잃음' → 엔딩 '홀로 남은 AI', 사용자 결정 2026-11-30) — `GameSession.EmptyStationAllowed` (`Func<bool>`, null = 예전 그대로) · `AllowsEmptyStation` · 허락하는 동안 인구 0은 게임 오버가 아니고 인구 0인 채로는 실패 시계(산소 · 만족도 · 코어 붕괴)도 멈춤 · 시험 1 | `Simulation/GameSession.cs` · `Simulation/StationSimulation.cs` (`EvaluateFailure` 앞 두 줄) · `Tests/EditMode/ProgressionTests.cs` | `GameSession.EmptyStationAllowed` | 없음 (쓰는 판이 없으면 예전 그대로) |
| 9 | `f29f7de5` | **새 시스템 안내 카드가 시간을 잠근 창 위에 겹침** (M-393 안내 카드, 서사판 7장 플레이 확인 2026-11-30 — '열 관리' 카드가 장 결과 창 · 마지막 화면 위에 떴음) — 연구 화면 · 내부 말고도 `SimulationClock.InputLocked`(일시정지 메뉴 · 게임 결과 · 장 결과 창 · 연출)인 동안 숨기고 기다림 | `UI/SystemIntroCards.cs` (`Blocked` · 시계 찾기) | 없음 (시간을 잠그는 창이면 저절로 기다림) | 없음 |
| 10 | `3e2181b7` | **내부 둘러보기 연출 고리 · 불러오는 동안 게임 오버 판정 안 함** (서사판 14-7 '홀로 남은 코어', 2026-11-30) — `InteriorMode.Tour(방들, 방마다 초, 멈춤)` = 조작 없이 정한 방들을 1인칭으로 지나감 (들어가기 화면 · 안내 · 방 제목 · 지도 · Esc 나가기 없음, 끝나면 잠금 · 시점 그대로, 도전 과제 '들어감'에 세지 않음) · `StationStateSerializer.Restore`가 복원하는 동안 `Session.NoGameOver`를 켜고 마지막 `Tick(0)`에서 판정 (주민 0명 판을 불러오면 장 기록 복원 전에 '인구 0' 게임 오버가 났음) | `Interior/InteriorMode.cs` (`Tour` · `Touring` · 들어가기 화면 · `AnyEntered` · 나온 뒤 선택 · `Update` 둘러보기 줄) · `Simulation/StationStateSerializer.cs` (`Restore` 앞뒤 두 줄) | `InteriorMode.Tour` (판의 연출이 부름 — 엔드리스는 안 써도 됨) | 없음 (부르지 않으면 예전 그대로 · 빈 정거장을 허락하지 않는 판은 불러온 뒤 판정에서 예전처럼 게임 오버, 시험 `ChapterSevenTests` 둘 — 서사판 시험 파일이라 옮길 때 `main` 쪽 시험은 따로 필요하면 추가) |
| 11 | `673b7960` | **내부 '정전' 조명 모드** (서사판 14-7b '정전의 밤', 2026-11-30) — `RoomLightMode.Blackout` · `InteriorMoodTuning.BlackoutBelow` (전력 효율이 이 값보다 낮으면 방 조명 꺼짐 · 붉은 비상등 맥박 · 경보음, 파손 방은 파손 연출이 먼저 · 비활성 방은 호박색 그대로) · 시험 2 | `Interior/InteriorMood.cs` · `Interior/InteriorAtmosphere.cs` (`IsAlarm` · `SetEmergency` 색 · `PulseBlackout`) · `Tests/EditMode/InteriorMoodTests.cs` | `InteriorMoodTuning.BlackoutBelow` (씬 값 — 서사판 0.4, 엔드리스는 0 = 쓰지 않음 그대로 · 원하면 씬에서) | 없음 (기본 0이라 엔드리스 씬은 예전 그대로) |
| 12 | `040bd4a2` | **내부 템플릿 조립을 다른 편집기 코드에서 부르게** (서사판 14-7c 추모관 내부, 2026-11-30) — `InteriorTemplateBuilder.Build` · `OneCellSockets` · `LightSpec` · `OrbitSpec` · `F` · `Socket`을 internal로, `Build(modulePath)` = 모듈 데이터가 `Data/Modules` 밖일 때 그 경로 | `Editor/InteriorTemplateBuilder.cs` | `InteriorTemplateBuilder.Build(…, modulePath)` (판 전용 모듈의 내부 템플릿을 판 쪽 편집기 코드가 지음) | 없음 (기존 호출 그대로 · 동작 변화 없음) |
| 13 | `b36355da` | **새 연구 화면에 판 고리 상태 칩 · 판 고리가 통합 연구 (다리)를 숨김** (M-408 메모 "서사판 세션이 채울 것", 2026-11-30) — 연구 칩 줄에 `IResearchGate.Status` 칩 (서사판 "기록 조각 N"), `IResearchGate.ShowBridges` · `ResearchSystem.ShowBridges` (false면 `ResearchExpansionSystem.Bridges` 빈 목록 · `CanStart` = Unknown) · 시험 2 | `UI/ResearchChipRow.cs` (`MaxChips` 4) · `Simulation/IResearchGate.cs` · `Simulation/ResearchSystem.cs` · `Simulation/ResearchExpansionSystem.cs` · `Tests/EditMode/ResearchTests.cs` (FakeGate 칸) · `Tests/EditMode/ResearchBridgeTests.cs` | `IResearchGate.ShowBridges` (판이 다리를 숨김 — 고리가 없으면 늘 보임) | 고리를 구현한 다른 클래스가 있으면 `ShowBridges` 한 줄 (main · tycoon엔 시험 FakeGate뿐). 빈 다리 자리 (점선 마름모 · 지나는 레시피 그림)는 화면 틀이라 남음 |
| 14 | `1f11935e` | **판이 연구 · 등급 없이 여는 편의** (서사판 D-21 '코어가 배운다', 사용자 결정 2026-12-05) — `ResearchEffects.SetBoardUnlocks(무료 몫, 효과)` · `BoardOpened` · `BoardValue` (효과 = 레벨 · 연계 값이 없을 때, 다리 효과도) · 새 enum `Data/ConvenienceFeature` (무료 몫 여섯) → 여섯 판정이 등급 앞에서 봄 · 습격 창 노림 줄 아래 [규칙 바꾸기] (방어 목표 규칙이 켜졌을 때 — 연구 카드가 없는 판도 고를 곳) · 시험 `BoardUnlocksTests` 3 | `Simulation/ResearchEffects.cs` · `Data/ConvenienceFeature.cs` (새) · `Simulation/ResearchStartable.cs` · `Interior/InteriorIncidentRules.cs` · `Simulation/RepairPriority.cs` · `Simulation/PowerPrioritySystem.cs` · `Simulation/ImmigrationForecast.cs` · `Simulation/DefensePriority.cs` · `UI/RaidFleetPanel.cs` · `Tests/EditMode/BoardUnlocksTests.cs` (새) | `ResearchEffects.SetBoardUnlocks` (판이 편의를 엶 — 엔드리스는 안 불러도 됨) | 없음 (부르지 않으면 그대로). 습격 창 [규칙 바꾸기]는 엔드리스에서도 요격 교범 뒤 보임 (연구 카드 단추와 같은 명령) |
| 15 | `553b7ea9` | **봇 측정 고리 넷** (서사판 14-5e 캠페인 봇을 사람처럼, 사용자 결정 2026-12-05 '게임 값 대신 봇부터') — `BalanceBot.ShowerBlocksFor` (유성우 예보 한 번에 장갑으로 막을 수, null = 6) · `DecoyArmor` (평소 외곽 미끼 장갑, 기본 켬) · `ResearchFirst` (성향 순서보다 먼저 할 연구 — 남은 단계가 있으면 그 몫을 기다림) · `HoldForUpkeep` (참이면 정비비를 못 낸 때처럼 저축) · `NightDeficit` (읽기). 연구 시작은 같은 동작을 `TryStartResearch`로 뺌 | `Editor/Balance/BalanceBot.cs` | 위 넷 (서사판 캠페인 봇이 채움 — 엔드리스는 비움) | 없음 (비우면 예전과 같음 — 엔드리스 봇 기준선 그대로). 엔드리스 봇도 정비 자동화를 연구하게 하려면 `ResearchFirst = { Automation }` + `HoldForUpkeep = 자동 정비 보호선 대기`를 채우면 됨 (서사판 측정: 재건축 3,417 → 31번) |
| 16 | `611860f0` | **봇 합성 상한 고리** (서사판 14-5e 7장 끝 긴장도 100 까닭 = 봇이 보안청 1채만 지음, 2026-12-06) — `BalanceBot.SynthesisCap` (레시피마다 진화 모듈을 몇 개까지 합성할지, 진행 중 합성 포함 · null = 1) | `Editor/Balance/BalanceBotExpansion.cs` | `SynthesisCap` (서사판 캠페인 봇이 채움 — 치안이 모자라면 보안청을 하나씩 더. 엔드리스는 비움) | 없음 (비우면 예전과 같음 — 엔드리스 봇 기준선 그대로). 엔드리스에도 치안 요구가 있으면 같은 고리로 보안청을 늘릴 수 있음 |
