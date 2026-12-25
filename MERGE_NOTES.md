# MERGE_NOTES.md — main → 각 판 합칠 때 충돌 예상 체크리스트

`main`(공통 바닥)을 바꿀 때마다, 각 판 브랜치에 합칠 때 생길 충돌과 해결 방법을 여기에 적는다 (SPLIT.md 3번).
해결하고 합치면 그 항목에 `[x]`와 날짜 · 커밋을 적는다.

**합침 기록**: `narrative` ← main (2026-10-15, 9648272) — M-1 ~ M-5 해결, 서사판 EditMode 398개 통과. 씬은 서사판 것 유지 + 레시피 설정 다시. 서사판 봇의 합성 확장은 이제 장 규칙 '합성'이 열린 때부터 (main 봇 수정). `tycoon` ← main (bd0e0cd).

**합침 기록**: `narrative` ← main (2026-10-18, 33ad7da · d1dfcf8) — M-6 ~ M-14 해결, 글자 충돌 없음. 서사판 EditMode 403개 통과 · 플레이 확인 (건설 메뉴에 1장 모듈 · [관리] 메뉴 맨 끝 코어 기록).

**합침 기록**: `narrative` ← main (2026-10-25, 0ab1f65 · 5b76f74) — M-30 ~ M-42. 충돌은 문서 둘뿐: MODELING.md (main 7-9 진화 모듈 외형을 두고 서사판 난파선 · 이민선 · 지구를 7-10 ~ 7-12로) · TASKS.md. 씬 = 내부 템플릿 5종만 넣음 (레시피 48은 자동). 서사판 EditMode 455개 통과.

**합침 기록**: 
arrative ← main (2026-11-24, d02dc189) — M-330 ~ M-341. M-336 ~ M-340은 서사판 '공통 대기' 커밋을 옮긴 것 (MERGE_PENDING.md), 글자 충돌은 BALANCE.md 하나. 서사판 EditMode 706 / 707 통과 (실패 1 = FontCoverageTests — SoundLibrary.cs:111 문자열의 '—', M-334).

---

## M-1. 13-1 공통 판정 고리 (2026-10-15, `main`)

**main에 넣은 것**
- `Data/StationRule.cs` (새 파일): `StationRule` 플래그 enum + `IStationRules` 인터페이스(`Allows(rule)`) + `StationRules.ForSynthesisStage` · `DisplayName`
  - 값은 서사판 `ChapterData.cs`의 `StationRule`과 **같은 이름 · 같은 숫자**(MeteorShower 1 · Policies 2 · Synthesis 4 · Heat 8 · SocialCrisis 16 · Contact 32) + 새로 3개(SynthesisStage2 64 · SynthesisStage3 128 · PolicyExpansion 256)
- `StationSimulation`: `Rules`(IStationRules) · `RuleOpen(rule, byGrade)` · `SetRules(rules)` — 규칙을 정하는 쪽이 없으면 등급 조건 그대로 (동작 변화 없음)
- `StationProgression`: `RuleCheck` · `IsRuleLocked(data)`, `IsUnlocked`가 모듈의 `RequiredRule`도 봄
- `ModuleData`: `_requiredRule` (예: 방열판 = 열). 기본 None
- `PolicyConfig`: `_expansionSlots`(기본 1), `PolicySystem.SlotCount`가 규칙을 정하는 쪽이 있으면 정책 규칙 · 확장 규칙을 봄
- 6개 시스템 판정 줄: `HeatSystem.Active` · `MeteorShowerSystem`(Idle) · `SocialCrisisSystem`(Calm) · `ContactSystem.Unlocked` · `SynthesisSystem.IsUnlocked` · `PolicySystem.SlotCount`
- `BuildMenu`: 규칙 때문에 잠긴 모듈 안내 ("잠김 · 칸 단위 열")

### `narrative` 합칠 때 (서사판 13-1 장 틀이 같은 자리를 이미 고침)
- [x] **`StationRule` 중복 정의** (컴파일 오류, 글자 충돌 아님) — `ChapterData.cs` 66~83줄의 `enum StationRule`을 지우고 main의 `Data/StationRule.cs`를 쓴다. 이름 · 숫자가 같아서 장 데이터 에셋 값은 그대로.
- [x] **`StationSimulation.RuleOpen`** — 서사판 줄 `Chapters != null ? Chapters.Allows(rule) : byGrade` ↔ main 줄 `Rules != null ? Rules.Allows(rule) : byGrade` 충돌 → **main 줄 채택**하고, `ChapterSystem`이 `IStationRules`를 구현하게(`class ChapterSystem : StationSystem, IModuleUnlocks, IStationRules` — `Allows`는 이미 있음), 생성 직후 `SetRules(Chapters)` 한 줄 추가 (`Progression.UnlockSource = Chapters;` 옆).
  - 주의: `SetRules`는 `Progression.RuleCheck`도 연결한다. 장 틀은 `IModuleUnlocks`로 모듈 해금을 따로 정하므로, 모듈의 `RequiredRule`이 비어 있으면 영향 없음.
- [x] **`HeatSystem` · `MeteorShowerSystem` · `SocialCrisisSystem` · `ContactSystem`** — 코드는 같고 주석만 다름 ("장 틀이면 장 규칙" ↔ "규칙을 정하는 쪽이 있으면 그쪽") → 어느 쪽이든 하나. `using SpaceStation.Data;` 추가도 양쪽이 같음.
- [x] **`SynthesisSystem.IsUnlocked`** — 서사판 `StationRule.Synthesis`(단계 무관) ↔ main `StationRules.ForSynthesisStage(recipe.Stage)` → **main 줄 채택**. 서사판 장 데이터가 2 · 3단계 레시피를 열려면 그 장의 규칙에 `SynthesisStage2` · `SynthesisStage3`도 넣는다 (지금 서사판 레시피는 1단계 5종 + 4단계 1종 → 4단계 '심우주 통신기지'는 `SynthesisStage3` 필요).
- [x] **`PolicySystem.SlotCount`** — 서사판 `RuleOpen(Policies, true) ? SlotsAt(...) : 0` ↔ main 속성 블록 → **main 채택**. 결과: 정책 규칙이 열리면 등급 표 슬롯, `PolicyExpansion`도 열리면 +`ExpansionSlots`. 서사판이 확장 규칙을 안 쓰면 동작 같음.
- [x] **`StationProgression.IsUnlocked`** — 서사판 `UnlockSource` 분기 ↔ main `IsRuleLocked` 분기, 두 줄 모두 남긴다 (순서: 준비 중 → 규칙 잠김 → UnlockSource → 등급).
- [x] 합친 뒤 시험: main `StationRulesTests` 4개 + 서사판 장 틀 시험 모두 통과 확인.

### `tycoon` 합칠 때

- [x] 충돌 없음 (2026-10-15, 164d663). 이 고리 위에 타이쿤판 해금 선택 `UnlockChoiceSystem`을 얹음.

---

## M-2. 13-2 이벤트 규모 고리 · 파업 기준 보정 고리 (2026-10-15, `main`)

**main에 넣은 것**
- `Data/IEventScale.cs` — 서사판 파일을 **그대로 복사** (같은 내용 추가라 합칠 때 충돌 없음)
- `StationGrade : IEventScale` — 서사판과 같은 줄
- `StationSimulation`: `EventScale => _eventScale ?? Progression.Current` + `SetEventScale(scale)`, `EventIntensity` · `Events.IntervalMultiplier`가 `EventScale`을 봄 (서사판과 같은 줄)
- `MeteorShowerSystem.BeginWarning` · `StationMeteors.RollHits`: `var grade = Sim.EventScale;` (서사판과 코드 같음, 주석만 다름)
- `SocialCrisisSystem.ThresholdModifier` (Func<float>, null = 0) — 파업 기준에 더함

### `narrative` 합칠 때
- [x] **`StationSimulation.EventScale`** — 서사판 `Chapters != null ? (IEventScale)Chapters : Progression.Current` ↔ main `_eventScale ?? Progression.Current` 충돌 → **main 줄 채택**하고, 장 틀 생성 직후 `SetEventScale(Chapters)` 한 줄 추가 (M-1의 `SetRules(Chapters)` 옆). `EventIntensity` 주석 줄도 충돌 가능 → 어느 쪽이든.
- [x] **`MeteorShowerSystem` · `StationMeteors`** — 주석만 다름 ("13-1 장 틀이 있으면 장" ↔ "13-2 규모를 정하는 쪽이 있으면 그쪽") → 어느 쪽이든.
- [x] `IEventScale.cs` · `StationGrade : IEventScale` — 같은 내용이라 충돌 없음 (확인만).
- [x] 합친 뒤 시험: main `StationRulesTests`(이벤트 규모 · 파업 기준 포함 6개) + 서사판 장 틀 시험 통과 확인.

### `tycoon` 합칠 때

- [x] 충돌 없음 (2026-10-15, 4b65577). 이 고리 위에 타이쿤판 성장 비례 위협 `GrowthThreatSystem`을 얹음.

---

## M-3. 13-3 요구 종류 교육 · 검역 + 요구별 감점 (2026-10-15, `main`)

**main에 넣은 것** — 어느 등급에도 넣지 않았으므로 동작 변화 없음
- `ResidentNeed`: `Education`(교육) · `Quarantine`(검역) 추가 (enum 뒤에 붙임 — 기존 값 그대로)
- `BalanceConfig._needPenalties`(요구별 만족도 상한 감소량, 없으면 공통 30) + `NeedPenaltyFor(need)`, `NeedsSystem`이 이것을 씀. 에셋: 교육 15 · 검역 15
- 학교 = 교육 반경 4 · 30명, 검역소 = 검역 반경 3 · 20명 (`NewModulesSetup` 정의 + 에셋). 두 모듈은 main에서 여전히 '준비 중'
- 시험 `NeedsTests.PerNeedPenalty_OverridesCommonValue`

### `narrative` 합칠 때
- [x] 충돌 없음 예상 (서사판은 이 파일들을 고치지 않음 — 2026-10-15 확인). 서사판 장에서 교육 · 검역을 쓰려면 장의 새 요구에 넣고 두 모듈 '준비 중'을 풂.
- [x] 주의: `NewModulesSetup`을 다시 돌리면 학교 · 검역소가 다시 '준비 중'이 됨 → 그 판의 설정 메뉴(타이쿤판 `Setup Needs`)를 뒤에 다시 돌릴 것.

### `tycoon` 합칠 때
- [x] 충돌 없음 (2026-10-15). 도시급 새 요구 배치 · 준비 중 해제 · 역병은 타이쿤판에서.

> 각 판 브랜치에서 이 문서를 고치면 main을 합칠 때 충돌한다 → 체크 표시도 main에서 하고 합친다.


---

## M-4. 13-4 레시피 6종 추가 (2026-10-15, `main`)

**main에 넣은 것** — `RecipeSetup`(메뉴 SpaceStation/Recipes/Setup) 정의 + 에셋 · 그레이박스 프리팹 · 씬 연결(레시피 목록 · 레시피 창 다시 만듦)
- 1단계 문화 센터(학교 + 휴게실, 도시급 — main은 학교가 준비 중이라 실제로는 못 만듦)
- 2단계 5종(국가급, 진화 모듈이 재료): 그리드 허브(축전 뱅크 ×2) · 아콜로지(거주 타워 ×2) · 바이오돔(생태 모듈 ×2) · 시민 회관(⇒ 복지 센터 + 문화 센터) · 연구원(연구 단지 + 데이터 센터)
- `MakeModule`이 `_researchSpeedBonus`도 비우고 채움. 시험 `SynthesisTests.Stage2_UsesEvolvedModulesAsIngredients`

### `narrative` 합칠 때
- [x] **`Main.unity` 충돌 가능** (레시피 창을 지우고 다시 만들어 fileID가 바뀜) → 서사판 쪽 씬을 유지(`git checkout --ours`)하고 메뉴 SpaceStation/Recipes/Setup을 다시 돌려 연결.
- [ ] 2단계 레시피는 `SynthesisStage2` 규칙이 열려야 함 (M-1) → 장 틀이 2단계를 열 때 그 장 규칙에 넣음. 서사판 24종 선택에 안 들어가면 장 데이터에서 빼 둠. → **남은 일 (서사판 설계)**: 2026-10-15 합침 뒤 지구급 '심우주 통신기지'(4단계)도 `SynthesisStage3`이 필요해짐 — 쓸 장이 정해지면 그 장 규칙에 넣음

### `tycoon` 합칠 때
- [x] **`Main.unity` 충돌 가능** → 타이쿤판 씬을 유지하고 SpaceStation/Recipes/Setup → SpaceStation/Tycoon/Setup Unlock Choices · Setup Growth Threat · Setup Needs를 다시 돌림 (모두 다시 돌려도 같은 결과).

---

## M-5. 13-2 보강 유성우 배율 고리 (2026-10-15, `main`)

**main에 넣은 것**: `MeteorShowerSystem.HitsMultiplier` (Func<float>, null = `BalanceConfig.ShowerHitsMultiplier`) — `BeginWarning`에서 운석 1회 개수에 곱하는 배율. 동작 변화 없음. 시험 `StationRulesTests.ShowerHitsMultiplier_Override`.

### `narrative` 합칠 때
- [x] `MeteorShowerSystem.BeginWarning`의 `HitsPerWave` 줄 근처 — 서사판은 M-2의 `var grade = …` 한 줄만 고쳤으므로 겹치지 않을 가능성이 큼. 충돌하면 main 줄 채택.

### `tycoon` 합칠 때
- [x] 충돌 없음 예상 (타이쿤판 `GrowthThreatSystem`이 노출 면으로 이 배율을 정함).

---

## M-6. 13-5 요구 종류 소비 · 행정 (2026-10-15, `main`)

**main에 넣은 것** — 어느 등급에도 넣지 않았으므로 동작 변화 없음 (M-3과 같은 방식)
- `ResidentNeed`: `Commerce`(소비) · `Administration`(행정) 추가 (enum 뒤에 붙임)
- 감점: 소비 15 · 행정 15 (`BalanceConfig._needPenalties`)
- 상업 구역 = 소비 반경 4 · 30명, 행정 관제소 = 행정 반경 5 · 40명 (`NewModulesSetup` 정의 + 에셋). main에서는 여전히 '준비 중'

### `narrative` 합칠 때
- [x] (2026-10-18, 33ad7da) 충돌 없음 (enum 뒤에 붙임 · 에셋 값만). 서사판 장에서 쓰려면 장의 새 요구에 넣고 '준비 중'을 풂.

### `tycoon` 합칠 때
- [x] 충돌 없음 예상 (국가급 배치 · 준비 중 해제는 타이쿤판에서).

---

## M-7. 13-6 1인칭 가볍게 고리 (2026-10-16, `main`)

**main에 넣은 것** — 기본값이 지금 동작 그대로라 변화 없음
- `IncidentEffects.MissScale` (기본 1): 놓친 내부 사고 손실 배율. 0이면 "손실 없음"으로 끝 (`StationInteriorOutcomes.MissIncident`)
- `SupplyCrateSystem.AutoCollectRate` (기본 -1 = 끔): 켜면 다음 보급선이 올 때 줍지 않은 상자를 바깥에서 회수 (자원 × 비율, 특별 상자 그대로) — `StationSimulation.AutoCollectCrates` · `StationEventEffects.ApplySupply`
- 레시피 창 연구 포인트 안내 "내부 보급 특별 상자" → "보급 특별 상자"
- 시험 2개 (`StationSimulationTests.Incident_MissScale_*` · `SupplyShip_AutoCollect_*`)

### `narrative` 합칠 때
- [x] (2026-10-18, 33ad7da) 충돌 없음 (새 속성 · 메서드 추가, `MissIncident` 본문과 `ApplySupply` 두 줄만 바뀜 — 서사판이 그 자리를 고쳤으면 main 줄 채택 후 서사판 변경을 다시 얹음).

### `tycoon` 합칠 때
- [x] 충돌 없음 예상 (타이쿤판 `InteriorBonusSystem`이 두 값을 정함).

---

## M-8. 13-6a 좌상단 [관리] 메뉴 · 건설 패널 정리 (2026-10-16, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (사용자 결정)
- `HudLauncher` (새 파일): 왼쪽 위 [관리] 버튼 하나 → 펼치면 아이콘 + 이름 + 키캡 칸, 열린 시스템만 순서대로, 새로 열리면 '새로' · 고를 것이 있으면 '! 확인' (깜박임)
- 연구 · 주민 · 합성 · 정책 · 외부 접촉 창: 각자 만들던 왼쪽 위 버튼(`BuildLauncher` · `RefreshLauncher` · `_launcherLabel`)을 지우고 `HudLauncher.For(...).Add(...)`로 등록. 단축키는 그대로
- 아이콘: `LauncherIconBuilder` (메뉴 SpaceStation/UI/Build Launcher Icons) → `Art/UI/Launcher/LI_*.png` · `HoloArt.LauncherIcons`
- 건설 패널: `StationProgression.IsRevealed`(지금까지 도달한 최고 등급 기준 · 규칙 · 준비 중) · `BuildCategories.Filter/GetAvailable`에 보이는 것 · 정렬(열리는 등급 → 금속 비용) · `BuildController.RefreshModules/ModulesChanged/Revealed` · `BuildMenu.Relayout`(열린 것만 · 순서 · 숫자키 · 탭 수) · 패드 건설 탭도 같은 순서
- 시험 2개 (`BuildCategoriesTests.Filter_VisibleOnly_SortedByGradeThenMetal` · `ProgressionTests.Revealed_FollowsHighestGrade_StaysAfterDrop`)

### `narrative` 합칠 때
- [x] (2026-10-18, 442610c) 서사판은 다섯 창을 고치지 않아 그대로. 서사판 전용 [코어 기록]은 M-14 방식으로 등록. 원문: 서사판이 위 다섯 창의 `BuildLauncher` 근처를 고쳤으면 main 쪽(등록)으로 맞추고, 서사판 전용 창 버튼이 있으면 같은 방식으로 `HudLauncher`에 등록 (Order 값 사이에 넣음).
- [x] (2026-10-18, 442610c) `StationProgression.IsRevealed`: 서사판은 해금을 장(UnlockSource)이 정하므로, 합칠 때 `IsRevealed`도 같은 해금 출처를 보게 고침 (안 고치면 장에서 연 모듈이 건설 메뉴에 안 보일 수 있음).

### `tycoon` 합칠 때
- [x] `UnlockChoicePanel`의 [시스템] 버튼을 `HudLauncher`에 등록 (Order.Systems, 아이콘 키 "systems", 고를 것이 있으면 Attention).

---

## M-9. 13-6a 튜토리얼 카드 자리 설정 (2026-10-16, `main`)

**main에 넣은 것** — 기본값은 지금 그대로(왼쪽 위)라 동작 변화 없음
- `TutorialView._dockUnderResources` (기본 false) · `_dockGap`: 켜면 카드가 오른쪽 자원 패널 바로 아래에 붙음 (패널 높이를 따라감, 내부에서는 오른쪽 위). 왼쪽 위 [관리] 메뉴(M-8)와 겹치지 않게. 타이쿤판 씬이 켬

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음, 설정 꺼 둔 채. 서사판은 장 표시가 자원 패널 아래에 있으므로 이 설정은 꺼 둔 채로 (카드는 왼쪽 위 · [관리] 메뉴와 겹치는지는 서사판에서 따로 봄).

### `tycoon` 합칠 때
- [x] 씬의 TutorialView에서 켬 (메뉴 SpaceStation/Tycoon/Setup Hud Layout).

---

## M-10. 13-7 측정 도구: 새 일 간격 · 위기 빈도 · 여유 자원 (2026-10-16, `main`)

**main에 넣은 것** — 게임 동작 변화 없음 (측정 도구만)
- `BalanceMilestones` (새 파일): 한 판에서 처음 생긴 일(등급 · 지을 수 있게 된 모듈 · 새 요구 · 열 · 정책 · 외부 접촉 · 합성 시스템 · 처음 겪은 위기 · 첫 합성)의 시각 → 시작 ~ 도시급까지 '새 일 간격'(평균 · 가장 긴 공백과 그 등급), 위기 10분당 횟수, 여유 자원 시간(네 자원 모두 한도 70% 이상). `milestones.csv` · `milestones.txt`
- 봇 루프 연결: `BalanceRun` 두 줄(만들기 · Tick) · `BalanceJob.Start` / `BalanceRunner.Run`에서 Clear · `BalanceReportWriter.Write`에서 파일 쓰기
- 기준점 빌드에도 같은 파일을 넣어 돌릴 수 있게 그때 있던 API만 씀

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음 (봇 루프 두 줄 · 새 파일). 장 진행은 아직 새 일로 세지 않음. 서사판 장 진행도 새 일로 세고 싶으면 `CheckSystems`에 장을 더함.

### `tycoon` 합칠 때
- [x] 같은 변경이 tycoon에 먼저 들어가 있음 (같은 내용이라 그대로 합쳐짐).

---

## M-11. 13-7 봇 플레이어 행동 (2026-10-16, `main`)

**main에 넣은 것** — 측정 도구만 (게임 동작 변화 없음). 봇 측정 결과는 이전과 달라짐
- `BalanceBot.PlayerHabits` (기본 켬, 끄면 이전 봇): 유성우 예보 중 오는 방향 앞면 모듈(비싼 것부터) 앞에 장갑 격벽 (결정마다 1개 · 예보 한 번에 최대 6개 · 금속 40 남김) / 보급 상자를 처음부터 줍기 / 파손은 현장 수리 먼저 (걸어가는 시간을 흉내 내 30초에 1번)
- `ShowerBlocks` · `FieldRepairs` 횟수
- (2026-10-16 추가) 다음 등급 조건 중 인구만 모자라고 수용이 꽉 찼으면 생존 자원 다음으로 거주를 먼저 (`OnlyPopulationShort`)
- (2026-10-17 추가) 한 번이라도 파손을 겪었는데 방어 모듈(실드 · 포탑 · 손상 통제실)이 0개면, 거주 습관 다음으로 첫 방어를 금속 여유(건설비 + 거주 1개분)와 무관하게 먼저 (`_wasHit` · `CountDefense`). 모듈 15개당 1개 한도는 그대로

### `narrative` 합칠 때
- [x] (2026-10-18) 서사판 봇에는 장 진행 판단이 없어 자동 합침 그대로. 원문: 서사판 봇에 장 진행 판단이 있으면 `Decide` 맨 앞(막기 · 상자)과 `RepairDamaged`의 현장 수리 한 줄 위치만 맞춤. `PickNeed`의 거주 습관 · 첫 방어 두 덩이는 생존 자원(음식) 바로 다음에 그대로 둠.

### `tycoon` 합칠 때
- [x] 같은 변경이 tycoon에 먼저 들어가 있음.

---

## M-12. 13-7 먼저 연 모듈 고리 (2026-10-16, `main`)

**main에 넣은 것** — 기본 null이라 동작 변화 없음
- `StationProgression.ExtraUnlock` (Func<ModuleData, bool>): 등급 해금 목록과 별개로 먼저 열린 모듈 → `IsUnlocked` · `IsRevealed`가 참 (준비 중 · 규칙 조건은 그대로). 타이쿤판 '중형 중간 단계'가 씀
- 시험 1개 (`ProgressionTests.ExtraUnlock_OpensBeforeGrade`)

### `narrative` 합칠 때
- [x] (2026-10-18) 서사판 `IsUnlocked`는 장(UnlockSource)을 먼저 보므로, 합칠 때 `IsUnlocked` · `IsRevealed` 끝의 `|| IsExtraUnlocked(data)`를 서사판 판정 뒤에도 붙임 (서사판이 쓰지 않으면 null이라 영향 없음).

### `tycoon` 합칠 때
- [x] 충돌 없음 예상 (타이쿤판 `MidGradeSystem`이 값을 정함).

---

## M-13. 12-5 모델 연출: 레이더 이름 규칙 · 깃발 펄럭임 (2026-10-16, `main`)

**main에 넣은 것** — 공통 아트 (행정 관제소 외형 모델이 씀)
- `StationArtBuilder`: 레이더 회전 부품을 이름이 정확히 "SpinRadar"인 것 하나 → "SpinRadar"로 시작하는 모든 부품 (Blender 이름은 겹칠 수 없어 `SpinRadar_Administration`처럼 뒤를 붙임). 센서 어레이는 그대로
- `ModuleFlutter` (새 런타임 컴포넌트, `.meta` GUID 고정 160aec14…): 사슬 맨 앞 조각 "Flutter_{이름}"에 붙어, 같은 부모 아래 "_1", "_2" 조각까지 부모 공간에서 사슬을 계산해 위쪽 축 사인 흔들림 (비활성 = 서서히 멈춤). 조각을 계층으로 겹치지 않는 까닭 = Blender FBX 내보내기가 자식의 자식 축을 한 번 더 돌림
- (2026-10-17 추가) `StationArtBuilder`: "SpinDish"로 시작하는 부품 = 천천히 도는 접시 안테나 (`ModuleSpinner` 초당 8°, 레이더는 40° 그대로). 통신 중계소 `SpinDish_CommRelay`가 씀

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음, 두 프리팹의 `ModuleFlutter` · `ModuleSpinner` 확인. 행정 관제소 모델(`SM_Administration.fbx` · `PF_Administration`)을 합친 뒤 Unity에서 프리팹의 `ModuleFlutter` · 레이더 `ModuleSpinner`가 붙어 있는지만 확인. 통신 중계소(`PF_CommRelay`)도 접시 `ModuleSpinner`(속도 8) 확인.

### `tycoon` 합칠 때
- [x] (2026-10-17 ~ 19) 충돌 없음 (자동 합침, 타이쿤판 PC에서 만든 변경).

---

## M-14. 판 전용 칸 · 건설 메뉴 정렬 고리 (2026-10-18, `main`)

**main에 넣은 것** — 동작 변화 없음
- `StationProgression.UnlockOrder(data)`: 건설 메뉴 정렬 기준 (지금은 `GetUnlockGrade`와 같음). `BuildController` · `PadBuild`가 이것으로 정렬
- `HudLauncher.Order.Edition` (= Systems 60): 판 전용 창 칸은 [관리] 메뉴 맨 끝 같은 자리 (타이쿤판 시스템 · 서사판 코어 기록, 사용자 결정 2026-10-18)
- `LauncherIconBuilder`: 아이콘 "core" (코어 구슬 + 기록 줄) → `LI_core.png`
- 시험: `ProgressionTests.Unlocks_FollowCurrentGrade`에 `UnlockOrder` 한 줄

### `narrative` 합칠 때
- [x] (2026-10-18, 442610c) 서사판 `StationProgression`에서 `UnlockOrder` · `IsRevealed`가 장(`UnlockSource`)을 보게 고침 (M-8 두 번째 항목과 같이).
- [x] (2026-10-18, 442610c) `CoreLogPanel`의 따로 뜬 버튼을 지우고 `HudLauncher`에 Key "core" · `Order.Edition`으로 등록.

### `tycoon` 합칠 때
- [x] (2026-10-19, e74ab11) 충돌 없음. `UnlockChoicePanel`의 `Order.Systems`는 그대로.
- [x] (2026-10-19, e74ab11) `BalanceMilestones.cs.meta` GUID 충돌(add/add) → main 것으로 맞춤.

---

## M-15. 13-3 주민 종류 · 인구 고리 (2026-10-18, `main`)

**main에 넣은 것** — 기본값이 지금 동작 그대로라 변화 없음 (서사판 이민선 시계 · 종족이 씀)
- `Resident.Kind` (빈 문자열 기본) + `ResidentState.Kind` 세이브. `ResidentRoster.KindPicker`(새 주민 종류) · `QueueKinds(kind, n)`(이민선: 다음 도착 n명, 다 안 쓰이면 버림) · `CountKind`
- `ResidentRoster.KindAbility`(종류가 주는 능력, 특성 통로로 더함) · `AbilityCap`(종류 + 개인 합산 상한, KindAbility가 있을 때만) · `TraitAbility`(개인만, 표시용)
- `NeedsSystem.PenaltyScale` (요구별 감점 배율, null = 1)
- `StationSimulation.GrowthIntervalScale` (자연 증가 간격 배율, 기본 1) — `StationModuleStats.RefreshNeeds`의 증가 간격 줄에 곱함
- `ImmigrationSystem.Suppressed` (포트 이민선 시계 끄기)
- 내부: `InteriorResidents.Spawn`이 `Kind`와 같은 동물 모델 Id가 있으면 그 동물 (없으면 번호로, 지금 그대로)
- UI: `ResidentText.KindTag` (null = 표시 없음) — 있으면 특성 앞에 "토끼 | 기술자·낙천가"
- 시험 2개 (`ResidentTests.Kinds_QueueFirst_ThenPicker_AddAbility_WithCap_AndSurviveSave` · `GrowthIntervalScale_Hook`)

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음 (자동 합침). 서사판 13-3 `ArkShipSystem`이 고리를 모두 씀 · EditMode 408개 통과.

### `tycoon` 합칠 때
- [x] (2026-10-19, e74ab11) 충돌 없음 (자동 합침).

---

## M-16. 13-4 긴 밤 · 튜토리얼 판별 문구 고리 (2026-10-18, `main`)

**main에 넣은 것** — 고리를 쓰지 않으면 동작 그대로
- `DayNightCycle.OverrideNight(from, seconds)` · `ClearOverride` · `HasOverride`: 정해진 구간을 밤으로 덮음 (해질녘 · 새벽 전환 포함). 덮은 밤이 끝날 때 원래 주기가 아직 밤이면 원래 새벽까지 낮으로 덮음. `IsDay` · `SolarMultiplier` · `TimeUntilPhaseChange`가 모두 따름 (조명 · 소리 · 자원 패널도 같이). 저장하지 않음 (덮는 쪽이 복원 때 다시 덮음)
- `TutorialData`: `_headerLabel`(카드 머리말, 비면 "튜토리얼") · `_finishTitle` · `_finishBody`(비면 기본 완료 문구) · `_transient`(진행 중이어도 저장하지 않음) + `SetTexts(...)`
- `StationStateSerializer.Capture`: 저장하지 않는 튜토리얼은 빼고
- `TutorialView`: 처음에 튜토리얼이 없어도 꺼지지 않고, `sim.Tutorial`이 새로 시작되면 카드가 다시 붙음 (`Bind` · `Unbind` · `_watched`). 머리말 · 완료 문구는 데이터에서
- 시험 2개 (`PowerStorageTests.Cycle_OverrideNight_LongNightThenDawn` · `TutorialTests.Transient_NotSaved_HeaderLabelDefaults`)

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음 (자동 합침). 서사판 13-4 '첫 긴 밤' 절정 · 코어 기동 안내 · 내부 안내가 씀 · EditMode 413개 통과.

### `tycoon` 합칠 때
- [x] (2026-10-19, e74ab11) 충돌 없음 (자동 합침).

---

## M-17. 13-4 내부 화면: 방 이름 상단 중앙 · 안에서 시작한 튜토리얼 카드 (2026-10-18, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (사용자 피드백)
- `InteriorMode.BuildOverlay`: 방 이름(`_title`) · 사고/부탁 줄(`_tracker`)을 왼쪽 위 → **상단 중앙** (왼쪽 위 [관리] 메뉴와 겹쳤음). 사건 배너(`EventBanner`, 같은 상단 중앙)가 보이는 동안은 그 아래로 비켜 섬 (`PlaceTop`, 매 프레임). 밝은 벽 위에서도 읽히게 글자 크기에 맞춘 반투명 바탕(`TitleBack`)
- `InteriorMode.DriveTutorial`: 들어갈 때는 튜토리얼이 없어 숨긴 "Tutorial" 카드를, 안에서 튜토리얼이 새로 시작되면 다시 켬 (서사판 내부 안내가 안 보였음)

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음 (자동 합침) · 서사판 내부 안내 카드 · 상단 중앙 방 이름 플레이 확인 · 413개 통과.

### `tycoon` 합칠 때
- [x] (2026-10-19, e74ab11) 충돌 없음 (자동 합침).

---

## M-18. 13-5a 탐사 아이콘 · 판 전용 칸 하나 더 (2026-10-18, `main`)

**main에 넣은 것** — 동작 변화 없음
- `LauncherIconBuilder`: 아이콘 "probe" (레이더 원 + 신호 점 셋) → `LI_probe.png`
- `HudLauncher.Order.EditionExtra` (= Contact + 5): 판마다 더 붙는 창 칸 (서사판 탐사)

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음 · 서사판 탐사 창이 씀 · 417개 통과.

### `tycoon` 합칠 때
- [x] (2026-10-19, e74ab11) 충돌 없음 (자동 합침).

---

## M-19. 13-5b 연구 판 고리 `IResearchGate` (2026-10-18, `main`)

**main에 넣은 것** — 고리를 꽂지 않으면 동작 그대로 (타이쿤판 · 봇)
- `IResearchGate` (새 파일): 연구를 열지(`IsOpen` · `ClosedReason`) · 메뉴 이름(`Title`) · 창 위 상태(`Status`) · 단계 시작 조건(`BlockReason`) · 시작할 때 쓰는 것(`OnStarted`) · 완료한 단계의 실제 효과(`Modifiers` — 빈 목록 = 효과 대기, 다른 값 = 강화) · 상세 한 줄(`Note`)
- `ResearchSystem.Gate`(바꾸면 효과 다시 계산) · `IsOpen` · `RefreshEffects()`. `CanStart`: 인구 조건 다음에 고리가 막으면 `ResearchStartResult.Gated`(끝에 추가). `Begin`이 `OnStarted`를 부름. 효과 계산은 모두 `RefreshEffects`로
- `ResearchEffects.Recalculate(..., modifiersOf = null)`: 완료 단계마다 고리가 준 효과를 씀
- `ResearchView`: `Gated` 사유 = 고리 문구, 창 위 줄에 `Status` · 닫혔으면 `ClosedReason`, 상세에 현재 · 다음 단계 `Note`
- `ResearchPanel`: [관리] 이름 · 창 제목 · 왼쪽 위 진행 줄 = `Title`(없으면 "연구"), 닫혔으면 메뉴에서 숨기고 단축키로도 열지 않음
- 시험 2개 (`ResearchTests.Gate_BlocksStart_ConsumesOnStart_Closes` · `Gate_Modifiers_PendingThenBoosted`)

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음 (자동 합침) · 서사판 13-5b 기록 복원(`RecordArchiveSystem`)이 고리를 꽂음 · EditMode 424개 통과.

### `tycoon` 합칠 때
- [x] (2026-10-19, e74ab11) 충돌 없음 (자동 합침).

---

## M-20. 13-5c 유성우 판 규칙 고리 (2026-10-18, `main`)

**main에 넣은 것** — 부르지 않으면 동작 그대로 (방향 고르기 난수 순서도 같음)
- `MeteorShowerSystem.ScheduleNext(seconds, waves)`: 다음 평소 유성우를 그 시간 뒤로 맞추고 그 한 번만 파 수를 바꿈 (파당 운석 수는 보통 파 수 기준 그대로). 서사판 2장 첫 유성우 = 3분 뒤 1파
- `CancelWarning()`: 예보 중인 평소 유성우를 거둠 (서사판 장 절정이 대신 옴), 다음은 보통 간격 뒤
- `BeginRaid(..., label = "포격", avoid = 0)`: 포격 틀로 판이 부르는 특별 유성우 — 화면 이름(`Label`) · 고르지 않을 방향. 끝 알림 = "{이름}이/가 끝났습니다" (포격은 그대로 "포격이 끝났습니다")
- `Waves`: 앞당긴 한 번의 파 수를 따름. 예보 알림의 파 수도 `Waves`
- 세이브에 이름 · 이번 / 다음 파 수 추가 (예전 세이브는 빈 값 = 포격 · 보통)
- 시험 2개 (`MeteorShowerTests.ScheduleNext_FiresEarly_OnceWithCustomWaves` · `Raid_Label_AvoidsDirection_CancelWarning`)

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음 (자동 합침) · 서사판 13-5c 2장 유성우 · 절정 '큰 유성우'가 씀 · EditMode 430개 통과.

### `tycoon` 합칠 때
- [x] (2026-10-19, e74ab11) 충돌 없음 (자동 합침).

---

## M-21. 13-5c 연구 판 고리: 연계 연구 칸 숨기기 (2026-10-18, `main`)

**main에 넣은 것** — 고리를 꽂지 않으면 동작 그대로 (타이쿤판 · 봇)
- `IResearchGate.ShowLinked` (M-19 고리에 한 항목 추가): 연구 창에 연계 연구(12-4) 칸을 보일지. `ResearchSystem.ShowLinked` = 고리가 없으면 늘 true
- `ResearchView`: 숨기면 연계 연구 머리줄 · 줄을 끄고 `Height`가 그만큼 줄어듦 (연계 칸이 없는 패드 탭은 그대로)
- `ResearchPanel`: 창이 열려 있을 때 높이가 바뀌면 창 크기를 다시 맞춤(`FitHeight`)
- `HoloUi.RefitDecor(rt)`: 창 크기를 바꾼 뒤 장식 무늬(격자 · 주사선 · 스캔 띠) 간격을 새 크기에 맞춤
- 시험: `ResearchTests.Gate_BlocksStart_ConsumesOnStart_Closes`에 `ShowLinked` 확인 추가

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음 (자동 합침) · 서사판 `RecordArchiveSystem.ShowLinked` = 합성 규칙(4장)부터 보임 · EditMode 431개 통과 · 플레이 모드 2장 연구 창에서 칸 숨김 · 창 줄어듦 확인.

### `tycoon` 합칠 때
- [x] (2026-10-19, e74ab11) 충돌 없음 (자동 합침, 타이쿤판은 `IResearchGate`를 구현하지 않음).

---

## M-22. 13-6a 정책 판 고리 `IPolicyGate` · 정책 성격 (2026-10-18, `main`)

**main에 넣은 것** — 고리를 꽂지 않으면 동작 그대로 (타이쿤판 · 봇)
- `IPolicyGate` (새 파일): 슬롯 수(`SlotCount(byDefault)`) · 고를 수 있는 정책(`Offers`) · 적용 대기 · 교체 대기(`ApplyDelay` · `SwapCooldown`, 설정 값을 받아 판이 바꿈) · 시행 중 효과의 실제 값(`Value` — 예: 주민 반응) · 정책 줄 덧붙임(`Note`) · 창 위 슬롯 안내(`Summary`) · 잠긴 슬롯 문구(`LockedSlot`)
- `PolicySystem.Gate`(바꾸면 효과 다시 계산) · `Offers` · `ApplyDelay` · `SwapCooldown` · `ValueOf` · `Refresh()`(판이 효과 조건이 바뀌었을 때 부름). `AssignResult.NotOffered`(끝에 추가). 효과 합산은 정책마다 `ValueOf`로
- `PolicyData.Stance`(`PolicyStance` Neutral · Control · Autonomy, 기본 Neutral) + `SetStance`. 메뉴 Grade Rules/Setup Policies가 8종에 넣음(통제형 = 배급제 · 야간 근무 · 정비 의무 · 감시 강화 · 비상 대비 / 자율형 = 이민 개방 · 축제 문화 / 연구 우선 = 중립). 정책 에셋 8개에 `_stance` 추가. 공통 틀은 성격을 쓰지 않음
- `PolicyPanel`: 고를 수 있는 정책만 차례로 놓고 줄 수만큼 창 높이를 맞춤(8종이면 지금과 같음) · 효과 = 실제 값 · 이름 옆에 `Note` · 위 안내와 잠긴 슬롯 문구는 고리 값(없으면 지금 문구) · 시간은 `PolicySystem` 값
- 시험 1개 (`PolicyTests.Gate_SlotsOffersTimingAndValues`)

### `narrative` 합칠 때
- [x] (2026-10-18) 충돌 없음 (자동 합침) · 서사판 3장 정책(`ChapterPolicySystem`)이 고리를 꽂음 — 슬롯 1 → 대형 때 2 · 4종 · 30초 · 3분 · 종족 반응 · EditMode 435개 통과 · 플레이 모드 정책 창 4종 · 두 줄 높이 확인.

### `tycoon` 합칠 때
- [x] (2026-10-19, e74ab11) 정책 에셋 `_stance`는 자동 합침. `PolicyPanel` 위 안내 · 잠긴 슬롯 문구가 타이쿤판 해금 선택 문구(13-1)와 충돌 → 고리 문구(`Summary` · `LockedSlot`)가 있으면 그것, 없으면 타이쿤판 문구 · 시간은 `PolicySystem.ApplyDelay` · `SwapCooldown`.

---

## M-23. 13-7 봇: 핵융합로 저축 중에도 거주 (2026-10-17, `main`)

**main에 넣은 것** — 측정 도구만 (게임 동작 변화 없음). 봇 측정 결과는 이전과 달라짐
- `BalanceBot.PickNeed` 맨 앞(낮 전력 여유 다음)에 거주 습관 한 덩이 더: 다음 등급 조건 중 인구만 모자라고 수용이 꽉 찼을 때 생존 자원이 안정적(`LifeSupportStable`)이고 금속 수입이 있으면 거주. 생존 자원이 줄 때는 원래 자리(생존 자원 다음, M-11)에서 판단
- 까닭: 타이쿤판 측정에서 밤 전력 부족 → 핵융합로 저축 규칙이 거주 습관보다 앞이라, 저축하는 15 ~ 20분 동안 거주가 꽉 찬 채 인구가 멈췄음 (tycoon BALANCE 47번 시드 8 · 9)
- 2026-10-19 보완: 밤을 배터리로 못 버티면(`NightUncovered` — 배터리 규칙과 같은 조건을 함수로 뺌) 이 덩이를 건너뜀. 처음 넣은 대로는 배터리 규칙까지 건너뛰어 측정 12판 중 3판이 밤 정전 → 산소 고갈로 게임 오버

### `narrative` 합칠 때
- [x] (2026-10-19, c9d37b1) `BalanceBot` 자동 합침 · EditMode 444개 통과. 서사판 봇 측정은 아직 다시 돌리지 않음 (13-8 준비 ①에서).

### `tycoon` 합칠 때
- [x] 같은 변경이 tycoon에 먼저 들어가 있음.

---

## M-24. 13-7 봇 측정 결정성 · 시드에 묶인 봇 성향 (2026-10-19, `main`)

**main에 넣은 것** — 게임 동작 변화 없음 (봇 측정만). 봇 측정 결과는 이전과 달라짐
- 결정성: `StationSimulationSettings.CrateSeed` (int?, null = 매 판 다른 시스템 난수 = 게임 그대로). 보급 상자 내용 · 내부 결과 난수(`_crateRandom`)가 시드를 받지 않아, 봇이 상자를 처음부터 줍게 된 뒤(M-11) 같은 시드도 약 10분부터 결과가 갈라졌음. `BalanceRun`이 `BalanceBotPersona.CrateSeedFor(seed)`를 넣음
- 봇 성향 (사용자 결정 2026-10-19): `BalanceBotPersona` (BalanceBot.cs 안) — 시드에서 성장 ↔ 안전 · 저축 · 연구 순서를 정함 (세기 ±40%). `BalanceBot.Persona` (기본 켬, 끄면 `Neutral` = 이전 봇 값 그대로). 바뀌는 값: 방어 빈도(모듈 15개마다 → 9 ~ 21) · 방어 · 장갑 · 연료전지 전 금속 여유(거주 1개분 × 0.6 ~ 1.4) · 거주 미리 짓기(1 → 성장형 최대 4) · 핵융합로 시작 밤 부족량(15 → 9 ~ 21) · 핵융합로 여유(60 → 36 ~ 84) · 회전 링 여유(100 → 60 ~ 140) · 연구 순서(이웃끼리 2번 자리 바꿈)
- `BalanceBot` 생성자에 `persona` (생략 = 중립), `BalanceRunResult.Persona` · `PersonaGrowth` · `PersonaSaving`, summary.txt "봇 성향 시드 n: …" 줄 · summary.csv `persona_growth` · `persona_saving` 열

### `narrative` 합칠 때
- [x] (2026-10-19, c9d37b1) `BalanceRun` · `BalanceRunner` 자동 합침. `StationSimulationSettings`만 충돌 — 서사판 `Chapters` 다음에 `CrateSeed`를 둘 다 둠 · EditMode 444개 통과. 서사판 봇 측정은 아직 다시 돌리지 않음 (13-8 준비 ①에서).

### `tycoon` 합칠 때
- [x] (2026-10-19, e74ab11) `BalanceRun` · `BalanceRunner` 자동 합침 (`CrateSeed` · 해금 선택 블록 둘 다 살아 있음) · M-14 ~ M-24 합친 뒤 EditMode 424개 통과.

---

## M-25. 내부 보급 상자 자리 · 걷는 주민이 상자를 뚫지 않게 (2026-10-19, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (사용자 피드백 "주민이 돌아다니다 코어 보급품과 겹치면 보급품이 사라졌다 나타남")
- `InteriorSpots.Floor(..., ignoreResidents = false)`: true면 빈 자리 판단에서 주민 몸(`ResidentFigure`)을 뺌 (기본값이면 그대로 — 부탁 물건 등)
- `InteriorSupply.Spawn`: 보급 상자 자리 = 다른 상자 · **그 방 주민 자리(템플릿 서기 · 앉기 · 일터)에서 0.9m 이상** + 주민 몸은 보지 않음 → 내부를 다시 만들 때(들어갈 때 · 패드로 지을 때) 주민이 선 곳에 따라 상자가 다른 자리로 튀던 것이 없어짐 (같은 상자 = 늘 같은 자리). 상자 자리가 바뀌므로 예전과 놓이는 곳이 다를 수 있음 (저장 안 함)
- `ResidentWander`: 걷는 중 0.25초마다 앞 0.8m에 새 상호작용 물건(보급 상자 · 부탁 물건 — `InteriorInteractable`, 주민 제외)이 있으면 그 자리에 섬 (`PropAhead`, `LastDecision` "가는 길에 물건이 놓여 멈춤"). 길은 출발 때 한 번만 봐서 걷는 사이 놓인 상자를 뚫고 지나갈 수 있었음

### `narrative` 합칠 때
- [x] (2026-10-19, c9d37b1) 충돌 없음 (같은 내용) · EditMode 444개 통과 · 플레이 모드: 코어 상자 6개가 나갔다 다시 들어가도 같은 자리 · 주민 자리에서 1.75m 이상, 걷는 토끼 0.75m 앞에 물건을 놓으면 바로 멈춤(겹침 0).

### `tycoon` 합칠 때
- [ ] 충돌 없음 예상. 타이쿤판이 `InteriorSupply` 자리 고르기나 `ResidentWander.UpdateWalk`를 고쳤으면 그 부분만 맞춤.

---

## M-26. 12-5 새 기본 모듈 내부 템플릿 9종 · 방 안 실행 중 표시 · 모듈 확인 세이브 (2026-10-19, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (새 내부 9종이 일반 내부 대신 쓰임)
- 데이터: `ModuleData._closedFaces` + `IsClosedFace(셀, 방향)` — 문 자리를 만들지 않는 면 (단백질 배양실 +z 생산 라인 벽). `ConnectorDepthBaker`가 닫힌 면 깊이를 −1로 굽는다
- `InteriorTemplate.ShowOwnExterior` (+ `EditorSetShowOwnExterior`): 창 너머로 자기 바깥 모델을 숨기지 않음 (구조 프레임 트러스 · 센서 접시). `InteriorExteriorView.Create(..., showOwnExterior)`가 받음
- 재질 `M_InteriorCulture.mat` (배양액 발광, `InteriorSetup.CulturePath`)
- 방 안 실행 중 표시 틀 `InteriorRoomDisplay` (정적 `Font` · `Poll(정거장, 모듈, 활성)` 0.25초마다 · TMP 글자 칸): `InteriorWayfinding`(허브 표지판 · 키오스크 = 실제 연결 · 이어 주는 인접 효과) · `InteriorRadar`(센서 레이더 = 실제 유성우 예보 · 경광등 깜빡임) · `InteriorConveyor`(단백질 바 컨베이어 · 상자 뚜껑) · `InteriorServerLights`(데이터 센터 표시등 · 상황판 = 연구 처리 상태, 색이 아니라 깜빡임 · 밝기). `InteriorAtmosphere`가 방마다 `Displays`를 모아 부름, `InteriorMode.Awake`가 글꼴을 넣음, `InteriorOrbit.Angle` 공개
- 편집 도구: `SpaceStation/Interior/Build New Basic Templates` (Build All도 부름), `InteriorPlantSpots`(허브 화분 2 · 상업 구역 나무), `ResidentSpotBaker` 일터 특성 · 여가 방(상업 구역)
- 검수 반영 (같은 날): 허브 키오스크 · 센서 레이더 화면 빛을 화면 반사점이 안 생기는 자리로, 키오스크 인접 효과 글자 크기 = 목록 줄, 허브 표지판 글자 칸 (0.36, 폭 1.0)
- 검수 2차 (같은 날, 16항목):
  - 발광 없는 소품 색 재질 9종 `M_Interior{Paper, PropBlue, PropGreen, PropOrange, PropPurple, PropYellow, Fish, Ice, Aqua}` (`InteriorSetup.Plain`). 소품 색을 발광 재질(Screen · Light · Accent)로 칠해 "텍스처가 안 들어간 것처럼" 보이던 문제
  - Blender 재질 `Paint` → `M_Paint_{모듈}.mat` (`InteriorTemplateBuilder.PaintFor`: 강조색 바탕색 · 발광 없음). 탱크 · 배관 · 의자처럼 강조색으로 칠할 큰 면
  - 화면 재질(Screen · ScreenDark · ScreenGrid) 광택 0.85 → 0.55 (`InteriorSetup.ScreenSmoothness`): 천장 조명이 화면에 작고 강한 흰 반사점으로 비침
  - 물 추출기 드럼 · 단백질 배양 점광원 제거 (붉은 반사광), 허브 키오스크 빛은 화면 면 뒤
  - `InteriorSlidingDoor` (검역소 격리실 미닫이 문, `_Door` 조각에 MeshCollider) · `InteriorFalling` (물 추출기 낙하관 속 얼음 조각)
  - 상업 구역 생선 · 포도 디테일 (같은 날, 사용자 요청): 에셋만 바뀜 (SM_Interior_Commerce · PF_Interior_* 재빌드). 생선 · 포도는 INT_Commerce_Soft(충돌체 없음)로 옮김. 상업 구역 9.3만 → 12만 삼각형 — 상업 구역 13개 최악 배치 측정(RTX 3060 Ti, 1080p)에서 폴리곤 2배까지도 렌더 시간 차이가 오차 범위
  - 2026-10-20: 생선 가게 얼음판의 통생선 → 눈 없는 손질된 상품 (연어 · 흰살생선 토막 트레이 · 조개 · 생선 모양 어묵, 사용자 결정). 에셋만 바뀜. `Interior_NewBasic.blend`에 공용 헬퍼 텍스트 `int_common` · `overlap_check` 복구 (fake user)
- `TutorialView.DockUnderResources`: 내부에서도 자원 패널이 보이면(내부 일시정지 꺼짐 = 기본) 패널 아래에 붙음 — 내부에서 카드가 패널을 덮던 문제. (타이쿤판 Product Name 분리로 설정값이 기본값으로 돌아간 뒤 드러남)
- `SpaceStation/Module Check (전체 모듈 1개씩 → 수동 저장 3)` (`ModuleCheckSave`): 모든 모듈(진화 포함)을 한 개씩 코어에 이어 붙인 정거장 + 모자란 전력 · 산소 · 물 · 식량을 내는 보조 생산 모듈 → 수동 저장 3. 새 모듈 에셋은 자동 포함
- 모델 · 프리팹 · 템플릿 에셋(SM_Interior_* · PF_Interior_* · IT_* · Interior_NewBasic.blend)은 tycoon에서 만들어 binary patch로 옮김 (아래 체크)

### `narrative` 합칠 때
- [x] (2026-10-20, 6a75189) 코드 · 에셋은 자동 합침. `MODELING.md`만 충돌 — 서사판 7-8 ~ 7-10(난파선 · 이민선 · 지구)을 7-9 ~ 7-11로 밀고 main 7-8을 둠. **씬은 따로 맞춰야 했음**: 새 9종 템플릿이 씬 `InteriorMode._templates`에 없어 새 내부가 쓰이지 않음 (main 씬에도 없음) → 목록만 넣음 (`Interior/Setup`은 아래 주의 때문에 안 돌림). EditMode 444개 통과 · 플레이 모드 연결 허브 내부(표지판 "연결 없음" · 환승 안내 키오스크 = 실제 연결) · 콘솔 오류 0.

### `tycoon` 합칠 때
- [x] (2026-10-19, fda99db) 자동 합침 · 템플릿 재빌드 · 플레이 검수 (9종 뚫림 검사 0px · 키트 ↔ 템플릿 같은 평면 = 안 보이는 면뿐).
- [x] ⚠ (2026-10-20 narrative에서 발견) `Build New Basic Templates`가 부르는 `Interior/Setup`이 선택 패널 [들어가기] 줄을 다시 만들며 같은 줄의 **[옮기기 (M)] 버튼을 지움** — `origin/tycoon` 씬에 `Move` 버튼이 없음. 메뉴 `SpaceStation/Move/Setup Selection Button`을 한 번 돌리면 되살아남 (M-27 이후로는 `Interior/Setup`이 저절로 부름). → (2026-10-20, 15f8cfb) tycoon 씬에서 `_moveButton` 비어 있음 확인 → 메뉴로 되살림 · 씬 저장

---

## M-27. `Interior/Setup`이 [옮기기] 버튼을 지우지 않게 (2026-10-20, `main`)

**main에 넣은 것** — 편집 도구만 (게임 동작 변화 없음)
- `InteriorSetup.Setup` 끝에서 `MoveSetup.Setup()`을 부름: [들어가기] 줄을 다시 만들며 지운 12-3b [옮기기 (M)] 버튼을 다시 붙이고 `SelectionActionsPanel._moveButton` · `_moveLabel`에 연결 (이미 연결돼 있으면 아무것도 안 함)

### `narrative` 합칠 때
- [x] (2026-10-20, 1422264) 충돌 없음 · `Interior/Setup`을 돌려도 [옮기기 (M)]가 Row3 맨 앞에 다시 붙고 템플릿 31개 그대로 확인 (확인용으로 다시 만들어진 씬 · 재질은 되돌림).

### `tycoon` 합칠 때
- [x] (2026-10-20, c4f21da) 자동 합침 · 컴파일 오류 0 · [옮기기] 버튼 되살림 (15f8cfb, M-26 주의 항목).

---

## M-28. 동물 주민 Mesh LOD (2026-10-20, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (먼 주민일수록 덜 자세한 메시로 그림, 가까이서는 구별 안 됨)
- 모델 8종(`Art/Models/Resident/Animal/SM_Animal_*.fbx`) 가져오기 설정: `generateMeshLods` 1 · `maximumMeshLod` 4 (LOD0~4, 약 1.2만 → 0.8천 삼각형). `.meta`만 바뀜
- `ResidentFigure.MeshLodBias` = 1 → 만들 때 `SkinnedMeshRenderer.meshLodSelectionBias` (가장 가까운 주민도 LOD1)
- 측정: 화면 삼각형 코어(주민 47) 125.5만 → 104만, 상업 구역(주민 42) 110만 → 95만 (MODELING 맨 위)

### `narrative` 합칠 때
- [x] (2026-10-20, 1ce16f7) 자동 합침 · 모델 8종 가져오기 설정 그대로 (곰 · 토끼 · 펭귄 LOD 5단계 확인) · EditMode 446개 통과 · 플레이 확인 메뉴 4번(대형 정거장) 콘솔 오류 0.

### `tycoon` 합칠 때
- [x] (2026-10-20, b058c94) 자동 합침 · 컴파일 오류 0 · 플레이 확인 (편향 1 적용, 1.4m 펭귄 얼굴 정상).

---

## M-29. 직함 승진 · 동물용 발판 · 패드 비용 아이콘 (2026-10-20, `main`)

**main에 넣은 것** — 화면 · 주민 표시가 바뀜 (사용자 결정 2026-10-20, 오래 미뤄 둔 것 정리)
- **직함 승진** (등급 상한 + 오래 산 주민부터, 표시만 · 효과 없음, BALANCE 26번): `ResidentConfig._ranks`(`TitleRank` 앞말 · 열리는 등급 · 근속) — 선임 = 소형 · 10분, 수석 = 대형 · 30분. `RankOf(근속, 가장 높은 등급)` · `TitleOf(특성, 단계)`. `Resident.JoinedAt`(저장, 이전 세이브 = 0) · `Rank`, `ResidentRoster.Now` · `HighestGrade`(시뮬레이션이 연결) · 매 틱 단계 셈 · `Promoted` 이벤트(불러온 직후 첫 셈은 조용히). `ResidentText.FullName` · 내부 이름표가 단계 붙은 직함, `StatusBar` 승진 알림 "승진 · 두부 → 선임 기관사" / "주민 n명 승진 · …". `ResidentSetup.CreateData`가 단계를 넣음 (에셋에도 들어감)
- **동물용 발판** (작업대에 손이 안 닿던 동물이 올라서서 일함): Blender `BlenderWork/InteriorProps/stool_builder.py` → `Art/Models/Interior/Stool/SM_AnimalStool{15,30,45}.fbx`(노란 상판 · 검은 고무 홈 · 금속관 다리 · 고무 발, 0.45는 뒤 디딤판, 검사 열린 · 비다양체 · 뒤집힘 0). `AnimalModelSet._stools`(모델 · 발 높이 = 상판 + 0.008) · `_workHandHeight` 0.37 · `StoolFor(작업대 높이, 크기)`, `AnimalResidentSetup.WireStools`(Wire Animal Residents도 부름, 씬 안 건드림). `InteriorResidents`: 작업 자세 주민 앞 0.2~0.8m의 작업대 높이를 광선으로 재서 발판을 발밑에 두고 그만큼 올려 세움 (상자 충돌체, 내부를 다시 만들면 지움)
- **패드 비용 아이콘**: `HudText.BigIcons(글, %)` = 글 속 `<sprite>`만 키움. 휴대 패드의 건설 칸 비용 · 건설 상세 · 알림 · 모듈 정보 · 수리 · 정비 · 재건축 · 철거 환급에 150% (작은 글자에서 점처럼 보였음 — 11-12 남은 것)
- (확인만) 파손 · 비활성 모듈 창문 · 띠 불빛: 5-4 `ModuleView`가 이미 비활성 = 끔 · 파손 = 불규칙 깜빡임, 모듈 48종 모두 발광 재질 슬롯이 있어 그대로 먹힘 — 코드 변경 없음
- 시험 2개 (`ResidentTests.TitleRanks_GradeOpens_LongestLivedFirst_AnnouncedAndSaved` · `HudTextTests.BigIcons_WrapsEverySpriteOnly`)

### `narrative` 합칠 때
- [x] (2026-10-20, 1ce16f7) 서사판 작업 트리에 먼저 넣어 둔 같은 변경(main과 내용 같음 확인)을 비우고 main을 합침 — 충돌 없음 · EditMode 446개 통과. 승진 알림 · 발판 · 패드 아이콘은 합치기 전 서사판에서 플레이 확인함.

### `tycoon` 합칠 때
- [x] (2026-10-20, 637237a) 자동 합침 · 충돌 없음 · 컴파일 오류 0 · 플레이(수동 저장 3 불러오기 · 내부) 콘솔 오류 0.

---

## M-30. 12-5 행정 관제소 내부 템플릿 · 모듈 상태 지도(층 버튼) · 실제 주민 번호 대기 (2026-10-20, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (행정 관제소가 일반 내부 대신 새 템플릿을 씀)
- 템플릿 `BuildAdministration` (2칸, `Build New Basic Templates`에 포함, 환경음 Life): 서쪽 민원 홀(창구 3 · 대기 의자 · 발권기 · 천장 돔) + 칸막이 + 동쪽 관제실(모듈 상태 지도 벽 · 콘솔 4 · 레이더 빛줄 `INT_Admin_Sweep` 회전). 문 자리 10, **해치 = 0번 칸 (−2.0, −2.0) · 1번 칸 (2.25, −2.25)** (0번 칸은 구석 벽기둥과 떨어지게)
- `InteriorStationMap : InteriorRoomDisplay` (사용자 결정 2026-10-20 "실제로 움직이게"): 이 모듈과 같은 층의 실제 모듈 칸을 위에서 본 지도 (지도 위 = 관제실에서 지도 벽을 보는 쪽, 모듈 회전을 따름). 여기 = 속 빈 흰 테두리 · 숨 쉬듯 / 정상 = 밝음 / 꺼짐 = 어두움 / 고장 = 빠른 깜빡임 (색약: 모양 · 밝기 · 움직임). 제목 · 요약 "모듈 n · 꺼짐 n · 고장 n · 다른 층 n" · 범례. `StationGrid.Version` + 모듈 상태가 바뀔 때만 메시 4개(상태별)를 다시 만듦, 깜빡임은 속성 블록. 모듈이 꺼지면 "전원 꺼짐"
- `InteriorQueueBoard : InteriorRoomDisplay` — **실제 주민이 움직여야 번호가 바뀜** (사용자 결정 2026-10-20, 같은 날 바꿈 · 처음엔 시간만으로 올라갔음):
  - 창구 직원 = 창구 의자에 앉은 주민. 직원이 없는 창구(밤 · 배정 없음) = "창구 닫힘"(어둡게) · 번호를 부르지 않음, 모든 창구가 닫히면 발권기 "발권 중지"
  - 민원인 = 대기 의자의 쉬는 주민. 번호표가 없으면 발권기로 걸어가 뽑음(발권기 번호가 그때만 올라감), 직원이 있는 빈 창구가 가장 작은 번호를 부르면 창구 앞으로 걸어가 6~10초 머문 뒤 돌아옴
  - 통로는 한 번에 한 명 (돌려보내기 → 호출 → 번호표 순). 오래 막힌 심부름(40초)은 발권기 · 창구를 놓아줌
- 주민 배치 (`ResidentPlacement`): `PlacementRoom.OpenWork` — 일터 특성이 맞는 방이 없거나 꽉 찬 주민이 특성과 상관없이 일하는 방 (사용자 결정: 행정 관제소 직원 = 일터 없는 주민). 순서 = 특성 일터 → OpenWork → 여가 → 집. 시험 `Day_OpenWork_TakesResidentsWithoutWorkplace`
- `InteriorTemplate._openWork` · `_visitStatus`(쉬러 온 사람 상태 글, 행정 관제소 = "민원 보는 중") + `EditorSetVisit`, `InteriorResidents`가 넘김. IT_* 에셋에 두 칸이 생김 (값은 기본값)
- `ResidentSpotBaker`: 행정 관제소는 고정 자리 15 (창구 직원 3 → 관제 콘솔 4 = 앉아서 일함, 대기 의자 8) · 여가 방에 행정 관제소. **휴게실(IT_Recreation)은 다시 구우면 자리가 바뀜** (예전에 템플릿이 바뀐 뒤 굽지 않았던 듯) — 이번엔 되돌려 원래 자리 유지
- `ResidentWander`: 심부름 `StartErrand(길, 방향, 머묾, 도착 · 떠남 · 돌아옴)` · `EndStay` · `ErrandMoving/Staying` · `Hold`(스스로 나들이 안 함). **버그 고침**: 돌기(Turn) 중 플레이어를 보고 손을 흔들면 걷기 동작이 남아 반응이 끝나지 않고 영영 서 있었음 → 기다리는 동안 `Walk(0)`
- 지도 층 버튼: `InteriorStationMap.ConfigureFloors` — 지도 아래 위층 · 아래층 버튼(F 한 번, `InteriorInteractable.Tap` = 새 한 번 누르기 — `InteriorMode`가 처리), 모듈이 있는 층만 · 다른 층에서는 이 모듈 자리 점선 · 가운데 층 이름 화면 · 맨 위/아래층이면 안내
- 모델 · 프리팹 · 템플릿 에셋(SM_Interior_Admin · PF_Interior_* · IT_* · M_Paint_Administration · Interior_NewBasic.blend `admin_builder`)은 tycoon에서 만들어 binary patch로 옮김

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65 · 00eb2ce) 자동 합침 · 씬 목록에 `IT_Admin`을 넣음 (목록만, `Interior/Setup`은 안 돌림 — 아래 4종과 함께 31 → 36). 행정 관제소는 서사판 1~3장에서 열리지 않아 플레이 확인은 그 장을 만들 때. EditMode 455개 통과.

### `tycoon` 합칠 때
- [x] (2026-10-20, 09ba7c7 ~) 자동 합침 · 템플릿 재빌드 · 플레이 검수 (수동 저장 3: 모듈 64 지도 · 이웃 회전 링을 고장 내 깜빡임 · 요약 "고장 1" · 창구 041/042 → 053/054 · 발권기 다음 번호 045 → 057) · 뚫림 검사 390장 0px (대조 97% 자홍) · 키트 ↔ 템플릿 같은 평면 6곳 = 모두 바닥 밑 아래 보는 면.
- [x] (2026-10-20, d65da8e) 층 버튼 · 실제 주민 번호 대기: Bake Resident Spots · 템플릿 재빌드 · EditMode 427개 통과 · 플레이 (낮, 주민 150: 직원 7 · 민원인 8, 걷는 민원인 늘 1명 이하, 발권기 051 → 052는 민원인이 뽑을 때만, 창구 2 직원을 숨기면 "창구 닫힘", 위층에 임시 모듈을 놓고 1층 ↔ 2층 버튼 · 점선 확인) · 뚫림 검사 다시 390장 0px.

---

## M-31. 내부 소품 자리 = 플레이어가 닿는 곳만 · 상단 알림 클릭 → 패드가 그 모듈을 고름 (2026-10-20, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (사용자 요청 2026-10-20 "창구 뒤에는 돌발 상황 안 생기게 · 플레이어 이동이 어려운 곳에는 안 생기도록" · "패드를 꺼낸 상태에서 상단 알림을 클릭하면 그 모듈이 골라지게")
- `InteriorSpots` (돌발 상황 · 현장 수리 · 보급 상자 · 부탁 물건 자리를 고르는 곳): **방마다 플레이어가 걸어갈 수 있는 바닥 격자** (0.25m 칸, 플레이어 반지름 0.3 · 키 1.75 · 눈 1.6, 해치 자리 + 칸 가운데에서 넓이 우선 탐색, 움직이는 것 = 플레이어 · 주민 · 상호작용 물체는 장애물에서 뺌, 방 부모가 바뀌면 다시 셈). 벽 자리 = 벽 앞 0.55/0.8/1.05m에 설 수 있고 눈에서 그 자리가 보여야 함, 바닥 자리 = 둘레 어딘가에 설 수 있어야 함. 쓰는 거리 2.4m. `LastUnreachable`(뺀 개수, 확인용)
  - 화면(재질 이름에 `Screen`) 위는 벽 자리에서 뺌 — 행정 관제소 지도 벽 화면이 환풍구 자리로 잡혔음
  - `InteriorSpots.IFloorKeepClear` + `KeepClear(방 부모, 구역)`: 바닥 소품을 놓지 않을 통로. `InteriorQueueBoard`가 민원인 길(선분 8개 · 반폭 0.35, `ConfigureLanes`)을 등록 — `InteriorTemplateBuilder.BuildAdministration`이 넣음 (PF_Interior_Admin 재빌드)
  - 확인: 48종 방 모두 뺀 자리 0~2개 · 격자 만드는 데 최대 19ms (회전 링). 행정 관제소 360번 뽑기 — 창구 뒤 0 · 지도 화면 0 · 못 닿아 뺀 것 106, 바닥 소품이 통로에 놓인 것 0/40
- `InteriorMode.Builder` (읽기 전용, 확인용)
- 상단 알림 클릭 (밖에서 파손 모듈 창을 누르면 그 모듈로 가는 것처럼): 패드를 확대해 마우스가 풀린 동안 상단 줄(탑승 안내 · 사고 · 부탁)의 대상 모듈이 지금 방이 아니면 안내가 "(클릭하면 패드에서 고름)"로 바뀌고, 글자 위에 올리면 밑줄 · 소리, 왼쪽 클릭 = `InteriorPad.FocusModule(모듈)` → 관리 탭 · 그 모듈 층으로(층 따라가기 끔) · 모듈 선택 → **[이 방으로 이동]만 누르면 감**
- `InteriorInteractable.Tap` (M-30 층 버튼에 쓴 한 번 누르기, 여기 다시 적음)
- PF_Interior_* 10개는 tycoon에서 재빌드해 binary patch로 옮김 (fileID만 새로 · 행정 관제소 = 통로 추가)

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65) 자동 합침 (서사판은 세 파일을 고치지 않았음). 3장 여객 도킹 포트 안에서 소품 자리 계산 · 콘솔 오류 0. 패드 상단 줄 클릭은 따로 확인하지 않음.

### `tycoon` 합칠 때
- [x] (2026-10-20, 7a23197) 템플릿 재빌드 · EditMode 427개 통과 · 플레이 (수동 저장 3: 회전 링에 "차단기 내려감"을 일으켜 상단 줄 "(클릭하면 패드에서 고름)" · 밑줄 · 클릭 → 패드가 회전 링 선택 · [이 방으로 이동] 누를 수 있음). 모양은 안 바뀜 (통로는 자리 고르기만).

---

## M-32. 내부 벽 소품 자리 늘림 (2026-10-20, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (사용자 요청 2026-10-20 "벽 자리 늘리는 것도 이어서"): 돌발 상황 · 현장 수리 · 환풍구 자리(`InteriorSpots.Walls`)가 48종 중 40종에서 한쪽 높이 0 ~ 2자리였음 → 36종이 자리 있음
- 원인 1: 방 칸 가운데에서 30°마다 쏘는 광선이 대칭이라 거의 문 옆(문 패널 · 문틀)에만 닿았음 → **갈 수 있는 바닥 가장자리 칸**(0.5m 간격, 몸이 못 서는 칸이 1.25m 안에 있는 방향만)에서 1.15m 광선을 더 쏨. 같은 자리(0.35m)는 한 번, 떨어진 점은 0.1m로만 기억
- 원인 2: 일반 방 벽 대부분인 **막힌 벽 키트 패널(KIT_Wall)**을 패널 범위째 뺐음 (충돌체가 없어 벽면에 붙이면 패널 뒤에 가려짐) → 패널 모델을 2.5cm 칸 지도(칸마다 가장 튀어나온 면, 삼각형 감김으로 방향)로 재서 소품 자리(0.72 × 0.68)에서 가장 앞면에 붙임. 그 면이 자리의 반 이상이어야 (가장자리 세로 테 · 위 테에만 닿으면 뺌), 패널과 맨 벽 · 구석 옆벽 패널에 걸쳐도 뺌. 문 패널(KIT_WallDoor)은 계속 뺌. 키트 패널은 모델 +z가 방 바깥, 보이는 면이 -z
- 받침: 소품 위아래 끝 ±0.34에도 받치는 면(6cm 안) — 낮은 가구 윗모서리에 반쯤 걸치지 않게. 받침 점이 화면이면 뺌 (행정 관제소 지도 화면 아래 끝)
- 갈 수 있는 바닥 격자: **층마다 따로** (칸 = (x, 층, z) — 아콜로지 · 거주 타워 · 코어의 위층이 아래층 격자와 겹쳐 아래층 눈높이로 판정됐음), **문 패널 안은 뺌** (열린 문 너머 연결 통로 벽이 자리로 잡혔음)
- `Clear`(앞 0.4m 빔)는 주민 · 플레이어 몸을 봐 줌 — 같은 씨앗이면 같은 자리
- 확인 (수동 저장 3): 0자리 40 → 12종, 방 밖(통로) 0, 행정 관제소 401번 뽑기 창구 뒤 0 · 지도 화면 0. 계산 = 방마다 처음(바닥 격자 포함) 최대 52ms(바이오돔 8칸) · 그다음 최대 15ms(회전 링). 통신 중계소 패널에 배관 누출을 일으켜 판 앞면에 붙는 것 확인
- 남은 0자리 12종 (상업 구역 · 거주 구역 · 학교 · 배터리실 · 연결 허브 · 연료 전지 · 산소 · 창고 · 구조 프레임 · 포탑 · 물 추출기 · 물 재활용): 템플릿 벽이 문 · 장비 · 유리 · 가구로 다 덮여 0.72m 평평한 곳이 없음 — 사고는 옆방으로, 현장 수리는 예전 연출(가운데 연기 · 아무 벽 스파크). **사용자 결정 2026-10-20: 그대로 둠** (템플릿마다 자리 지정은 안 함)
- 현장 수리 지점 순서가 바뀜 → 예전 세이브에서 일부만 고친 손상 모듈은 고친 자국 위치가 달라 보일 수 있음 (개수 · 진행은 그대로)

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65) 자동 합침. 일반 방 사고 자리는 따로 일으켜 보지 않음 (공통 코드 그대로).

### `tycoon` 합칠 때
- [x] (2026-10-20, c244093) 자동 합침 · EditMode 427개 통과 · 플레이 측정 (위 확인 내용).
- **고침 (2026-10-21, M-33)**: 패널 모양을 재는 `ShapeOf`가 게임 루프(Update)에서 `SM_InteriorKit.fbx`(Read/Write 꺼짐) 메시를 못 읽어 예외 — 막힌 벽 패널이 있는 방에서 환풍구 부탁을 고를 때마다 났음. 위 측정은 에디터 명령(읽기 허용)으로 돌려 못 봤음.

---

## M-33. 12-5 방사선 차폐실 내부 템플릿 · 방사선 경보판 · 벽 소품 자리 예외 고침 (2026-10-21, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (방사선 차폐실이 일반 내부 대신 새 템플릿을 씀)
- 템플릿 `BuildRadiationShelter` (2칸, `Build New Basic Templates`에 포함, 환경음 Machine): 사용자 1안 **제염실 + 대피실**. 원통 콘크리트 천장(`M_InteriorConcrete` · `T_InteriorConcrete_*` 굽기) + 칸막이 둥근 금고문 통로. 서쪽 제염실 = 선량계 게이트(발바닥 발판) · 제염 샤워 부스 2 · 방호복 · 방독면 · 배지판 · 게이트 콘솔 · 폐기물 드럼 · 열린 금고문 문짝 / 동쪽 대피실 = 2층 침상 2 · 벤치 2 · 비상 물자 선반 · 공기 정화기 + 덕트 · 정수기. 문 자리 6, **해치 = 0번 칸 (−0.8, 0) · 1번 칸 (1.5, 0)** (원통 천장 꼭대기 평평한 띠)
  - 금고문 문짝 = 따로 조각 `INT_Shelter_Door` (충돌체 있음 · `InteriorSpots`가 이름의 `Door`로 벽 소품 자리에서 뺌). 경첩 축을 0° ~ 90° 돌려 보는 검사로 **실제로 닫힘** (닫히면 통로 테 앞 3mm, 가운데 = 통로 가운데). 닫히며 쓸고 가는 자리는 바닥 점선 호로 표시하고 비움 — 사용자 지적 (2026-10-21): 처음엔 선량계 게이트가 그 안에 있어 문을 닫을 수 없었음 → 게이트를 바닥 해치 자리와 문 사분면 사이로 옮김
  - 정수기 물통 = 물 추출기 정수기와 같은 투명 병 + 속의 물 (사용자 지적: 처음엔 불투명 통)
- `InteriorRadiationBoard : InteriorRoomDisplay` (사용자 결정 "방사선 경보판", 통로 위 칸막이 양면): 외부 방사선 상태 + 대피 수용 (지금 이 방의 주민 / 정원 = 침상 4 + 벤치 8). 방사선 폭풍이 아직 없어 늘 "정상" — 12-8에서 경보 글 · 경광등으로 이음. 모듈이 꺼지면 "전원 꺼짐"(밝기로 구분)
- 주민: **일터 없는 주민이 비축 물자 관리** (사용자 결정, `OpenWork` — 행정 관제소와 같음). 고정 자리 3 = 게이트 콘솔(앉음) · 비상 물자 선반 · 공기 정화기 제어판. 샤워 부스 앞 자리는 뺌 (사용자 지적: 샤워 부스는 일하는 자리가 아님). 침상 · 벤치는 대피 때 자리라 평소엔 비움
  - `InteriorTemplate._workStatus` + `WorkStatus` · `EditorSetVisit(openWork, visitStatus, workStatus)`: 일하는 사람 상태 글 (차폐실 = "물자 관리 중"), `InteriorResidents`가 넘김. **IT_* 에셋 모두에 칸이 생김** (값은 비어 있음 = 기본 글)
- **벽 소품 자리 예외 고침 (M-32 버그)**: `SM_InteriorKit.fbx` Read/Write 켬 (메시 메모리가 조금 늘어남 — 키트 조각은 작음) + `InteriorSpots.CollectPanels`가 읽을 수 없는 메시는 예외 대신 문 패널처럼 뺌
- 모델 · 프리팹 · 템플릿 에셋(SM_Interior_Shelter · PF_Interior_* · IT_* · M_InteriorConcrete · M_Paint_RadiationShelter · T_InteriorConcrete_* · Interior_NewBasic.blend `shelter_builder`)은 tycoon에서 만들어 binary patch로 옮김. PF_Interior_* 다른 방은 재빌드로 fileID만 새로

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65 · 00eb2ce) 자동 합침 · 씬 목록에 `IT_Shelter`. 방사선 차폐실은 서사판 5장 모듈이라 1~3장에서 안 쓰임 (D-11).

### `tycoon` 합칠 때
- [x] (2026-10-21) 자동 합침 · 템플릿 재빌드 · Bake Resident Spots · EditMode 427개 통과 · 플레이 (수동 저장 3: 차폐실 직원 3 · 경보판 "외부 방사선 정상 / 대피 수용 3 / 12명" · 뚫림 검사 2132장 0px (대조 97% 자홍, 자동문은 닫고) · 키트 ↔ 템플릿 같은 평면 0 · 벽 자리 7(문짝 위 0) · 64개 방 벽 자리 계산 · 1분 게임 루프에서 부탁이 생겨도 예외 0). Blender 검사: 겹침(숨은 면 6 = 이전과 같음) · 문 구역 · 벽 뚫림 · 해치 자리 비움 · 문짝 회전 0 ~ 90° 부딪힘 0.

---

## M-34. 12-5 여객 도킹 포트 내부 템플릿 · 도착 안내판 (2026-10-21, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (여객 도킹 포트가 일반 내부 대신 새 템플릿을 씀)
- 템플릿 `BuildPassengerPort` (2칸, `Build New Basic Templates`에 포함, 환경음 Life): 사용자 결정 2026-10-21 = **1안 대합실 + 2안 입국장을 칸별로**. 앞면(+z)은 이민선 접근로라 문 자리 없음 → 앞벽 전체 유리(바깥 화면) + 둥근 탑승구 2 (외형 도킹 해치, 닫힌 두 쪽 문 · 초록 고리 · 번호판 "도착" / "탑승")
  - 서쪽 입국장: 탑승구 1 → 입국 심사 부스 쌍(등을 맞댐, 양옆 줄 · 줄 기둥 · 바닥 화살표, **부스 안 조명** — 사용자 요청 "너무 어두워 보임" → 처음 0.9는 "너무 밝아" → 점광원 0.45) → 수하물 컨베이어(가방 4 · 표지) → 환영 아치("어서 오세요" / 뒷면 "입국장") · 발자국 깔개 → 뒤 문
  - 동쪽 대합실: 창을 보는 공항 의자 14 · 탑승권 확인기 2 · 안내 데스크(i 표지) · 자판기 · 바닥 우주선 표식 · 화분
  - 가운데 유리 칸막이(뒤쪽 통로) 위 양면 도착 안내판. 천장 = 외형 물결 지붕(칸 가운데가 높음), 뒤쪽 띠는 평평 F + 3.6 → **해치 = 0번 칸 (−2.15, −2.15) · 1번 칸 (2.15, −2.15)**. 문 자리 = 양 끝 + 칸마다 뒤
- `InteriorArrivalBoard : InteriorRoomDisplay` (사용자 결정 "도착 안내판"): 실제 이민선 시계 — "다음 이민선 m분 ss초 후 · 지금까지 도착 n명", 이민선이 오면 10초 깜빡임 "이민선 도착 n명 입국" / "이민선 출발 내린 주민 없음", 모듈이 꺼지면 "운항 중지". 방 안 표지 글자(탑승구 · 심사 · 수하물 · 아치 · 안내)도 같은 컴포넌트가 그림
  - `ImmigrationSystem.Visits` (이번 실행에서 이민선이 온 횟수, 저장 안 함): 안내판이 도착을 알아채는 데 씀 (시계가 다시 차오르는 것으로 보면 게임 시간이 멈춘 동안 놓쳤음)
- 주민: 안내 직원 = 일터 없는 주민(`OpenWork`, 행정 관제소와 같음) — 심사 부스 2 · 안내 데스크 1, 상태 글 "여객 안내 중". 쉬러 온 주민 = 대합실 의자 14 (여가 방, "우주 구경 중")
- 화분 2 = 템플릿에는 화분 · 흙만, 식물은 `InteriorPlantSpots` (MODELING 7-5 — 처음에 잎 덩어리로 만들었다가 사용자 지적 "나무가 또 뭉뚱그려져 있음")
- 모델 · 프리팹 · 템플릿 에셋(SM_Interior_Passenger · PF_Interior_* · IT_* · M_Paint_PassengerPort · Interior_NewBasic.blend `passenger_builder`)은 tycoon에서 만들어 binary patch로 옮김. PF_Interior_* 다른 방은 재빌드로 fileID만 새로

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65 · 00eb2ce) 자동 합침 · 씬 목록에 `IT_Passenger` · 안내판은 M-42로 서사판 이민선 시계와 이음 (사용자 결정 2026-10-25). 플레이 (확인 메뉴 4 = 3장 대이주, 포트를 붙여서): 안내판 "다음 이민선 19초 후 · 지금까지 도착" · 표지 글자 9개 → 첫 배 모두 받기 → 다시 들어가 "17초 후 · 10명". 답하는 순간의 깜빡임은 서사판에선 안에서 보이지 않음 (도착 창이 바깥에서 뜸).

### `tycoon` 합칠 때
- [x] (2026-10-21) 자동 합침 · 템플릿 재빌드 · Bake Resident Spots · EditMode 테스트 · 플레이 (수동 저장 3: 주민 17 = 직원 3 · 대합실 14 · 안내판 "다음 이민선 2분 41초 후 / 지금까지 도착 0명" → 이민선을 앞당기면 "이민선 출발 내린 주민 없음" 깜빡임(집 150/150) · 창 너머 실제 바깥 정거장 · 화분 식물 2 · 뚫림 검사 2704장 0px (물결 천장 높이 포함, 자동문은 닫고) · 키트 ↔ 템플릿 같은 평면 0 · 벽 자리 37 · 콘솔 오류 0). Blender 검사: 겹침 0 · 해치 자리 비움 · 벽 뚫림 0 (탑승구 고리 아래 0.1은 바닥 속) · 문 구역 6 = 끝 벽 위 천장 단(띠 끝 면, 소품 아님).

---

## M-35. 12-5 방열판 내부 템플릿 · 열 감시판 · 표지 글자 분리 (2026-10-22, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (방열판이 일반 내부 대신 새 템플릿을 씀)
- 템플릿 `BuildRadiator` (1칸, `Build New Basic Templates`에 포함, 환경음 Machine): 사용자 결정 2026-10-22 **냉각 펌프실**. 가운데 받침 위 열교환기(서쪽 고온 머리관 · 동쪽 저온 머리관 + 구불 관 2 · 관 받침 · "고온" / "저온" 표 · "열교환기" 이름판) · 열교환기 북쪽 통제 콘솔(계기 · 밸브 손잡이, 윗면이 작업자 쪽으로 기운 경사 몸통 — 사용자 지적 2026-10-22: 처음엔 윗판이 반대로 기울어 계기판과 엇갈렸음) · 바닥 접근 금지 선 · 북쪽 양 모서리 세로 펌프 2 · 머리 위 · 모서리 배관(죔쇠 · 걸이) · 천장 방열 지느러미 뿌리 + 조명 두 줄. 문 자리 4면, **해치 = (−2.25, −2.25)**
- `InteriorHeatBoard : InteriorRoomDisplay` (사용자 결정 "열 감시판", 동쪽 벽 남쪽): 맨 위 = 이 방열판 상태 ("방열 중 · 이웃 n곳 -4" / "막힘 · 바깥에 드러난 면 없음" / "멈춤" / 꺼지면 "전원 꺼짐" / 칸 단위 열 규칙 전 "열 관리 전 · 대륙급부터 방열" + 맞닿은 모듈 이름 · "대기"), 아래 = 면이 맞닿은 모듈마다(최대 6, 뜨거운 순) 이름 · 열 막대(어두운 홈 위) · "열 / 한도 정상 · 과열 · 위험" — 위험은 깜빡임 (색약: 글자 · 막대 길이 · 깜빡임). 값은 `HeatSystem` 그대로 (`HeatOf` · `Limit` · `IsOverheated` · `IsDanger` · `RadiatorWorking`, 노출 판정은 `DamageSystem.IsExterior`)
- `InteriorSignLabels : InteriorRoomDisplay` (새): 템플릿 안 고정 표지 글자(모델엔 어두운 판만). 모듈이 꺼지면 어둡게. **여객 도킹 포트의 표지 글자(탑승구 · 심사 · 수하물 · 아치 · 안내)를 `InteriorArrivalBoard`에서 이리로 옮김** — `InteriorArrivalBoard.Configure`는 안내판 판만 받음
- 주민: 기술자 일터 (사용자 결정, 배터리 · 태양광 · 연료전지와 같은 `Technician`) — 고정 자리 3 = 통제 콘솔 · 열 감시판 앞(자판) · 북동 펌프. `ResidentSpotBaker` 고정 자리 방도 `WorkTraits`가 있으면 일터 특성을 넣음 (지금까지 고정 자리 방 = 행정 · 차폐실 · 여객은 특성 없음 → 변화 없음)
- 모델 · 프리팹 · 템플릿 에셋(SM_Interior_Radiator · PF_Interior_* · IT_Radiator · M_Paint_Radiator · Interior_NewBasic.blend `radiator_builder`)은 tycoon에서 만들어 binary patch로 옮김. PF_Interior_* 다른 방은 재빌드로 fileID만 새로 (여객은 표지 글자 컴포넌트가 바뀜)

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65 · 00eb2ce) 자동 합침 · 씬 목록에 `IT_Radiator`. 열 규칙은 서사판 5장이라 1~3장에서 안 쓰임.

### `tycoon` 합칠 때
- [x] (2026-10-22) 자동 합침 · 템플릿 재빌드 · Bake Resident Spots · EditMode 427개 통과 · 플레이 (수동 저장 3: 기술자 3 · 감시판 "열 관리 전" + 이웃 4곳 "대기" → 열 규칙을 켜면 "방열 중 이웃 4곳 -4" · 핵융합로 0.3 / 8 정상 · 심우주 통신기지 · 연료전지 · 물 추출기 0.0 / 8 · 뚫림 검사 1222장 0px (자동문은 닫고) · 키트 ↔ 템플릿 같은 평면 0 · 콘솔 오류 0). Blender 검사: 겹침 0 · 문 구역 0 · 벽 뚫림 0 · 해치 자리 비움.

---

## M-36. 12-5 통신 중계소 내부 템플릿 · 신호판 + 세력 평판 (2026-10-22, `main`)

**main에 넣은 것** — 화면 동작이 바뀜 (통신 중계소가 일반 내부 대신 새 템플릿을 씀)
- 템플릿 `BuildCommRelay` (1칸, `Build New Basic Templates`에 포함, 환경음 Electric): 사용자 결정 2026-10-22 **신호 해독실**. 가운데 수신 기둥 (증폭기 받침 · 유리 관 · 도파관 심 · 빛 고리 4 = 조각 `INT_CommRelay_Pulse_0~3`) + 천장 접시 회전 구동부 (`INT_CommRelay_Drive` → `InteriorOrbit` 초당 8°, 바깥 접시 `SpinDish`와 같은 속도) · 구동 모터 · 케이블 트레이 3. 북동 ㄱ자 해독 책상 (경사 조작면 2 · 헤드셋 걸이 · 거위목 마이크) + 구석 벽 화면 2, 북서 기록 책상 (기록계 · 릴 테이프 데크 · 기록철), 남동 송수신기 함 (주파수 표시창 · 큰 다이얼 · 레벨 계기 · 패치 베이 + 패치 코드 4 · 증폭기 방열 핀). 문 자리 4면, **해치 = (−2.25, −2.25)**, 스폰 = 남쪽 문 앞 조금 동쪽 (0.7, −2.4)
- `InteriorSignalBoard : InteriorRoomDisplay` (사용자 결정 "신호판 + 평판"): 값은 `ContactSystem` · 외부 접촉 창(U)과 같은 문구
  - 신호판 (북쪽 벽): 맨 위 = 수신 상태 ("수신 대기 · 다음 함선 약 m분 ss초" / "함선 접근 · 도착 …" / "함선 도착 · 응답 마감 …"(깜빡임) / 규칙 전 "외부 접촉 전 · 신호 대기" / 꺼지면 "전원 꺼짐"), 그 아래 = "해독 중 n% · 세기 a / 필요 b" + 진행 막대 / "해독 불가 · 정체 불명" / "해독 완료 · 세력 계급", 가운데 = 파형 막대 36 (평소 잔잔 · 해독 못 함 = 거친 잡음 · 해독 중 = 진행만큼 고른 물결로 · 해독 끝 = 고른 물결), 맨 아래 = "통신 세기 n · 해독 말단 ~ …" (침입 드론이 있으면 그 경보, 깜빡임)
  - 평판판 (동쪽 벽): 세력 3개마다 이름 (방문 중이고 해독됐으면 "· 방문 중") · 단계 +값 (적대는 굵게) · −100 ~ +100 막대 위 표시 · 직전 대응. 규칙 전 "-" · "아직 만난 적 없음"
  - 수신 기둥 빛 고리: 평소 하나가 느리게, 함선이 오면 넷이 빠르게 위 → 아래 (꺼지면 없음)
- `InteriorRoomDisplay`에 공통 도우미 `CreateQuad`(화면 위 사각 판) · `Clock`("2분 05초") — `InteriorHeatBoard`의 사각 판 · `InteriorArrivalBoard`의 시계 글이 이것을 씀 (동작 같음)
- 주민: 연구원 일터 (사용자 결정, `Scientist` — 연구소 · 데이터 센터와 같음). 고정 자리 3 = 해독 책상 (구석 화면을 봄, 앉음) · 기록 책상 (앉음) · 송수신기 앞 (서서). **연구원은 일터가 많아(수동 저장 3: 연구원 14명 · 일터 13방 43자리) 주민 번호 배치에서 이 방이 비는 일이 흔함** — 규칙대로임
- 모델 · 프리팹 · 템플릿 에셋(SM_Interior_CommRelay · PF_Interior_* · IT_CommRelay · M_Paint_CommRelay · Interior_NewBasic.blend `comm_builder`)은 tycoon에서 만들어 binary patch로 옮김. PF_Interior_* 다른 방은 재빌드로 fileID만 새로 (열 감시판 · 도착 안내판은 코드 도우미만 바뀜)

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65 · 00eb2ce) 자동 합침 · 씬 목록에 `IT_CommRelay`. 통신 중계소는 서사판 7장이라 1~3장에서 안 쓰임.

### `tycoon` 합칠 때
- [x] (2026-10-22) 자동 합침 · 템플릿 재빌드 · Bake Resident Spots · EditMode 427개 통과 · 플레이 (수동 저장 3, 통신 세기 5: "외부 접촉 전 신호 대기" · "통신 세기 5 · 해독 말단 ~ 간부" → 방문 세력 규칙을 켜고 방문 시작 → "함선 접근 도착 1분 00초" · "해독 중 0%" 거친 잡음 → 해독 55% 막대 반 · 파형 반쯤 고름 → "해독 완료 상인 연합 말단" 고른 물결 · 평판 "상인 연합 · 방문 중" (내부에 있는 동안 게임 시간이 멈춰 `ContactSystem.Tick`을 직접 불러 진행) · 연구원 자리 3 (모든 주민에 연구원 특성을 잠시 붙여 확인 — 수동 저장 3 그대로면 0명) · 구동부 회전 · 빛 고리 흐름 · 뚫림 검사 1196장 0px (대조 99% 자홍, 자동문은 닫고) · 키트 ↔ 템플릿 같은 평면 0 · 벽 소품 자리 13 (흩어진 6) · 콘솔 오류 0). Blender 검사: 경계 0 · 겹침 0 · 문 구역 0 · 벽 뚫림 0 · 해치 자리 비움.

---

## M-37. 남은 요구 2종 — 식단 다양성 · 치안 + 진화 모듈 보안청 · 치안 본부 (2026-10-22, `main`)

**main에 넣은 것** — 요구 종류 · 데이터만 (어느 등급에서 여는지는 판마다, main 등급 표에는 넣지 않음 → main 화면 동작은 바뀌지 않음)
- `ResidentNeed.Diet` (식단) · `Security` (치안) — enum 끝에 붙여 기존 번호 그대로 (Diet = 7 · Security = 8)
- **식단 = 정거장 전체 식량 균형** (사용자 결정 2026-10-22, 서비스 반경 방식 아님): `FoodKind` [Flags] 채소 · 단백질 + `ModuleData._foodKinds`. `NeedsSystem`이 식품 종류가 붙은 모듈의 식량 생산 × 가동률을 종류별로 모아 **종류마다 (1 / 종류 수)까지만** 더함 → 채소 · 단백질 반반 = 100% · 한 종류만 = 50% · 80 · 20 = 70%, 위치 상관없이 모든 거주 모듈이 같은 비율. 여러 종류를 붙인 모듈은 생산을 똑같이 나눔. `DietShare(kind)` 공개. 부족해도 사회 사건 없이 감점만 (GDD)
  - 데이터: 수경 농장 = 채소 · 단백질 배양실 = 단백질 (메뉴 **SpaceStation/Needs/Setup Diet and Security**) · 생태 모듈 · 바이오돔 = 채소 (Recipes/Setup)
  - 화면: 인구 툴팁 "식단 균형 채소 n% · 단백질 n% (반반이면 충족)" · 식량 모듈 선택 창 "식단 채소 · 정거장 식단 균형 n%" · 건설 툴팁 "식단 채소"
  - 봇: 식단이 모자라면 비중이 가장 낮은 종류를 만드는 식량 모듈 (가장 이른 해금)
- **치안** = 진화 모듈이 맡는 반경 요구 (PHASESET C4-2). `RecipeSetup`에 보안청 · 치안 본부 추가 (레시피 14, 사용자 결정 2026-10-22 — 재료 행정 관제소를 합성해도 행정이 비지 않게 **치안 + 행정을 함께** 맡고 포탑 기능 유지):
  - 보안청 (1단계, 대륙급, 거주 탭 · 거주 연구): 행정 관제소 + 포탑 → ㄱ자 3칸 · 합성 금속 160 · 60초 → 건설비 480 · 치안 + 행정 반경 5 · 요구마다 45명 · 포탑 반경 2 · 요격 0.25 · 전력 10
  - 치안 본부 (2단계, 대륙급): 보안청 + 센서 어레이 → 2×2 · 290 · 70초 → 860 · 치안 + 행정 반경 7 · 80명 · 포탑 반경 3 · 0.3 · 예보 +20초 · 전력 14
  - 치안 부족 사회 사건 '쿠데타 시도'는 아직 없음 (국가급 이후 작업 때 비리 · 파업과 함께, 사용자 결정)
- 감점: 식단 · 치안 15 (`BalanceConfig._needPenalties`, 같은 메뉴)
- `RecipeSetup` 다시 실행 때 서비스 요구 · 반경 · 포탑 · 예보 · 식품 종류도 비우고 채움. 데이터 에셋(진화 모듈 14 · 레시피 · 그레이박스 프리팹 · 재질 · BalanceConfig · 수경 농장 · 단백질 배양실)은 tycoon에서 메뉴를 돌려 binary patch, main 씬 레시피 목록(`SimulationHost._recipes`)은 두 줄 추가 (레시피 창은 다시 만들지 않음 — Recipes/Setup을 돌리면 다시 만듦)
- 시험 2개 (식단 균형 · 치안 + 행정 함께)

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65) 자동 합침 · 데이터 에셋(binary patch)이 그대로 들어와 메뉴는 안 돌림. 서사판 장 데이터에 식단 · 치안 요구가 없어 1~3장은 그대로.

### `tycoon` 합칠 때
- [x] (2026-10-22) 자동 합침 · 메뉴 Needs/Setup Diet and Security · Recipes/Setup · Tycoon/Setup Needs (**도시급 식단 · 대륙급 치안**, BALANCE 48번) · EditMode 429개 통과. 봇 측정 120분 × 12판: 등급 도달 · 게임 오버 0 · 만족도 기준과 같음, 봇이 수경 농장 · 단백질 배양실을 반반 · 보안청 · 치안 본부를 지음 (tycoon BALANCE 48번).

## M-38. 진화 모듈 48종 — 계통표 나머지 34종 그레이박스 + 도킹 한도 몫 + 레시피 창 스크롤 (2026-10-22, `main`)

**main에 넣은 것**
- `RecipeSetup`에 계통표 나머지 34종 (사용자 승인 2026-10-22, 카테고리마다 — 에너지 6 · 거주 3 · 생산 5 · 방어 7 · 유지보수 5 · 건설 6 · 연구소 2) → 레시피 48. 수치 · 규격 · 이유는 BALANCE 32번 '계통표 나머지 34종'. 1단계 도시급(4) · 2단계 국가급(5) · 3단계 대륙급(6), 연구 분야 = 계통. 규격 도우미 `Box` · `Ring` · `Join` · `L3`
  - 방사선 차폐벽은 **준비 중** ("방사선 차폐 시스템 (국가급 이후 작업)") — 방사선 시스템 작업 때 풂
  - 규격 수정 (Recipes/Setup 검사 `RecipeData.OnValidate` — 결과 칸 수 = 재료 칸 합이어야 합성 가능): 대형 토러스 21 → **22** (허브 한 칸 올림) · 궤도 도시 32 → **38** (계단식 + 첨탑, 6층) — 사용자 결정. 장갑 외벽은 재료(장갑 격벽)처럼 **등급 모듈 수에 안 듦** (`RecipeSetup`이 재료에서 `_countsTowardGrade`를 정함, `OnValidate`도 같은 기준)
  - 다시 실행할 때 비우는 효과 항목을 넓힘 (태양광 · 도킹 · 장갑 · 미끼 · 실드 · 손상 통제 · 수리 · 저장 · 화물 · 인구 증가 · 열 · 확산 · 준비 중 · 통신 세기)
- **도킹 한도 몫** (사용자 결정 2026-10-22): `ModuleData._limitedModuleShare` — 진화 모듈은 재료로 들어간 채굴 도킹 수만큼 `StationProgression.CountLimited`에 셈 (메뉴가 재료에서 자동 계산: 광물 처리 단지 1 · 정련 콤비나트 2). 합성으로 한도 자리가 비지 않음. `StationConstruction.CheckRebuild`의 '한도 넘으면 재건축 불가'도 몫이 있는 모듈에 적용. 건설 툴팁 "채굴 도킹 한도에 n개로 셈"
- `RecipePanel` 왼쪽 목록에 세로 스크롤 (레시피 48개 — 보이는 높이 560, `RectMask2D` + `ScrollRect`)
- 시험 1개 (진화 모듈 도킹 몫)

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65) 자동 합침 · 씬 레시피 목록 48개가 main 줄 그대로 들어옴 (빈 칸 0) → **Recipes/Setup은 안 돌림** (합성 = 서사판 4장, 24종 선택 · 장 규칙은 4장을 만들 때).

### `tycoon` 합칠 때
- [x] (2026-10-22) 자동 합침 · 메뉴 Recipes/Setup → Tycoon/Setup Synthesis → Tycoon/Setup Needs. 첫 실행에서 `RecipeData` 검사가 대형 토러스 · 궤도 도시 칸 수 · 장갑 외벽 등급 모듈 수를 잡아 main에서 고친 뒤 다시 돌림 → 경고 0 · 레시피 48 · EditMode 434개 통과. 봇이 새 레시피로 합성하므로 다음 측정 결과는 바뀔 수 있음.

## M-39. 진화 모듈 외형 1단계 6종 + 진화 외형 연결 (2026-10-22, `main`)

**main에 넣은 것**
- 모델 `Art/Models/Modules/SM_Evo_{Id}.fbx` + 텍스처 `Textures/Evo_{Id}/T_Evo_{Id}_*` 6종 (Blender `Modules_Work.blend` 텍스트 블록 `evo_builder`, MODELING 7-9 — 사용자가 한 종씩 확정). 공통 = 매끈한 흰 몸체 · 유리 · 위쪽 밝은 테두리 띠 · 별 배지(단계 수):
  - 연구 단지: 흰 캡슐 + 유리 띠(보라 데이터 빛줄 = 계산 설비) + 투명 유리 관측 돔(망원경 `SpinDish`) + 돔을 도는 궤도 고리 둘(`SpinOrbit` A · B)
  - 거주 타워: 둥근 사각 층 4개를 8°씩 돌려 쌓음 + 세대 칸 창살 · 켜진 창(`Window`) + 층판 주황 형광선 + 옥상 유리 돔 공용 라운지
  - 생태 모듈: ㄱ자 받침 + 유리 온실 볼트(재배대 · 초록 재배 빛) + 유리 산소 기둥 셋(청록) + 물 구체(파랑) + 순환 유리관
  - 축전 뱅크: 유리 에너지 셀 2×2 다발(노랑) + 흰 고리 띠 5 + 둥근 단자 마개 + 받침 충전 게이지(켜진 칸 수)
  - 복지 센터: 의료동(분홍 십자 빛 줄) + 휴게 라운지 동(별빛 점 + 반원 유리 전망 라운지) + 모서리 유리 원형 홀 + 분홍 돌봄 고리
  - 문화 센터: 하루가 도는 유리 띠(켜진 교실 창 → 별빛 → 다시 낮) + 플라네타륨 돔(별빛 점) + 짧은 기둥 위 금빛 시계(`SpinClock`, 바늘이 초당 6°) + 지붕 금빛 길
- `ModuleFxMaterials` `FluorPink` (복지 센터 십자 · 돌봄 고리)
- `RecipeSetup.MakePrefab`: `SM_Evo_{Id}.fbx`가 있으면 칸 상자 대신 모델 (`StationArtBuilder.AttachModel` — 재질 슬롯 · 움직이는 부품 · 그림자는 기본 모듈과 같은 규칙), 칸 판정 · 선택 콜라이더는 칸마다 그대로, 통로 깊이 `ConnectorDepthBaker.Measure` (그레이박스는 기본 깊이)
- `StationArtBuilder`: 모델 넣기를 `PlaceModel` · 그림자를 `ApplyShadows`로 나눔 (동작 같음). 새 이름 규칙 `SpinOrbit*` = 궤도 고리 + 전자가 고리 기울기 축으로 초당 45° (축은 메시에서 계산 `OrbitAxis` — 그런 모델은 가져오기 설정 Read/Write를 켬, 꺼져 있으면 에디터에서도 점을 못 읽음) · 돔 안 망원경은 `SpinDish*` (초당 8°)
- `ModuleSpinner._axis` (모듈 루트 기준 회전축, 0 = 위쪽 — 기존 부품 동작 같음) + 시험 4개 (`ModuleSpinnerTests`)
- `ModuleFxMaterials` `EvoGlass` = 진화 모듈 공통 투명 유리 `M_EvoGlass`

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65) 자동 합침 · 모델 프리팹(tycoon에서 만든 것)이 그대로 들어와 메뉴는 안 돌림. 4장 전이라 플레이 확인 없음.

### `tycoon` 합칠 때
- [x] (2026-10-22) 메뉴 Recipes/Setup → 1단계 6종 프리팹이 모델 (칸 상자 0 · 통로 깊이 측정), 회전 부품 축 = 연구 단지 궤도 ±20° · 문화 센터 시계 z축. 편집 모드 렌더(게임 조명 + 후처리)로 재질 · 움직임 확인, 플레이 (수동 저장 3: 이미 있던 진화 모듈 12개가 새 모델로 바뀜 + 6종을 실제 모듈로 붙여 가동 확인, 망원경 · 궤도 · 시계가 회전 배율 1.0으로 돎) · EditMode 434개 통과.

## M-40. 진화 모듈 외형 1단계 나머지 18종 + 연출 코드 (2026-10-22, `main`)

**main에 넣은 것**
- 코드 (c397d42): `Art/Shaders/Twinkle.shader` (점마다 다른 박자로 반짝 — 꼭짓점 색 R = 위상, 밝기만) · `ModuleFxMaterials` `TwinkleWhite` · `TwinklePurple` · `ShieldSail` · `StationArtBuilder` (`SunPanel*` → 해 따라 기움, `Emitter_{이름}` + 같은 꼬리 고리 · 코어 → 실드 연출을 발생기마다) · `MeteorFx` (요격 때 `Head` · `Head_*` 머리를 모두 돌리고 가장 가까운 포구에서 발사)
- 모델 18종 `SM_Evo_{Id}.fbx` + 텍스처 (MODELING 7-9, 사용자가 한 종씩 확정): 태양광 어레이(집전 홀 + 해 따라 기우는 패널판) · 융합 발전소(유리 돔 홀 토카막 + 펌프실 냉각수 구체, 남색) · 수소 플랜트(전기분해 홀 · 연료전지 발전동 · 산소 저장동) · 중력 거주구(도는 두 층 링 + 돛대 + 거주 캡슐, 주황) · 수직 농장(유리 재배 층 2단 + 배양실) · 광물 처리 단지(격납고 + 도가니 둘) · 실드 매트릭스(육각 격자 돔 + 작은 돔 둘 · 실드 연출) · 방어 포대(포탑 머리 둘 · 거리 측정기) · 장갑 외벽(벌집 장갑 + 반짝 신호등) · 정비 공창(부품 창고 등뼈 + 유리 작업장 · 로봇 팔 둘) · 비상 대응 센터(지휘탑 경광등 · 드론 · 정비칸) · 자재 재생 플랜트(재생 홀 · 도는 폐자재 고리) · 축전 뱅크 v2(유리 볼트 축전 홀) · 물류 허브(자동 창고 + 하역장) · 대형 창고(교차 아치 홀) · 조선소(건조 독 홀 · 만드는 중인 화물선) · 자동화 센터(학습 중추 돔 · 정비동 · 연구동) · 보안청(청사 + 감시탑 포탑 머리 · 반짝 경광등)
- 복지 센터 · 문화 센터 별빛 점을 반짝임 재질로 바꿔 다시 내보냄 · 진화 모듈 23종 FX 부품 n각형을 삼각형으로 다시 내보냄 (Unity가 버리던 면)
- 공통 규칙 추가 (MODELING 7-9): 모듈 색 포인트 + 받침 옆면, 실내가 있을 수 있는 형태, 부품 이름 꼬리 · 따로 굽기, 반짝이는 점

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65) 자동 합침 · 프리팹이 그대로 들어와 메뉴는 안 돌림 (서사판은 `MeteorFx` · `StationArtBuilder`를 고치지 않았음). 4장 전이라 플레이 확인 없음.

### `tycoon` 합칠 때
- [x] (2026-10-22) Recipes/Setup → Tycoon/Setup Synthesis → Setup Needs (경고 0) · 프리팹 23종 모델 + 배선 확인 (도는 부품 · 해 따라 패널 1 · 실드 연출 1 + 돔 유리 · 포탑 머리 3 · 반짝임 재질 + 꼭짓점 색) · EditMode 434개 통과 · 플레이 (수동 저장 3에 20종을 정거장에 붙여 가동 — 도는 부품 19개 회전 배율 1.0, 실드 매트릭스 빛점 4, 패널판 해 쪽으로 기움, 콘솔 오류 0, 저장 되돌림)

## M-41. 진화 모듈 외형 2단계 6종 (Unity 반영 전) + 가는 조각 굽기 색 칸 (2026-10-23, `main`)

**main에 넣은 것**
- 모델 6종 `SM_Evo_{Id}.fbx` + 텍스처 (Blender `Modules_Work.blend` `evo_builder`, 사용자가 한 종씩 확정). 2단계 몸체 색 = **미드나잇** (짙은 남색 + 은빛 테 + 청백 빛줄 2줄, `evo_palette2`, MODELING 7-9):
  - 그리드 허브 v2 (유리 볼트 저장 홀 둘 + 배전 탑 · 도는 배전 고리 `SpinOrbit_GridHub`) · 궤도 미러 (오목 거울 지붕 날개동 + 집광 탑 · 도는 작은 거울 셋 `SpinOrbit_OrbitalMirror`) · 융합 플랜트 (유리 돔 토카막 · 세 가닥 플라즈마 `SpinOrbit_FusionPlant`, 보라)
  - 아콜로지 v2 (유리 알 속 떠 있는 도시 + 도는 혼천의 고리 둘 `SpinOrbit_ArcologyRingA/B`) · 대형 토러스 v2 (은하철도 링 — 도는 밤 열차 `SpinDish_GrandTorusTrain` · 자정 시계탑) · 시민 회관 (천구 회관 — 별자리 유리 돔 · 도는 행성 궤도 셋 `SpinOrbit_CivicHallOrbit1~3`, 분홍 십자 의료동)
- Blender 굽기 `tex_builder.bake_object`: 텍스처 칸을 못 받는 가는 면 → 텍스처 맨 위 재질별 색 칸 (MODELING 7-9 — 잎 · 가는 기둥 · 창 살이 검게 · 들쭉날쭉하던 것). 1단계 24종은 다시 굽지 않음
- 아직 안 한 것: 프리팹 (Recipes/Setup) · 새 FX 재질 `ModuleFxMaterials` 등록 (FX_FluorIce · FX_EvoGlassTeal · FX_EvoGlassClear · FX_Mirror · FX_LightBeam) · 받침 없는 모델 통로 깊이 확인 — 2단계를 다 만든 뒤 한꺼번에

### `narrative` 합칠 때
- [x] (2026-10-25, 0ab1f65) 자동 합침 (모델 · 텍스처). 2단계 Unity 반영이 들어오면 다시 봄.

### `tycoon` 합칠 때
- [ ] 2단계 Unity 반영 때 함께 확인.

## M-42. 도착 안내판이 보는 이민선 일정을 바꿀 수 있게 (2026-10-25, `main`)

**main에 넣은 것** — 공통 고리만 (main · 타이쿤판 동작 변화 없음)
- `IArrivalSchedule` (`ImmigrationSystem.cs` 안): `TimeLeft` · `Arrived` · `Visits`. `ImmigrationSystem`이 이것을 따름 (이미 있던 값 그대로)
- `StationSimulation.Arrivals` — 기본 = `Immigration`, 다른 일정을 넣으면 그쪽 (null이면 다시 포트 시계)
- `InteriorArrivalBoard`가 `Immigration` 대신 `Arrivals`를 봄 — 사용자 결정 2026-10-25: 서사판은 포트 시계를 끄고(`Suppressed`) 자체 이민선을 써서 3장 여객 도킹 포트 안내판이 늘 "운항 일정 없음"이었음 (M-34 서사판 주의)
- 시험 1개 (`NewModulesTests.Arrivals_DefaultsToPortClock_OtherScheduleReplacesIt`)

### `narrative` 합칠 때
- [x] (2026-10-25, 5b76f74 · e16e049) 자동 합침 · `ArkShipSystem`이 따름(받은 인원 = `Accepted`, 다녀간 횟수 = 답한 배 수 `Answered`) · 시험에 두 줄 · EditMode 455개 통과 · 플레이는 M-34 줄.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상, 동작 같음. 타이쿤판이 `InteriorArrivalBoard`를 고쳤으면 `Immigration` → `Arrivals` 한 줄만 맞춤.

## M-43. 짧은 판은 나갈 때 자동 저장하지 않음 (2026-10-25, `main`)

**main에 넣은 것** — 저장 동작이 바뀜 (사용자 결정 2026-10-25 "짧은 판은 건너뜀")
- `SaveManager`: 메인 메뉴로 나갈 때(`SaveBeforeLeaving`) · 게임을 끌 때(`OnApplicationQuit`) 게임 시간이 `_minExitAutosaveSeconds`(기본 60초)보다 짧으면 자동 저장을 건너뛰고 로그 "[Save] 게임 시간 n초 · 짧은 판이라 …". 새 게임을 열자마자 나가면(서사판 1장 컷신은 시간이 멈춰 0초) 0초짜리 판이 이전 판의 자동 저장을 덮었음 (2026-10-20 서사판에서 실제로 일어남). 불러온 판은 게임 시간이 이어져 그대로 저장. 게임 시간 N분마다 자동 저장은 그대로
- 씬 칸은 기본값으로 읽혀 씬은 바뀌지 않음

### `narrative` 합칠 때
- [x] (2026-10-25) 자동 합침 · EditMode 455개 통과 (처음 로그의 `—`가 글꼴에 없어 `FontCoverageTests`가 잡음 → `·`로) · 플레이: 저장 폴더를 돌리고 새 게임(1장 컷신, 0초) → 바로 멈춤 → "[Save] 게임 시간 0초 · 짧은 판이라 …" · 폴더의 auto 시각 그대로 / 확인 메뉴 1(불러온 판 220초) → 멈춤 → auto 저장됨. 실제 세이브 그대로.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 같은 확인.

## M-44. 게임 모드 고리 — 메인 메뉴 모드 목록 · 저장 모드 · 진행 표시 · 버전 줄 (2026-10-25, `main`)

**main에 넣은 것** — 고리만 (모드 목록이 비면 main · 타이쿤판 동작 변화 없음). 사용자 결정 2026-10-25: 서사판 = 캠페인 모드, 타이쿤판 = 엔드리스 모드, 합칠 때 다시 손대지 않게 고리로 (SPLIT.md 6번 표)
- `Data/GameModeData` (SO 새 파일): Id · 이름 · 설명 · 고정 난이도(비우면 난이도 셋에서 고름) · 튜토리얼 켜기/끄기 줄 · 새 게임 로딩 제목 · 설명. `GameStartOptions.Mode`
- `MainMenuController._modes`: 있으면 모드마다 버튼 ([새 게임] 자리부터, 나머지는 복제) → 시작 창(난이도 창 재사용): 고정 난이도면 [시작] + 설명 하나, 아니면 난이도 셋. 모드가 원하면 [뒤로] 모양을 복제한 '튜토리얼 받기 켬 / 끔' 줄 (설정 '다음 새 게임에서 튜토리얼'과 같은 값). `_versionLabel`: 비우지 않으면 오른쪽 아래 버전 글자
- `SaveMeta.Mode` · `Progress` · `Headline` (진행 표시가 있으면 그것, 없으면 등급 이름) · `StationSimulation.ProgressLabel` (모드가 채움) — `SaveManager`가 저장마다 넣음(불러온 판은 그 저장의 모드). 이어하기 · 저장 목록 · 불러오기 로딩 화면이 진행 표시를 씀. 세이브 버전 그대로 (칸이 없으면 비어 읽힘)
- 시험 1개 (`SaveTests.Meta_ModeAndProgress_RoundTrip_HiddenSlotsStayOutOfLists` — 목록에 없는 칸(체크포인트용)은 이어하기 · 목록에 안 낌)

### `narrative` 합칠 때
- [x] (2026-10-25, 1bb1961) 자동 합침 · 서사판 13-7d: `GM_Campaign` (단일 난이도 노멀 · 코어 기동 안내 줄) · 메뉴 `SpaceStation/Campaign/Setup Main Menu`가 메인 메뉴 씬 `_modes` = [캠페인] · `_versionLabel` "v0.13 · 캠페인 1~3장" · `ChapterSystem`이 `ProgressLabel` ("3장 · 무리 합류"). 시작 창 머리말 = 모드 Id (6094fc9). EditMode 457개 통과 · 플레이 (메뉴 → [캠페인] → 시작 창 → 노멀 캠페인 · 저장 Mode campaign · Progress "1장 · 깨어남").

### `tycoon` 합칠 때
- [ ] 자동 합침 예상, 동작 같음 (메뉴 씬 `_modes` 비움). 타이쿤판이 `MainMenuController` 난이도 단추 · 이어하기 글을 고쳤으면 그 부분만 맞춤. 엔드리스 모드 이름을 붙일 때 `GameModeData` 에셋을 만들어 `_modes`에.

## M-45. 게임 오버 다시 시작 지점 고리 (2026-10-25, `main`)

**main에 넣은 것** — 고리만 (비면 동작 같음). 사용자 결정 2026-10-25: 캠페인 실패 안전망 = 게임 오버 때 [절정 직전부터] [이 장 처음부터] [메인 메뉴]
- `ResultScreen.RetryOptions` (정적 `Func<IReadOnlyList<RetryOption>>`) · `RetryOption` (글 · 할 일): 게임 오버 때 목록이 있으면 [재시작] 대신 첫 지점 = 주 버튼, 나머지는 주 버튼을 복제해 같은 줄에 + [메인 메뉴]. 모드 쪽이 씬에 있는 동안 넣고 나갈 때 비움

### `narrative` 합칠 때
- [x] (2026-10-25, 1bb1961) 자동 합침 · 서사판 `CampaignCheckpoints`가 채움 · 플레이: [이 장 처음부터] 하나 / [절정 직전부터] 하나 / 둘 다 → 세 버튼 한 줄(각 153 폭)에 [메인 메뉴]까지 들어감, 누르면 그 체크포인트로.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상, 동작 같음. 타이쿤판이 `ResultScreen` 게임 오버 버튼을 고쳤으면 그 부분만 맞춤.

## M-46. 측정 확장 고리 — 봇 위에 모드별 결정 · 게임 오버 뒤 다시 시작 (2026-10-25, `main`)

**main에 넣은 것** — 측정 도구 고리만 (확장이 없으면 결과 같음 — 같은 시드 timeseries 비교). 사용자 결정 2026-10-25 (13-8 준비 ①, S5-3): 서사판 캠페인 봇은 공통 봇 위에 확장으로
- `Editor/Balance/IBalanceExtension` (새 파일): `Configure`(시뮬레이션 설정 — 모드 데이터) · `Attach`(만든 직후 · 복원 전 — 시스템 붙이기) · `Decide`(매 틱 봇 결정 뒤) · `Finished` · `RetryState`(게임 오버 때 이어 갈 상태) · `Finish`(결과)
- `BalanceRunSettings.Extension` (판마다 새로 만드는 함수) · `BalanceRunResult.Extra` (확장 결과) · `Retries`
- `BalanceRun`: 시뮬레이션 만들기를 `CreateSim(seed, attempt)`로 (attempt 0 = 예전과 같은 난수 씨앗), 게임 오버면 확장이 준 상태로 새 시뮬레이션 · 새 봇(같은 성향)을 만들어 이어 감 — 되돌아간 시간은 `Elapsed`에 더함, 봇 수(건설 · 수리 · 정비 …)는 모든 시도의 합, 13-7 새 일 지표는 첫 시도만
- `BalanceBot.TryBuild(모듈)`: 확장이 원하는 모듈을 봇의 자리 찾기로 지음

### `narrative` 합칠 때
- [x] 자동 합침 예상. 서사판 캠페인 봇 확장이 꽂힘 (13-8 준비 ①).
  - 확인 (2026-10-25): 자동 합침(충돌 0). `Editor/Balance/CampaignBot`(`CampaignBotExtension` — 장 · 이민선 · 탐사 · 정책 · 기록 시스템을 붙이고 장 목표 · 이민선 답 · 방향 · 정책 처리, 게임 오버면 체크포인트로 다시 시작) · 메뉴 SpaceStation/Balance/Campaign Bot. 노멀 20판 → 캠페인 끝 20/20 · 무너짐 7번 모두 다시 시작으로 넘김, 같은 시드 두 번 결과 같음

### `tycoon` 합칠 때
- [ ] 자동 합침 예상, 결과 같음 (확장 없음). 타이쿤판이 `BalanceRun` 생성자 · 게임 오버 처리를 고쳤으면 그 부분만 맞춤.

## M-47. 봇 정비 기준 · 자리 점수 고리 (2026-10-25, `main`)

**main에 넣은 것** — 측정 도구 고리만 (고리를 비우면 결과 같음). 사용자 결정 2026-10-25 (13-8 준비 ① 다시 측정 — 봇 집 · 금속 관리 먼저 · 절정 대비 넣기)
- `BalanceBot.MaintainAtFor` · `RebuildBelowFor`: 모듈마다 정비 기준 · 재건축 기준 (null = 모두 `DefaultMaintainAt` 55 · `DefaultRebuildBelowMax` 55, 예전과 같음)
- `BalanceBot.WearMatters(모듈)`: 내구도 효율이 하는 일에 걸리는지 (생산 · 실드 · 포탑 · 손상 통제실 · 서비스). 거짓 = 거주 · 배터리 · 창고 · 장갑 격벽 · 센서 … (파괴 전까지 하는 일이 같음)
- `BalanceBot.TryBuild(모듈, 자리 점수 더하기)`: 확장이 자리 점수를 더해 지음 (예: 유성우 예보 방향 앞면을 덮는 실드)
- 측정 메모: 공통 봇은 모든 모듈을 내구도 55에서 정비하고 정비 뒤 최대가 55 아래면 재건축 → 모듈 하나가 약 7분 반마다 재건축되어 실제 유지비가 이론값(건설비 × 0.0004/초)의 약 2.7배. 서사판 3장(모듈 약 100개)에서 금속 수입 분당 250~310 중 정비 · 재건축이 분당 약 250이라 봇이 늘 "정비비 저축"에 묶여 거주를 못 지었음. 효율과 무관한 모듈을 늦게 정비하면 풀림 — 공통 봇 기본값을 바꿀지는 두 판 측정을 보고 정함

### `narrative` 합칠 때
- [x] 자동 합침. 서사판 캠페인 봇이 꽂음 (효율과 무관한 모듈 · 장갑 격벽 제외 = 내구도 30 아래 정비 · 최대 45 아래 재건축, 유성우 예보 방향 실드 · 포탑 자리).
  - 확인 (2026-10-25): 캠페인 봇 대비를 끈 20판이 고리 전 측정과 timeseries · summary · milestones 같음. 켠 20판 = 캠페인 총 47.4분 · 3장 준비 꼬리 없어짐 (최대 101.9 → 18.5분)

### `tycoon` 합칠 때
- [ ] 자동 합침 예상, 결과 같음 (고리 비움). 측정 메모 참고 — 타이쿤판 봇도 같은 이유로 유지비가 클 수 있음 (쓸지는 타이쿤판이 정함)

## M-48. 공통 튜토리얼 '주민 부탁' 문장 — 방 이름 위치 (2026-10-25, `main`)

**main에 넣은 것** — 문장만. 사용자 요청 2026-10-25 (서사판 13-8 준비 ② 문구 톤 확인 중 발견): 공통 튜토리얼 '주민 부탁' 단계가 "왼쪽 위 방 이름 아래에 표시됩니다"였는데 방 이름 · 사고/부탁 줄은 M-17에서 상단 가운데로 옮겼음
- `Data/Tutorial/TutorialData` '주민 부탁' 단계(12번째) 본문 · `Editor/TutorialSetup` 원본: "누가 어느 방에서 부탁했는지 **화면 위쪽** 방 이름 아래에 표시됩니다."

### `narrative` 합칠 때
- [x] 자동 합침 예상 (서사판 캠페인은 코어 기동 · 방주 안 안내를 쓰고, 같은 문장은 `TUT_ArkInterior`에서 이미 고침).
  - 확인 (2026-10-25): 자동 합침(충돌 0) · 에디터에서 에셋 문장 읽힘

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 타이쿤판이 `TutorialData`를 다시 만들었거나 고쳤으면 같은 줄만 맞춤.

## M-49. 자동 정비는 소리 없이 (2026-10-25, `main`)

**main에 넣은 것** — 사용자 피드백 2026-10-25 (서사판 13-8 플레이 확인): 정비 자동화 연구 뒤 모듈이 많아지면 자동 정비가 거의 매초 모듈을 정비해 정비 소리가 끊이지 않음 → 다른 소리가 안 들림. 결정 = **자동 정비는 소리 없이** (직접 누른 정비 · 재건축만 소리, 자동은 상태 줄 알림 그대로)
- `MaintenanceAutomation.Executing`: 자동 정비(`Tick`) · 일괄 정비(`RunBatch`)가 모듈을 처리하는 동안만 true
- `GameAudio`: `Durability.Maintained` 소리는 `Executing`이면 건너뜀 · 일괄 정비(`Performed` batch)는 한 번만 정비 소리 (자동 재건축은 원래 소리 없음)
- 시험: `ResearchTests.Automation_Executing_OnlyWhileAutoOrBatch`

### `narrative` 합칠 때
- [x] 자동 합침 예상 (`GameAudio` 구독 목록에 서사판 `CampaignFinished` 줄이 있어 근처지만 다른 줄).
  - 확인 (2026-10-25): 자동 합침(충돌 0) · EditMode 461개 통과 (서사판 시험 포함)

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 타이쿤판이 `GameAudio`의 정비 소리를 고쳤으면 그 부분만 맞춤.

## M-50. 장이 여는 레시피 · 지을 수 있는 칸 · 합성 속도 통로 (2026-10-26, `main`)

**main에 넣은 것** — 서사판 14-1 (4장 '좁아진 하늘', 사용자 결정 2026-10-26: 레시피는 장이 바로 엶 · 위기 '파편 띠' 동안 새 칸 금지 · 여우 = 합성 속도)
- `SynthesisSystem.OpensDirectly` (`Func<RecipeData, bool>`, null = 없음) · `IsOpenedDirectly(recipe)` = 자동 해금 또는 여는 쪽이 연 레시피. `IsUnlocked`(연구 확장 없을 때) · `ResearchExpansionSystem.StateOf` · `RecipePanel`이 이것으로 '해금'을 봄 (규칙 · 등급 조건은 그대로 따로) — 연 레시피는 해금 연구가 '이미 해금'으로 막힘
- `IBuildZone` (Core, `Allows(cell)`) · `StationSimulation.BuildZone` (null = 없음) · `PlacementResult.OutsideZone` — 건설(`EvaluatePlacement`) · 이동(`EvaluateMove`)은 모든 칸이 허용돼야 함, 재건축 · 합성은 같은 칸이라 막지 않음. 사유 글 "지금은 새 칸에 지을 수 없음 (모듈이 있던 칸에만)"
- `ResidentTrait.Artisan` (손재주, 맨 끝에 더함 — 개인 특성 정의는 없어 아무도 뽑히지 않음, 서사판 종족 기술이 통로로 씀) · `ResearchEffects.TraitSynthesisSpeedMultiplier` · `SynthesisSpeedMultiplier` → `SynthesisSystem.Tick`이 곱함 · `SecondsLeft(job)` · 레시피 창 시간 · 진행 표시도 반영
- 시험: `SynthesisTests.OpensDirectly_UnlocksWithoutResearch` · `SynthesisSpeed_ShortensJob` · `BuildZone_BlocksNewCells_RebuildAndMoveFollowZone`

### `narrative` 합칠 때
- [x] 자동 합침 예상. 서사판이 4장에서 채움 (장이 여는 레시피 · 파편 띠 칸 · 여우 `SP_Fox` 기술 통로 = Artisan, `SpeciesData.TechName`에 "합성 속도").
  - 확인 (2026-10-26): 자동 합침(충돌 0) · EditMode 464개 통과 (서사판 시험 포함) · 서사판 `SpeciesData.TechName`에 손재주 = "합성 속도"

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 타이쿤판은 셋 다 비워 둠 (값이 없으면 예전과 같음). 타이쿤판이 `ResidentTrait`에 값을 더했으면 순서를 맞춤 (세이브 · 에셋은 정수로 저장 — 맨 끝에 붙이기).

## M-51. 조작을 막지 않는 안내 · 합성 안내 단계 (2026-10-26, `main`)

**main에 넣은 것** — 서사판 14-1c (사용자 결정 2026-10-26: 4장에서 처음 열리는 합성을 따라 하는 짧은 안내로 — 건너뛸 수 있고 조작을 막지 않음). 기존 튜토리얼 틀은 진행 중에 조작 · 무작위 이벤트 · 노후 · 파손 타이머를 멈추고 보급을 하므로, 장 중간 안내용 설정을 더함
- `TutorialData._free` (`Free`, `SetFree`) — 켜면 `TutorialRunner`가 이벤트를 잡지 않고(`Events.Held` 그대로) · 모든 조작 허용(`Allows`) · 보급 없음 · 끝날 때 이벤트를 풀거나 미루지 않음, `StationSimulation`의 튜토리얼 틱(노후 · 파손 타이머 멈춤)도 끔. `TutorialView`는 막지 않는 안내가 끝나도 설정 "다음 새 게임에서 튜토리얼"을 건드리지 않음
- `TutorialGoal.OpenRecipes` · `PlaceSynthesis` · `StartSynthesis` (맨 끝에 더함) + `TutorialRunner.ReportSynthesis(goal)` — `RecipePanel.Open`이 창 열기, `SynthesisController.Begin(레시피)`가 위치 지정을 알림, 시작은 진행 중 · 마친 합성으로 판정. 뒤 단계에 닿으면 앞 단계까지 완료, 보고는 시간이 멈춰 있어도 바로 판정. `TutorialView` 단계 줄 3종
- 시험: `TutorialTests.FreeGuide_HoldsNothing_SynthesisStepsAdvanceOnReports`

### `narrative` 합칠 때
- [x] 자동 합침 예상. 서사판 = 장 안내(`ChapterData`) 4장 합성 안내 `TUT_Synthesis`(저장 안 함 + 막지 않음), `ChapterSystem.ReleaseEvents`도 막지 않는 안내는 이벤트를 잡지 않게.
  - 확인 (2026-10-26): 자동 합침(충돌 0) · EditMode 468개 통과 · 플레이 확인 4장 시작 → 안내 3단계 진행 · 안내 중 무작위 이벤트 그대로

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 기존 튜토리얼은 `_free` 꺼짐이라 그대로. 타이쿤판이 `TutorialGoal`에 값을 더했으면 순서를 맞춤 (에셋에 정수로 저장 — 맨 끝에 붙이기), 합성 안내가 필요하면 같은 단계를 씀.

## M-52. 여는 쪽이 있으면 자동 해금 레시피도 그쪽이 정함 · 합성 창 문구 · 창 위치 칸 (2026-10-26, `main`)

**main에 넣은 것** — 서사판 14-1c 플레이 확인 (사용자 결정 2026-10-26: 4장 합성 창에 공통 자동 해금 레시피 '연구 단지'가 같이 열림 → 6종만, 연구 단지는 뒤 장)
- `SynthesisSystem.IsOpenedDirectly` = `OpensDirectly`가 있으면 그쪽만 (자동 해금 `UnlockedByDefault`도 그쪽이 정함), 없으면 자동 해금 — M-50의 뜻을 바꿈 (규칙 고리처럼 "정하는 쪽이 있으면 그쪽")
- 합성 창을 여는 곳 문구: 버튼은 왼쪽 위 [관리] 메뉴 안 → `TutorialView` 합성 안내 줄 · `RecipePanel` 설명을 "[관리] → [합성]"으로
- `RecipePanel._windowOffset` (기본 (-150, 40) = 예전과 같음) — 서사판 씬은 (-50, 40): 왼쪽 위 안내 카드와 오른쪽 장 카드 사이 (창이 안내 카드를 가렸음)
- 시험: `SynthesisTests.OpensDirectly_UnlocksWithoutResearch`에 자동 해금이 닫히는 경우를 더함

### `narrative` 합칠 때
- [x] 자동 합침 예상. 씬 `RecipePanel._windowOffset` = (-50, 40).
  - 확인 (2026-10-26): 자동 합침(충돌 0) · 씬 값 (-50, 40) · EditMode 468개 통과

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 타이쿤판은 `OpensDirectly`를 비워 두므로 자동 해금 그대로, 창 위치 기본값도 그대로.

## M-53. 칸을 정하는 쪽의 사유 글 (2026-10-26, `main`)

**main에 넣은 것** — 서사판 14-1d (사용자 결정 2026-10-26: 4장 위기 '파편 띠' — 새 칸에 지으려 하면 고스트가 빨갛고 '파편 띠' 사유)
- `IBuildZone.Reason` (막힌 칸 사유, 비면 기본 문구) · `HudText.PlacementReason(result, zone)` — `OutsideZone`이고 사유가 있으면 그 글. 상태 줄(`StatusBar`) · 휴대 패드 건설(`PadBuild`)이 씀
- 시험: `HudTextTests.PlacementReason_ZoneReasonOnlyForOutsideZone`

### `narrative` 합칠 때
- [x] 자동 합침 예상. 서사판 파편 띠 구역이 사유를 채움.
  - 확인 (2026-10-26): 자동 합침(충돌 0) · EditMode 470개 통과 (파편 띠 시험 포함)

### `tycoon` 합칠 때
- [ ] 자동 합침 예상 (칸을 정하는 쪽이 없으면 예전과 같음).

## M-54. 진화 모듈 외형 2단계 나머지 11종 + 그리드 허브 · 궤도 미러 다시 만듦 (Unity 반영 전) (2026-10-26, `main`)

**main에 넣은 것** (tycoon에서 생성, tycoon 커밋 `eea9e29c`와 같은 파일)
- 2단계 테마 = **여가 테마파크** (사용자 결정 2026-10-26, MODELING 7-10 — 기본 = 생존 공업 · 1단계 = 발달한 미래 기술 · 2단계 = 여가 테마파크 · 3단계 미정), 몸체 = 미드나잇. 모델 11종 `SM_Evo_{Id}.fbx` + 텍스처 (Blender `Modules_Work.blend` `evo_builder`, 사용자가 한 종씩 확정):
  - 치안 본부 (푸른 등 파출소 광장) · 바이오돔 (비눗방울 돔 셋 · 도는 구름 고리) · 식량 공장 (도는 유리 드럼 둘 `SpinWheel_FoodFactoryProtein/Harvest`) · 정련 콤비나트 (작은 해 용광로 · 도는 쇳물 국자)
  - 실드 돔 (오로라 등대 · 프레넬 렌즈 실드 발생기 `Emitter*_ShieldDome`) · 요새 포대 (별 요새 · 포탑 `Head_FortressA/B`) · 방사선 차폐벽 (별자리 병풍 + 은하수 차폐 몸통) · 드론 정비창 (드론 라이트쇼 격납고)
  - 화물 환적장 (은하수 후룸라이드) · 저장 단지 (별빛 회전목마 창고) · 연구원 (별빛 데이터 미로)
- 다시 만듦 (테마 점검 뒤): 그리드 허브 v3 (번개 정원) · 궤도 미러 v3 (해바라기 정원)
- `MODELING.md` 7-10 (단계별 테마 · 2단계 이상 내부 아이디어 — 우주복 개방형 정원 · 후룸라이드 · 회전목마 직접 탑승), `.gitignore` (NamuFX 불꽃놀이 팩 제외 — 실드 패키지와 같은 정책)
- 아직 안 한 것 (2단계 Unity 반영 때 한꺼번에, tycoon TASKS): 프리팹 · `SpinWheel_` 접두사 처리 (축 = 부품 로컬 z) · 새 FX 재질 `ModuleFxMaterials` 등록 (FX_AuroraGreen/Violet · FX_FluorTeal · FX_GalaxyWater · FX_SplashMist · FX_FluorYellow/Orange/Red · FX_RefineryGlow · FX_ProteinCulture 등) · 실드 돔 오로라 장벽 · 요새 불꽃놀이 · 1층인데 칸 위로 넘는 6종 처리 (사용자 결정 대기)

### `narrative` 합칠 때
- [x] 모델 · 텍스처 · 문서만이라 자동 합침 예상. 2단계 Unity 반영이 들어온 뒤 Recipes/Setup.
  - 확인 (2026-11-01, M-54 ~ M-115 한꺼번에): 충돌 = MODELING.md 절 번호 겹침 하나 (서사판 절을 7-12 ~ 7-14로) · Recipes/Setup 돌림 (값 변화 없음, 프리팹 내부 번호 · 재생성 잡음) · 내부 템플릿은 main에서 받은 빌드 결과 그대로 (서사판이 내부 코드를 고치지 않아 다시 굽지 않음) · EditMode 486개 통과

### `tycoon` 합칠 때
- [ ] 같은 파일이 tycoon 커밋 `eea9e29c`에도 있어 자동 합침 예상. 2단계 Unity 반영 때 함께 확인.

## M-55. 2단계 위 칸 레시피 (모델 모양 그대로) + 높이 손본 3종 다시 내보냄 + 2단계 프리팹 모델 연결 (2026-10-26, `main`)

**main에 넣은 것** (tycoon에서 생성, tycoon 커밋 `03275d96`과 같은 파일 — 메뉴 · 시험은 tycoon에서 돌림)
- 높이 점검 (모델 원점 기준 맨 위 vs 칸 위 경계 = 층 수 − 0.5, StationArtBuilder는 모델을 줄이지 않고 그대로 넣어 넘치면 위층 모듈과 겹침): 1층인데 넘던 6종 중
  - 정련 콤비나트 · 요새 포대 · 융합 플랜트 = 작은 돌출(불꽃 분수 · 뿔지붕 · 돛대 · 빛 기둥)을 낮춰 칸 안으로, 다시 내보냄
  - 궤도 미러 · 실드 돔 · 그리드 허브 = **모델은 그대로, 레시피 재료를 늘려 위 칸을 얻음** (사용자 결정 2026-10-26 "A안" — 줄인 시안 · 등대 옮긴 배치는 "기존 모듈 형태에 변화가 없도록"으로 멈춤, 두 모델은 원래 모양으로 다시 내보냄)
- `RecipeSetup.cs` (공통 바닥): 궤도 미러 = 태양광 어레이 ×3 · 4×2 + 가운데 위 2×2 · 190 · 태양광 175 / 실드 돔 = 실드 매트릭스 ×2 + 센서 어레이 ×2 · `Box(2, 2, 2)` · 630 · 반경 8 · 88% · 예보 +45 · 전력 32 / 그리드 허브 = 축전 뱅크 ×2 + 배터리 ×2 · 3×2 + 가운데 위 1×2 · 180 · 7000 / 130 / 이어지는 3단계: 항성 발전망 7×2 + 위 6칸 · 550 · 태양광 210, 궤도 방어망 5×2 + 위 2×2 · 1550 · 반경 9 · 예보 +55. 수치 = BALANCE 34종 표 (칸 수 = 재료 칸 합 · 합성비 ≥ 재료 건설비 × 0.5 · 효과 15 ~ 25%)
- Recipes/Setup이 만든 파일: 레시피 5종 · 진화 모듈 19종 데이터 (2단계 모델이 생겨 통로 깊이 `_faceDepths`도 채워짐) · 프리팹 2단계 + 3단계 (2단계 = 칸 상자 대신 모델) · 2단계 텍스처 재질 `M_Evo_*_Tex` + Emission · MaskMap · 텍스처 가져오기 설정 (최대 1024). EditMode 434 통과 (tycoon)
- 아직 안 한 것 (2단계 Unity 반영 때): 새 FX 재질 슬롯 `ModuleFxMaterials` 등록 (지금은 프리팹 만들 때 "알 수 없는 재질 슬롯" 경고) · `SpinWheel_` 처리 · 오로라 장벽 · 요새 불꽃놀이 · 플레이 확인
- 세이브: 예전 저장에 이 다섯 모듈이 있으면 새 모양으로 다시 놓음 — 위 칸이 다른 모듈과 겹치면 그 모듈만 건너뜀 (불러오기 경고)

### `narrative` 합칠 때
- [x] `RecipeSetup.cs` · 데이터 · 프리팹 자동 합침 예상 (서사판이 같은 레시피를 고쳤으면 칸 · 재료만 이쪽으로). 합친 뒤 **Recipes/Setup 다시 돌림** + EditMode (`SynthesisTests` 칸 수 = 재료 칸 합).

### `tycoon` 합칠 때
- [x] (2026-10-26) 같은 파일이 tycoon 커밋 `03275d96`에 있음 (tycoon에서 메뉴 · 시험 · 칸 검사를 먼저 함).

## M-56. 2단계 Unity 반영 ① — 새 FX 재질 · 드럼 회전 · 등대 렌즈 속도 · 미드나잇 몸체 그늘 밝기 (2026-10-26, `main`)

**main에 넣은 것** (tycoon에서 생성, tycoon 커밋 `b5be0440`과 같은 파일)
- `ModuleFxMaterials` 2단계 FX 재질 9종: `FluorIce` (테두리 띠 청백 빛줄) · `EvoGlassTeal` · `EvoGlassClear` (유리) · `AuroraGreen` · `AuroraViolet` · `LightBeam` (URP Unlit 가산 양면 — 모델 FX 메시 꼭짓점 색이 검정(반짝임 위상용)이라 꼭짓점 색을 곱하는 Particles/Unlit은 안 보임) · `GalaxyWater` (반투명 남청, 큐 −1로 먼저 그려 속 빛 띠 · 별가루가 묻히지 않게) · `SplashMist` (윤기 없는 물안개) · `Mirror` (은빛 금속) → 2단계 "알 수 없는 재질 슬롯" 경고 0
- `StationArtBuilder`: 새 이름 규칙 `SpinWheel*` = 부품 로컬 z축(드럼 축)으로 초당 10° (식량 공장 유리 드럼 둘 — 테가 둘인 넓은 드럼은 `OrbitAxis`가 축을 기울게 잡아 부품 축을 씀) · 실드 돔(`Emitter_ShieldDome`)만 렌즈 드럼 + 위아래 프리즘이 한 덩어리로 초당 40° (등대 빛 두 줄기가 렌즈 드럼 Fx 자식이라 함께 돎, 다른 실드는 120 / −80 그대로)
- `ModuleTextureMaterials` **미드나잇 몸체 그늘 밝기**: 해가 모듈 뒤(+z)에서 비춰 게임 카메라 쪽 면은 그늘(평평한 환경광 0.34 · 0.27 · 0.24만) → 짙은 남색 · 은빛 2단계가 거의 검게 보임 (금속 값을 낮춰도 그대로) → 2단계 17종(`MidnightBody`) 텍스처 발광에 바탕색 × 0.5를 더함. 1단계 흰 몸체는 그대로. 발광이라 비활성 · 파손 때 ModuleView가 함께 어둡게
- Recipes/Setup 산출물: 2단계 프리팹 17종 · FBX 리맵(.meta) · 2단계 발광 텍스처 41장 · 새 FX 재질 9개

### `narrative` 합칠 때
- [x] 자동 합침 예상 (`StationArtBuilder` · `ModuleFxMaterials` · `ModuleTextureMaterials`를 서사판이 고쳤으면 해당 부분만 손으로). 합친 뒤 Recipes/Setup.

### `tycoon` 합칠 때
- [x] (2026-10-26) 같은 파일이 tycoon 커밋 `b5be0440`에 있음 (미리보기 렌더 17종 확인 · EditMode 434 통과).

## M-57. 2단계 Unity 반영 ② — 실드 돔 오로라 장벽 + 움직이는 부품 `Fx_` 자식 제자리 (2026-10-26, `main`)

**main에 넣은 것** (tycoon에서 생성, tycoon 커밋 `55be6dab`과 같은 파일)
- `AuroraBarrierFx` (새 연출 컴포넌트, `StationArtBuilder`가 실드 돔 발생기 `Emitter_ShieldDome`에 자동 배선): 운석이 실드 구면에 닿으면 `MeteorFx`가 모듈에서 이 컴포넌트를 찾아 구면 파문 대신 `Play` — 닿은 자리에 오로라 커튼(실드 구면에 붙은 조각 메시 48×12, 아래 밝은 단 초록 → 위 보라로 옅어짐 · 세로 빛살 · 가로로 흐르는 주름 · 닿은 자리 번쩍)이 0.12초에 펼쳐져 1.6초 동안 일렁이며 사라짐. 파편 불꽃 · 실드 코어 번쩍임 · `Deflected` 알림(소리)은 그대로. 재질 `M_AuroraBarrier` = 꼭짓점 색을 곱하는 가산 파티클 (HDR 0.9 — 더 세면 블룸에 하얗게 날아감). 시험 `AuroraBarrierFxTests` (구면에 붙음 · 맨 위 / 양옆 투명)
- `StationArtBuilder.PlaceModel`: 움직이는 부품 아래 `Fx_*` 자식(유리 · 빛 · 반짝임)을 부품 기준 제자리(위치 0 · 회전 0)로 — Blender 내보내기 `bake_space_transform=True`가 손자 오브젝트에 축 변환을 한 번 더 넣어 X 90° + 위치 밀림으로 들어오던 것 (사용자 발견: 식량 공장 드럼 유리 커버가 누움). 1 · 2단계 20개 (1단계 중력 거주구 링 유리 포함). MODELING 7-9
- 산출물: 프리팹 (Fx 자식 제자리 · 실드 돔 오로라 장벽), 식량 공장 통로 깊이 다시 잼, FX 재질 저장값

### `narrative` 합칠 때
- [x] `MeteorFx` 실드 빗겨냄 부분을 서사판이 고쳤으면 `AuroraBarrierFx` 분기만 손으로. 합친 뒤 Recipes/Setup + EditMode.

### `tycoon` 합칠 때
- [x] (2026-10-26) 같은 파일이 tycoon 커밋 `55be6dab`에 있음 (EditMode 438 통과, 오로라 장벽은 정지 화면으로 확인 — 플레이 확인은 2단계 반영 ④).

## M-58. 2단계 Unity 반영 ③ ④ — 요새 포대 별자리 불꽃놀이 · 실드 돔 오로라 구면 파문 다시 만듦 (2026-10-26, `main`)

**main에 넣은 것** (tycoon에서 생성, tycoon 커밋 `b290798b`와 같은 파일)
- `FireworkFx` (새 연출 컴포넌트, `StationArtBuilder`가 `SM_Evo_Fortress` 모델에 자동 배선): 포탑 요격 때 `MeteorFx.Intercept`가 이 컴포넌트를 찾으면 공중 폭발 대신 `Burst` — 빛 점이 꼬리를 끌며 별자리 별 자리로 퍼져 반짝이고 별을 잇는 빛줄이 차례로 그어진 뒤 불티처럼 내려앉음 (2.3초, 면은 카메라를 향하고 위쪽 = 월드 위). 별자리 5종(북두칠성 · 카시오페이아 · 오리온 · 북십자 · 전갈자리) 무작위, 바로 앞과 같은 것은 피함 (사용자 요청). 뒤 능보 박격포대(포구 = 모델 (0, 0.05, 1) · (2, 0.05, 1))에서 가동 중 평균 22초마다 포탄이 올라가 별자리 또는 둥근 불꽃 (`Launch` — 확인용으로 직접 불러도 됨). `Exploded` 알림(소리)은 그대로
- 재질 `M_FireworkSpark` (둥근 빛 점) · `M_FireworkLine` + `T_SoftBand` (가로질러서만 부드러운 띠 — 별자리 선 · 입자 꼬리). 불꽃놀이 팩(NamuFX, git 제외)은 직접 쓰지 않음 — 프리팹이 반복 발사기 · 모듈의 10배 크기라 같은 모양을 코드로 만들어 팩 없는 PC에서도 동작
- `AuroraBarrierFx` 다시 만듦 (M-57의 구면 조각 커튼 → 사용자 "잡초 느낌", 평면 원 → "진짜 원, 기존 실드처럼 구형으로"): 파란 구면 파문 대신 실드 구 전체가 오로라로 — 닿은 자리에서 구면을 따라 퍼지고(0.9초) 기존 파문처럼 0.96 → 1.04배로 부풀며 사라짐(1.6초), 구를 가로로 감싸 흐르는 오로라 띠 셋, 앞면 윤곽이 밝고 가운데는 비침 (꼭짓점 색을 매 프레임 카메라 방향으로 칠함, 뒷면 감춤). `MeteorFx`는 실드 돔이면 `Ripple` 대신 `AuroraBarrierFx.Play` + 파편 불꽃
- 시험 `FireworkFxTests` 4개 (별자리 자료 · 카메라를 향한 배치) · `AuroraBarrierFxTests` 4개 (단위 구 · 닿은 자리부터 퍼짐 · 윤곽 밝고 뒷면 감춤)

### `narrative` 합칠 때
- [x] `MeteorFx` 요격 · 빗겨냄 분기를 서사판이 고쳤으면 `FireworkFx` · `AuroraBarrierFx` 분기만 손으로. 합친 뒤 Recipes/Setup + EditMode.

### `tycoon` 합칠 때
- [x] (2026-10-26) 같은 파일이 tycoon 커밋 `b290798b`에 있음 — EditMode 442 통과, 플레이 확인 (프리팹을 임시로 띄워 별자리 불꽃 무작위 · 박격포대 · 오로라 구면 파문 재생 캡처, 도는 부품 축 · 속도 측정). 실제 판에서 합성한 실드 돔 · 요새 포대로 운석이 오는 장면은 아직.

## M-59. 모듈 확인 세이브 단계별 구획 (2026-10-26, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `eaceb0a6`과 같은 파일)
- `ModuleCheckSave` (M-26 `SpaceStation/Module Check`): 배치 설정 추가 — 메뉴 `SpaceStation/Module Check 배치/단계별 구획 (기본 · 1 · 2 · 3 · 4단계)` · `한데 모음 (예전 방식)` (체크 표시, `EditorPrefs`에 기억, 기본 = 단계별 구획). 단계별 구획 = 같은 단계 모듈끼리 모임: 기본 = 코어 둘레 · 1단계 = 화면 왼쪽(−x +z) · 2단계 = 오른쪽(+x −z) · 3단계 = 안쪽(+x +z) · 4단계 = 3단계 너머 · 보조 생산 = 기본 구획 앞 (기본 게임 카메라 기준). 단계 = 결과로 만드는 레시피의 `Stage` (기본 모듈 0). 구획 중심 = 방향 × (기본 구획 반지름 + 그 구획 반지름, 바닥 면적으로 어림), 자리 후보는 구획 중심에서 가까운 순이고 기존 덩어리에 면이 닿는 자리만이라 모두 코어에 연결. `Write(slot, confirm)`은 지금 설정, `Write(slot, confirm, layout)`으로 직접 고를 수 있음

### `narrative` · `tycoon` 합칠 때
- [ ] 편집기 도구만이라 자동 합침 예상. tycoon은 같은 파일 (`eaceb0a6`, 임시 폴더에 만들어 83종 모두 배치 확인).

## M-60. 진화 모델 일렁거림 고침 — FBX 가져오기 후처리 `EvoFxDepthOffset` (2026-10-27, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `1eae392c`와 같은 파일)
- 사용자 점검: 1단계 뚜껑(유리) · 중력 거주구 링 위 · 융합 발전소 플라즈마 아래 바닥이 일렁거림. 원인 = `evo_builder`가 유리 · 창 · 형광 빛줄 · 반짝임(`Emblem_Fx_*`, 부품 아래 `Fx_*`) 면을 몸체 면과 같은 평면(0mm)에 겹쳐 둔 곳이 진화 모델 거의 전부에 수천 개 (투명 유리는 깊이를 안 써서 같은 깊이 불투명 몸체와 화소마다 경쟁)
- `Scripts/Editor/EvoFxDepthOffset.cs` (AssetPostprocessor, `Art/Models/Modules/SM_Evo_*.fbx`만): 같은 평면(0.3mm 안)에서 넓이 있게 겹친 삼각형 짝을 찾아 우선순위가 높은 쪽(반짝임 3 > 투명 2 > 그 밖 연출 1 > 몸체 0)을 평평한 덩어리째 법선 방향으로 1.7mm × 순위 차이만큼 띄움 (같은 순위는 재질 이름 순 0.9mm), 띄운 면이 다른 층에 새로 걸리면 거리를 바꿔 3번 + 작게 2번 되풀이. 등을 맞댄 불투명 면끼리는 그대로. 남는 것은 0.05 ~ 0.3mm 근접 짝 149개 (32비트 깊이라 안 깜빡임). `CountOverlaps`로 남은 짝을 셀 수 있음
- 모델 파일 · 프리팹은 그대로 (가져오기 결과만 바뀜 — 다른 PC도 가져오면 같아짐). MODELING 7-9: 앞으로 Blender에서 연출 면은 몸체에서 2mm 이상 띄움
- FX 유리 재질 몇 개는 URP가 다시 저장한 값

### `narrative` 합칠 때
- [x] 자동 합침 예상. 합친 뒤 Unity가 진화 모델을 다시 가져옴 (몇 분).

### `tycoon` 합칠 때
- [x] (2026-10-27) 같은 파일이 tycoon 커밋 `1eae392c`에 있음 (40개 다시 가져옴 · EditMode 442 통과 · 렌더 확인).

## M-61. 2단계 후속 ② — 플라즈마 · 오로라 커튼 · 은하수 물 · 궤도 미러 빛기둥 (2026-10-27, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `0199785f`와 같은 파일)
- 셰이더 (`Art/Shaders`, HLSL — 기존 Twinkle · ShieldShell과 같은 방식, UV 없는 진화 FX 메시라 물체 공간 위치로 잡음): `StationNoise.hlsl` (공용 값 잡음) · `Plasma` (흐르는 소용돌이 · 빛 실 · 맥동, 가산) · `AuroraCurtain` (꼭짓점 너울 · 아랫단 밝고 위로 옅게 · 세로 빛살, 가산 양면, `_Center` · `_BaseY` · `_Height`) · `GalaxyWater` (흐르는 물결 · 반짝이는 별 · 물빛, 삼면 투영) · `LightShaft` (LineRenderer용 빛기둥: 가운데만 밝게 · 흐르는 알갱이 · 양끝 스며듦). 모두 `_BaseColor`를 곱해 ModuleView 상태(비활성 · 파손)에 따라 어두워짐
- `ModuleFxMaterials`: `PlasmaBlue` · `PlasmaViolet` · `AuroraCurtainGreen` · `AuroraCurtainViolet` · `LightShaft` · `Hidden`(빈 슬롯), `GalaxyWater`는 새 셰이더로
- `StationArtBuilder.FxOverrides` (모델마다 다른 슬롯 재질): 실드 돔 FX_AuroraGreen/Violet → 커튼 셰이더 (차폐벽 · 환적장 은하수 띠는 그대로), 융합 발전소 · 융합 플랜트 FX_FusionPlasma → 플라즈마 (기본 핵융합로는 그대로), 궤도 미러 FX_LightBeam → Hidden. 이미 다른 재질로 리맵돼 있어도 바꿈
- `LightBeamFx` (새 연출 컴포넌트, 궤도 미러에 자동 배선): 모델 빛줄기 메시를 이어진 덩어리로 나눠 거울 → 수신기 끝점 16쌍을 찾아(끝이 몰리는 쪽 = 수신기) 카메라를 향한 넓은 띠로 그림, 비활성이면 옅어짐 · 파손이면 깜빡임
- 프리팹 · 재질 산출물

### `narrative` 합칠 때
- [x] 자동 합침 예상. 합친 뒤 Recipes/Setup.

### `tycoon` 합칠 때
- [x] (2026-10-27) 같은 파일이 tycoon 커밋 `0199785f`에 있음 (플레이 캡처로 확인).

## M-62. 2단계 후속 ③ — 열차 별빛 가루 · 정련 불꽃 분수 · 드론 라이트 쇼 · 요새 폭죽 자주 (2026-10-27, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `1746b927`과 같은 파일)
- `SparkEmitterFx` (새 연출 컴포넌트, 런타임에 입자 묶음을 만듦): StarSmoke = 대형 토러스 기관차 굴뚝에서 0.4초마다 뭉텅 뿜어져 흩어지며 반짝이다 사라지는 별빛 가루 (월드 공간 — 달리는 열차 뒤로 꼬리), SparkFountain = 정련 콤비나트 돔 꼭대기 배출구에서 열 갈래로 낮게 솟아 돔 둘레로 흘러내리는 금빛 불꽃. 가동 중에만 뿜고 고스트에서는 안 만듦
- `DroneShowFx` (드론 정비창 옥상): 빛 점 드론 서른이 별 → 왕관 고리 → 하트 → 은하 소용돌이 → 물결 대형을 차례로 이룸 (잇는 선 없음, 대형 위쪽이 카메라 반대편, 비활성이면 멈춰 어두워짐) + `DroneShowFxTests`
- `FireworkFx`: 박격포대 평균 22초 → 4.5초 (좌우 번갈아 · 넷에 하나는 양쪽 연발 · 포구 불빛), 터짐 = 별자리 · 국화 · 고리 · 버들 넷 중 무작위
- `EvoBakedFxStrip` (가져오기 후처리, `EvoFxDepthOffset`이 먼저 부름 — GetVersion 8): Blender에 멈춘 입자로 구운 열차 별 연기 · 정련 분수 · 드론 무리(잇는 빛줄 포함)를 FBX 가져올 때 지움. Blender 원본은 그대로
- `StationArtBuilder.PlaceModel`: 위 셋 자동 배선 (방출구 위치 = Blender 굴뚝 · 배출구 · 드론 무리 원점), 요새 `_showInterval` 4.5
- MODELING.md 7-9 아래 "멈춘 입자로 구운 연출 → Unity 움직이는 연출" 한 줄
- 프리팹 · 재질 산출물

### `narrative` 합칠 때
- [x] 자동 합침 예상. 합친 뒤 Recipes/Setup (FBX는 후처리 버전이 올라 다시 가져옴).

### `tycoon` 합칠 때
- [x] (2026-10-27) 같은 파일이 tycoon 커밋 `1746b927`에 있음 (EditMode 444 통과 · 플레이 캡처로 확인).

## M-63. 2단계 후속 ④ — 치안 본부 순찰차 추진 불꽃 · 출동, 화물 환적장 보트 운행 · 입자 물보라 (2026-10-27, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `8e64a9f9`와 같은 파일)
- 모델 (Blender `Modules_Work.blend` 같이): 구운 본체에서 움직일 조각만 떼어 부품으로 (본체 텍스처 공유, 다시 굽지 않음)
  - `SM_Evo_SecurityHQ`: 광장 순찰차 둘 → `PatrolCar_SecurityHQ1 · 2` (+ 빛 `Fx_SecurityHQCar1 · 2`). `build_security_hq`도 다음부터 부품으로 만듦
  - `SM_Evo_CargoTransfer`: 화물 보트 템플릿 셋 → `FlumeBoat_CargoTransfer1~3` (+ `Fx_CargoTransferBoat1~3`, 원점 = 보트 가운데 · 앞 +x), 나머지 구운 보트 · 고정 큰 물보라 연출 메시는 지움 (`evo_builder`에 `cargo_flume_split()` — 확정 뒤 부름)
- `PatrolCarFx` (순찰차마다 자동 배선): 합성 고리와 같은 추진 불꽃 (재질 `Synthesis/M_Synth_Particle`, 없으면 `M_FireworkSpark`) + 떠서 출렁임, 가동 중 가끔 출동 (경광등 → 떠오름 → 차 앞쪽으로 날아가 사라짐 → 돌아와 내려앉음) + `PatrolCarFxTests`
- `FlumeRideFx` (환적장 자동 배선): 보트 여섯이 물길 한 바퀴 (빌더가 Blender와 같은 캣멀-롬 물길을 계산해 넣음) — 체인 리프트 일정 · 낙하 가속 · 평지 감속, 낙하 바닥에서 입자 물보라 + 물결 고리 + `FlumeRideFxTests`
- `ModuleFxMaterials`: `Ripple` (가산 + 고리 텍스처 `T_SoftRing.png`)
- `FireworkFx` · 새 입자들: 속도를 안 준 Emit(섬광 등)이 기본 속도 5로 날아가던 것 고침 (`startSpeed = 0`)
- MODELING.md 7-9 아래 "구운 본체에서 움직일 조각 떼어 내기" 주의 셋
- 프리팹 산출물

### `narrative` 합칠 때
- [x] 자동 합침 예상 (.blend는 바이너리 — 서사판에서 Modules_Work.blend를 따로 고쳤으면 충돌, 이쪽을 받음). 합친 뒤 Recipes/Setup.

### `tycoon` 합칠 때
- [x] (2026-10-27) 같은 파일이 tycoon 커밋 `8e64a9f9`에 있음 (EditMode 446 통과 · 플레이 캡처로 확인).

## M-64. 유리 멍울 고침 · 유리 거의 투명 · 그리드 허브 번개 (2026-10-27, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `4e453a32`와 같은 파일)
- 셰이더 `Art/Shaders/Glass.shader` (`SpaceStation/Glass`): 모든 유리 재질(`ModuleFxMaterials.Glass` — FarmGlass · EvoGlass · EvoGlassTeal · EvoGlassClear · ShieldSail · IceChunk · SplashMist)을 URP Lit에서 바꿈.
  양면 그대로 + 뒷면은 법선을 뒤집어 앞면처럼 비춤 (URP Lit 양면은 안 뒤집어서 껍질 안쪽 뒷면이 프레넬 최대로 하늘을 비춰 뿌연 흰 뭉치 = 사용자 "멍울"),
  반사 보존 (바탕색만 알파만큼, 해 반짝임 · 하늘 반사는 그대로), `_Reflection` = 하늘 반사 · 주변광 세기. 한 장짜리 유리가 14곳이라 앞면만 그리기(Cull Back)는 안 씀.
- 유리 값 (사용자 "유리가 있다는 정도만"): 바탕색 알파 0.01~0.04 · 발광 0 (실드 매트릭스만 아주 옅게) · 하늘 반사 0.5~0.7
- `LightningFx` (그리드 허브 자동 배선): 탑 에너지 구 → 번개 나무 여섯 · 이웃 나무끼리 치는 번개 (가운데 점 나누기 갈래 · 번쩍임 · 흐르는 전류 덩이 · 잔가지 · 불티 · 구 둘레 지직거리는 덩굴) + `LightningFxTests`.
  구운 번개 줄은 `EvoBakedFxStrip` 규칙으로 지움 (`EvoFxDepthOffset` GetVersion 9 → 모델 다시 가져옴)
- 재질 · 프리팹 산출물

### `narrative` 합칠 때
- [x] 자동 합침 예상. 합친 뒤 Recipes/Setup (유리 재질은 `ModuleFxMaterials.Get`이 새 셰이더 · 값으로 다시 씀).

### `tycoon` 합칠 때
- [x] (2026-10-27) 같은 파일이 tycoon 커밋 `4e453a32`에 있음 (EditMode 447 통과 · 플레이 캡처로 확인).

## M-65. 3단계 첫 모듈 궤도 도시 외형 (2026-10-27, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `a8e345d0`와 같은 파일)
- 3단계 테마 · 몸체 색 결정 (사용자 2026-10-27, MODELING 7-10): **살아 있는 행성 정원 + 빛과 수정** (유리 없이 바깥에 숲 · 물 · 동물, 수정 · 프리즘이 빛을 다룸 — 지구급 상징 모듈에서 프리즘 = 태양), 몸체 = **진주 · 금** (`evo_builder` `S3_STYLES` · 재질 EVO_S3*)
- `SM_Evo_OrbitalCity.fbx` + 텍스처 (`Textures/Evo_OrbitalCity`): 알이 깨어난 정원 섬 도시 (고리 강 · 언덕 마을 · 폭포 · 수정 나무가 받친 프리즘), 도는 부품 `SpinDish_OrbitalCityTrain` (궤도열차) · `SpinDish_OrbitalCityHalo` (기운 무지개 고리 + 수정 조각, FX만)
- Blender `Modules_Work.blend` (`evo_builder`에 3단계 구역 + `build_orbital_city`), MODELING 7-10 표
- **아직 프리팹에 안 씀** — 3단계 Unity 반영(FX_Prism · FX_FluorGold · FX_Rainbow0~6 재질 · 물 · 프리즘 빛)은 3단계를 다 만든 뒤 한꺼번에. 그 전에 Recipes/Setup을 돌리면 궤도 도시가 모델로 바뀌고 이 FX 슬롯은 "알 수 없는 재질" 경고가 남

### `narrative` 합칠 때
- [x] 자동 합침 예상 (.blend는 바이너리 — 이쪽을 받음).

### `tycoon` 합칠 때
- [x] (2026-10-27) 같은 파일이 tycoon 커밋 `a8e345d0`에 있음.

## M-66. 3단계 바이오스피어 외형 · 물 · 구름 · 빗줄기 · 무지개 · 수정 따로 재질 (2026-10-27, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `a97ad3d9`와 같은 파일)
- `SM_Evo_Biosphere.fbx` + 텍스처 (`Textures/Evo_Biosphere`): **물의 순환 고리** (사용자 B안 — 3단계 = 자연의 아름다움 예찬) — 고리 땅 · 계단 논밭 다섯 단 · 연꽃 호수 · 물길 셋 · 진주 아치 셋이 받친 하늘 호수 → 폭포 기둥 · 무지개 · 프리즘, 도는 부품 `SpinDish_BiosphereClouds` (새, 따로 구움) + `Fx_BiosphereClouds` (구름 · 빗줄기)
- **3단계 따로 재질 규칙** (사용자 2026-10-27, MODELING 7-10): 물 `FX_PureWater` · 떨어지는 물 `FX_Falls` · 구름 · 물안개 `FX_Cloud` · 빗줄기 `FX_Rain` · 무지개 `FX_Rainbow0~6` · 프리즘 `FX_Prism`은 몸체 텍스처에 굽지 않고 FX 부품 재질 칸으로 (`evo_builder` `s3_fx_mats`)
- `SM_Evo_OrbitalCity.fbx` + 텍스처 다시 내보냄: 강 · 개울 · 호수 → `FX_PureWater`, 폭포 → `FX_Falls` (몸체 텍스처에서 물이 빠짐)
- Blender `Modules_Work.blend` (`evo_builder` 3단계 구역에 `_s3_*` 도우미 · `build_biosphere`), MODELING 7-10
- **아직 프리팹에 안 씀** — 3단계 Unity 반영 때 ModuleFxMaterials에 위 FX 재질을 더함 (그 전에 Recipes/Setup을 돌리면 이 FX 슬롯에 "알 수 없는 재질" 경고)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (.blend는 바이너리 — 이쪽을 받음).

### `tycoon` 합칠 때
- [x] (2026-10-27) 같은 파일이 tycoon 커밋 `a97ad3d9`에 있음 (TASKS.md는 브랜치마다 따로라 안 옮김).

## M-67. 3단계 항성 발전망 외형 (꿀벌 정원) · 3단계 디테일 올림 (2026-10-27, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `c3059229`와 같은 파일)
- `SM_Evo_StellarGrid.fbx` + 텍스처 (`Textures/Evo_StellarGrid`): **꿀벌 정원** (사용자 C안) — 바닥 7×2 + 위 2×2 (등나무 꽃 정자: 진주 갈비대 돔 · 보라 꽃송이 커튼 · 수정 꽃송이 · 꿀 샘) · 1×2 (꿀 언덕: 계단처럼 솟은 육각 기둥 · 빛나는 꿀 칸 · 벌집 입구 · 여왕 수정), 사이 들꽃 초원 · 꿀벌 물터 · 해바라기 무리 · 라벤더 이랑
- 꿀벌 20마리 `BeeSwarm_StellarGrid` (귀여운 2등신, 얼굴 · 줄무늬 = 손그림 텍스처 재질 `FX_Bee` + `T_Bee_BaseColor.png`, 굽지 않음) + `Fx_StellarGridBees` (수정 날개 · 빛 꽃가루 공)
- **3단계 폴리 한도 = 최대 15만** (사용자 2026-10-27, MODELING 7-10) — 궤도 도시 (8.0만: 강가 등불 · 작은 진주 배 · 창가 꽃상자 · 옹벽 꽃 테두리) · 바이오스피어 (9.1만) 잎 덩이 둥글게 다시 내보냄, 항성 발전망 11.4만
- **모듈 속 생물 얼굴 = 텍스처** 규칙 (MODELING 7-10), Blender `Modules_Work.blend` (`evo_builder`에 `build_stellar_grid` · 3단계 공용 도우미 `rrect` · `_s3_base` · `_lathe` · `_oval` · `_s3_bee` · `bee_tex` · `_bee_uv`)
- **아직 프리팹에 안 씀** — 3단계 Unity 반영 때 ModuleFxMaterials에 FX_Bee (T_Bee 텍스처) 추가, 꿀벌이 고리 길을 따라 나는 FX 스크립트

### `narrative` 합칠 때
- [x] 자동 합침 예상 (.blend는 바이너리 — 이쪽을 받음).

### `tycoon` 합칠 때
- [x] (2026-10-27) 같은 파일이 tycoon 커밋 `c3059229`에 있음 (TASKS.md는 브랜치마다 따로라 안 옮김).

## M-68. 3단계 궤도 방어망 외형 (등대 곶 해안) · 네 모듈 동물 부품 · 진화 모델 가져오기 느려짐 고침 (2026-10-27, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `c228b8e6` · `bab24594`와 같은 파일)
- `SM_Evo_OrbitalDefense.fbx` + 텍스처 (`Textures/Evo_OrbitalDefense`, 갈매기 부품 `Evo_OrbitalDefense_Gulls`): **등대 곶 해안** (사용자 C안) — 지층 곶 · 진주 등대 (도는 빛줄기 `SpinDish_OrbitalDefenseBeam` FX만 · 도는 갈매기 `SpinDish_OrbitalDefenseGulls`) · 오로라 커튼 셋 `Fx_OrbitalDefenseAurora1~3` (재질 FX_AuroraGreen · FX_AuroraViolet = 실드 돔과 같은 오로라, UV u = 길이 · v = 아래→위) · 산호 방파제 · 수정 부표 포대 · 모래 해변 · 바다 동굴 둘 (굽은 굴을 층마다 불리언으로 파냄, 굴 안 벽 재질 `EVO_CaveR1~3` · `EVO_CaveS1~3`은 몸체 텍스처에 구움)
- 궤도 도시 · 바이오스피어 · 항성 발전망 다시 내보냄: **동물을 한 마리씩 따로 부품** (`Critter_<모듈>_<번호>_<종류>`, 원점 = 그 동물 자리, 실제 메시 겹침 0) — 얼굴 · 등딱지 · 점박이 무늬 = 공용 손그림 텍스처 `Textures/Evo_Critters/T_Critters_BaseColor.png` (재질 `FX_Critters`, 굽지 않음)
- `EvoFxDepthOffset` (진화 모델 가져오기 후처리) 느려짐 고침: 아주 작은 삼각형은 `normalized`가 0이라 같은 평면 칸 하나에 몰려 짝이 될 수 없는데도 서로 비교만 수십억 번 → 법선 0 면은 칸에 넣지 않음 (결과 같음, GetVersion 그대로). 궤도 도시 가져오기 13분 → 6초 (Unity 시작 화면에서 멈춘 것처럼 보였음)
- MODELING 5 (불리언 잘린 면 재질 = TRANSFER + 번호마다 다른 임시 재질 · 자연 동굴은 굴 덩어리를 층마다 불리언으로), Blender `Modules_Work.blend` (`evo_builder`에 `build_orbital_defense` · 동물 `cr_*` · `CritterSet` · `cr_check`)
- **아직 프리팹에 안 씀** — 3단계 Unity 반영 때 ModuleFxMaterials에 FX_Critters (T_Critters 텍스처) · FX_Beam · FX_AuroraGreen/Violet (궤도 방어망) 추가, 오로라 커튼이 일렁이게 (실드 돔도), 동물 움직임 (제자리 활동 범위 + 서로 밀어내는 간격)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (.blend는 바이너리 — 이쪽을 받음). `EvoFxDepthOffset.cs`는 한 곳 (칸에 넣기 전 법선 0 면 건너뜀)만 바뀜.

### `tycoon` 합칠 때
- [x] (2026-10-27) 같은 파일이 tycoon 커밋 `c228b8e6` · `bab24594`에 있음 (TASKS.md는 브랜치마다 따로라 안 옮김).

## M-69. 3단계 수리 사령부 외형 (반딧불 고목 치유소) (2026-10-27, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `1a1817d7`과 같은 파일)
- `SM_Evo_RepairCommand.fbx` + 텍스처 (`Textures/Evo_RepairCommand`): **반딧불 고목 치유소** (사용자 A안 — 수리 = 돌봄 · 치유, 드론 쇼 = 반딧불 드론 떼, 비상 대응 = 금빛 경종 · 빛 수정 등대). 뒤 3×2 (2층) = 금빛 이음 (킨츠기) 진주 껍질 고목 · 줄기 앞 아치 문간 나무 구멍 공방 둘 · 나무집 관제실 (지붕 위 금빛 경종) · 도르래 구조 바구니, 앞 한 줄 (1층) = 치유의 샘 연못 · 돌봄 오두막 · 빛 버섯
- 도는 부품 `SpinDish_RepairCommandFireflies` (반딧불 드론 떼, FX만 — 굽지 않음), 동물 19마리 `Critter_RepairCommand_*` (FX_Critters)
- Blender `Modules_Work.blend` (`evo_builder`에 `build_repair_command` · `_rc_tube` (굵기가 부드럽게 줄어드는 관) · `_rc_firefly` · `_rc_door`)
- **아직 프리팹에 안 씀** — 3단계 Unity 반영 때 반딧불 드론 떼가 돌며 별 · 하트 대형 (드론 정비창 DroneShowFx처럼), 동물 움직임

### `narrative` 합칠 때
- [x] 자동 합침 예상 (.blend는 바이너리 — 이쪽을 받음).

### `tycoon` 합칠 때
- [x] (2026-10-27) 같은 파일이 tycoon 커밋 `1a1817d7`에 있음 (TASKS.md는 브랜치마다 따로라 안 옮김).

## M-70. 3단계 궤도 항만 외형 (진주 조개 항구 · 인어 왕국의 항구) (2026-10-28, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `9bc8cdba`과 같은 파일)
- `SM_Evo_OrbitalPort.fbx` + 텍스처 (`Textures/Evo_OrbitalPort`): **진주 조개 항구 · 인어 왕국의 항구** (사용자 C안 + "살짝 판타지풍, 인어 왕국의 항구 느낌" — 사람 모양 인어 없이 궁전 · 해마 · 꼬리 분수 · 삼지창 · 왕관으로). 7×2 · 1층. 왼쪽 = 산호 섬 위 진주 조개 궁전 (조개 돔 본관 · 소라 첨탑 넷 · 큰 계단 · 삼지창 문 · 인어 꼬리 분수), 가운데 = 석호 위 해마 회전목마, 오른쪽 = 열린 큰 진주 조개 부두 셋 · 진주 잔교 · 산호 기중기 · 앵무조개 나선 창고, 앞 진주 모래 해변 · 뒤 산호 방파제와 바다 문 · 물속 산호초
- 도는 부품 둘 (따로 굽는 텍스처, 원점 = 받침 가운데 (3, 0, 0.45)): `SpinDish_OrbitalPortCarousel` (해마 넷 민트 · 분홍 · 금 · 연보라 + 진주 조개 저장 칸 넷, 저장 단지 회전목마의 다음) + `Fx_OrbitalPortCarousel`, `SpinDish_OrbitalPortBoats` (해마가 끄는 가리비 배 넷, 환적장 후룸 보트의 다음) + `Fx_OrbitalPortBoats`. 동물 11마리 `Critter_OrbitalPort_*` (FX_Critters)
- Blender `Modules_Work.blend` (`evo_builder`에 `build_orbital_port` · `_po_fan` (가리비 껍데기) · `_po_clam` (열린 조개 + 같은 모양 진주층) · `_po_conch` · `_po_crown` · `_po_seahorse` · `_po_nautilus`)
- **아직 프리팹에 안 씀** — 3단계 Unity 반영 때 회전목마가 돌고 배가 그 둘레를 돌기, 분수 물방울 · 조개 속 진주 빛, 동물 움직임

### `narrative` 합칠 때
- [x] 자동 합침 예상 (.blend는 바이너리 — 이쪽을 받음).

### `tycoon` 합칠 때
- [x] (2026-10-28) 같은 파일이 tycoon 커밋 `9bc8cdba`에 있음 (TASKS.md는 브랜치마다 따로라 안 옮김).

## M-71. 3단계 AI 중추 외형 (수정 뇌 미로 정원) · 진화 모델 가져오기 느려짐 고침 (2026-10-28, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `20c348df`과 같은 파일)
- `SM_Evo_AICore.fbx` + 텍스처 (`Textures/Evo_AICore`): **수정 뇌 미로 정원** (사용자 A안, "연구와 운영 자동화가 하나의 두뇌로"). 4×2에서 뒤 오른쪽 한 칸이 빠진 7칸 · 1층. 위에서 보면 정원 전체가 뇌 — 앞 · 뒤 두 반구 꽃 생울타리 미로 (뇌 주름처럼 구불구불), 고랑에 빛 신경 (앞 = 연구 보라, 뒤 = 자동화 금), 가운데 큰길 끝 장미 아치 문 · 드론 둥지에서 오는 두 빛이 가운데 진주 유리 돔 정자 속 수정 뇌에서 만남. 오른쪽 앞 칸 = 정원 손질 드론 둥지 · 유리 온실 · 자동 꽃밭
- 도는 부품 `SpinDish_AICoreThoughts` (생각 고리 — 금빛 고리 · 떠다니는 펼친 책 넷, 따로 굽는 텍스처) + `Fx_AICoreThoughts` (수정 조각 · 보라 빛 구슬), 동물 13마리 `Critter_AICore_*` (FX_Critters, 부엉이 · 고슴도치 새로)
- `Scripts/Editor/EvoFxDepthOffset.cs`: 같은 평면 짝 찾기에서 짝이 5만 넘는 칸은 칸 안 법선이 모두 같을 때 평면 격자 (`PlaneGrid`)로 테두리 상자가 닿는 삼각형끼리만 비교 — 결과 같음 (정점 해시 확인, GetVersion 9 그대로 → 다시 가져오기 없음). AI 중추 가져오기 247 → 5.4초, 궤도 방어망 59 → 7.6초
- Blender `Modules_Work.blend` (`evo_builder`에 `build_ai_core` · `_ai_field` / `_ai_iso_lines` (반구 안쪽 거리 + noise 등고선 = 주름 미로) · `_ai_hedge` · `_ai_brain` · `_ai_drone` · `cr_owl` · `cr_hedgehog`). 원래부터 zstd 압축 저장 (크기 = 모델 자체, 50MB 넘어 GitHub 경고만 — 100MB 넘을 것 같으면 끝난 모듈을 다른 .blend로)
- **아직 프리팹에 안 씀** — 3단계 Unity 반영 때 생각 고리 돌기, 빛 신경 흐름 · 시냅스 깜빡임, 수정 뇌 맥박 빛, 드론 날기, 동물 움직임

### `narrative` 합칠 때
- [x] 자동 합침 예상 (.blend는 바이너리 — 이쪽을 받음). `EvoFxDepthOffset.cs`를 그쪽에서 고쳤으면 `PlaneGrid` 부분만 손으로 합침.

### `tycoon` 합칠 때
- [x] (2026-10-28) 같은 파일이 tycoon 커밋 `20c348df`에 있음 (TASKS.md는 브랜치마다 따로라 안 옮김).

## M-72. 4단계 심우주 통신기지 외형 (은하수 천문 언덕) · 4단계 테마 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `1fbbc8be`과 같은 파일)
- **4단계 테마 = 우주 · 별빛** (사용자 2026-10-28), 몸체 색 = **성운 남보라 · 은** (월장석 은빛과 비교해 고름). evo_builder `S4_STYLES` · `s4_style` (재질 EVO_S4Deck · Wall · Low · Trim) · `_s4_base` (남보라 아랫단 · 하늘빛 줄 · 밤 잔디) · `_s4_badge` (별 넷). 밤하늘은 몸체 색보다 풍경 (밤 잔디 · 은하수 빛 강 · 별)으로 — 2단계 미드나잇과 겹치지 않게
- `SM_Evo_DeepSpaceComm.fbx` + 텍스처 (`Textures/Evo_DeepSpaceComm`): **은하수 천문 언덕** (사용자 B안). 1×3 · 1층. 밤 언덕 능선 위 천문대 돔 셋 (통신 중계소 셋을 한 배열로 — 틈으로 망원경이 하늘을 봄, 은빛 갈비 · 셔터 · 발코니) + 하늘빛 신호 호 · 신호 고리, 뒤 능선 소형 전파 접시 넷 (같은 하늘을 보는 배열) + 빛 케이블, S자 은하수 빛 강 · 은빛 아치 다리, 별똥별 아치 · 별자리 광장 · 초승달 벤치
- 도는 부품 `SpinDish_DeepSpaceCommDome` (가운데 돔 껍데기 + 망원경, 따로 굽는 텍스처) + `Fx_DeepSpaceCommDome` (렌즈), 동물 9마리 `Critter_DeepSpaceComm_*` (FX_Critters)
- Blender `Modules_Work.blend` (`evo_builder`에 `build_deep_space_comm` · `_ds_dome` (틈 방향 기준 좌표의 두께 있는 돔 — 틈 가장자리가 반듯함) · `_ds_dome_trim` · `_ds_slab` · `_ds_dish` · `_ds_drape` (언덕 위에 덮는 띠) · `_ds_spline` · `_ds_lantern` · `_ds_star`)
- **아직 프리팹에 안 씀** — Unity 반영 때 가운데 돔 돌기, 신호 고리 · 은하수 연출, 짙은 몸체 발광 보정 (2단계처럼), FX_GalaxyWater · FX_TelescopeLens · FX_FluorCyan 재질

### `narrative` 합칠 때
- [x] 자동 합침 예상 (.blend는 바이너리 — 이쪽을 받음).

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `1fbbc8be`에 있음 (TASKS.md는 브랜치마다 따로라 안 옮김).

## M-73. 3 · 4단계 Unity 반영 ① — FX 재질 · 도는 부품 속도 · 몸체 그늘 밝기 · 가져오기 가짜 같은 평면 짝 고침 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `3f3a05f8`과 같은 파일)
- `ModuleFxMaterials` 3 · 4단계 FX 재질: `FluorGold` · `Prism` (수정 유리) · `Rainbow0~6` (가산 무지개 띠) · `PureWater` · `Falls` (반투명 물) · `Cloud` · `Rain` · `Beam` (= LightBeam) · `Critters` · `Bee` (손그림 아틀라스 Lit + 약한 발광) → 8종 "알 수 없는 재질 슬롯" 0. 꿀벌 텍스처 `T_Bee_BaseColor.png`는 `Textures/Evo_StellarGrid` → `Textures/Evo_Critters`로 옮김 (GUID 그대로 — 모듈 텍스처 폴더에 있으면 `ModuleTextureMaterials`가 쓸모없는 발광 맵을 만듦)
- `StationArtBuilder.DishSpeeds`: 도는 부품 `SpinDish_*` 속도 (등대 빛줄기 30 · 갈매기 12 · 구름 5 · 반딧불 10 · 회전목마 10 · 가리비 배 −6 · 생각 고리 6 · 천문대 돔 3, 그 밖 8 그대로)
- `ModuleTextureMaterials`: 3 · 4단계 8종은 차폐 세기 0.3 + 바탕색 × 0.3 발광 (색 칸 AO가 덮인 큰 면 때문에 0에 가까워 그늘 쪽 진주 몸체가 검게 보였음), 4단계 심우주 통신기지는 미드나잇과 같은 0.5
- `EvoFxDepthOffset` (GetVersion 10 → 모델 전부 다시 가져옴): 같은 평면 짝을 원점 기준 거리 D만으로 고르면 법선이 조금 다른 비스듬한 면끼리 실제로 떨어져 있어도 짝이 됨 → 서로의 가운데가 상대 평면에 실제로 가까운 짝만 (심우주 통신기지 은하수 강이 1.5cm 밀려 언덕 속으로 들어가던 것). 진짜 같은 평면 짝은 그대로
- `SM_Evo_AICore.fbx` (생울타리 밑면을 막아 법선 바로 — 열린 면이면 Blender 법선 다시 계산이 안쪽을 골라 Unity에서 검게) · `SM_Evo_DeepSpaceComm.fbx` (언덕 통째로 색 칸 · 언덕 위 띠 닫힌 판 / 은하수 강 한 장) 다시 내보냄 + 텍스처, Blender `Modules_Work.blend` (`tex_builder` 굽기에 재질 `palette_all` 표시 = 재질 전체를 색 칸으로)
- Recipes/Setup 산출물: 진화 프리팹 48종 (3 · 4단계 8종에 모델) · 3 · 4단계 모듈 데이터 통로 깊이 · FBX 리맵(.meta) · 3 · 4단계 텍스처 재질 · 발광 · 마스크 맵 · 새 FX 재질 16개
- 아직 안 한 것 (tycoon TASKS 3 · 4단계 Unity 반영 ② ~ ④): 오로라 커튼 일렁임 · 동물 움직임 · 꿀벌 비행 · 반딧불 드론 · 모듈별 연출

### `narrative` 합칠 때
- [x] 자동 합침 예상 (위 스크립트 넷을 서사판이 고쳤으면 해당 부분만 손으로). 합친 뒤 Recipes/Setup + EditMode.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `3f3a05f8`에 있음 (Unity 미리보기 렌더 8종 확인. EditMode는 MCP에서 실행이 막혀 아직 — Test Runner에서 직접).

## M-74. 3 · 4단계 Unity 반영 ② — 오로라 커튼 일렁임 (궤도 방어망 UV 모드 + 실드 돔) (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `34e5a4ba`와 같은 파일)
- 셰이더 `SpaceStation/AuroraCurtain` 보강: 커튼 면에 수직으로 길이를 따라 흐르는 너울 셋 (아랫단은 조금 · 위로 갈수록 크게) + 주름이 옆으로 미끄러짐 + 위끝 오르내림. 실드 돔은 지금처럼 둘레 모드 (UV 없는 FX 메시, 등대 중심 기준 각 · 높이)
- **UV 모드** (`_UVMODE` 토글, 긴 커튼): u = 길이 · v = 아랫단 → 위, 커튼 면 수직 = 접선 (u 방향) × 위 — 얇은 판의 앞 · 뒷면 법선은 서로 반대라 법선으로 밀면 판이 벌어짐. `_VStart` = 그 겹이 시작하는 v (궤도 방어망 위쪽 보라 겹 0.35): 밝기 · 색은 겹 기준, 너울은 커튼 전체 기준 (두 겹이 같이 움직임)
- `ModuleFxMaterials`: `AuroraCurtainGreenUV` · `AuroraCurtainVioletUV` (세기 0.48) / `StationArtBuilder.FxOverrides`: `Evo_OrbitalDefense` FX_AuroraGreen · FX_AuroraViolet → UV 재질 (`SM_Evo_OrbitalDefense.fbx.meta` 리맵). 기존 실드 돔 재질 둘은 새 속성 기본값만 더해짐
- Recipes/Setup을 다시 돌리면 진화 프리팹 4종 (화물 환적장 · 요새 포대 · 그리드 허브 · 궤도 미러) · Main 씬 RecipePanel의 fileID만 새로 매겨짐 (내용 같음 — main에는 안 넣음)
- 확인: 미리보기에서 시간을 0 · 1.5 · 3 · 4.5초 민 프레임 넷으로 두 모듈 커튼 모양이 바뀜. 새 셰이더 변형의 첫 렌더는 비동기 컴파일로 안 보일 수 있음 (`ShaderUtil.allowAsyncCompilation = false`)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (ModuleFxMaterials · StationArtBuilder를 서사판이 고쳤으면 해당 부분만 손으로). 합친 뒤 Recipes/Setup.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `34e5a4ba`에 있음.

## M-75. 3 · 4단계 Unity 반영 ③ — 동물 움직임 · 꿀벌 비행 (CritterFx) (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `10cce603`과 같은 파일)
- 새 런타임 스크립트 `Building/CritterFx`: 모델 "Model"에 하나 — 동물 "Critter_{모듈}_{번호}_{종류}" · 꿀벌 "Bee_{모듈}_{번호}" 부품 (Blender CritterSet, 원점 = 동물 자리)을 종류별로 움직임. 오리 · 백조 = 물 위 타원, 새끼 오리 = 어미 자국을 처음 간격대로 줄지어, 거북 = 느린 타원, 물고기 · 날치 = 물속에서 기다렸다 뛰어오름 · 활공, 나비 = 팔랑 (날개 = 위아래 납작), 사슴 = 풀 뜯기 · 돌아봄, 토끼 = 깡충, 물범 = 숨 · 고개 듦, 게 = 옆걸음, 부엉이 = 돌아봄, 고슴도치 = 킁킁, 꿀벌 = 항성 발전망 고리 길을 같은 속도로 · 꽃 곁 맴돌기 · 꽃 위 쉼. 가까워지면 서로 밀어냄. 게임 시간, 고스트 멈춤, 화면에 하나도 없으면 계산 안 함
- `StationArtBuilder.WireCritters`: 프리팹 만들 때 동물마다 종류 · 앞쪽 (메시 모양 — 위쪽 정점이 몰린 쪽 = 머리 · 거북 = 멀리 나온 쪽 · 게 = 옆 주축) · 간격 반지름 · 어미 · 날개, 헤엄 타원 · 게 걸음이 물가 · 바위 · 배에 막히지 않게 모델 정점 높이로 도는 쪽 · 크기를 고름 (`CritterHeightGrid`)
- Recipes/Setup 산출물: 3 · 4단계 진화 프리팹 8종 (CritterFx 추가). 화물 환적장 · 요새 포대 · 그리드 허브 · 궤도 미러 프리팹과 Main 씬은 fileID만 다시 매겨져 넣지 않음

### `narrative` 합칠 때
- [x] 자동 합침 예상 (StationArtBuilder를 서사판이 고쳤으면 해당 부분만 손으로). 합친 뒤 Recipes/Setup.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `10cce603`에 있음.

## M-76. 3 · 4단계 Unity 반영 ④ — 모듈별 연출: 물 흐름 · 비 · 무지개 · 수정 반짝 · 흐르는 빛 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `e6268f3e`와 같은 파일). FX 메시에 UV가 없어 모두 위치로 계산하는 셰이더, 색은 그대로 두고 밝기만 바뀜 (색약 배려)
- `SpaceStation/Glass` 키워드 셋 (꺼져 있으면 예전과 같음 — 다른 유리 재질은 새 속성 기본값만 더해짐): `_FLOW_POOL` (`M_PureWater` 잔물결 · 윤슬), `_FLOW_FALL` (`M_Falls` 가파른 면에 흘러내리는 물줄기), `_GLINT` (`M_Prism` 도는 빛에 무지개빛 반짝). 움직임 밝기는 발광(`_EmissionColor`)을 따라 비활성 · 파손 때 같이 어두워짐
- 새 셰이더 `SpaceStation/Rain` (`M_Rain` 떨어지는 물방울), `SpaceStation/Shimmer` (`M_Rainbow0~6` 빛 물결), `SpaceStation/PulseGlow` (형광 재질과 같은 바탕 · 발광 × 한 점에서 퍼지거나 모여드는 빛 물결 · 맥박 · 칸 반짝, 그림자 · 깊이 패스 포함)
- `ModuleFxMaterials`: `NeuralPurple` · `NeuralGold` · `SignalCyan` · `HoneyGold` · `PearlWhite` (PulseGlow), `GlassMotion` · `Shimmer` · `PulseGlow` 도우미 / `StationArtBuilder.FxOverrides`: AI 중추 (보라 · 금 형광 → 빛 신경), 심우주 통신기지 (하늘빛 → 신호), 항성 발전망 (금 → 꿀 빛), 궤도 항만 (흰 형광 → 진주 빛) + 해당 FBX 리맵 .meta
- Recipes/Setup을 다시 돌리면 진화 프리팹 12종 · Main 씬은 fileID만 다시 매겨짐 (내용 같음 — main에는 안 넣음)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (Glass.shader · ModuleFxMaterials · StationArtBuilder를 서사판이 고쳤으면 해당 부분만 손으로). 합친 뒤 Recipes/Setup.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `e6268f3e`에 있음.

## M-77. 3 · 4단계 플레이 피드백 — 빗줄기 아치 가림 · 물 해 되비침 번쩍임 · 해마 배 뒤쪽 호 왕복 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `e8438277`과 같은 파일)
- 빗줄기가 바이오스피어 진주 아치를 뚫음 → 새 런타임 `Building/RainShelterFx` (빗줄기 재질을 모듈 것으로 복제해 모델 좌표 `_WorldToModule`을 넘김) + `SpaceStation/Rain` `_Shelter` (가운데에서 본 각이 아치 방향 띠에 걸친 빗줄기만 감춤). StationArtBuilder가 `Fx_BiosphereClouds`에 배선
- 궤도 항만 화면 번쩍임 = ④ 물 잔물결이 해를 거울처럼 되비춰 HDR 밝기 최대 470 → 블룸 → `Glass` `_FLOW_POOL`에 최종 밝기 상한 `_Ripple2.x` (1.4, 물 재질만 이 변형). `PulseGlow`에 쓰지 않는 `_EMISSION` 키워드 (ModuleView가 발광 재질로 알아보고 비활성 · 파손 때 어둡게)
- 해마 가리비 배가 해변을 지남 (사용자 선택 "뒤쪽 호 왕복") → 새 런타임 `Building/BoatShuttleFx` + StationArtBuilder `WirePortBoats`: 배 부품을 네 척 메시로 나눠 `Art/Models/Modules/Generated/OrbitalPortBoat0~3.asset` (다시 만들어도 같은 파일 · GUID) + `PortBoat_0~3`, 원래 `SpinDish_OrbitalPortBoats`는 꺼 두고 회전 속도 표에서 뺌. 갈 수 있는 각은 프리팹 만들 때 해변 다각형 · 높은 지형 검사로 고름 (지금 334° ~ 575°)
- Recipes/Setup 산출물: 바이오스피어 · 궤도 항만 프리팹 (다른 진화 프리팹 · Main 씬은 fileID만 바뀌어 안 넣음), 물 · 흐르는 빛 재질

### `narrative` 합칠 때
- [x] 자동 합침 예상 (Glass · Rain 셰이더, StationArtBuilder를 서사판이 고쳤으면 해당 부분만 손으로). 합친 뒤 Recipes/Setup.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `e8438277`에 있음.

## M-78. 3 · 4단계 플레이 피드백 2 — 진주 몸체 해 되비침 번쩍임 · 입자 비 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `a242ac63`과 같은 파일)
- 궤도 항만 번쩍임의 진짜 원인 = 몸체 텍스처 진주 면 (텍셀 73%가 매끈함 0.78 넘게 구워짐 → 둥근 진주 면마다 해 되비침 HDR ~20 → 블룸). `ModuleTextureMaterials`: 3 · 4단계 8종 몸체 · 부품 텍스처 재질 매끈함 배율 0.7 (`Stage3Smoothness`) → 해당 `M_Evo_*_Tex.mat` 갱신. 1 · 2단계는 그대로
- 바이오스피어 비 = 입자: 새 런타임 `Building/RainFx` (구름마다 빗방울 · 비 안개 입자, 월드 공간, 아치 가림) + 새 셰이더 `SpaceStation/RainParticle` + 재질 `M_RainDrop` · `M_RainMist`. 구운 빗줄은 `FxOverrides` Evo_Biosphere FX_Rain → Hidden (`SM_Evo_Biosphere.fbx.meta` 리맵). **M-77의 `RainShelterFx`는 지움** (RainFx로 합침 — 바이오스피어 프리팹을 Recipes/Setup으로 다시 만들면 참조가 없어짐)
- Recipes/Setup 산출물: 바이오스피어 프리팹 (다른 진화 프리팹 · Main 씬은 fileID만 바뀌어 안 넣음)

### `narrative` 합칠 때
- [x] 자동 합침 예상. 서사판에 `RainShelterFx` 참조가 남아 있으면 Recipes/Setup으로 바이오스피어 프리팹을 다시 만들 것.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `a242ac63`에 있음.

## M-79. 3 · 4단계 플레이 피드백 3 — 진주 빛 NaN이 블룸으로 번쩍이던 것 고침 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `e2fbf0ff`와 같은 파일)
- 궤도 항만을 돌려 보면 나타났다 사라지던 큰 빛 덩어리의 진짜 원인: `SpaceStation/PulseGlow` 진주 빛 (`M_PearlWhite`, 물결 지수 0)에서 `pow(0, 0)` = NaN → 픽셀 하나를 블룸이 화면만 한 원으로 번지게 함
- `PulseGlow`: 물결 세기 0이면 계산 안 함 · 밑과 지수를 0보다 크게, 법선 정규화에 작은 값, 마지막 색을 0 ~ 64로 묶음. `Glass`: 반짝임 지수 · 법선 같은 보호 + 마지막 색 0 ~ 64
- 확인: 픽셀마다 NaN · 무한대를 세면 궤도 항만 36각도 7 → 0, 3 · 4단계 일곱 모듈 각 16각도 0
- 참고 (다른 셰이더를 만들 때): HDR + 블룸에서는 NaN 픽셀 하나가 큰 원으로 번짐 — `pow`의 지수가 0이 될 수 있으면 막고, 출력을 `min(max(c, 0), 상한)`으로 묶을 것

### `narrative` 합칠 때
- [x] 자동 합침 예상 (두 셰이더를 서사판이 고쳤으면 해당 부분만 손으로).

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `e2fbf0ff`에 있음.

## M-80. 실드 계열 단계별 이펙트 — 1단계 육각 무늬 · 3단계 수정 결정 막 · 프리즘 광선 + 수정 불꽃 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `64330e66`과 같은 파일)
- 사용자 결정 (2026-10-29): 3단계 궤도 방어망에 연출이 없어 2단계보다 약해 보이던 것 → 차단 = 수정 결정 막, 격추 = 프리즘 광선 + 수정 불꽃, 1단계 실드 매트릭스 = 조금 강하게
- 1단계: 새 런타임 `Building/HexBarrierFx` + 셰이더 `SpaceStation/HexShield` + 재질 `M_HexShield` — 파란 파문 위로 닿은 자리에서 육각 격자가 구면을 따라 퍼지며 옅어짐 (등거리 방위 투영 · 스치는 각 격자 감춤)
- 3단계 차단: 새 런타임 `Building/CrystalBarrierFx` + 셰이더 `SpaceStation/CrystalShard` + 재질 `M_CrystalShard` — 육각 수정판 19장이 가운데부터 맺혀 버티다 세모 조각으로 깨져 흩어짐 + 무지개 반짝이, 같은 모듈의 `AuroraBarrierFx` 오로라 파문도 함께
- 3단계 격추: 새 런타임 `Building/PrismBeamFx` (가장 가까운 수정 부표 끝 → 흰 빛줄기 → 일곱 빛깔 부채꼴 → 운석에서 모임) + `FireworkFx` 무지개 모드 (`_rainbow`, 별 일곱 빛깔 · 수정 조각 흩어짐 · 더 반짝임)
- `MeteorFx`: 차단 = 수정 → 오로라 → 육각(+파란 파문) → 파란 파문 순, 격추 = 프리즘 광선이 있으면 빨간 레이저 대신. `StationArtBuilder`가 실드 매트릭스 · 궤도 방어망에 자동 배선, `ModuleFxMaterials`에 HexShield · CrystalShard
- Recipes/Setup 산출물: 실드 매트릭스 · 궤도 방어망 프리팹 (다른 진화 프리팹 · Main 씬은 fileID만 바뀌어 안 넣음)

### `narrative` 합칠 때
- [x] 자동 합침 예상. `MeteorFx` · `FireworkFx`를 서사판이 고쳤으면 해당 부분만 손으로, 그 뒤 Recipes/Setup으로 두 프리팹을 다시 만들 것.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `64330e66`에 있음.

## M-81. 진화 모듈 내부 시작 — 1단계 키트 (파노라마 창 띠) + 연구 단지 내부 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `6a38588f`과 같은 파일)
- 사용자 결정: 진화 모듈 내부 = **단계 키트 + 대표 공간** (단계마다 벽 · 바닥 · 창 · 조명 키트, 모듈마다 대표 볼거리 · 움직이는 메인 부품은 고유) + 플레이 테스트 의견 "개방감 — 창을 많이" → 1단계 키트 = 벽 둘레 파노라마 창 띠
- Blender `BlenderWork/Interior_Evo.blend` (텍스트 `evo_kit` · `rc_builder`, `int_common` · `overlap_check` · `nb_preview`는 Interior_NewBasic에서 가져옴) → `SM_Interior_EvoResearch.fbx`
- 연구 단지 내부 템플릿 `IT_EvoResearch` · `PF_Interior_EvoResearch`: 둥근 모서리 2칸 홀 (천장 F + 4.0) · 네 모서리 곡면 창 + 긴 벽 가운데 창 · 양 끝 천창 · 가운데 관측 돔 (Window), 관측 단 기둥 위 망원경 회전 · 궤도 고리 둘 회전 (`InteriorOrbit`), 창 아래 계산 설비 장, 모서리 연구 책상, 주민 고정 자리 7 (연구원)
- 새 재질 `M_InteriorEvoWhite` · `EvoFloor` · `EvoDark` (`InteriorSetup`), 강조색 `M_Accent_Evo_ResearchComplex` · `M_Paint_Evo_ResearchComplex` (`InteriorTemplateBuilder.EvoAccent`), `InteriorKit.asset` 강조색 목록에 연구 단지 추가
- 메뉴 `SpaceStation/Interior/Build Evolved Templates` (진화 템플릿만 + 주민 자리도 진화 템플릿만 — `ResidentSpotBaker.BakeTemplates`), `Build Templates`(전체)에도 포함
- 주의: `InteriorSetup.CreateMaterials`에 같은 이름 지역 함수(`Plain`)를 하나 더 두면 소품 재질 22종의 금속도 · 광택이 뒤바뀜 (한 번 그렇게 저장됐다가 되돌림 — 커밋에는 없음). 문 구멍은 천장이 높은 방에서 패널 높이까지만 (MODELING 7-11)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (세 편집기 스크립트를 서사판이 고쳤으면 해당 부분만 손으로). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `6a38588f`에 있음.

## M-82. 내부 단계별 키트 벽 — 1단계 매끈한 백색 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `05f78abb`과 같은 파일)
- 사용자 요청: "내부 벽도 단계별 모듈의 외형에 맞게" · "1단계 진화 모듈은 매끈한 백색의 벽 — 미래형에 걸맞게" (흰 세라믹 방 안에 회색 공업용 문 패널이 어색했음)
- `Data/InteriorKit`: 새 `InteriorKitStage` (단계 · 모듈 목록 · 벽 / 문 벽 / 문짝 / 바닥 / 천장 / 해치 틀 · 뚜껑) + `WallFor(모듈)` 등 — 그 단계 모듈 방이면 단계 조각, 아니면 기본 조각. `Interior/InteriorBuilder`가 이 함수들로 조각을 고름 (기본 모듈 방은 그대로)
- `Editor/InteriorSetup`: `SM_InteriorKit_Evo1.fbx`(Read/Write 켬) 조각 + 레시피 단계 1 결과 모듈(23종)로 1단계 묶음을 키트에 등록, 키트 재질 슬롯에 EvoWhite · EvoFloor · EvoDark
- Blender `Interior_Evo.blend` 텍스트 `evo1_kit_builder` → `SM_InteriorKit_Evo1.fbx` (조각 이름 = 기본 이름 + `_Evo1` — InteriorSpots가 `KIT_Wall`로 시작하는 이름으로 벽 패널을 알아봄). MODELING 7-11
- 연결 통로(튜브)는 그대로 — 단계별 통로는 따로 작업 (사용자 요청 2026-10-29, TASKS)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (`InteriorBuilder` · `InteriorKit` · `InteriorSetup`을 서사판이 고쳤으면 해당 부분만 손으로). 그 뒤 메뉴 SpaceStation/Interior/Setup.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `05f78abb`에 있음.

## M-83. 거주 타워 내부 + 유리 엘리베이터 탑승 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `4c075ced`과 같은 파일)
- 사용자 결정: 여러 층 진화 모듈 안의 층 이동 = **유리 엘리베이터 탑승** (캡슐이 실제로 오르내리고 플레이어도 함께 실림 — 아콜로지 · 궤도 도시까지 같은 방식)
- 새 런타임 `Interior/InteriorLift` (캡슐 이동 · 층마다 샤프트 문짝 = 캡슐이 서 있을 때만 열림 · 출발 전 문 닫힘) · `Interior/InteriorLiftButton` (캡슐 안 층 버튼 · 문 옆 호출 버튼)
- `Interior/FirstPersonController`: `Ride(탈것)` · `Dismount()` · `Riding` (실려 가는 동안 걷기 · 중력 멈춤, 둘러보기 됨 — 따라가기는 LateUpdate). `Interior/InteriorMode`: 시선이 닿은 엘리베이터 버튼 안내 글 + 상호작용 키 한 번으로 누름
- 거주 타워 내부 `IT_EvoTower` · `PF_Interior_EvoTower` · `SM_Interior_EvoTower.fbx` (Blender `Interior_Evo.blend` 텍스트 `ht_builder`): 2 × 2 칸 × 2층 안 3개 층 + 가운데 아트리움 엘리베이터, 1층 공용 라운지 · 식당 / 2층 모서리 집 / 3층 옥상 돔 라운지. 주민 고정 자리 12 (`ResidentSpotBaker`) · 화분 자리 14 (`InteriorPlantSpots`), 강조색 `M_Accent_Evo_HabitatTower` · `M_Paint_Evo_HabitatTower`, `InteriorKit.asset` 강조색 목록 추가
- MODELING 7-11 (여러 층 모듈 · 엘리베이터 조각 이름 규칙)

### `narrative` 합칠 때
- [x] `FirstPersonController` · `InteriorMode`를 서사판이 고쳤으면 해당 부분만 손으로 (Ride/Dismount · 엘리베이터 버튼 분기). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `4c075ced`에 있음.

## M-84. 생태 모듈 내부 — 유리 볼트 온실 · 물 구체 순환 코어 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `397766ab`과 같은 파일)
- 생태 모듈 내부 `IT_EvoEco` · `PF_Interior_EvoEco` · `SM_Interior_EvoEco.fbx` (Blender `Interior_Evo.blend` 텍스트 `eco_builder`): ㄱ자 4칸 — 온실 세 칸 (낮은 유리 볼트 · 등줄기 재배등 · 재배대 두 줄) + 이음 칸 + 순환 코어 (유리 물 구체 + 도는 고리 `INT_EvoEco_Ring` · 산소 기둥 · 순환관 · 천창)
- 사용자 요청 "온실 식물은 수경 농장 등에서 쓰던 식물로": 수경 농장 상추 포기(`farm_builder lettuce` → `evo_kit`) + 화분 식물 자리 18 · 나무 자리 2 (`InteriorPlantSpots`)
- `evo_kit` 일반화: `rounded(다각형, r, d)` — 직각 다각형 둥근 모서리 방 (ㄱ자 등). 기존 사각형 호출은 같은 결과
- 정원사 자리 5 (`ResidentSpotBaker`), 강조색 `M_Accent_Evo_EcoModule` · `M_Paint_Evo_EcoModule`, `InteriorKit.asset` 강조색 목록, 거주 타워 도장 재질 `_Color` 동기화, MODELING 7-11 (식물 다시 쓰기 · 볼트 아래 문 자리 · 꺾인 방)

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `397766ab`에 있음.

## M-85. 진화 내부 플레이 확인 고침 — 가구 충돌체 · 재배대 흙 · 수레 작물 · 나무 화분 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `fcccabd7`과 같은 파일)
- `InteriorTemplateBuilder.Build`: 진화 템플릿(이름 `Evo…`)의 `_Soft` 조각(소파 · 의자 방석)에 MeshCollider — 사용자 플레이 확인 "거주 타워 가구를 지나감". 작물 · 잎은 `_Leaves` (충돌체 없음). 기본 템플릿은 그대로
- 생태 모듈 (`eco_builder`): 재배대 윗면을 파서 흙이 보이게 (상추 · 화분 식물이 흰 윗면에 파묻혀 보였음), 수확 수레 덩어리 작물 → 흰 쟁반 둘 (상추 포기 · 방울토마토), 나무 화분을 키움 (안 테 0.64) + `InteriorPlantSpots` 나무 자리 (±1.95, F + 0.502, −1.95) · 0.8배
- 다시 구운 `PF_Interior_EvoTower` · `PF_Interior_EvoResearch` (Soft 충돌체) · `PF_Interior_EvoEco` · `IT_EvoEco`, MODELING 7-11 (가구 충돌 · 작물 조각 이름 · 흙 판 자리 · Tree 화분 크기)

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `fcccabd7`에 있음.

## M-86. 축전 뱅크 내부 — 유리 캡슐 홀 · 저장량 게이지 셀 두 줄 · 충전 고리 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `a64df445`과 같은 파일)
- 축전 뱅크 내부 `IT_EvoPowerBank` · `PF_Interior_EvoPowerBank` · `SM_Interior_EvoPowerBank.fbx` (Blender `Interior_Evo.blend` 텍스트 `pb_builder`): 3칸 일자 홀 — 유리 볼트 + 띠 아치 둘 (벽 따라 띠 기둥) · 머리 위 거대 셀 두 줄 · 모선 다리 + 빛 기둥 + 충 · 방전 제어대 둘 · 창 아래 예비 셀 선반
- 셀 심 10칸 = 실제 정거장 저장량 게이지 (`INT_EvoPowerBank_Gauge_00 ~ 09` → 기존 `InteriorGauge`), 충전 고리 `INT_EvoPowerBank_RingA` · `RingB` (`InteriorOrbit`)
- `InteriorTemplateBuilder.BuildEvoPowerBank` (문 자리 14 · 조명 12 · 분위기 Electric), 기술자 자리 10 (`ResidentSpotBaker`), 강조색 `M_Accent_Evo_PowerBank` · `M_Paint_Evo_PowerBank`, `InteriorKit.asset` 강조색 목록, MODELING 7-11 (실제 값 게이지 조각)

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `a64df445`에 있음.

## M-87. 복지 센터 내부 + 앉은 주민 의자 맞춤 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `841f1385`과 같은 파일)
- 복지 센터 내부 `IT_EvoWelfare` · `PF_Interior_EvoWelfare` · `SM_Interior_EvoWelfare.fbx` (Blender `Interior_Evo.blend` 텍스트 `wc_builder`): ㄱ자 3칸 — 마음 쉼터 (연결점 없는 두 면 = 둥근 유리 벽, 나무 화단 · 원형 벤치 · 도는 빛 고리 모빌 `INT_EvoWelfare_Halo`) + 몸 돌봄 (스캔 고리가 도는 침대 둘 `GantryA` · `GantryB`) + 여가 (소파 · 라운지 의자 · 홀로 탁자 위 빛 픽셀 `Holo` · 빛 픽셀 천장)
- `InteriorTemplateBuilder.BuildEvoWelfare` (문 자리 = 연결점 있는 면만 12), `ResidentSpotBaker` 연구원 자리 4 + 쉬는 방 (`LeisureRooms`에 EvoWelfare, 쉬는 자리 14), `InteriorPlantSpots` 나무 1 · 화분 2, 강조색 `M_Accent_Evo_WelfareCenter` · `M_Paint_Evo_WelfareCenter`, `InteriorKit.asset` 강조색 목록
- `evo_kit.rounded`가 꼭짓점마다 반지름 목록을 받음 (기존 템플릿 결과 그대로)
- **새 `Interior/ResidentSeatFit` + `InteriorResidents.Spawn` 두 줄** (사용자 요청 "앉을 때 다리가 의자 속으로 · 꼬리가 등받이 뒤로 뚫고 나옴"): 앉힐 때 앉는 판 앞 가장자리 · 등받이를 광선으로, 정강이 · 꼬리를 구운 메시로 재서 앞으로만 옮김. 모든 방 공통 (앉는 판 충돌체가 없으면 그대로)
- MODELING 7-11 (앉는 가구 충돌체)

### `narrative` 합칠 때
- [x] `InteriorResidents.Spawn`을 서사판이 고쳤으면 `ResidentSeatFit.Fit` 두 줄만 손으로 (ResidentFigure.Create 바로 뒤, ResidentWander.InitSeated보다 먼저). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `841f1385`에 있음.

## M-88. 앉은 주민 꼬리가 앉는 판을 뚫지 않게 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `e2d1c715`과 같은 파일)
- 사용자 요청 "고양이 꼬리 하단부가 의자를 뚫고 들어감": 꼬리는 실행 중 기분만큼 처지는데 (보통 8° · 우울 28°) M-87 맞춤은 처지기 전 자세로 재고 있었음
- `ResidentSeatFit`: 꼬리 뿌리 뒤 꼭짓점을 처짐 각까지 돌려 재서 앉는 판 위에서 앉는 면 아래로 내려가지 않는 가장 작은 드는 각을 고르고, 든 꼬리의 등받이 맞춤도 함께
- `ResidentMotion`: `SeatTailLift` (앉은 동안만 꼬리를 듦, 일어서면 서서히 0) · `Tail` · `TailDroop`
- `InteriorResidents.Spawn`: 맞춤 호출을 기분(`Configure`) 다음으로

### `narrative` 합칠 때
- [x] `ResidentMotion.UpdateTail` · `InteriorResidents.Spawn`을 서사판이 고쳤으면 해당 줄만 손으로 (꼬리 처짐에 `SeatTailLift * (1 − 일어섬)` 더하기, 맞춤을 Configure 다음으로).

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `e2d1c715`에 있음.

## M-89. 앉은 꼬리 — 뒤통수 안 뚫게 · 끊어진 막대처럼 안 보이게 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `f6b61400`과 같은 파일)
- 사용자 요청 "꼬리가 뒤통수를 뚫음 · 꼬리가 뚝 끊어진 막대처럼 끊어져 보임"
- `animal_builder.py`: 긴 꼬리(고양이 · 강아지 · 여우) 섞는 폭 0.05 → 0.12 → `SM_Animal_Cat` · `Dog` · `Fox.fbx` · `animal_*.blend` 다시 뽑음 (꼭짓점 수 그대로, 꼬리 가중치만) — 크게 돌려도 뿌리가 접히지 않고 휘어짐
- `ResidentSeatFit`: 꼬리 본을 실제로 돌려 메시를 구워 잼, 후보 = 드는 각 × 옆으로 기울이는 각, 머리 타원체 · 앉는 판 · 등받이 높이 조건 (없으면 벌점 최소), `Fit(root, seatHeight, scale)`
- `ResidentMotion.SeatTailRoll` (앉은 동안만 옆으로 기울임) · `InteriorResidents` 크기 넘김, MODELING 7-1

### `narrative` 합칠 때
- [x] 동물 FBX는 이진 파일 — 서사판이 동물 모델을 따로 고쳤으면 `animal_builder.py`를 합친 뒤 세 종류를 다시 뽑음. `ResidentMotion.UpdateTail`은 M-88 메모대로.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `f6b61400`에 있음.

## M-90. 문화 센터 내부 — 천체 투영실 · 교실 · 놀이 · 독서 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `65c4f2ee`과 같은 파일)
- 문화 센터 내부 `IT_EvoCulture` · `PF_Interior_EvoCulture` · `SM_Interior_EvoCulture.fbx` (Blender `Interior_Evo.blend` 텍스트 `cc_builder`): 2 × 2칸 — 가운데 천체 투영실 (짙은 돔 속에서 별 하늘 · 행성 · 투영기 머리가 함께 도는 `INT_EvoCulture_Sky` + 곡면 벤치 두 겹), 교실 (홀로 칠판 · 분침이 도는 벽시계 `INT_EvoCulture_Clock` · 책상 여섯), 놀이 (보드게임 탁자), 독서 (책장 · 안락의자), 쉼터 (긴 벤치 · 화분)
- `InteriorTemplateBuilder.BuildEvoCulture` (문 자리 16 · 조명 10), `ResidentSpotBaker` 연구원(선생님) 2 + 쉬는 방 (`LeisureRooms`에 EvoCulture, 쉬는 자리 26), `InteriorPlantSpots` 화분 2, 강조색 `M_Accent_Evo_CultureCenter` · `M_Paint_Evo_CultureCenter`, `InteriorKit.asset` 강조색 목록

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `65c4f2ee`에 있음.

---

## M-91. 태양광 어레이 내부 — 실제 해를 보는 추적 가대 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `15873532`과 같은 파일)
- 태양광 어레이 내부 `IT_EvoSolar` · `PF_Interior_EvoSolar` · `SM_Interior_EvoSolar.fbx` (Blender `Interior_Evo.blend` 텍스트 `sa_builder`): 2 × 2칸 — 가운데 추적 가대 (바닥 구동부 · 금색 톱니 · 유리 울타리 → 흰 기둥이 천장 우물 유리 고리를 지나 머리, 머리 가로축 둘에 양면 패널 줄 `INT_EvoSolar_PanelA` · `PanelB`), 관제석 · 패널 정비대 · 변환 장치 · 해 추적 홀로 탁자 (`INT_EvoSolar_Holo`가 돎) · 모서리 전력 기둥 · 화분
- 새 런타임 `Interior/InteriorSunTracker.cs`: 바깥 `SunFacingPanel`과 같은 규칙으로 머리(`INT_EvoSolar_Mast`)를 해 방위로 돌리고 패널 줄을 해 쪽으로 최대 38° (템플릿 = 모듈 회전을 빼고 계산)
- `InteriorTemplateBuilder.BuildEvoSolar` (문 자리 12 · 조명 12, `configure`로 추적기 연결), `ResidentSpotBaker` 기술자 9 (관제석은 앉아서 일함), `InteriorPlantSpots` 화분 6, 강조색 `M_Accent_Evo_SolarArray` · `M_Paint_Evo_SolarArray`, `InteriorKit.asset` 강조색 목록, MODELING 7-11 (바깥과 같은 방향을 보는 부품)

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `15873532`에 있음.

---

## M-92. 융합 발전소 내부 + 창 밖 ㄱ자 모듈 사라짐 고침 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `4153ee95`과 같은 파일)
- 융합 발전소 내부 `IT_EvoFusion` · `PF_Interior_EvoFusion` · `SM_Interior_EvoFusion.fbx` (Blender `Interior_Evo.blend` 텍스트 `fs_builder`): 3칸 일자 — 가운데 유리 돔 아래 융합로 (유리 도넛 그릇 속 도는 플라스마 `INT_EvoFusion_Plasma` · 파란 코일 · 솔레노이드 + 냉각수 머리), 냉각수 구체 둘 + 천장 밑 관, 제어대 · 펌프 · 자석 전원 · 남는 물 탱크, 정수 필터 기둥. 걸어 다닐 길 1.3m 이상 (사용자 "길을 지나다닐 수가 없네")
- `InteriorTemplateBuilder.BuildEvoFusion` (문 자리 12 — 가운데 칸 위 해치는 돔을 비켜 오프셋, 조명 10, 환경음 열), `ResidentSpotBaker` 연구원 10, 강조색 `M_Accent_Evo_FusionStation` · `M_Paint_Evo_FusionStation`, `InteriorKit.asset` 강조색 목록, MODELING 7-11 (걸어 다닐 길)
- **공통 코드 고침** `Interior/InteriorExteriorView.Hide`: "카메라를 품은 이웃 모듈"을 카메라 칸 주변 27칸 모듈의 렌더러 경계 상자로 고르던 것을 → 카메라 칸을 실제로 차지한 모듈만. ㄱ자 모듈(생태 모듈)의 경계 상자가 빈 모서리 칸까지 덮어, 그 칸에 놓인 옆 모듈 방 창에서 ㄱ자 모듈이 통째로 사라졌음 (사용자 2026-10-29). 튜브 · 문가에서 옆 모듈 속에 들어간 카메라 처리는 그대로 (그때는 카메라 칸이 옆 모듈 칸)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (서사판이 `InteriorExteriorView.Hide`를 고쳤으면 이 블록 채택). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `4153ee95`에 있음.

---

## M-93. 수소 플랜트 내부 + 투명한 물 재질 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `a38b5007`과 같은 파일)
- 수소 플랜트 내부 `IT_EvoHydrogen` · `PF_Interior_EvoHydrogen` · `SM_Interior_EvoHydrogen.fbx` (Blender `Interior_Evo.blend` 텍스트 `hp_builder`): ㄱ자 3칸 — 모서리 칸 전기분해조 (유리 통 속 물 · 전극 위 쌍둥이 유리관, 나선 거품이 돌아 솟아 보이는 `BubblesA` · `BubblesB`), +x 칸 연료전지 더미 + 빛 고리 `Pulse`, +z 칸 물 · 산소 구체 · 화분
- `InteriorTemplateBuilder.BuildEvoHydrogen` (문 자리 14 — 해치 둘은 장치를 비켜 오프셋, 조명 8, 환경음 물), `ResidentSpotBaker` 기술자 · 정원사 8, `InteriorPlantSpots` 화분 2, 강조색 `M_Accent_Evo_HydrogenPlant` · `M_Paint_Evo_HydrogenPlant`, `InteriorKit.asset` 강조색 목록, MODELING 7-11 (통 속 물은 덩어리로)
- **새 공용 재질** `M_InteriorWaterClear` (`InteriorSetup.WaterClearPath` + `CreateMaterials`, 템플릿 재질 슬롯 `WaterClear`): 하늘색 반투명 물 (알파 0.55 · 매끈함 0.3 · 반사 하이라이트 · 환경 반사 끔) — 통 · 수조 속 물 덩어리용 (사용자 "물 표면이 어색 · 투명도 조금 줄여 · 반사광")

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates (`CreateMaterials`가 새 재질을 만듦).

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `a38b5007`에 있음.

---

## M-94. 중력 거주구 내부 — 엘리베이터 탑 · 지붕 위 전망실 · 망원경 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `fcdb69d3`과 같은 파일)
- 중력 거주구 내부 `IT_EvoGravity` · `PF_Interior_EvoGravity` · `SM_Interior_EvoGravity.fbx` (Blender `Interior_Evo.blend` 텍스트 `gh_builder`): 3 × 3 + 꼬리 2칸 — 가운데 유리 엘리베이터 탑 (`InteriorLift`, 1층 ↔ 2층 F + 2.9) · 허브 (탑 둘레 벤치 · 유리 벽 · 도는 미니 링 + 바퀴살 `INT_EvoGravity_Spokes`) · 원형 통로 (창가 벤치 · 나무 화단) · 꼬리 골목 (작은 집 넷 · 둥근 탁자). 2층 = 천장을 뚫고 솟은 둥근 전망실, 낮은 턱 위 360° 바깥 창 (`INT_EvoGravity_Lookout`) — 사용자 "2층은 아예 돌출되어 나와서 자유롭게 둘러보게"
- 새 런타임 `Interior/InteriorLookoutWindow.cs` (전망실 창 표시 — `Lift` 내부 m) + **공통 코드 고침** `Interior/InteriorExteriorView`: 전망실 창은 같은 방의 다른 창과 따로 묶어 자기 모듈 바깥 모델도 보이게 하고 바깥 카메라를 `Lift`만큼 들어 올려 그림 (실내가 바깥 모델보다 낮아 그대로면 카메라가 바깥 탑 속). 카메라가 그 창 경계 (아래 1m 여유) 안일 때만 그리고 그동안 같은 방의 다른 창은 건너뜀. 새 `RenderLookout` (주어진 자리 · 방향 · 시야각으로 target에 바로) · `Suspended`. 전망실 창이 없는 방은 동작 그대로
- 새 런타임 `Interior/InteriorTelescope.cs`: 망원경 머리를 보고 F → 둥근 시야 화면 (마우스 돌려 보기 · 휠 배율 x2.5 ~ x10 · F / ESC / 오른쪽 클릭 그만 보기, ESC는 내부 나가기보다 먼저 — 실행 순서 −320), 경통이 시선 따라 돎 — 사용자 "망원경으로 실제로 둘러보는 상호작용"
- `InteriorTemplateBuilder.BuildEvoGravity` (문 자리 26 — 가운데 칸 위 해치는 전망실 지붕, 조명 17, 환경음 생활, `configure`로 엘리베이터 · 전망실 창 · 망원경 연결), `ResidentSpotBaker` 자리 33 + 쉬는 방 (`LeisureRooms`에 EvoGravity), `InteriorPlantSpots` 14, 강조색 `M_Accent_Evo_GravityHabitat` · `M_Paint_Evo_GravityHabitat`, `InteriorKit.asset` 강조색 목록, MODELING 7-11 (지붕 위로 솟은 전망실)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (서사판이 `InteriorExteriorView`를 고쳤으면 Group · LateUpdate · SyncPose 블록을 합침). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `fcdb69d3`에 있음.

---

## M-95. 중력 거주구 엘리베이터에 못 들어가던 것 고침 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `b51c5c78`과 같은 파일)
- `SM_Interior_EvoGravity.fbx` · `PF_Interior_EvoGravity` (Blender `gh_builder`): 샤프트를 한 바퀴 두른 허리 높이 색 고리가 1층 엘리베이터 문 자리를 가로질러 막았음 (사용자 "엘리베이터에 들어갈 수가 없는데 · 문이 닫혀 있어") → 문 자리를 비운 부채꼴 띠
- MODELING 7-11: 걷기 검사는 문 앞에서 멈추지 말고 안쪽까지 · 두르는 고리는 문 자리를 비운 부채꼴로

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `b51c5c78`에 있음.

---

## M-96. 수직 농장 내부 — 재배 선반 홀 · 공중 재배 기둥 정원 · 꼭대기 배양실 (2026-10-29, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `ba3a43b0`과 같은 파일)
- 수직 농장 내부 `IT_EvoFarm` · `PF_Interior_EvoFarm` · `SM_Interior_EvoFarm.fbx` (Blender `Interior_Evo.blend` 텍스트 `vf_builder`): 2칸 × 2층 + 꼭대기 1칸 — 세 층을 가운데 칸 유리 엘리베이터로 잇음 (`InteriorLift` 세 층 0 · 8 · 16, 문 = +x 홀 쪽 → 문짝 축 `Vector3.forward`), 1층 등을 맞댄 3단 재배 선반 (상추 · 재배등), 2층 공중 재배 기둥 넷이 천천히 돎 (`INT_EvoFarm_Tower1~4`) + 창가 모종 선반, 꼭대기 빛나는 배양 통 셋 + 거품 (`Bubbles1~3`) · 관제 책상 · 천창
- `InteriorTemplateBuilder.BuildEvoFarm` (문 자리 13, 조명 22, 환경음 물, `configure`로 엘리베이터 연결), `ResidentSpotBaker` 정원사 11, `InteriorPlantSpots` 화분 3, 강조색 `M_Accent_Evo_VerticalFarm` · `M_Paint_Evo_VerticalFarm`, `InteriorKit.asset` 강조색 목록

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-29) 같은 파일이 tycoon 커밋 `ba3a43b0`에 있음.

---

## M-97. 광물 처리 단지 내부 — 용광로 · 아치 하역장 · 나사 이송관 (2026-10-30, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `5f1d9a23`과 같은 파일)
- 광물 처리 단지 내부 `IT_EvoMineral` · `PF_Interior_EvoMineral` · `SM_Interior_EvoMineral.fbx` (Blender `Interior_Evo.blend` 텍스트 `mc_builder`): 3칸 일자 — 가운데 하역장 (z 방향 아치 볼트 · 꼭대기 유리 천창 띠 · 착륙 화살표 · 분쇄기 깔때기 → 광석 승강 기둥 `INT_EvoMineral_OreLift`), 천장 밑 유리 나사 이송관 둘 (`AugerA` · `AugerB`, 반대 방향으로 돎), 양 끝 허리 높이 항아리 용광로 (녹은 금속 웅덩이 · 유리 난간 · 틈 창 · 배기 후드) + 주괴 더미
- `InteriorTemplateBuilder.BuildEvoMineral` (문 자리 14, 조명 13, 환경음 열), `ResidentSpotBaker` 정비공 6, 강조색 `M_Accent_Evo_MineralComplex` · `M_Paint_Evo_MineralComplex`, `InteriorKit.asset` 강조색 목록

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-30) 같은 파일이 tycoon 커밋 `5f1d9a23`에 있음.

---

## M-98. 실드 매트릭스 내부 — 돔 아래 코어 · 고리 · 장 증폭 통로 (2026-10-30, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `ec0fde7e`과 같은 파일)
- 실드 매트릭스 내부 `IT_EvoShield` · `PF_Interior_EvoShield` · `SM_Interior_EvoShield.fbx` (Blender `Interior_Evo.blend` 텍스트 `sm_builder`): ㄱ자 3칸 — 모서리 코어실 (천장 위 유리 돔 · 꼭대기 원 = 위 해치, 유리 구 속 빛나는 코어 + 기운 고리 둘 `INT_EvoShield_RingA` · `RingB`), 두 팔 장 증폭 통로 (천장 유리 도관 속 빛 구슬 나선 `FlowX` · `FlowZ` · 발생 노드 · 관제 콘솔)
- `InteriorTemplateBuilder.BuildEvoShield` (문 자리 14, 조명 12, 환경음 전기), `ResidentSpotBaker` 연구원 6, 강조색 `M_Accent_Evo_ShieldMatrix` · `M_Paint_Evo_ShieldMatrix`, `InteriorKit.asset` 강조색 목록

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-30) 같은 파일이 tycoon 커밋 `ec0fde7e`에 있음.

## M-99. 진화 모듈 공용 상태 화면 (2026-10-30, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `187119e8`과 같은 파일)
- 새 `Interior/InteriorStatusScreens.cs` (`InteriorRoomDisplay` 상속): 화면마다 모듈 이름 · 상태 (가동 중 / 멈춤 / 파손 · 수리 필요 — 경고는 글자 깜빡임) · 생산 · 소비 · 모듈 특성 값 세 줄 · 막대 파형. 세로 0.16m 미만 화면은 이름 · 상태 · 막대만
- `InteriorTemplateBuilder.AddStatusScreens` · `Islands` · `TryPanel`: `Evo*` 템플릿 빌드 끝에 껍데기 `_Shell`의 Screen 재질 면을 덩어리마다 찾아 앞면 (4cm 앞이 비어 있는 쪽)에 화면 칸을 붙임. 작은 면 (0.18 × 0.1m 미만) · 사각형을 85% 못 채우는 면 제외
- 프리팹 4개 다시 뽑음: `PF_Interior_EvoShield` (4칸) · `EvoMineral` (3) · `EvoFarm` (2) · `EvoResearch` (8)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (새 파일 + 빌더 메서드 추가). 그 뒤 메뉴 Build Evolved Templates (화면 칸은 빌드 때 붙음).

### `tycoon` 합칠 때
- [x] (2026-10-30) 같은 파일이 tycoon 커밋 `187119e8`에 있음.

## M-100. 공용 상태 화면 — 기본 모듈 · 모든 진화 단계 (2026-10-30, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `97804ebb`과 같은 파일)
- `InteriorStatusScreens`: 값 줄 = 모듈 정보창 효과 전부를 짧게 (`AppendLines`, 연구 반영), 세 줄씩 5초마다 넘김, 줄 접지 않음, 세로로 긴 화면 두 줄 배치, 칸마다 막대 재질 · 어두운 모니터 (`Panel.Bar` · `Dark` · `Lift`)
- `InteriorTemplateBuilder`: 모든 템플릿에 붙임 (`Evo*` 조건 없앰), 화면 재질 이름 규칙 `M_InteriorScreen*`, 어두운 모니터 (`TryDarkPanel`), 보이는 면 (`Visible` — 아래를 보는 면 · 앞 45cm 막힘 제외), 전용 화면 자리 (`Reserved`), 메뉴 `SpaceStation/Interior/Add Status Screens` (이미 만든 프리팹에 화면만)
- 프리팹 32개에 `InteriorStatusScreens` (기본 22 · 진화 10), EditMode `InteriorStatusScreensTests`, MODELING 7-11 화면 모델링 규칙

### `narrative` 합칠 때
- [x] 서사판에만 있는 내부 템플릿 (난파선 · 이민선 · 지구 등)이 있으면 합친 뒤 메뉴 Add Status Screens를 한 번 돌림 (프리팹 글자 충돌 시 main 쪽을 받고 다시 돌리면 됨). `InteriorRoomDisplay`를 서사판이 새로 만들었다면 화면 가운데 좌표를 `Center` 같은 이름으로 직렬화해야 상태 화면이 피함.

### `tycoon` 합칠 때
- [x] (2026-10-30) 같은 파일이 tycoon 커밋 `97804ebb`에 있음.

## M-101. 방어 포대 내부 — 포탑실 둘 · 장갑 벙커 사격 통제실 · 실제 예보 레이더 (2026-10-30, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `a046860c`과 같은 파일)
- 방어 포대 내부 `IT_EvoDefense` · `PF_Interior_EvoDefense` · `SM_Interior_EvoDefense.fbx` (Blender `Interior_Evo.blend` 텍스트 `db_builder`): 3칸 일자 — 양 끝 포탑실 (흰 돔 · 관측 창 · 도는 포탑 고리 `TurretA` · `B` · 탄약고 드럼 + 승강관 탄 나선 `HoistA` · `B` · 사수 콘솔), 가운데 장갑 벙커 (격벽 문틀 · 탄 선반 · 틈 창 · 사격 통제 책상 · 레이더 상황판 `Sweep` · 천창 돛대 `Mast` · 경광등 `Beacon`)
- `InteriorTemplateBuilder.BuildEvoDefense` (문 자리 14, 조명 17, 환경음 전기, 센서 어레이와 같은 `InteriorRadar` 연결 — 실제 유성우 · 포격 예보), `ResidentSpotBaker` 기술자 10, 강조색 `M_Accent_Evo_DefenseBattery` · `M_Paint_Evo_DefenseBattery`, `InteriorKit.asset` 강조색 목록, MODELING 7-11 (레이더도 기본 장치를 다시 씀)

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-30) 같은 파일이 tycoon 커밋 `a046860c`에 있음.

## M-102. 장갑 외벽 내부 — 긴 방패 회랑 · 수리장 · 충격 감시실 (2026-10-30, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `9f9aafb4`과 같은 파일)
- 장갑 외벽 내부 `IT_EvoArmor` · `PF_Interior_EvoArmor` · `SM_Interior_EvoArmor.fbx` (Blender `Interior_Evo.blend` 텍스트 `aw_builder`): 3칸 일자 — 문 사이 기운 장갑면 넷 (큰 흰 육각판 · 밝은 회색 틈 · 고정 띠 양옆 큰 육각 창), 칸 경계 고정 띠 갈비, 천장 미끼 신호등 셋 (`Beacon0` · `1` · `2`), 가운데 장갑판 수리장 (도는 로봇 팔 `Arm` · 수리대 · 예비 판 선반), 양 끝 충격 감시실 (육각 상황판 · 감시 콘솔)
- `InteriorTemplateBuilder.BuildEvoArmor` (문 자리 14, 조명 15, 환경음 전기), `ResidentSpotBaker` 기술자 8, 강조색 `M_Accent_Evo_ArmorWall` · `M_Paint_Evo_ArmorWall`, `InteriorKit.asset` 강조색 목록, MODELING 6-1 환공포증 배려 규칙 (작은 구멍 · 칸이 빽빽한 무늬 금지)

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-30) 같은 파일이 tycoon 커밋 `9f9aafb4`에 있음.

## M-103. 정비 공창 내부 — 양 격납고 홀 · 수리 패드 용접 팔 · 부품 창고 (2026-10-30, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `b53c65cd`과 같은 파일)
- 정비 공창 내부 `IT_EvoWorks` · `PF_Interior_EvoWorks` · `SM_Interior_EvoWorks.fbx` (Blender `Interior_Evo.blend` 텍스트 `mw_builder`): 3 × 2칸 — 유리 볼트 천장 격납고 홀 둘 (다리 크레인), 수리 패드 넷 (도는 부품 `Pad0` ~ `3` · 용접 팔 · 진단 콘솔), 작업대 위 로봇 팔 `ArmA` · `ArmB`, 가운데 공용 부품 창고 (유리 원통 회전 선반 `CarouselA` · `B` · 건널목 둘)
- 새 `InteriorWelder` (공통 내부 코드): 패드 아래로 옮긴 토치 `Torch0` ~ `3` 끝에서 현장 수리와 같은 불꽃 (`InteriorFx.Spark`), 한 번에 하나 · 용접 중 토치 떨림 · 모듈이 꺼지면 멈춤. `InteriorSetup.SparkPath` → internal
- `InteriorTemplateBuilder.BuildEvoWorks` (문 자리 14, 조명 18, 환경음 기계), `ResidentSpotBaker` 기술자 · 정비공 8, 강조색 `M_Accent_Evo_MaintenanceWorks` · `M_Paint_Evo_MaintenanceWorks`, `InteriorKit.asset` 강조색 목록, MODELING 6-1 (빛 연출은 발광 구 말고 이펙트 + 닿는 도구 · 곡면 위 평평한 판 금지)

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-30) 같은 파일이 tycoon 커밋 `b53c65cd`에 있음.

## M-104. 비상 대응 센터 내부 — 지휘탑 · 출동실 · 긴급 보수실 (2026-10-30, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `c1c2f229`과 같은 파일)
- 비상 대응 센터 내부 `IT_EvoEmergency` · `PF_Interior_EvoEmergency` · `SM_Interior_EvoEmergency.fbx` (Blender `Interior_Evo.blend` 텍스트 `ec_builder`): ㄱ자 3칸 — 지휘탑 (원통 천장 · 둘레 고창 띠 · 도는 경광등 `Beacon` · 실제 정거장 지도 상황 테이블 = `InteriorStationMap` 눕힘), 출동실 (유리 발사관 속 진화 드론 `DroneA` · `DroneB` · 발사 콘솔 둘 · 소화약제 선반), 긴급 보수실 (주황 · 흰 아치 유리 볼트 · 보수판 이음선 용접 팔 `Torch0` = `InteriorWelder` · 보수판 선반)
- `InteriorTemplateBuilder.BuildEvoEmergency` (문 자리 8, 조명 14, 환경음 전기), `ResidentSpotBaker` 기술자 · 정비공 6, 강조색 `M_Accent_Evo_EmergencyCenter` · `M_Paint_Evo_EmergencyCenter`, `InteriorKit.asset` 강조색 목록

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-30) 같은 파일이 tycoon 커밋 `c1c2f229`에 있음.

## M-105. 창 바깥 화면 — 창을 방 오브젝트로 묶음 (2026-10-30, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `f68223e8`과 같은 파일 — 공통 내부 코드)
- 바깥 창은 방(모듈)마다 바깥 카메라가 그 방 모듈 바깥 모델을 숨기고 그린다. 창 렌더러를 방에 묶을 때 경계 상자 가운데 칸으로 정해, ㄱ자 비상 대응 센터는 창 덩어리 가운데가 빈 모서리 칸(옆 모듈 자리)에 떨어져 자기 바깥 모델 안쪽(흰색)을 비췄음 (칸 경계 0.5에 걸려 회전에 따라 달라짐)
- `InteriorBuilder.RoomOf` (렌더러 → 부모를 따라 방 오브젝트 → 모듈) 추가, `InteriorExteriorView.Create`에 `roomOf` (선택 인자, 없거나 방 밖이면 예전처럼 위치로), `InteriorMode`가 넘김. 템플릿 검사에서 기본 농장 유리도 가운데가 위 칸이었음 — 같이 고쳐짐

### `narrative` 합칠 때
- [x] 자동 합침 예상 (내부 공통 코드 3파일).

### `tycoon` 합칠 때
- [x] (2026-10-30) 같은 파일이 tycoon 커밋 `f68223e8`에 있음.

## M-106. 메인 메뉴 두 번째 모드 버튼 오류 — 복제 버튼의 실행 중 장식 · 효과를 떼고 새로 꾸밈 (2026-10-30, `main`)

**main에 넣은 것** (합본 `combined` 브랜치에서 찾음, 합본 커밋 `d09d5485`과 같은 파일)
- M-44 게임 모드 고리: 모드가 둘 이상이면 [새 게임] 버튼을 복제하는데, HoloSkin이 실행 중에 꾸민 버튼을 그대로 복제해 효과 `HoloButtonFx`의 내부 참조(실행 중에 채움)가 빈 채로 복사 → 매 프레임 NullReferenceException + 장식 두 벌. 모드가 하나인 서사판 · 모드 없는 타이쿤판에서는 드러나지 않았고, 합본 메인 메뉴 [캠페인, 엔드리스]에서 처음 드러남 (실행 확인 시험)
- `MainMenuController.CloneModeButton` (꺼진 채 복제 → 떼고 → 켬), `HoloSkin.StripRuntimeDecor(GameObject)` (장식 자식 · HoloButtonFx 떼기, 패널이면 옛 테두리 되살림)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (UI 2파일, 서사판에서 고치지 않은 줄).

### `tycoon` 합칠 때
- [ ] 자동 합침 예상 (타이쿤판은 M-44 이후 main을 아직 받지 않음 — main을 받을 때 함께).

## M-107. 자재 재생 플랜트 내부 — 유리 돔 아래 재생로 · 집게 크레인 · 벽 작업대 넷 (2026-10-31, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `eea4e963`과 같은 파일)
- 자재 재생 플랜트 내부 `IT_EvoReclaim` · `PF_Interior_EvoReclaim` · `SM_Interior_EvoReclaim.fbx` (Blender `Interior_Evo.blend` 텍스트 `mr_builder`): 2 × 2칸 — 천장 구멍을 덮는 유리 돔 (흰 갈비살 · 모듈 색 띠) 아래 둥근 단 위 재생로 (쇳물 · 유리 난간 · 깔때기 넷), 돔 꼭대기에서 도는 집게 크레인 `Gantry`, 머리 위 컨베이어 둘, 벽 작업대 넷 (선별대 · 주형 줄 · 분해 작업대 · 제어 콘솔 상태 화면 둘)
- `InteriorTemplateBuilder.BuildEvoReclaim` (문 자리 16, 조명 10, 환경음 열), `ResidentSpotBaker` 기술자 · 정비공 4, 강조색 `M_Accent_Evo_MaterialReclaimer` · `M_Paint_Evo_MaterialReclaimer`, `InteriorKit.asset` 강조색 목록
- MODELING 7-11: 천장 구멍 유리 돔 = 끝 뚜껑 없는 얇은 껍질 (회전체 뚜껑이 평평한 창 원판이 되어 갈비살을 가렸음)

### `narrative` 합칠 때
- [x] 자동 합침 예상. 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-31) 같은 파일이 tycoon 커밋 `eea4e963`에 있음.

## M-108. 자재 재생 플랜트 집게 크레인 — 컨베이어 덩이를 집어 쇳물에 넣음 · 작업대 판 뚫림 고침 (2026-10-31, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `8fe892f4`과 같은 파일)
- 새 `Interior/InteriorScrapCrane` (`InteriorRoomDisplay`): 남 컨베이어가 압축 폐자재 덩이 (`INT_EvoReclaim_Bale` 복제, 벽 쪽 덮개에서 나옴)를 돔 끝까지 실어 오면 붐이 돌고 트롤리가 나가 집게를 벌려 내려 쥐고, 들어 올려 돌아 쇳물 위에서 놓음 → `InteriorFx.Spark` 불꽃 · 가라앉음. 모듈이 멈추면 멈춤
- `InteriorTemplateBuilder.BuildEvoReclaim`: 크레인 조각마다 피벗 계층 (붐 → 트롤리 → 줄 · 집게 → 손가락 넷, 덩이 본) + `InteriorScrapCrane` (도는 부품 `Gantry` 없앰)
- 모델 `SM_Interior_EvoReclaim.fbx` · 프리팹: 크레인 조각 분리 · 붐 4.15로 늘림, 남 컨베이어 F + 2.1로 낮춤 + 벽 쪽 덮개, 분해 작업대 부서진 판 (기울어 윗면을 뚫던 것 → 꺾인 판 · 눕힌 판), 폐자재 통 = 위가 열린 통
- MODELING 6-1: 작업대 위 판을 가운데 높이만 정해 기울이지 않음 · 막힌 통에 판을 꽂지 않음

### `narrative` 합칠 때
- [x] 자동 합침 예상 (새 파일 1 + 진화 내부 빌더). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-31) 같은 파일이 tycoon 커밋 `8fe892f4`에 있음.

## M-109. 자재 재생 플랜트 분해 작업대 — 판을 휜 선체 조각으로 (2026-10-31, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `1be8523f`과 같은 파일)
- 금에서 꺾인 납작한 흰 판 둘이 "내용 없이 펼쳐진 책"으로 보였음 (사용자) → 휜 선체 조각 (원통 껍질 일부 · 두께 3.5cm · 찢긴 톱니 끝 · 모듈 색 띠, 아치처럼 엎음) + 작은 갈색 조각. 모델 `SM_Interior_EvoReclaim.fbx` · 프리팹 · Blender `mr_builder` `shard`
- MODELING 6-1에 규칙 추가

### `narrative` 합칠 때
- [x] 자동 합침 예상 (모델 · 프리팹만).

### `tycoon` 합칠 때
- [x] (2026-10-31) 같은 파일이 tycoon 커밋 `1be8523f`에 있음.

## M-110. 물류 허브 내부 — 하역문 · 화물선 시계 · 자동 창고 스태커 · 셔틀 레일 (2026-10-31, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `86fd5b99`과 같은 파일)
- 물류 허브 내부 `IT_EvoLogistics` · `PF_Interior_EvoLogistics` · `SM_Interior_EvoLogistics.fbx` (Blender `Interior_Evo.blend` 텍스트 `lh_builder`): 3칸 일자 도킹 — 북 = 화물선이 붙는 파노라마 창 · 화물 하역문 · 스캔 아치 · 팔레트, 남 = 자동 창고 칸 둘 (스태커), 천장 = 천창 · 셔틀 레일 · 덮개 넷, 양 끝 = 배차 콘솔 (상태 화면 둘) · 포장대 · 저울 · 카트
- 새 `Interior/InteriorCargoBoard` (`InteriorRoomDisplay`): 하역문 위 실제 화물선 시계 — `CargoSystem` 진행도 · `DefenseSystem` 가동률로 남은 시간, `Delivered`로 도착 알림 10초 깜빡임 (색약: 글자 · 밝기). 패널 꼴은 `InteriorArrivalBoard.Panel`
- 새 `Interior/InteriorLogistics`: 스태커 (나르는 상자 둘 · 빈 칸 셋 사이로 넣고 뺌, 방금 꺼낸 · 넣은 칸 피함) · 셔틀 (덮개 속에서만 상자 켜고 끔). 모듈이 멈추면 멈춤
- `InteriorTemplateBuilder.BuildEvoLogistics` (문 자리 11, 조명 11, 환경음 기계, 피벗 계층 · 두 컴포넌트), `ResidentSpotBaker` 정비공 5, 강조색 `M_Accent_Evo_LogisticsHub` · `M_Paint_Evo_LogisticsHub`, `InteriorKit.asset` 강조색 목록
- MODELING 7-11: 나르는 장치는 움직이는 전 범위에서 실은 물건 · 몸체가 겹치지 않게 (짐판 상자가 운반 기둥과 겹쳤음)

### `narrative` 합칠 때
- [x] 자동 합침 예상 (새 파일 2 + 진화 내부 빌더). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-31) 같은 파일이 tycoon 커밋 `86fd5b99`에 있음.

## M-111. 물류 허브 강조색 바로잡음 (2026-10-31, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `9bbf312e`과 같은 파일)
- M-110에서 물류 허브 내부 강조색을 기본 화물 터미널 색 (#7CD957)으로 잘못 넣었음 → `RecipeSetup` 물류 허브 색 #8FE0B0. `M_Accent_Evo_LogisticsHub` · `M_Paint_Evo_LogisticsHub` 색만 바꿈 (GUID 그대로), `BuildEvoLogistics` 값

### `narrative` 합칠 때
- [x] 자동 합침 예상 (재질 2 · 빌더 한 줄).

### `tycoon` 합칠 때
- [x] (2026-10-31) 같은 파일이 tycoon 커밋 `9bbf312e`에 있음.

## M-112. 대형 창고 내부 — 고창 다리 크레인 · 높은 선반 세 줄 · 회전 보관탑 (2026-10-31, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `fffd0083`과 같은 파일)
- 대형 창고 내부 `IT_EvoStorage` · `PF_Interior_EvoStorage` · `SM_Interior_EvoStorage.fbx` (Blender `Interior_Evo.blend` 텍스트 `bs_builder`): 2 × 2칸 칸막이 없는 한 공간 — 가운데 양면 3단 높은 선반 세 줄 위 고창 천장 (창살 촘촘한 고창 · 천창 · X자 아치 리브), 네 귀 유리 회전 보관탑 (`Carousel0` ~ 3), 벽 = 크레인 조작 책상 (상태 화면 둘) · 재고 카운터 · 입고 작업대 · 출고 팔레트
- 새 `Interior/InteriorStorageCrane` (`InteriorRoomDisplay`): 고창 레일의 다리 · 트롤리 · 줄 · 집게가 윗단 상자 셋을 빈 윗단 칸 (넷)으로 옮김 (방금 놓은 상자 · 집은 칸 피함). 모듈이 멈추면 멈춤
- `InteriorTemplateBuilder.BuildEvoStorage` (문 자리 16, 조명 11, 보관탑 도는 물체 넷, 환경음 기계, 크레인 피벗 계층), `ResidentSpotBaker` 정비공 6, 강조색 `M_Accent_Evo_BigStorage` · `M_Paint_Evo_BigStorage` (#B0C0A0), `InteriorKit.asset` 강조색 목록

### `narrative` 합칠 때
- [x] 자동 합침 예상 (새 파일 1 + 진화 내부 빌더). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-31) 같은 파일이 tycoon 커밋 `fffd0083`에 있음.

## M-113. 조선소 내부 — 유리 아치 건조 도크 · 용접 갠트리 · 선체 판 공방 · 출항 관제 (2026-10-31, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `c69d5b56`과 같은 파일)
- 조선소 내부 `IT_EvoShipyard` · `PF_Interior_EvoShipyard` · `SM_Interior_EvoShipyard.fbx` (Blender `Interior_Evo.blend` 텍스트 `sy_builder`): 3 × 2칸 한 홀 — 가운데 = z 방향 유리 아치 아래 짓는 화물선 (뒤 반 = 판 붙인 선체 · 엔진 셋 · 날개 · 별 배지, 앞 반 = 골조) · 아치 레일 용접 갠트리 · 북 출항 게이트 (도킹 앞면, 연결 없음) · 화물선 시계 판, 서 = 선체 판 공방 (용광로 · 롤러 길 · 3롤 굽힘기 · 판 받침대 · 완성 판 수레 · 홀로 탁자 · 판 조립대 로봇 팔), 동 = 출항 관제 콘솔 (상태 화면 둘) · 수리 드론 거치대 · 검사 아치 드론 · 엔진 점검 지그 · 조종실 모듈 대차
- 새 `Interior/InteriorShipyard` (`InteriorRoomDisplay`): 갠트리가 판 이음선 셋을 옮겨 다니며 토치를 선체에 대고 한쪽씩 용접 (`InteriorFx.Spark`, 옮길 때 토치를 뗌). 모듈이 멈추면 멈춤. 판 조립대 = `InteriorWelder`, 게이트 위 = `InteriorCargoBoard` 재사용
- `InteriorTemplateBuilder.BuildEvoShipyard` (문 자리 19, 조명 11, 도는 물체 6, 환경음 기계, 갠트리 피벗 · 토치), `ResidentSpotBaker` 기술자 · 정비공 8, 강조색 `M_Accent_Evo_Shipyard` · `M_Paint_Evo_Shipyard` (#90C8B0), `InteriorKit.asset` 강조색 목록

### `narrative` 합칠 때
- [x] 자동 합침 예상 (새 파일 1 + 진화 내부 빌더). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-31) 같은 파일이 tycoon 커밋 `c69d5b56`에 있음.

## M-114. 자동화 센터 내부 — 유리 돔 학습 코어 · 홀로 팔이 따라 하는 실습 팔 · 정비 기록 연구실 (2026-10-31, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `f162c53f`과 같은 파일)
- 자동화 센터 내부 `IT_EvoAutomation` · `PF_Interior_EvoAutomation` · `SM_Interior_EvoAutomation.fbx` (Blender `Interior_Evo.blend` 텍스트 `ac_builder`): ㄱ자 3칸 기록 → 학습 → 실습 — 모서리 = 천장 구멍 유리 돔 아래 매달린 코어 구 · 도는 궤도 고리 둘 · 코어 탁자 위 홀로 팔 · 연구 책상 둘, +x = 실습 정비 베이 (천창 · 고장 판 · 로봇 팔 · 정비 콘솔 · 예비 판 선반 · 정비 로봇 셋 · 부품 수레), +z = 정비 기록 연구실 (서버장 · 기록 투영대 · 귀퉁이 책상 둘), 천장 = 기록이 흐르는 유리 관 둘
- 새 `Interior/InteriorMirrorArm` (`InteriorRoomDisplay`): 실습 팔이 금 두 줄을 번갈아 용접 (`InteriorFx.Spark`, 옮길 때 아래 팔을 들어 토치를 뗌), 홀로 팔이 같은 각도로 따라 움직임. 모듈이 멈추면 멈춤
- `InteriorTemplateBuilder.BuildEvoAutomation` (문 자리 14 — 외형 면이 있는 바깥 면 8 + 칸마다 해치, 조명 11, 도는 물체 5, 환경음 전기, 팔 · 홀로 팔 피벗), `ResidentSpotBaker` 연구원 · 기술자 · 정비공 6, 강조색 `M_Accent_Evo_AutomationCenter` · `M_Paint_Evo_AutomationCenter` (#C8B0FF), `InteriorKit.asset` 강조색 목록

### `narrative` 합칠 때
- [x] 자동 합침 예상 (새 파일 1 + 진화 내부 빌더). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-31) 같은 파일이 tycoon 커밋 `f162c53f`에 있음.

## M-115. 보안청 내부 — 민원 창구 · 검색 아치 · 운석 예보 레이더 · 예보 방향으로 도는 포탑 받침 (2026-10-31, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `987c77d4`과 같은 파일)
- 보안청 내부 `IT_EvoSecurity` · `PF_Interior_EvoSecurity` · `SM_Interior_EvoSecurity.fbx` (Blender `Interior_Evo.blend` 텍스트 `se_builder`): ㄱ자 3칸 — 남 홀 = 민원 · 치안 창구 (남쪽 문 안 보안 검색 아치 · 로비 바닥 별 배지 · 창구 셋 (유리 가림막 · 번호판 · 직원 의자) · 대기 의자 두 줄 · 발권기 · 둥근 천창 아래 순찰 드론 · 순찰 장비함 · 드론 충전대), 북 탑 = 감시 · 요격 관제 (레이더 상황판 · 휜 화면 벽 · 경광등 · 서 벽 정거장 지도 · 천장 포탑 받침 · 귀퉁이 관제 책상 둘)
- 새 `Interior/InteriorTurretAim` (`InteriorRoomDisplay`): 평소 경계 회전 · 유성우 · 포격 예보 방향으로 돎 · 낙하 중 쌍포 약실 반동. 모듈이 멈추면 멈춤
- `InteriorQueueBoard`: 창구 · 통로 값의 틀 각 `ConfigureFrame` (창구 줄이 x축과 나란한 방) — 행정 관제소는 0 그대로
- `InteriorExteriorView.RenderersOf`: 숨길 모듈 렌더러를 그릴 때마다 다시 모음 — 패드를 들면 생기는 선택 테두리 복제본(`_Rim`)이 처음 목록에 없어 창에 청록 빛줄기가 비쳤음 (모든 내부 공통)
- `InteriorTemplateBuilder.BuildEvoSecurity` (문 자리 14, 조명 11, 도는 물체 2, 환경음 생활, 번호표 · 레이더 · 지도 · 포탑 피벗), `ResidentSpotBaker` 기술자 + 일터 없는 주민 8 · 대기 의자 12 ("민원 보는 중"), 강조색 `M_Accent_Evo_SecurityBureau` · `M_Paint_Evo_SecurityBureau` (#7FA8FF), `InteriorKit.asset` 강조색 목록

### `narrative` 합칠 때
- [x] 자동 합침 예상 (새 파일 1 + 진화 내부 빌더 · 번호표 · 바깥 창). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-10-31) 같은 파일이 tycoon 커밋 `987c77d4`에 있음.

## M-116. 봇: 칸 제한을 보고 자리를 찾음 · 합성 시작 조건을 규칙으로 (2026-11-01, `main`)

**main에 넣은 것** — 서사판 14-1e (4장 위기 파편 띠 · 필수 목표 '진화 모듈 하나 만들기'를 캠페인 봇이 실제로 하게)
- `BalanceBot.TryFindPlacement` · `HasAnyPlacement`: 칸을 정하는 쪽(`BuildZone`)이 있으면 허용된 자리만 (`ZoneAllows`) — 공간 규칙만 보면 막힌 칸을 지을 수 있다고 잘못 알았음. 칸을 정하는 쪽이 없으면 결과 그대로
- `BalanceBotExpansion.DecideExpansion`: 규칙을 정하는 쪽이 있으면 합성 규칙이 열린 때부터 (타이쿤판 13-4와 **같은 줄**), 없으면 예전대로 도시급부터

### `narrative` 합칠 때
- [x] 자동 합침 예상. 캠페인 봇 4장 측정에 씀.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상 (`DecideExpansion`은 타이쿤판과 같은 내용, 자리 찾기는 칸을 정하는 쪽이 없어 그대로).

## M-117. 봇: 합성 계획을 고르는 고리 (2026-11-01, `main`)

**main에 넣은 것** — 서사판 14-1e 측정: 캠페인 봇이 4장에서 레시피마다 합성하다 무너짐. 합성 계획 시작 기준(금속 저장 한도의 60%)이 핵융합로 저축액보다 낮아, 금속이 모일 때마다 재료에 써서 발전이 모자라고 생산이 떨어짐
- `BalanceBot.SynthesisWanted` (`Func<RecipeData, bool>`, null = 해금된 레시피 모두 — 기존 결과 그대로): 새 합성 계획을 세울 레시피를 측정 확장이 고름. 서사판 캠페인 봇 = 필수 목표 몫만

### `narrative` 합칠 때
- [x] 자동 합침 예상. `CampaignBotExtension`이 채움.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상 (타이쿤판은 비워 둠). 타이쿤판 봇도 금속 저장 한도가 작은 구간에서 같은 일이 있는지는 따로 확인할 만함.

## M-118. 게임 오버 뒤 시뮬레이션 멈춤 (2026-11-01, `main`)

**main에 넣은 것** — 사용자 피드백: 게임 오버 상태에서 시간이 흘러 건물 파괴음이 계속 들림. 일시정지는 결과 화면(`ResultScreen.Show`)에만 있었고 시뮬레이션은 게임 오버를 몰라, 시계가 다시 돌면 노후화 · 파괴 · 주민 이탈이 그대로 이어졌음 (이번에 들린 것은 플레이 확인 명령이 시계를 직접 푼 경우)
- `SimulationHost.HandleTicked`: `Session.IsGameOver`면 틱을 넘기지 않음 — 게임 화면에서는 모든 틱 단계가 멈춤. 시스템마다 있던 `IsGameOver` 검사는 그대로 둠. 밸런스 봇 · 시험은 `Tick`을 직접 불러 결과 그대로
- **`StationSimulation.Tick` 안에 넣지 말 것**: 시험의 '사건이 올 때까지 `while`로 틱'(`ResearchTests` 조기 경보: 인구 4 · 집 0이라 바로 게임 오버)이 끝나지 않아 Unity가 멈췄음 (2026-11-01)

### `narrative` 합칠 때
- [x] 자동 합침 예상. 플레이 확인: 게임 오버 뒤 일시정지를 일부러 풀어 시계가 90틱 더 돌아도 경과 시간 · 인구 · 파괴 수 그대로, EditMode 486개 통과.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 게임 오버 화면과 재시작은 그대로.

## M-119. 상태 패널이 큰 숫자 · 요구 8종을 받게 (2026-11-01, `main`)

**main에 넣은 것** — 사용자 요청: 인구가 세 자리면 "217/217상한 91"처럼 붙고, 뒤에는 4자리가 넘을 테니 미리 고려. 패널 글 폭 400px를 실제 글꼴로 재어 정함 (값 칸 176px)
- 요구 줄: 항목 단위로 줄을 바꿈 (`_populationText` 줄바꿈 켬 · `<indent=36%>` · 항목마다 `<nobr>`). 요구 8종 · 5자리까지 패널 안. `상한`은 요구 줄 오른쪽 칸에서 **만족도 옆**으로 ("100 / 상한 91")
- 전력 줄: 1000부터 소수를 뺌 (소수까지 4자리면 179px로 넘침). "공급  / " 띄어쓰기 하나로 줄임
- 금속 줄 `남김`: 고정 칸(58%)을 없애고 재고 바로 뒤에 (재고 5자리부터 겹쳤음). 지금 막고 있는 자원은 "남김" 대신 렌치 아이콘
- `HudText.Amount`: 재고 · 한도 · 배터리 · 전력 · 남김 칸은 10만부터 "123k" (내림). 인구 줄 · 요구 줄은 칸 제약이 없어 그대로

### `narrative` 합칠 때
- [x] 자동 합침 예상. 플레이 확인: 지금 값 + 패널 글에 5자리 · 요구 8종을 넣어 칸 겹침 없음 · 장 카드가 패널 아래로 따라옴, EditMode 487개 통과.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 패널은 공통 코드라 값을 따로 고칠 것 없음, 씬 값도 바꾸지 않음.

## M-120. 칸 단위 방사선 + 집 환경 고리 (2026-11-01, `main`)

**main에 넣은 것** — 서사판 14-2 5장 환경 (REDESIGN S1 · S2, 사용자 결정 2026-11-01). 값 · 이유 = BALANCE '칸 단위 방사선'
- `RadiationSystem` (`StationSimulation.Radiation`, 열 바로 뒤): 규칙 `StationRule.Radiation`이 열려야 동작 — 등급 조건 없음, 닫혀 있으면 모두 0. 집마다 방사선 = 우주(두께) · 방출 중 큰 값 − 차폐, `SpaceMultiplier` = 폭풍 배율, `ShelterCapacity` = 대피 정원 합
- `ModuleData`: `RadiationOutput` · `RadiationLayers` · `RadiationRemoval` · `ShelterCapacity` / `BalanceConfig`: Radiation 헤더, `HomeHeatComfort`
- `HeatSystem.OutputScale` · `RemovalScale` (위기 등이 바꾸는 배율, 1 = 그대로) · `ResidentTrait.Cooler` + `ResearchEffects.HeatRemovalMultiplier` (방열 통로, 개인 특성 정의는 없음 — M-50 손재주와 같은 방식)
- `ResidentRoster.HomeStress` (주민 × 집 → 힘든 정도, null = 없음): 있으면 자동 배정이 피함 · 힘든 주민을 덜 힘든 빈집으로 틱마다 8명까지 옮김(고정 주민 제외) · 이탈 때 먼저 떠남 · `StressMoodPerResident` × 수만큼 상한 감소(`StressMoodMax`까지) · `StressExempt` = 세지 않는 수(대피 정원) · `StressedCount` · `StressMood`
- `RosterView`: 힘든 주민 · 이사 고를 때 "집이 힘듦"
- `HeatMapView`: J 지도에 방사선 높은 집 (같은 뷰, 씬 변경 없음) · 조작 안내 "열 · 방사선 지도 보기" / `HudText`: 모듈 툴팁 4줄 / `SelectionActionsPanel`: 거주 모듈 "집 환경" / `ResourcePanel`: 만족도 옆 `상한`을 요구 · 특성 · 정책 · 집 환경을 다 더한 값으로
- 에셋 (`SpaceStation/Grade Rules/Setup Radiation`과 같은 값): 핵융합로 · 융합 발전소 · 융합 플랜트 방출, 장갑 격벽 · 외벽 두께 · 차폐, **방사선 차폐실 · 차폐벽 '준비 중' 풀고 `_requiredRule` = Radiation**
- 밸런스 봇 · 기존 시험: 규칙을 열지 않으면 결과 그대로

### `narrative` 합칠 때
- [x] 합침 때 `BALANCE.md` 끝에서 충돌 (양쪽 다 끝에 더함) — 둘 다 남김. 5장이 규칙을 열고 `HomeStress`를 붙임.

### `tycoon` 합칠 때
- [x] 2026-11-28 받음 (CONNECT 7번 ① — 코드 · 시험만 3-way, tycoon `MERGE_NOTES_TYCOON`): 국가급 해금 선택 "방사선 차폐"로 엶 · 힘든 주민은 엔드리스 `EndlessHomeComfort` (보통 한도 4 + 특성). 차폐실 · 차폐벽이 "잠김 · 칸 단위 방사선"으로 보임 (규칙을 정하는 쪽이 있는 판) — 국가 단계에서 규칙을 열지 그때 정함 (BALANCE 표 '5 국가 — 방사선 차폐는 시스템이 생기면 여기에'). `tycoon` `BalanceBot`은 방사선을 모름.

## M-121. 안내 단계 '열 · 방사선 지도 열기' (2026-11-01, `main`)

**main에 넣은 것** — 서사판 14-2c 5장 안내 (M-51 합성 안내와 같은 방식)
- `TutorialGoal.OpenEnvironmentMap` · `TutorialRunner.ReportEnvironmentMap` (`HeatMapView`가 지도를 켤 때 알림) · `TutorialView` 안내 줄. 다른 안내에는 영향 없음

### `narrative` 합칠 때
- [x] 자동 합침됨. 5장 환경 안내가 씀.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상 (쓰지 않음).

## M-122. 방사선 폭풍 연출 · 이탈 사유 (2026-11-01, `main`)

**main에 넣은 것** — 서사판 14-2d 5장 위기 '항성 폭풍'이 쓸 연출. 새 화면을 만들지 않고 태양 폭풍 것을 씀
- `RadiationSystem.StormActive` (`SpaceMultiplier` > 1) → `SolarStormFx`(화면 톤 · 패널 스파크) · `GameAudio`(폭풍 소리) · `InteriorAtmosphere`(내부 지직거림)가 함께 켜짐 · `InteriorRadiationBoard` "방사선 폭풍 · 매우 높음 · 대피"
- `PopulationChangeReason.Environment` ("열 · 방사선") — 알림 · 주민 기록
- `HeatMapView` 라벨 상한 (보임 24 · 가려진 위험 8, 위험 → 방사선 → 나머지 순): 모듈 400개 정거장에서 '안쪽 과열' 라벨 100개 넘게 떠 읽을 수 없었음. 가려진 일반 과열은 라벨 없음, 상자 · 왼쪽 아래 수는 그대로
- 규칙을 열지 않거나 배율을 바꾸지 않으면 그대로

### `narrative` 합칠 때
- [x] 자동 합침됨. 항성 폭풍이 배율을 바꿈.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상 (쓰지 않음).

## M-123. 자동 정비 알림 끔 · 보호선 교착 수정 (2026-11-02, `main`)

**main에 넣은 것** — 서사판 14-3 직접 플레이에서 나온 문제
- `StatusBar`: 자동 정비 완료 문구를 띄우지 않음 (사용자 피드백 — 잦아서 하단 짧은 알림을 다 가림). 일괄 정비 문구 · 자동 정비 대기(보호선) 문구는 그대로. `Performed` 이벤트는 그대로라 소리 등 다른 구독자는 영향 없음
- `MaintenanceAutomation`: 맨 앞 작업 비용 + 보호선이 저장 한도를 넘으면 자원이 꽉 차도 영원히 대기해 자동 정비 전체가 멈췄음 (플레이: 재건축 485 + 보호선 100 > 한도 500 → 금속 500인데 "85 더 모이면 정비", 노후 97개). 이제 **꽉 찼을 때 처리**, 저장 한도보다 비싼 작업은 건너뛰고 다음 작업 처리. `ReserveLine` 표시값은 그대로
- 시험 2개

### `narrative` 합칠 때
- [x] 자동 합침됨.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 사회 시험에서 보호선이 높을 때 값비싼 모듈이 꽉 찬 뒤 처리되는지 확인.

## M-124. 거주 타워 수용 +40 · 방사선 안내 (2026-11-02, `main`)

**main에 넣은 것** — 서사판 14-3 직접 플레이 보완 (사용자 결정)
- `MD_Evo_HabitatTower` 수용 30 → **40**: 붙여 지은 집 4채(인접 보너스로 34~36)보다 적어 합칠 이유가 없었음. `BALANCE.md` 진화 모듈 표
- `HeatMapView` 방사선 줄: "안쪽 칸" → "위 · 아래 · 옆 중 가장 얇은 쪽으로 정해짐 · 장갑 격벽 2겹" (플레이에서 지붕이 빈 집을 안쪽으로 잘못 알고 지음)

### `narrative` 합칠 때
- [x] 자동 합침됨.

### `tycoon` 합칠 때
- [ ] 거주 타워 수용이 오름 — 사회 시험 · 봇 등급 진행 영향 확인.

## M-125. 자동 수리 · 정비 순서 · 바닥 경고 · 요구 부족 표시 · 이벤트 간격 고리 (2026-11-02, `main`)

**main에 넣은 것** — 서사판 14-3 직접 플레이에서 나온 문제 (반복 수리 · 원인 모를 붕괴 · 노후 파괴)
- `MaintenanceAutomation.AutoRepair` (기본 꺼짐, 정비 자동화 연구 뒤 창에서 켬): 파손을 급한 순서로 수리 대기열에. 보호선을 따지지 않음 · 저장됨 (`HasAutoRepair` — 옛 세이브는 모드 기본값). 켜져 있으면 파손 알림 끝이 "자동 수리 등록"
- `MaintenanceAutomation` 정비 순서: 비용을 못 내면 건너뛰고 더 싼 작업을 먼저. 내구도 25% 아래(`UrgentRatio`)면 거기서 멈춰 그 모듈 몫을 모음 — 비싼 맨 앞 작업이 싼 정비까지 기다리게 하던 문제
- `ResourcePanel`: 산소 · 물 · 식량이 60초 안에 바닥나면 "물 38초 뒤 바닥 · 물을 쓰는 발전 · 생산도 멈춥니다" · 내구도 15 이하면 "파괴 임박 n개 · 내구도 0이 되면 사라집니다"
- `DefenseRangeView`: 의료 · 여가 모듈을 고르면 그 요구를 절반도 못 받는 집을 붉게 표시
- `EventScheduler.MinGapAfterEnd` (기본 0 — 난수 순서 그대로): 지속형 이벤트가 끝나고 이 시간 동안 같은 이벤트를 뽑지 않음
- `ResearchView`: 자동 수리 단추 · 내구도 0 파괴 안내 문구
- 시험 4개

### `narrative` 합칠 때
- [x] 자동 합침됨. `ChapterSystem`이 자동 수리 · 간격을 켬.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 정비 순서가 바뀌어 봇 결과가 달라질 수 있음 (보호선에 막히는 판). 자동 수리 · 이벤트 간격은 쓸지 정할 것.

## M-126. 핵융합로 냉각수 고갈 때 낮은 출력 · 거주 타워도 주거 단지 (2026-11-02, `main`)

**main에 넣은 것** — 서사판 14-3 직접 플레이에서 나온 문제
- `ModuleData._dryRunFactor` (기본 0 = 지금처럼 멈춤) · `MD_FusionReactor` 0.5: 입력이 바닥나도 멈추지 않고 그 비율로 가동, 입력은 쓰지 않음. 물 0 → 핵융합로 정지 → 전력 → 재활용기 멈춤 → 물 0으로 도는 고리를 끊음 (플레이: 45초 만에 물 370 → 0 → 전력 41 · 산소 -56/s, 세 번 겪음). `ResourceSimulation.DryRunModuleCount` · 패널 "냉각수 없이 낮은 출력: n기" · 모듈 설명 줄
- `AdjacencyRules`: 거주 모듈 옆 거주 타워도 주거 단지 +1 (최대 3회) · 거주 타워 옆 거주 모듈당 +1 (최대 6회). 타워를 지으면 옆 집 보너스가 사라져 정거장 수용이 243 → 234로 줄던 함정
- 시험 1개

### `narrative` 합칠 때
- [x] 자동 합침됨.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 봇 결과가 달라질 수 있음 (물 고갈 판 · 타워 수용).

## M-127. 행정 관제소 준비 중 풀기 · 연계 연구 2종 · 달램 통로 (2026-11-02, `main`)

**main에 넣은 것** — 서사판 6장(14-4) 고리, 타이쿤판은 값이 바뀌지 않게
- `MD_Administration`: 준비 중을 풂 (보안청 재료, 타이쿤판은 이미 풀려 있어 같은 값). `NewModulesSetup`도 같이 — 메뉴를 다시 돌려도 잠기지 않음
- `ResearchStat` 끝에 `HeatOutputMultiplier` · `SecurityRadiusExtra` · `TensionCalmBonus`, `ResearchEffects` 같은 이름 값 (기본 = 중립). `HeatSystem` 발열 × 값, `ServiceRadius`는 치안을 맡는 모듈만 +칸. `TensionCalmBonus`는 공통 바닥이 읽지 않음 (긴장도를 쓰는 판이 읽음)
- 연계 연구 2종 `LR_CoolingLoop` 냉각 순환 (융합 발전소 → 모든 모듈 발열 -25%) · `LR_JointPatrol` 공동 순찰 (보안청 → 치안 모듈 반경 +1칸), 비용 산소 · 물 80 · 금속 220 · 전력 14 · 180초 (공공 복지와 같은 값). `ResearchExpansionSetup` · `ResearchExpansionConfig`
- `ResidentTrait.Peacemaker` 달램 통로 + `ResearchEffects.TraitCalmMultiplier` (Artisan · Cooler와 같은 방식 — 개인 특성 정의는 없음)
- 시험 2개

### `narrative` 합칠 때
- [x] 자동 합침됨. 6장이 행정 관제소를 열고 강아지 · 긴장도가 통로를 읽음.

### `tycoon` 합칠 때
- [ ] 자동 합침 예상. 연계 연구가 2개 늘어 봇 연구 순서가 달라질 수 있음 (냉각 순환은 열 쪽 값이 줄어듦). 쓰지 않으려면 그 판 설정 목록에서 뺄 것.

## M-116. 2단계 플레이어 직접 체험 8가지 기록 (2026-11-02, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `d6e9c31a`과 같은 파일)
- `MODELING.md` 7-10: 2단계 내부에서 플레이어가 직접 타거나 들어가는 체험 8종 표 (대형 토러스 기차 · 연구원 미로 · 요새 포대 폭죽놀이 · 화물 환적장 후룸라이드 · 식량 공장 관람차 · 드론 정비창 드론 비행 · 시민 회관 스텔라돔 · 저장 단지 회전목마). 문서만 — 코드 · 에셋 변경 없음

### `narrative` 합칠 때
- [ ] 자동 합침 예상 (문서만).

### `tycoon` 합칠 때
- [x] (2026-11-02) 같은 파일이 tycoon 커밋 `d6e9c31a`에 있음.

## M-128. 그리드 허브 내부 "번개 정원" — 2단계 개방형 첫 방 · 우주복 · 압력 막 · 번개 (2026-11-02, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `628e995e`과 같은 파일)
- 그리드 허브 내부 `IT_EvoGridHub` · `PF_Interior_EvoGridHub` · `SM_Interior_EvoGridHub.fbx` (Blender `Interior_Evo.blend` 텍스트 `gd_builder`): 3×2칸 한 층 넓은 정원 — 가운데 둥근 전시관 (빛 나선 기둥 · 금빛 아치 입구 둘 · 관제 단말) + 테슬라 탑 · 도는 배전 고리, 번개 나무 여섯 · 화단 · 퍼걸러 길 · 귀퉁이 벤치 · 송전 단자. 하늘 = 창 셰이더 껍질 `_Sky` (바깥이 진짜로 보이고 이웃 방 내부를 가림), 해치는 바닥 6개
- 2단계 키트 `SM_InteriorKit_Evo2.fbx` · 재질 `M_InteriorEvo2*` (`InteriorSetup` 경로 · 조각 전환), `InteriorKit.asset` 2단계 키트 · 강조색 목록
- 새 `Interior/InteriorOpenAir` + `SM_ResidentSuit.fbx` + `M_InteriorSuitHelmet`: 실내 구역 밖 주민 = 유리 헬멧 · 금빛 목 테 · 등 팩, 들어오면 끔. 치수는 동물마다 쉬는 자세로 재서 본 기준으로 저장. 귀가 긴 동물은 귀만 유리 밖으로 + 유리 면에 눕는 금빛 고리 (귀를 따라 면을 미끄러짐)
- 새 `Interior/InteriorLightning` (나무 번개 깜빡임 · 번쩍 빛, 방에 있을 때만)
- 새 셰이더 `Art/Shaders/PressureVeil` · `M_InteriorEvo2Curtain` (압력 막: 도는 안개 · 테두리 금빛 · 빛 알갱이, UV = 아치 기준 미터)
- `InteriorTemplateBuilder.BuildEvoGridHub` (문 자리 = 바닥 해치 6, 조명 16 + 번쩍 빛 1, 도는 물체 2, 환경음 전기), `ResidentSpotBaker` 기술자 + 앉는 자리 20 · 서는 자리 8 ("정원 구경 중"), 강조색 `M_Accent_Evo_GridHub` · `M_Paint_Evo_GridHub` (#FFE07A), `MODELING.md` 7-11 2단계 개방형 방

### `narrative` 합칠 때
- [ ] 자동 합침 예상 (새 파일 + 진화 내부 빌더). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-11-02) 같은 파일이 tycoon 커밋 `628e995e`에 있음.

## M-129. 궤도 미러 빛줄기: 선 → 거울 지름만큼 넓은 반사 빛기둥 (2026-11-02, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `8a970b1d`과 같은 파일) — 사용자 "모듈 자체에서도, 내부 템플릿에서도 그냥 선 같아 보여서 반사광 느낌이 안 나"
- `LightBeamFx`: 빛띠 폭 = 해바라기마다 거울 지름 × 1.35 (`_mirrorDiameters`) → 수신기 쪽 `_receiverDiameter`로 모임. 예전 값(폭 0.075 → 0.03)은 거울 지름의 절반 아래라 선으로 보였음. 띠를 8토막으로 (폭이 변하는 띠의 대각선 자국)
- `LightShaft` 셰이더: 넓고 옅은 몸통 + 가운데 심 · 길이로 뻗은 빛 결 (`_Streak`) · 거울 쪽이 환한 반사 지점 · 수신기 쪽만 스며듦. 이 셰이더를 쓰는 곳은 궤도 미러뿐
- `StationArtBuilder.WireLightShafts`: 거울 재질(`M_Mirror`) 꼭짓점으로 빛줄기마다 지름을 잼. `PF_Evo_OrbitalMirror` 값 갱신

### `narrative` 합칠 때
- [ ] 자동 합침 예상. 프리팹은 이 파일로.

### `tycoon` 합칠 때
- [x] (2026-11-02) 같은 파일이 tycoon 커밋 `8a970b1d`에 있음.

## M-130. 궤도 미러 내부 "해바라기 정원" · 3D 빛기둥 · 열린 갑판의 문 (2026-11-02, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `de07f882`과 같은 파일)
- 궤도 미러 내부 `IT_EvoOrbitalMirror` · `PF_Interior_EvoOrbitalMirror` · `SM_Interior_EvoOrbitalMirror.fbx` (Blender `Interior_Evo.blend` 텍스트 `om_builder`): 4×2칸 + 가운데 위 2×2 — 거울 해바라기 열여섯 · 화단을 가르는 오솔길 · 거울 데이지 · 돌 마당 · 서 · 동 · 남 길 · 유리 덮개 속 진짜 해바라기 · 별 관측경 · 벤치, 가운데 전시관 (압력 막 아치 셋 · 해 우물 혼천의 · 해시계 바닥 · 북쪽 콘솔 둘), 위 집광탑 (금빛 해살 왕관 · 도는 거울 고리)
- 새 `Interior/InteriorHeliostat`: 해바라기 머리가 실제 태양을 따라 돎 (거울 면 = 해 방향과 수신기 방향의 가운데), 빛기둥 시작 면도 같이 옮김
- `LightBeamFx`: 카메라를 향한 띠 → 3D 빛기둥 (아래 테두리 = 거울 테두리, 거울 면도 빛남, `_mirrorNormals` · `SetMirror`), `LightShaft` 셰이더는 시선과 법선으로 윤곽을 흐리게 · `_Level` (모듈 상태), `PF_Evo_OrbitalMirror` 값 갱신 — 사용자 "빛줄기 시작점 해바라기 표면에서 명확하게"
- 2단계 키트 `SM_InteriorKit_Evo2.fbx`: 열린 갑판의 문 자리 — `KIT_Wall_Evo2` = 유리 난간 + 하늘 조각, `KIT_WallDoor_Evo2` = 둥근 문 (금빛 부채살). `InteriorSetup` 키트 슬롯 Evo2Glass · Evo2Sky, 재질 `M_InteriorEvo2Mirror`
- `InteriorTemplateBuilder.BuildEvoOrbitalMirror` (문 자리 4, 아래 해치 8, 조명 17, 도는 물체 3, `AddLightShafts` · `AddOpenAir`로 묶음), `ResidentSpotBaker` 기술자 + 앉는 자리 24 · 서는 자리 8 ("정원 구경 중"), 강조색 `M_Accent_Evo_OrbitalMirror` · `M_Paint_Evo_OrbitalMirror` (#FFE89A), `InteriorKit.asset`, `MODELING.md` 7-11

### `narrative` 합칠 때
- [ ] 자동 합침 예상 (새 파일 + 진화 내부 빌더). 그 뒤 메뉴 Build Evolved Templates.

### `tycoon` 합칠 때
- [x] (2026-11-02) 같은 파일이 tycoon 커밋 `de07f882`에 있음.

## M-131. 빛기둥 광량 · 감쇠 조절, 플라즈마 잡음, 번개 심 (2026-11-02, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `4975ff24`과 같은 파일) — 사용자 플레이 의견 넷
- `LightShaft` 셰이더 재질 슬라이더: 광량 · 감쇠 · 반사 지점 · 거울 면 빛 · 윤곽 · 빛 결 잘기 · 진하기. 바깥 `M_LightShaft` · 내부 새 `M_InteriorLightShaft` 따로, 기본값 낮춤, 빛 결 잘기 7 → 0.8 (줄이 넓고 적게). `LightBeamFx`의 색 칸은 없앰 (밝기는 재질 한 곳)
- `Plasma` 셰이더: 도메인 왜곡 · 대비 · 능선 잡음 빛 실 (슬라이더), 가산 / 불투명 (`_DstBlend` · `_ZWrite`). 기본 핵융합로 바깥 `M_FusionPlasma` · 내부 `M_InteriorPlasma` (Lit이던 것)도 불투명 모드로, 융합 발전소 내부 고리의 밝은 덩이 = 새 `M_InteriorPlasmaHot` (`BuildEvoFusion` configure)
- `LightningFx`: 흰 심 0.016 → 0.008 · 푸른 빛 0.09 → 0.07 (`PF_Evo_GridHub`), `_hubTargets` · `_rimCenter` · `_rimRadius` · `_fxScale` · `_roughness` · `Running` · `StrikeLevel`. 값을 안 넣으면 바깥 모델은 그대로
- 그리드 허브 내부: 메시 번개 Bolt00 ~ 09 지움 (`SM_Interior_EvoGridHub.fbx`), `InteriorLightning`이 `LightningFx`를 방에 있을 때만 켬 · 번쩍임에 맞춰 찬 빛
- `InteriorSetup`: 내부 플라즈마 · 빛기둥 재질은 처음 만들 때만 값을 넣음 (슬라이더 값을 덮어쓰지 않게), `MODELING.md` 7-11

### `narrative` 합칠 때
- [ ] 자동 합침 예상. 그 뒤 메뉴 Interior/Setup · Build Evolved Templates. 핵융합로가 서사판에서 눈에 잘 띄면 플라즈마 대비 · 밝기 확인.

### `tycoon` 합칠 때
- [x] (2026-11-02) 같은 파일이 tycoon 커밋 `4975ff24`에 있음.

## M-132. 오로라 커튼 다시 만듦, 방사선 차폐벽 은하수 강 (2026-11-02, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `5f03d370`과 같은 파일) — 사용자 플레이 의견 반영
- 새 `AuroraFx` (`Scripts/Building`): 띠 메시를 Start에서 만듦 (띠마다 겹 둘), 모듈 상태는 `_Level` (비활성 = 옅어짐 · 파손 = 깜빡임). `StationArtBuilder.WireAurora`가 실드 돔 · 궤도 방어망에 띠 자리를 넣음
- `AuroraCurtain` 셰이더 다시 씀: UV 방식 하나로 (옛 원 모드 · `_UVMODE` 없앰). 재질 하나 `M_AuroraCurtain` (슬라이더), 옛 `M_AuroraCurtainGreen` · `Violet` · `GreenUV` · `VioletUV` 삭제. 모델의 오로라 판 · 빛줄 슬롯 = `M_Hidden` (`SM_Evo_ShieldDome` · `SM_Evo_OrbitalDefense` fbx.meta, `FxOverrides`)
- 새 `MilkyRiver` 셰이더 · `M_MilkyRiver`: 방사선 차폐벽 물만 (`FxOverrides`의 `Evo_RadiationWall`, 속 보라 띠 슬롯 = `M_Hidden`). 환적장 · 심우주 통신의 `M_GalaxyWater` · `M_AuroraViolet`은 그대로
- `MODELING.md` 7-9에 자연 현상 효과 규칙

### `narrative` 합칠 때
- [ ] 자동 합침 예상. 삭제된 재질 넷을 쓰는 자기 쪽 프리팹이 있으면 슬롯이 비므로 `M_AuroraCurtain` 대상이 아니라 `M_Hidden` + `AuroraFx`로.

### `tycoon` 합칠 때
- [x] (2026-11-02) 같은 파일이 tycoon 커밋 `5f03d370`에 있음.

## M-133. 융합 플랜트 내부 "별을 키우는 온실" (2026-11-02, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `899e79f8`과 같은 파일)
- 융합 플랜트 내부 `IT_EvoFusionPlant` · `PF_Interior_EvoFusionPlant` · `SM_Interior_EvoFusionPlant.fbx` (Blender `Interior_Evo.blend` 텍스트 `fp_builder`): 3×2칸 — 유리 돔 (압력 막 아치 셋) 속 보라 코일 · 꼬인 플라즈마 · 받침 패널 넷, 돔 둘레 산책로 · 물 달 둘, 주황 열 관 아래 전구 길 · 둥근 화단 벤치 둘 (플라즈마 볼 꽃), 물 캡슐 · 거품 기둥 넷 · 열 교환 콘솔 둘 · 수소 풍선 수레 · 귀퉁이 벤치
- `InteriorTemplateBuilder.BuildEvoFusionPlant` (문 자리 4, 아래 해치 6, 조명 23, 도는 물체 8, 환경음 열), `ResidentSpotBaker` 연구원 · 기술자 · 정원사 + 일하는 자리 6 · 앉는 자리 13 · 서는 자리 6 ("정원 구경 중"), 강조색 `M_Accent_Evo_FusionPlant` · `M_Paint_Evo_FusionPlant` (#FFB070)
- 2단계 키트 재질 슬롯 Evo2Violet · Evo2Heat · Evo2WaterGlow (`InteriorSetup` · `InteriorTemplateBuilder` 재질 표), `InteriorKit.asset`, `MODELING.md` 7-11

### `narrative` 합칠 때
- [ ] 자동 합침 예상 (새 파일 + 진화 내부 빌더). `Main.unity`는 넣지 않았으므로 합친 뒤 메뉴 Interior/Setup · Build Evolved Templates로 템플릿 목록에 등록.

### `tycoon` 합칠 때
- [x] (2026-11-02) 같은 파일이 tycoon 커밋 `899e79f8`에 있음.

## M-134. 아콜로지 내부 "유리 알 속 하늘 섬" (2026-11-02, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `e4475d95`과 같은 파일)
- 아콜로지 내부 `IT_EvoArcology` · `PF_Interior_EvoArcology` · `SM_Interior_EvoArcology.fbx` (Blender `Interior_Evo.blend` 텍스트 `ar_builder`): 2×2칸 × 4층 — 유리 알 전체가 실내, 유리 엘리베이터 탑으로 전망대 (유리 바닥 고리 · 벤치 · 별 관측경) · 섬 도시 (광장 · 잔디 띠 · 타워 다섯 · 작은 집 · 나무 · 디딤돌 · 둘레 산책로) · 뿌리 층 (복도 둘레 집 여섯) · 결정실 (유리 바닥 아래 중력 결정 · 떠도는 돌), 알 밖 혼천의 고리 둘
- `InteriorTemplateBuilder.BuildEvoArcology` (문 자리 · 해치 없음, 조명 24, 도는 물체 4, 엘리베이터 4층, 환경음 생활), `ResidentSpotBaker` 앉는 자리 26 · 서는 자리 5 ("섬 도시 구경 중"), `InteriorPlantSpots` 나무 5 · 화분 6, 강조색 `M_Accent_Evo_Arcology` · `M_Paint_Evo_Arcology` (#8FD0FF)
- 재질 슬롯 Evo2EggGlass = `M_InteriorEvo2EggGlass` (`InteriorSetup` · `InteriorTemplateBuilder` 재질 표), `InteriorKit.asset`, `MODELING.md` 7-11
- **공통 동작 변경** `ResidentWander`: 의자 · 집 자리로 곧장 못 가면 제자리에 굳지 않고 둘레 바닥을 돌다가 트이면 돌아감 (`PickFloor` 분리, 모든 방)

### `narrative` 합칠 때
- [ ] 자동 합침 예상 (새 파일 + 진화 내부 빌더). `Main.unity`는 넣지 않았으므로 합친 뒤 메뉴 Interior/Setup · Build Evolved Templates로 템플릿 목록에 등록. `ResidentWander`를 고쳤다면 `Decide`의 돌아가는 분기 확인.

### `tycoon` 합칠 때
- [ ] 같은 파일 (tycoon에 이미 있음).

## M-135. 아콜로지 전망대 망원경 들여다보기 (2026-11-02, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `c08e5936`과 같은 파일)
- 아콜로지 내부 `SM_Interior_EvoArcology.fbx` · `PF_Interior_EvoArcology` (`ar_builder`): 망원경 둘을 난간 바로 안으로 옮기고 머리 `INT_EvoArcology_Scope1` · `2`를 따로 뺌, `InteriorTemplateBuilder.BuildEvoArcology`에서 `InteriorTelescope` 연결
- **공통 동작 변경** `InteriorTelescope.Configure`: 선택 인자 restYaw · yawLimit · startPitch · startFov · minPitch 추가 (기본값이면 이전과 같음), `InteriorExteriorView.RenderLookout`: 망원경 화면에 후처리 켬 (중력 거주구 망원경도 색이 또렷해짐)
- `MODELING.md` 7-11

### `narrative` 합칠 때
- [ ] 자동 합침 예상. `Main.unity`는 넣지 않았으므로 합친 뒤 메뉴 Interior/Setup · Build Evolved Templates로 템플릿 갱신.

### `tycoon` 합칠 때
- [ ] 같은 파일 (tycoon에 이미 있음).

## M-136. 대형 토러스 내부 "은하철도 링" · 열차 탑승 · 의자 앉기 (2026-11-02, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `57a73879`과 같은 파일)
- 대형 토러스 내부 `IT_EvoGrandTorus` · `PF_Interior_EvoGrandTorus` · `SM_Interior_EvoGrandTorus.fbx` (Blender `Interior_Evo.blend` 텍스트 `gt_builder`): 5 × 5칸 바퀴 — 고가 선로 · 역 넷 (승강장 · 스크린 도어 · 계단 · 유리 홀) · 둑 동네 넷 · 고가 아래 아치 회랑 · 아치 집 여덟 · 유리 통로 넷 · 돔 허브 · 엘리베이터 · 시계탑 방 (유리 시계 넷 · 도는 톱니). 전부 유리 · 지붕 안 실내 (우주복 없음), 하늘 껍질 = 바퀴 전체를 감싼 큰 상자
- 새 `Interior/InteriorTrain`: 직접 체험 — 열차가 역 넷을 돎, 스크린 도어 · 열차 문, 문 앞에 있으면 안 닫음, 객차 안 플레이어를 실어 나름, 긴 의자에 F로 앉기 · 일어나기, 승강장 이름판 (다음 열차 시간), 탑승 안내, 굴뚝 별빛 가루
- `InteriorTemplateBuilder.BuildEvoGrandTorus` (문 자리 12 — 가운데 칸은 깊이 3.9, 아래 해치 17, 조명 60, 엘리베이터 2층, 환경음 생활), `ResidentSpotBaker` 앉는 자리 68 · 서는 자리 16 ("은하철도 구경 중"), `InteriorPlantSpots` 나무 16 · 화분 8, 강조색 `M_Accent_Evo_GrandTorus` · `M_Paint_Evo_GrandTorus` (#B0E0FF)
- 새 재질 슬롯 Evo2ClearGlass = `M_InteriorEvo2ClearGlass` (`InteriorSetup` · `InteriorTemplateBuilder` 재질 표), `InteriorKit.asset`, `MODELING.md` 7-11
- **공통 동작 변경** `FirstPersonController`: 탈것이 돌면 시선도 같이 돎 (엘리베이터는 돌지 않아 그대로), 새 `RideAt` (탈것의 정해진 자리 · 눈높이), `Dismount` · `Teleport`가 눈높이를 되돌림

### `narrative` 합칠 때
- 없음 (공통 파일만, 충돌 없을 것). `FirstPersonController`를 고쳤다면 `Ride` · `LateUpdate`만 합치면 됨

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `57a73879`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-137. 대형 토러스 내부 다시 짬 · 원형 고리 · 시계탑 · 열차 65초 (2026-11-03, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `fc70e029`과 같은 파일)
- 대형 토러스 내부 `IT_EvoGrandTorus` · `PF_Interior_EvoGrandTorus` · `SM_Interior_EvoGrandTorus.fbx` (Blender `Interior_Evo.blend` 텍스트 `gt_builder`): 사용자 플레이 의견으로 내부 배치를 다시 짬 — 네모 광장 · 곧은 유리벽 · 유리 현관 · 떠 있는 상자 집 없앰 → 외형대로 원형 동네 고리 (안쪽 유리벽 r 13.55) + 통로 넷 + 시계탑 허브. 시계탑 = 둥근 사각 몸통 · 네 면 시계 (새 조각 `INT_EvoGrandTorus_DialFace`: 바깥에서만 보이는 판, 안에서는 창) · 종루 · 첨탑. 집 = 앞면이 허브 쪽으로 줄지음, 아치 집 여덟 = 고가 아래, 계단 = 고리를 따라 휨 (폭 1.33m)
- `InteriorTemplateBuilder.BuildEvoGrandTorus`: 시계탑 방 높이 5.7, 양옆 문 소켓 깊이 2.9 (가운데 3.9 그대로), 조명 89, 시작 자리 통로 끝, 엘리베이터 안쪽 반지름 0.62. `ResidentSpotBaker` 앉는 자리 56 · 서는 자리 16, `InteriorPlantSpots` 나무 12 · 화분 8
- `InteriorTrain`: 문 0.9초 · 정차 8초 · 달림 6.5초 (한 바퀴 약 96 → 65초)
- 새 재질 슬롯 Evo2Window = `M_InteriorEvo2Window` (`InteriorSetup` · `InteriorTemplateBuilder` 재질 표), `MODELING.md` 7-11

### `narrative` 합칠 때
- 없음 (공통 파일만, 충돌 없을 것). `InteriorSetup` · `InteriorTemplateBuilder`를 고쳤다면 재질 표 줄 하나 · `BuildEvoGrandTorus`만 합치면 됨

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `fc70e029`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-138. 대형 토러스 난간 · 구멍 수리 · 실내형 방의 닫힌 문 자리 (2026-11-03, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `45d49617`과 같은 파일)
- 대형 토러스 모델 수리 (`SM_Interior_EvoGrandTorus.fbx` · `PF_Interior_EvoGrandTorus` · `IT_EvoGrandTorus`, Blender `gt_builder`): 계단 안쪽 손잡이 받침 · 층계참 난간, 통로 입구 · 허브 문 · 통로 바닥 · 층계참 · 승강장 끝 · 돔 꼭대기 · 45° 이음매 틈. `arch_wall` 타원 구멍 · 구멍 없는 칸
- **공통 데이터 추가** 새 키트 조각 `KIT_WallSealed_Evo2` (`SM_InteriorKit_Evo2.fbx`, `InteriorKit.asset` 2단계 묶음), `InteriorKitStage.SealedWall` · `InteriorKit.SealedWallFor`, `InteriorTemplate.SealedSockets` (기본 꺼짐, 대형 토러스만 켬): 지붕 · 유리 안 실내형 방의 연결 안 된 문 자리에 난간 + 하늘 대신 아치 창 패널. `InteriorBuilder.Panel`이 이 값으로 고름, `InteriorSetup` 재질 슬롯 Evo2ClearGlass · `InteriorSpots`가 창 패널에 소품을 붙이지 않음
- Blender 텍스트 `interior_scan` (떠 있는 조각 · 바닥 구멍 · 밀폐 검사), `MODELING.md` 7-11 · 8-7

### `narrative` 합칠 때
- 없음 (공통 파일만, 충돌 없을 것). `InteriorBuilder.Panel` · `InteriorSetup` 조각 표를 고쳤다면 그 줄만 합치면 됨. 다른 템플릿은 `_sealedSockets` 없어도 꺼짐

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `45d49617`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-139. 진화 내부 전체 모델 검사 · 떠 있는 조각 수리 (2026-11-03, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `c69f4481`과 같은 파일. 그 커밋 때 main으로 옮기지 않아 M-140 앞에서 함께 옮김)
- 받침 없이 떠 있던 조각 수리 (Blender `Interior_Evo.blend`, FBX 8종: `SM_Interior_EvoArmor` · `EvoDefense` · `EvoFarm` · `EvoFusionPlant` · `EvoGridHub` · `EvoReclaim` · `EvoShield` · `EvoTower`): 코일 나무 · 덤불 · 콘솔 화면 받침 · 의자 등받이 · 예비 장갑판 · 재배등 · 쌓은 상자 · 깔때기 고철 · 수레 축
- 템플릿을 다시 구운 결과: `PF_Interior_Evo*` 프리팹 (fileID가 다시 매겨진 것이 대부분), `IT_*.asset` (`_sealedSockets: 0` 직렬화 한 줄, `IT_Recreation`은 `_workStatus`도), `M_Paint_Evo_*` 11종 `_Color`, `M_InteriorEvo2WaterGlow` · `M_InteriorWaterClear`
- 검사 도구 `interior_scan`을 모든 템플릿 공용으로, `MODELING.md` 7-11 · 8-7

### `narrative` 합칠 때
- 없음 (공통 파일만). 위 템플릿 · 프리팹을 고쳤다면 Build Evolved Templates로 다시 구우면 됨

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `c69f4481`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-140. 시민 회관 내부 "스텔라돔" · 별 상영 · 객석 앉기 (2026-11-03, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `aa6107b7`과 같은 파일)
- 새 템플릿 `IT_EvoCivicHall` · `PF_Interior_EvoCivicHall` · `SM_Interior_EvoCivicHall.fbx` (Blender `civ_builder`, `Interior_Evo.blend`), 재질 `M_InteriorEvo2StarDome` · `M_InteriorEvo2StarLines` · `M_Accent_Evo_CivicHall` · `M_Paint_Evo_CivicHall`, 셰이더 `StellaDome` · `StellaLines`
- 새 코드 `InteriorStellaDome` (상영 75초 · 별자리 8개 · 객석 F로 앉기), `InteriorTemplateBuilder.BuildEvoCivicHall`, `ResidentSpotBaker.EvoCivicHallSpots`, `InteriorPlantSpots`, `InteriorSetup` 재질 경로 둘 · `InteriorKit.asset` 재질 슬롯
- **공통 코드 변경** `InteriorSocket.SealedWall` (소켓별 닫힌 문 자리 = 아치 창, 생성자 인자 기본 false) · `InteriorBuilder.Panel(sealedWall)`, `FirstPersonController.RideAt`에 선택 인자 `yaw` · `pitch` (기본 null, 기존 호출 동작 그대로)
- `MODELING.md` 7-11 · 8-8 · 8-9

### `narrative` 합칠 때
- 없음 (공통 파일만). `InteriorBuilder.Panel` · `RideAt`을 고쳤다면 새 인자 줄만 합치면 됨

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `aa6107b7`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-141. 시민 회관 눕는 객석 · 주민도 함께 누워 관람 · 앉은 꼬리 몸통 검사 (2026-11-03, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `8f799fe0`과 같은 파일)
- 시민 회관 객석 다시 짬 (`SM_Interior_EvoCivicHall.fbx` · `PF_Interior_EvoCivicHall` · `IT_EvoCivicHall`, Blender `civ_builder`, `Interior_Evo.blend`): 눕는 등받이 56 (`INT_EvoCivicHall_Back00` ~ `55`), 충돌체 전용 `_SeatHit`, 객석 열 안쪽으로 (1열 4.27 · 2열 3.12 · 우물 끝 2.8), `InteriorTemplateBuilder.BuildEvoCivicHall` · `ResidentSpotBaker.EvoCivicHallSpots` 좌표
- `InteriorStellaDome`: 상영 동안 등받이 · 플레이어 · 앉은 주민이 함께 눕고 일어남, 이름표를 시선 위쪽 기준 · 눈 쪽으로 당김. `StellaDome` 셰이더 은하수 결
- **공통 코드 변경 (모든 모듈)** `ResidentSeatFit`: 꼬리가 몸통에 들어가는 각을 탈락, 어느 각도 안 맞으면 꼬리를 줄여 다시 잼 (`ResidentMotion.SeatTailSize`). `ResidentMotion`: `SeatTailSize` · `SeatRecline` (기본 1 · 0, 시민 회관 말고는 눕기 안 씀), 꼬리 크기를 매 프레임 씀. `FirstPersonController.Pitch` 읽기 속성
- `MODELING.md` 7-11 · 8-10

### `narrative` 합칠 때
- `ResidentSeatFit` · `ResidentMotion`을 고쳤다면 그 파일만 손으로 합칠 것: 꼬리 크기 반복 · 몸통 칸 (`Slice`) · 눕기 블록. 앉은 주민의 꼬리 크기가 다른 모듈에서도 줄어들 수 있음 (큰 꼬리 종이 등받이 있는 의자에 앉을 때)

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `8f799fe0`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-142. 치안 본부 내부 "푸른 등 파출소 광장" · 순찰차 경광등 · 닫힌 문 자리 하늘 조각 (2026-11-03, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `9b7e2bde`과 같은 파일)
- 치안 본부 템플릿 (`SM_Interior_EvoSecurityHQ.fbx` · `PF_Interior_EvoSecurityHQ` · `IT_EvoSecurityHQ` · `M_Accent_Evo_SecurityHQ` · `M_Paint_Evo_SecurityHQ`, Blender `sh_builder`, `Interior_Evo.blend`), `InteriorTemplateBuilder.BuildEvoSecurityHQ` · `ResidentSpotBaker.EvoSecurityHQSpots` · `InteriorPlantSpots`
- 새 코드 `InteriorPatrolCar` (내부 떠 있는 순찰차 출동) · `PatrolSiren` (순찰차 경광등 공통: 렌즈 모양 상자가 파랑 · 빨강 번쩍임)
- **공통 코드 변경** `PatrolCarFx` (바깥 모듈 순찰차): 둥근 입자 경광등 → `PatrolSiren`. 실행 때 상자 둘을 만들 뿐 프리팹 변경 없음
- **공통 코드 변경** `InteriorQueueBoard`: 창구를 돌아가며 부름 (행정 관제소 · 보안청도 번호가 고르게 바뀜), 새 `ConfigureVisitorArea` (비어 있으면 예전과 같음)
- **공통 자산 변경 (2단계 내부 모두)** 닫힌 문 자리 하늘 조각을 패널에서 분리: `SM_InteriorKit_Evo2.fbx` (`KIT_Wall_Evo2` · `KIT_WallSealed_Evo2`에서 빼고 `KIT_SkyPatch_Evo2` 추가) · `InteriorKit.asset` · `InteriorKit.cs` (`SkyPatch` · `SkyPatchFor`) · `InteriorSetup` · `InteriorBuilder.Panel` (칸 가운데 + 3.98에 놓음)
- 시험 `InteriorLiftShaftTests` · `InteriorKitSkyPatchTests` · `PatrolCarFxTests` 추가분, `MODELING.md` 7-11 · 8-11 · 8-12

### `narrative` 합칠 때
- `InteriorBuilder` · `InteriorKit` · `InteriorQueueBoard` · `PatrolCarFx`를 고쳤다면 그 파일만 손으로 합칠 것. `SM_InteriorKit_Evo2.fbx` · `InteriorKit.asset`은 메뉴 `SpaceStation/Interior/Setup`으로 다시 만들 수 있음
- 새 2단계 템플릿은 문 자리 하늘 조각을 Blender에서 만들지 말 것 (빌더가 놓음), 하늘 껍질의 문 구멍 안쪽 끝은 그대로 3.93

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `9b7e2bde`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-143. 바이오돔 내부 "비눗방울 돔 정원" · 내부 비 (2026-11-03, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `f5449ca4`과 같은 파일)
- 바이오돔 템플릿 (`SM_Interior_EvoBiodome.fbx` · `PF_Interior_EvoBiodome` · `IT_EvoBiodome` · `M_Accent_Evo_Biodome` · `M_Paint_Evo_Biodome`, Blender `bd_builder`, `Interior_Evo.blend`), `InteriorTemplateBuilder.BuildEvoBiodome` · `BiodomeTrees` · `ResidentSpotBaker.EvoBiodomeSpots` · `InteriorPlantSpots`
- 새 내부 재질 `M_InteriorEvo2Lawn` · `Soil` · `Pond` · `Falls` · `Rock` (`InteriorSetup`), 새 텍스처 `T_InteriorLawn` · `T_InteriorSoil`
- **공통 코드 변경** `RainFx` (바깥 바이오스피어와 같은 비): 크기 · 고리 가운데 · 항상 내림을 직렬화 값으로 뺌 (기본값 = 예전 값, 바깥 프리팹 변경 없음). `_shelterHalfWidth`가 0이면 아치 가림을 끔
- `MODELING.md` 7-11 · 8-13

### `narrative` 합칠 때
- `RainFx`를 고쳤다면 그 파일만 손으로 합칠 것 (`Drops` · `Mist`의 숫자가 필드로 바뀌었을 뿐 값은 같음)

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `f5449ca4`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-144. 식량 공장 내부 "유리 바퀴 관람차 공장" (2026-11-05, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `ebbf27f0`과 같은 파일)
- 식량 공장 템플릿 (`SM_Interior_EvoFoodFactory.fbx` · `PF_Interior_EvoFoodFactory` · `IT_EvoFoodFactory` · `M_Accent_Evo_FoodFactory` · `M_Paint_Evo_FoodFactory`, Blender `ff_builder`, `Interior_Evo.blend`), `InteriorTemplateBuilder.BuildEvoFoodFactory` · `FoodRiderSeats` · `ResidentSpotBaker.EvoFoodFactorySpots` · `InteriorPlantSpots`
- 새 스크립트 `InteriorFerrisWheel` (관람차 한 바퀴: 칸마다 정차 · 다리 · 문 · 탑승 · 벤치 앉기 · 탄 주민) · `InteriorFoodLine` (벨트 물건 · 로봇 팔)
- 새 내부 재질 `M_InteriorEvo2Bar` (`InteriorSetup`)
- `MODELING.md` 7-11 · 8-14

### `narrative` 합칠 때
- 새 파일뿐 (공통 코드 동작 변경 없음). `InteriorTemplateBuilder` · `ResidentSpotBaker` · `InteriorSetup` · `InteriorPlantSpots`는 항목 추가만

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `ebbf27f0`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-145. 정련 콤비나트 내부 "작은 해 용광로 · 견학 제철소" (2026-11-05, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `379b7837`과 같은 파일)
- 정련 콤비나트 템플릿 (`SM_Interior_EvoRefineryCombine.fbx` · `PF_Interior_EvoRefineryCombine` · `IT_EvoRefineryCombine` · `M_Accent_Evo_RefineryCombine` · `M_Paint_Evo_RefineryCombine`, Blender `rf_builder`, `Interior_Evo.blend`), `InteriorTemplateBuilder.BuildEvoRefineryCombine` · `ResidentSpotBaker.EvoRefineryCombineSpots`
- 새 스크립트 `InteriorSunForge` (도는 쇳물 국자 · 붓기 · 불꽃 · 홍염 · 불꽃 분수) · `InteriorOreCrane` (격납고 집게 크레인)
- 새 내부 재질 `M_InteriorEvo2Sun` · `M_InteriorEvo2Membrane` (`InteriorSetup`)
- `MODELING.md` 7-11

### `narrative` 합칠 때
- 새 파일뿐 (공통 코드 동작 변경 없음). `InteriorTemplateBuilder` · `ResidentSpotBaker` · `InteriorSetup`은 항목 추가만

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `379b7837`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-146. 정련 콤비나트 내부: 채굴선 앞면 · 해 홍염 빛 띠 (2026-11-05, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `30b72fb4`과 같은 파일)
- 채굴선 앞면을 이음새 없는 한 덩어리 코로 (`SM_Interior_EvoRefineryCombine.fbx`, 유리 조종석은 코 위, Blender `rf_builder`)
- 해 홍염 고리 메시를 지우고 움직이는 빛 띠로: 새 셰이더 `SolarFlare` · 재질 `M_InteriorEvo2SolarFlare`, `InteriorSunForge`가 LineRenderer로 그림
- `MODELING.md` 7-11

### `narrative` 합칠 때
- 새 파일과 이 모듈 전용 코드뿐 (공통 코드 동작 변경 없음)

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `30b72fb4`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-147. 실드 돔 내부 "오로라 등대" (2026-11-05, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `6f625708`과 같은 파일)
- 실드 돔 템플릿 (`SM_Interior_EvoShieldDome.fbx` · `PF_Interior_EvoShieldDome` · `IT_EvoShieldDome` · `M_Accent_Evo_ShieldDome` · `M_Paint_Evo_ShieldDome`, Blender `sd_builder`, `Interior_Evo.blend`), `InteriorTemplateBuilder.BuildEvoShieldDome` · `ResidentSpotBaker.EvoShieldDomeSpots`
- 새 셰이더 `StarSea` (걷는 별빛 유리 바다), 새 내부 재질 `M_InteriorEvo2StarSea` · `M_InteriorEvo2Aurora` · `M_InteriorEvo2BeaconBeam` · `M_InteriorEvo2BeaconCore` (`InteriorSetup`)
- `AuroraFx`에 칸 크기 값 `_unit` (기본 1, 내부 템플릿 8), `AuroraCurtain` 셰이더의 떠도는 범위 · 주름 슬라이더 최대를 1로 (값은 그대로)
- `InteriorTemplateBuilder.AddLightShafts`에 재질 경로 인자 (기본값 = 기존 재질)
- `MODELING.md` 7-11

### `narrative` 합칠 때
- `AuroraFx` · `AuroraCurtain` · `AddLightShafts`는 기본값이 그대로라 바깥 모델 오로라와 궤도 미러 빛줄기 동작 변경 없음. 나머지는 새 파일과 항목 추가

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `6f625708`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-148. 실드 돔 내부 오로라 · 바다 다듬기 (2026-11-05, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `a4f9d7a1`과 같은 파일)
- 오로라 띠를 안쪽으로 (가장 멀리 움직여도 하늘 벽 안, `PF_Interior_EvoShieldDome` · `M_InteriorEvo2Aurora`)
- `StarSea` 셰이더: 멀리서 물결이 굵어지거나 별이 지글거리지 않게
- `AuroraFx`: 그리기 범위를 슬라이더 최대 움직임까지 넓힘

### `narrative` 합칠 때
- 바깥 모델 오로라는 그리기 범위만 넓어짐 (보이는 모습 같음)

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `a4f9d7a1`). 글꼴 · `Main.unity`는 tycoon에만

## M-149. 요새 포대 내부 "별 요새 불꽃놀이" · 주민은 같은 높이 자리로만 (2026-11-05, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `889fe3ab`과 같은 파일)
- 요새 포대 템플릿 (`SM_Interior_EvoFortress.fbx` · `PF_Interior_EvoFortress` · `IT_EvoFortress` · `M_Accent_Evo_Fortress` · `M_Paint_Evo_Fortress`, Blender `fo_builder`, `Interior_Evo.blend`), `InteriorTemplateBuilder.BuildEvoFortress` · `ResidentSpotBaker.EvoFortressSpots`
- 새 스크립트 `InteriorFireworkShow` (관람석 앉기 · 쇼 레버 · 대롱 불티 · 터질 때 번쩍임)
- `FireworkFx`: 내부 방문 중 하늘 화면용 (`ViewCamera` · `Launched` · `IsFirework`, 실제 시간으로 움직임, 터지는 높이를 조금 낮춤), `InteriorExteriorView`: 자기 모듈을 숨겨도 불꽃은 보임
- `ResidentWander.PickTarget`: 높이가 0.3m 넘게 다른 자리로는 가지 않음 (모든 모듈 공통 — 공중을 걸어가는 문제 수정)
- `MODELING.md` 7-11

### `narrative` 합칠 때
- `ResidentWander` 조건 한 줄은 공통 동작 변경 (층이 다른 자리로 걸어가지 않음). `FireworkFx`는 내부 방문 중이 아니면 동작 같음
- 궤도 방어망 (`FireworkFx`, 박격포대 없음)도 내부 방문 중에는 하늘 화면에 불꽃이 보임

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `889fe3ab`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-150. 요새 포대 내부 하늘 불꽃 섬광 줄임 (2026-11-05, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `6a7970c0`과 같은 파일)
- `FireworkFx`: 내부 하늘 화면에서 터질 때 섬광을 0.45배로 (바깥 크기 그대로면 흰 공이 지름 4m로 보임)

### `narrative` 합칠 때
- 내부 방문 중이 아니면 동작 같음

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `6a7970c0`). 글꼴 · `Main.unity`는 tycoon에만

## M-151. 방사선 차폐벽 내부 "별자리 병풍 정원" (2026-11-05, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `29f6b8d7`과 같은 파일)
- 방사선 차폐벽 템플릿 (`SM_Interior_EvoRadiationWall.fbx` · `PF_Interior_EvoRadiationWall` · `IT_EvoRadiationWall` · `M_Accent_Evo_RadiationWall` · `M_Paint_Evo_RadiationWall`, Blender `rw_builder`, `Interior_Evo.blend`), `InteriorTemplateBuilder.BuildEvoRadiationWall` · `ResidentSpotBaker.EvoRadiationWallSpots`
- 새 스크립트 `InteriorBenchSeats` (벤치 앉기 — 보고 F, 다시 F로 일어남, 주민이 앉은 자리는 비었을 때만)
- `InteriorFireworkShow`: 실행 순서 -320 (요새 포대 관람석이 F를 누르면 앉자마자 일어나던 문제), 앉은 채 패드로 이동한 뒤 상태 정리
- `InteriorMode.UseHatch`: 해치로 올라올 때 앞이 막혔으면 덜 감 (개방형 방 난간 밖으로 나가던 문제, 모든 모듈 공통)
- 새 재질 `M_InteriorEvo2River` · `Star` · `Mount` · `Sand` · `Moon` · `Lemon` (`InteriorSetup`)
- `MilkyRiver.shader`: 프로퍼티 추가 (`_CoordScale` · `_StarSize` · `_StarDensity` · `_Bank*`, 기본값 = 지금까지의 숫자), 아랫면도 은하수로 그림
- `MODELING.md` 7-11

### `narrative` 합칠 때
- `UseHatch`는 공통 동작: 도착 자리 앞이 막혔을 때만 달라짐
- 바깥 `M_MilkyRiver`는 새 프로퍼티가 모두 기본값이라 그림이 같음. 아랫면을 그리게 된 것은 바깥에서 안 보임
- 방사선 경보판은 12-5 `InteriorRadiationBoard` 그대로 (방사선 폭풍이 생기면 함께 경보)

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `29f6b8d7`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-152. 개방형 방 밖으로 떨어지지 않게 · 차폐벽 설명판 별자리 틀 안으로 (2026-11-05, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `ba8cdf65`과 같은 파일)
- `InteriorBuilder.OpenAirBarrier`: 개방형 방 (하늘 조각 `_Sky`가 있는 템플릿)의 칸 경계 전체에 보이지 않는 벽, 열린 문 자리만 뚫림 (Ignore Raycast — 바라보기 · 상호작용 빛은 통과)
- `ResidentFigure`: 주민마다 머리 위까지 보이지 않는 기둥 `NoClimb` (앉은 주민 위로 올라서면 발 1.17m로 난간 1.05m를 넘어갔음, Ignore Raycast)
- `FirstPersonController.FallSeconds` · `InteriorMode`: 3초 넘게 떨어지면 있던 방 입구로 되돌림 (마지막 안전장치)
- 방사선 차폐벽 설명판 별자리를 판 안에 맞춤 (`SM_Interior_EvoRadiationWall.fbx`, Blender `rw_builder`)
- `MODELING.md` 7-11

### `narrative` 합칠 때
- 세 가지 다 공통 동작 변경. 벽은 개방형 방에만, 기둥 · 낙하 복구는 모든 내부에 적용됨. 걷는 자리 · 문 통과는 그대로
- 문을 새로 뚫는 코드를 만들면 `OpenAirBarrier`의 문 자리 (`InteriorGeometry.DoorWidth` · `DoorHeight`)와 맞출 것

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `ba8cdf65`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-153. 내부 모델 칸 경계 검사 · 방사선 차폐벽 · 시민 회관 고침 (2026-11-06, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `7a88c0a2`과 같은 파일)
- 새 테스트 `InteriorTemplateBoundsTests`: 모든 내부 템플릿 모델이 자기 칸 밖으로 옆 0.06 · 위 2m 넘게 나가지 않음 (옆 칸에 모듈을 붙이면 옆 방 벽을 뚫고 보였음). 대형 토러스는 사용자 결정 대기로 뺌
- `SM_Interior_EvoRadiationWall.fbx`: ㄱ자 안쪽 모서리 갑판 · 난간 반지름 0.7 → 0.12 (빈 칸으로 0.26m 나갔음, Blender `rw_builder`)
- `SM_Interior_EvoCivicHall.fbx`: 라운지 지붕 처마 칸 경계 안으로 (Blender `civ_builder`)
- `MODELING.md` 7-11 · 8-13

### `narrative` 합칠 때
- 모델 두 개 · 테스트 하나. 새 템플릿을 만들면 이 테스트가 칸 밖 조각을 잡음

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `7a88c0a2`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-154. 드론 정비창 내부 "드론 라이트쇼 격납고" · 2단계 열린 문 하늘 구멍 (2026-11-06, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `d316fd94`과 같은 파일)
- 진화 2단계 드론 정비창 템플릿 (`BuildEvoDroneDepot`, 모델 · 프리팹 · 재질, Blender `dd_builder`): 수리 칸 3 × 2층 (안으로 걸어 들어감) · 뚫린 홀 드론 모빌 · 쇼 대형 그림 · 드론 비행장 · 관제실 · 유리 엘리베이터 3정지 · 옥상 관람석. 코드 검토 반영 (통로 · 조명 · 해치 · 난간)
- `InteriorDroneShow` (새 파일): 쇼 버튼 · 관람석에 앉으면 시작 · 로비 / 관제실 화면
- `DroneShowFx`: 내부 하늘 화면 자세 (`Grand`, `BeginGrand`, `CurrentFormationName`, `IsDroneLight`), 아래에서 볼 때 대형 방향, 내부 방문 중 실제 시간. 바깥에서 볼 때 동작은 그대로
- `InteriorExteriorView.HideModule`: 드론 빛은 숨기지 않음
- `InteriorBenchSeats`: `IsSeated`, `SatDown` / `InteriorLiftButton`: 층 이름 (선택) / `InteriorOpenAir`: `SetIndoorBox` (건물 옥상 = 바깥)
- `InteriorLift.Start`: 내부를 다시 지으면 플레이어가 선 층에서 캡슐 시작 (위층에서 다시 지으면 빈 샤프트로 떨어졌음 — 모든 엘리베이터)
- **2단계 개방형 방 열린 문**: `InteriorTemplateBuilder.PunchSkyDoors` — 하늘 껍질 문 자리에 진짜 구멍 (Blender 하늘은 2cm 홈만 있어 열린 문 안을 하늘 그림이 덮었음). 새 메시 `Art/Models/Interior/Generated/*_SkyDoors.asset`, 바뀐 프리팹 14 (하늘 껍질 방), 새 테스트 `SkyShellIsOpenAtEveryDoor`
- `ResidentSpotBaker`: 드론 정비창 자리 30, `MODELING.md` 7-11

### `narrative` 합칠 때
- 하늘 구멍 · 엘리베이터는 공통 동작 수정 (2단계 개방형 방 · 엘리베이터 있는 방 전부). 닫힌 문 자리는 예전처럼 키트 하늘 조각이 메움
- `InteriorOpenAir` · `InteriorLiftButton`의 새 값은 비어 있으면 예전과 같음. `DroneShowFx`는 카메라가 쇼보다 아래면 대형 방향이 뒤집힘 (지금까지 그런 시점 없음)

### `tycoon` 합칠 때
- 이미 같은 파일 (tycoon 커밋 `d316fd94`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-155. 대형 토러스 안쪽 네 칸 "비워 둘 칸" (배치 금지) (2026-11-06, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `ba145675`의 변경분을 패치로 — 두 브랜치 내용이 원래 다른 파일 8개라 파일째 옮기지 않음. `PlacementRules` · `StationConstruction`은 main의 건설 구역 (`OutsideZone`, M-50)과 겹쳐 둘 다 살림: 열거는 `OutsideZone` 다음, 판정은 건설 구역 → 비워 둘 칸 순)
- 사용자 결정 (2026-11-06 "채굴 도킹이나 여객포트처럼 해당 칸에 배치를 못하게 막기만 해도"): 대형 토러스 고리가 칸 목록 밖 안쪽 대각선 네 칸 (1,0,1) · (3,0,1) · (1,0,3) · (3,0,3)을 지나감 → 칸 수 · 레시피는 그대로, 그 칸만 막음
- `ModuleData._keepClearCells` / `KeepClearCells` (새 필드, 회전 0 기준 오프셋, 비어 있으면 예전과 같음), `MD_Evo_GrandTorus`에 네 칸, `RecipeSetup` `Def.KeepClear`
- `PlacementRules`: `PlacementResult.KeepClearBlocked` (내 비워 둘 칸이 막힘) · `BlockedByKeepClear` (남의 비워 둘 칸에 지음) — 열거 끝에 추가, `GetKeepClearCells`, `HitsKeepClear`. 이동 (ignore)은 자기 칸을 없다고 봄
- `SynthesisSystem`: `SynthesisResult.KeepClearBlocked` (Overhang 다음 — 열거 값이 하나씩 밀림, 저장 · 비교에 안 씀) · `HitsPendingKeepClear` (합성 중인 결과의 칸 예약) / `StationConstruction`: 배치 · 이동 판정에 합성 중 예약 칸
- `HudText` 사유 · 툴팁 줄, `SynthesisController` 사유, `BuildController` 배치 중 호박색 칸 표시 (도킹 접근로와 같은 표시)
- `InteriorTemplateBuilder.PunchSkyDoors`: 메시 이름 = 파일 이름 (다르면 빌드마다 하늘 구멍 메시 14개가 바뀌었음)
- 테스트: `PlacementRulesTests` 넷 · `SynthesisTests` 하나 + 레시피 검사 한 줄, `InteriorTemplateBoundsTests` (비워 둘 칸 = 자기 자리, 토러스 `Pending` 해제 → `ExtraUp` 8m: 하늘이 고리 위층까지 — 시계탑 전망, 위층은 결정 대기). `MODELING.md` 7-11 · 8-13

### `narrative` 합칠 때
- 새 필드는 비어 있으면 예전과 같음. 대형 토러스가 있는 세이브는 안쪽 네 칸에 이미 지은 모듈을 그대로 둠 (새로 짓기 · 옮기기 · 합성만 막음)
- `SynthesisResult` 열거 중간에 하나 들어감 (`Overhang` 다음) — 숫자로 쓰는 곳이 있으면 확인

### `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `ba145675`). tycoon에는 `OutsideZone`이 없어 `PlacementResult` 열거 순서만 다름 (이름으로만 씀). TASKS · 글꼴 · `Main.unity`는 tycoon에만
- 따로 남은 일 (TASKS): 재료로 채울 수 없는 레시피 6종 (대형 토러스 · 궤도 도시 · 바이오스피어 · 식량 공장 · 융합 플랜트 · 수리 사령부) — 사용자 결정 대기

## M-156. 합성 틀 — 재료로 채울 수 없던 진화 레시피 6종 (2026-11-06, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `e928b93b` · `56a81eb1` · `1b98971f`의 변경분을 패치로 — `PlacementRules` · `StationConstruction` 등은 main의 건설 구역 (M-50)과 내용이 달라 파일째 옮기지 않음)
- 사용자 결정 (2026-11-06 "합성 틀로 진행해줘", 시안 https://claude.ai/artifact/RRwMM23MQ4GKi3QrwbTGQk): 칸 수만 맞고 재료 모양으로 결과 칸을 채울 수 없던 6종 (대형 토러스 · 궤도 도시 · 바이오스피어 · 식량 공장 · 융합 플랜트 · 수리 사령부)은 재료가 채울 칸(합성 틀)을 따로 둠. 재료 · 결과 모양 · 모델 · 내부 · 계통은 그대로. `PHASESET.md` A3-1에 변경 기록
- `RecipeData._templateCells` (새 필드, 비어 있으면 예전과 같음) · `HasTemplate` · `MaterialCells` · `GetFillCells` · `GetVacatedCells`, `RecipeSetup` `Def.Template` (+ `GravityCells` · `TorusCells` · `Shift` — 칸 값은 그대로), RC 6종 에셋에 틀 칸
- `SynthesisSystem`: 판정은 틀 칸 기준, `SynthesisResult.FillBlocked` (Overhang 다음 — 열거 값이 하나씩 밀림): 완성 때 채울 칸에 모듈 · 도킹 접근로 · 재료가 아닌 모듈의 비워 둘 칸 · 진행 중인 합성의 채울 칸 / 비워 둘 칸. 결과의 비워 둘 칸은 재료가 덮어도 됨 (토러스). `HitsPendingFill` (합성 중 채울 칸 예약), 완성 칸이 막혔으면 비워질 때까지 기다림
- `PlacementResult.ReservedBySynthesis` (열거 끝) — `StationConstruction` 배치 · 이동 판정 (`CheckPending`), `HudText` 사유
- `StationGrid.KeepClearModules`: 비워 둘 칸이 있는 모듈만 따로 — `PlacementRules.HitsKeepClear`가 배치 판정마다 모든 모듈을 훑어 큰 정거장에서 봇 자리 탐색이 크게 느려지던 것 (M-155에서 생김)
- `SynthesisController` 고스트 세 부분 (큰 상자 = 재료 자리 · 깜박이는 상자 = 완성 때 비워짐 · 작은 상자 = 완성 때 채워짐 — 색 대신 크기 · 깜박임) · 사유, `SynthesisFx` 고리가 틀 · 결과를 함께 감쌈, `RecipePanel` 규격 그림 = 층별 칸 그림 대신 입체 그림 (사용자 "레시피 표시 알아보기 너무 불편" — 새 `UI/IsoShapeRenderer`가 텍스처로 그림, 합성 틀이면 "재료 놓는 모양"(재료마다 번호 · 밝기, 새 `Core/ShapeTiling`이 배치를 찾음) → "완성되면 이 모양", 그림자 = 검은 실루엣, 레시피 · 상태가 같으면 다시 안 그림)
- 밸런스 봇: 틀 칸도 비어 있는 자리를 찾아 틀을 채움 (`TryFindPlacement` 선택 조건 인자, 하위 합성은 틀 없는 레시피만)
- 테스트: `SynthesisTests` 셋 (틀 합성 · 채울 칸 예약 · 이동 · 세이브, 레시피 48종이 재료로 실제로 채워지는지 — `ShapeTiling`) + 레시피 검사 두 줄

### `narrative` 합칠 때
- 새 필드는 비어 있으면 예전과 같음. 예전 세이브에는 틀 레시피 합성 중인 판이 없음 (전에는 합성 불가였음)
- `SynthesisResult` 열거 중간에 하나 들어감 (`Overhang` 다음) — 숫자로 쓰는 곳이 있으면 확인

### `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `e928b93b` · `56a81eb1` · `1b98971f`). TASKS · 글꼴 · `Main.unity`는 tycoon에만

## M-157. 화물 환적장 내부 "은하수 후룸 항구" · 탈것 시선이 앞뒤 기울기를 따라감 (2026-11-10, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `38904126`의 변경분을 패치로)
- 진화 2단계 화물 환적장 내부 (사용자 2026-11-09 "유니티로 옮겨줘"): `SM_Interior_EvoCargoTransfer.fbx` (Blender `ct_builder`) · `PF_Interior_EvoCargoTransfer` · `IT_EvoCargoTransfer` · `InteriorKit` 등록 · 강조 · 도장 재질, `InteriorTemplateBuilder.BuildEvoCargoTransfer` (보트 셋 · 크레인 둘 · 컨테이너 복제 · 체인 고리 · 벤치 17 · 실내 상자), `ResidentSpotBaker` (자리 24 · 정비공 · 여가 방 · "후룸 구경 중" / "후룸 운행 중"), `InteriorPlantSpots` (유리 덮개 식물 셋)
- 새 스크립트: `CargoFlumeCourse` (물길 표 — Blender와 같은 값) · `InteriorFlumeRide` (보트 탑승 · 정차 · 탄 주민 · 안내) · `InteriorFlumeSplash` (큰 물보라 입자)
- `InteriorStorageCrane`: `Rig.LiftSpeed` (0 = 기본 0.3) · `Configure(..., placed)` (처음 칸에 놓인 상자 수, 기본 = 모두) · 정차 자리 일 `RequestDock` / `CancelDock` / `DockBusy` / `DockCommitted` / `DockResult` / `Running` — 기존 대형 창고 크레인 동작은 같음
- **공통 바닥 `FirstPersonController`**: `RideAt(..., followPitch = false)` 새 인자 — 켜면 탈것 앞 방향의 위아래 각을 둘러본 시선에 더함 (`GameSettings.HeadBob`이 꺼져 있으면 수평 유지, 사용자 2026-11-09 "낙하 때 각도에 맞게 따라가게"). 기본값 false라 기존 탈것 (관람차 · 기차 · 엘리베이터 · 벤치)은 그대로. `Ride` · `Dismount` · `Teleport`가 이 상태를 지움
- 테스트: `CargoFlumeCourseTests` (코스 길이 · 리프트 각 · 물보라 자리 · 칸 안 · 옆 기울기 없음 · 보트 몸 통과 290곳)

### `narrative` 합칠 때
- `FirstPersonController.RideAt` 인자가 하나 늘었지만 선택 인자라 호출부 변경 없음. 이 브랜치의 탈것이 앞뒤로 기울면 `followPitch: true`로 쓸 수 있음

### `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `38904126`). TASKS · 글꼴은 tycoon에만

## M-158. 화물 환적장 물통 · 못 입구 이음새 (2026-11-10, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `a16aa9f2`)
- 사용자 플레이 확인 "서로 연결이 끊겨있잖아" (물통 벽이 둥근 못 벽과 떨어짐 · 물 없는 구덩이): Blender `ct_builder`에서 물통을 못 안쪽으로 2 m 더 쓴 뒤 못 안쪽 면으로 잘라 끝을 못 벽 안면에 맞춤, 물 띠는 못 물 1 cm 아래로 이어 줌 → `SM_Interior_EvoCargoTransfer.fbx` · `PF_Interior_EvoCargoTransfer` 다시 빌드. 코드 변경 없음

### `narrative` · `tycoon` 합칠 때
- 모델 · 프리팹만 바뀜 (tycoon 커밋 `a16aa9f2`). TASKS · 글꼴은 tycoon에만

## M-159. 화물 환적장 물통 · 항구 벽 맞물림 (2026-11-10, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `5c5179d7`)
- 사용자 플레이 확인 "난간 끝나는 지점에서 끝단이 서로 맞물려서 연결이 되어야지": 항구 뱃길 z 8.65 → 8.852 — 물통 바깥벽 (중심 ± 0.90 ~ 1.05)이 항구 남쪽 벽 (z 7.80 ~ 7.95)과 한 줄 (2 mm 엇갈림)이라 벽 · 은빛 테 · 민트 띠가 끝끼리 이어짐. 항구 끝에서 물통을 늘려 덮던 것 없앰. 항구 벽 위 은빛 테 (`CT_HarborRim`)가 안 · 밖 값이 바뀌어 빈 메시였던 것 고침
- `CargoFlumeCourse`: `LaneZ` 8.852, 항구 출구 굽이 반지름 = LaneZ − 5.15 (오른쪽 물길 x 18.4 그대로), 북서 굽이 중심 z = LaneZ − 2 → 한 바퀴 73.98 m, `SplashDragEnd` = 물보라 + 2.24. `InteriorTemplateBuilder.CargoBoatStarts` = 0 · Loop − 3.1 · Loop − 6.2. 모델 · 프리팹 · 템플릿 다시 빌드, `CargoFlumeCourseTests` 값 갱신

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `5c5179d7`). 씬 · TASKS · 글꼴은 tycoon에만

## M-160. 저장 단지 내부 "별빛 회전목마 창고" · 회전목마 탑승 (2026-11-10, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `593c8569`의 변경분을 패치로)
- 진화 2단계 저장 단지 내부 (사용자 2026-11-10 "좋아 이대로 유니티로 옮겨줘"): `SM_Interior_EvoStorageComplex.fbx` (Blender `sc_builder`) · `PF_Interior_EvoStorageComplex` · `IT_EvoStorageComplex` · `InteriorKit` 등록 · 강조 · 도장 재질, `InteriorTemplateBuilder.BuildEvoStorageComplex` (판 피벗 · 캡슐 22 복제 · 색 셋 · 안장 · 집게 팔 · 트임 막이 · 벤치 8 · 창고 둘 실내 상자 · 문 자리 10 · 해치 8), `ResidentSpotBaker` (자리 17 · 정비공 · 여가 방 · "회전목마 구경 중" / "캡슐 정리 중"), `InteriorPlantSpots` (창고 화분 둘)
- 새 스크립트: `StorageCarousel` (회전목마 값 — Blender와 같은 값, 캡슐 자세 · 오르내림) · `InteriorCarousel` (서고 돌기 · 안장 탑승 F · 멈추면 내림 · 판 위 사람 실어 감 · 탄 주민 · 집게 팔 · 앞뒤 간판 · 안내)
- `InteriorOpenAir.SetIndoorBox(xz, top, params Rect[] more)`: 같은 높이의 실내 상자를 더 받음 (`_moreBoxes`) — 기존 호출 (드론 정비창 · 화물 환적장)은 그대로
- 테스트: `StorageCarouselTests` (설 때 쉬는 높이 · 운행 곡선 · 앉은 머리가 지붕 밑 · 캡슐 · 탄 사람이 몸체 · 유리 · 집게 팔을 비킴)

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `593c8569`). 씬 · TASKS · 글꼴은 tycoon에만

## M-161. 연구원 내부 "별빛 데이터 미로" · 미로 체험 (2026-11-10, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `fc55f5b1`의 변경분을 패치로)
- 진화 2단계 연구원 내부 (사용자 2026-11-10 "좋아 이대로 유니티로 옮겨줘"): `SM_Interior_EvoResearchInstitute.fbx` (Blender `mz_builder`) · `PF_Interior_EvoResearchInstitute` · `IT_EvoResearchInstitute` · `InteriorKit` 등록 · 강조 · 도장 재질, `InteriorTemplateBuilder.BuildEvoResearchInstitute` (아래 해치 4 = 바깥 길 · 냉각탑 팬 넷 · 코어 빛 고리 피벗 · 길잡이 화면 누르는 자리 · 연구실 실내 원 · 벤치 둘), `ResidentSpotBaker` (자리 12 · 연구원 · 여가 방 · "미로 구경 중" / "데이터 연구 중"), `InteriorPlantSpots` (연구실 화분)
- 새 스크립트: `ResearchMaze` (미로 값 — Blender와 같은 값, 길잡이 길 · 해치 · 404 화면 · 고리 둘레 자리) · `InteriorMaze` (아치 통과 = 시간 재기 · 연구실 도착 = 기록 · 이번 실행 최고 기록 간판, 길잡이 화면 F = 점이 차례로 켜짐, 404 글씨, 데이터 빛 알갱이, 도착 때 코어 고리 · 빛)
- 테스트: `ResearchMazeTests` (길잡이 길 · 트임 · 해치 · 입구와 해치 넷에서 연구실까지 걸어 닿음 · 해치 뚜껑이 벽에 묻히지 않음)

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `fc55f5b1`). 씬 · TASKS · 글꼴은 tycoon에만

## M-162. 연구원 미로 글씨 넘침 · 길 막는 주민 · 튀어나온 턱 (2026-11-10, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `c164d215`의 변경분을 패치로)
- 사용자 확인 1차 세 가지: `InteriorMaze` 화면 글씨 (404 · 간판 · 길잡이) = 글씨 상자를 화면보다 작게 + 저절로 줄어듦 · `ResidentSpotBaker` 연구원 서는 자리를 미로 길 밖 (갑판 · 연구실 둘레)으로 · `mz_builder` 반쯤 막은 턱 다섯 없앰 (가로막 둘만) → `SM_Interior_EvoResearchInstitute.fbx` · 프리팹 · 템플릿 다시 빌드
- 테스트: `ResearchMazeTests.ResidentSpots_StayOutOfCorridors`

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `c164d215`). 씬 · TASKS · 글꼴은 tycoon에만

## M-163. 궤도 도시 내부 (3단계 첫 내부) · 3단계 키트 · 궤도열차 정지선 미니게임 · 소나무 · 꽃나무 (2026-11-10, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `2c751f88`의 변경분을 패치로)
- 3단계 진주 · 금 키트 `SM_InteriorKit_Evo3.fbx` (Interior_Evo.blend `evo3_kit_builder`) · `InteriorSetup` 3단계 재질 (`M_InteriorEvo3Pearl` · `Gold` · `Blossom`) · 키트 3단계 (내부 템플릿이 있는 3단계 모듈만 — 템플릿 없는 방의 대체 벽이 난간 + 하늘이 되지 않게)
- 식물 `PlantKind.Pine` · `Blossom` (`plant_builder` 소나무 · 꽃나무 + 시든 것, `SM_PlantPine*` · `SM_PlantBlossom*`), `InteriorPlants.Settings` 네 칸 — Setup이 장면 `InteriorMode._plantSettings`에 연결 (main 장면은 Setup을 한 번 돌리면 연결됨)
- 궤도 도시 템플릿 (`IT_EvoOrbitalCity` · `PF_Interior_EvoOrbitalCity` · `SM_Interior_EvoOrbitalCity.fbx`, `InteriorTemplateBuilder.BuildEvoOrbitalCity`, 값 = `OrbitalCity`): 둥근 언덕 단 셋 + 휘어 오르는 계단 · 언덕 속 길 · 뿌리 홀, 수정 나무 기둥 엘리베이터 5층 · 테라스 문 자리 15, 해치 21, 강둑 · 승강장 보이지 않는 턱, 외형 동물 (CritterFx `_autoPlay`), 주민 자리 24 · 식물 자리 32
- `InteriorOrbitTrain` (운전석 F · W 가속 · S 브레이크 · 정지선 판정 · 최고 기록), `OrbitalCityTests`, `StationArtBuilder.CritterKinds` · `CritterShape` internal

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `2c751f88`). 씬 (식물 연결 · 템플릿 등록) · TASKS · 글꼴은 tycoon에만

## M-164. 궤도 도시 시안 2 이식 · KWS 실사 물 · 우주 하늘 반사 · 폭포 (2026-11-11, `main`)

**main에 넣은 것** (tycoon에서 만듦, tycoon 커밋 `647ce7bd`의 변경분을 패치로)
- 궤도 도시 내부 시안 2 (`SM_Interior_EvoOrbitalCity.fbx` · 템플릿 · `OrbitalCity`): 진주 벽 · 기와 지붕 집, 기둥 가운데 층 승강장 · 문 자리 삭제 (엘리베이터 = 언덕 꼭대기 → 옥상 직행, `LiftStops` 2 · `TowerDoors` 3), 해치 · 식물 자리 · 주민 자리 갱신, 재질 `M_InteriorEvo3Roof` · `Door`
- 정원 동물 내부 전용 모델 `SM_InteriorCritters.fbx` (`BlenderWork/InteriorProps/critter_builder.py` 메타볼 몸)
- 물 = KWS Water System: `KwsWaterBuilder` (KWS 타입을 이름으로 찾아 수면 높이마다 꺼 둔 KWS 물 · 부피 메시 `SM_KWS_*` · 설정 `Data/Interior/Water/KWS_*`) · `InteriorKwsWater` (켜기 · 물 전용 우주 하늘 큐브맵 · 반사 세기, 패키지 없으면 Blender 수면 + `ToonWater`) · `OrbitalCity.WaterLevels` · `Falls`
- 폭포 `WaterFalls` 셰이더 · `T_WaterFallsMask` · `InteriorWaterfallFx` (물안개 · 물방울 · 수면 거품) · `M_InteriorFallsMist`, `OrbitalCityTests` 폭포 시험, KWS_PATCH.md · .gitignore (`Assets/KriptoFX`)

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `647ce7bd`). 씬 (템플릿 등록) · TASKS · 글꼴은 tycoon에만
- **KWS 패키지 (`Assets/KriptoFX`)는 git에 없음** — 다른 PC는 사용자가 패키지를 넣고 KWS_PATCH.md대로 셰이더 두 곳을 고쳐야 우주 하늘 반사가 나옴 (없으면 물은 Blender 수면 · 만화 물로 보임, 컴파일은 됨)

## M-165. 궤도 도시 지적 넷 고침 (2026-11-11, `main`)

**main에 넣은 것**
- 단 웅덩이를 물줄기 폭보다 크게 (0.95 · 바닥 0.85) 옹벽 밑에 붙이고 단 잔디 · 꼭대기 길 원판에 구멍 (2층부터 폭포가 풀에 떨어졌음) — `OrbitalCity.Falls` 착지점 갱신
- 옥상 망원경 머리 `ScopeHead` + `InteriorTelescope` (앞 ±100°), 옥상 화단 · 벤치 · 망원경을 바깥으로 (꼬인 줄기 때문에 1/4만 다녔음) — 시험 `Walk_RoofDeckAllAround`
- 섬을 모듈 경계까지 꽉 찬 둥근 사각 (초타원 n 9) + 모서리 나무 여덟 (안에서 이웃 모듈이 멀어 보였음), `InteriorPlantSpots` 47 · 해치 자리 갱신

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `46b0e84c`). 씬 (템플릿 등록) · TASKS · 글꼴은 tycoon에만

## M-166. 궤도 도시 계단 난간 · 다리 내린 자리 (2026-11-11, `main`)

**main에 넣은 것**
- 단 계단 여섯 바깥 손잡이 + 꼭대기 끝막이 · 꼭대기 참 · 위 두 단 계단 폭 1.3, 바닥 단 계단 둘을 뒤집어 315° 다리 안쪽 끝과 안 겹치게 (Blender oc_builder · FBX · 프리팹)
- 시험 `Walk_BridgeLandingsBothWays`

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `a962e008`). 씬 · TASKS · 글꼴은 tycoon에만

## M-167. 바이오스피어 내부 1차 (2026-11-11, `main`)

**main에 넣은 것**
- 진화 3단계 바이오스피어 내부 템플릿 "물의 순환 고리": Blender bio3_builder (Interior_Evo.blend) → `SM_Interior_EvoBiosphere.fbx` · `PF_Interior_EvoBiosphere` · `IT_EvoBiosphere`, 값 = `Biosphere`
- `InteriorTemplateBuilder.BuildEvoBiosphere` (승강기 · KWS 물 셋 · 폭포 물안개 · 물레방아 · 구름 고리 회전 · 동물) + 공용 `CritterGroup`, 재질 일곱 (밀 · 라벤더 · 튤립 · 밀밭 흙 · 노란 꽃 · 밝은 잎 · 나무껍질) + 물길 = Evo2Pond · 비 = 바깥 Rain
- 식물 자리 38 · 주민 자리 21, `BiosphereTests` 3, InteriorKit 등록

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `68789355`). 씬 (템플릿 등록) · TASKS · 글꼴은 tycoon에만
- KWS 패키지 없는 PC = 호수 · 하늘 호수는 Blender 수면 (만화 물)로 보임 (M-164와 같음)

## M-168. 바이오스피어 1차 지적 열하나 · MODELING.md 나눔 (2026-11-11, `main`)

**main에 넣은 것**
- 바이오스피어 내부 고침: 승강기 2층 문 (아치 위 관), 비 = RainFx 입자, 폭포 기둥 전용 재질, 무지개 = 새 셰이더 `SoftRainbow` (`M_InteriorSoftRainbow` · `SoftHalo`), 작물 잎 한 장씩, 물길 · 물레방아 · 수문 바퀴, 자리 비움 + 겹침 자동 검사, 반딧불이 쉼터, `_LakeHit` + 나무 줄기 충돌체, 시험 `Walk_LiftExitsAtEveryStop` · 물 바닥 못 내려감
- **MODELING.md → `docs/modeling/`** 주제 파일 아홉 + `00-checklist.md` (68항목), MODELING.md = 목차, CLAUDE.md 아트 규칙 줄 (체크리스트를 매번 처음부터 끝까지)

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `00046208`). 씬 · TASKS · 글꼴은 tycoon에만
- MODELING.md 충돌: main 판은 tycoon 판보다 한 줄 (3단계 내부 결정) 적었음 → tycoon에서 나눈 판을 그대로 씀. **narrative에서 MODELING.md를 고쳤다면 그 줄을 해당 `docs/modeling/` 주제 파일로 옮길 것**
- CLAUDE.md는 아트 규칙 한 줄만 바뀜 (브랜치별 머리말은 그대로)

## M-169. 바이오스피어 2차 지적 넷 (2026-11-11, `main`)

**main에 넣은 것**
- 뜬 덩굴 · 밭 덮개 물길 자리 · 나무 가지 자리 비움 · Z 겹침 0, 작은 폭포 재질 `M_InteriorEvo3Spill` (WaterFalls 맑은 변형) · 물보라 (`Biosphere.SmallFallLandings`)
- 체크리스트 69 ~ 72 · 06c 바이오스피어 2차 기록

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `b7f3a495`). 씬 · TASKS · 글꼴은 tycoon에만

## M-170. 바이오스피어 3차 지적 둘 (2026-11-11, `main`)

**main에 넣은 것**
- 하늘 면 밖에 심긴 나무 다섯 그루 · 같은 높이 겹침 여섯 곳 고침, 비탈 진주 화분 꽃나무 (나무 10그루, `InteriorPlantSpots` IT_EvoBiosphere)
- 체크리스트 73 ~ 76 · 06c 바이오스피어 3차 기록

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `38dacc5c`). 씬 · TASKS · 글꼴은 tycoon에만

## M-171. 바이오스피어 체험 둘 · 물꼬 맞추기 · 반딧불이 잡기 (2026-11-11, `main`)

**main에 넣은 것**
- 체험 `SluicePuzzle` · `InteriorSluiceGates` (수문 바퀴로 물꼬 단 고르기, 세 판 · 최고 기록) · 미니게임 `InteriorFireflyCatch` (밤 · 반딧불이 30마리 · 60초 · 하늘 호수로 풀어 줌), 바이오스피어 모델 조각 나눔 (밭 15 · 물길 물 / 폭포 물길 × 단 · 수문 바퀴)
- 공통: `InteriorOrbit.SpeedScale` (도는 빠르기 배율) · `InteriorWaterfallFx.SetLanding` (물보라 자리마다 켜고 끔) · `InteriorOrbitTrain` 안내 긴 줄표 (□) → 가운뎃점
- 정자 처마 칸 밖 · 연못 다리 끝 기둥 · 승강기 기둥 꼭대기 통로 걸림 고침, 체크리스트 77 · 78 · 06c 기록, BiosphereTests 6

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `100b1ca0`). 씬 · TASKS · 글꼴은 tycoon에만

## M-172. 바이오스피어 내부 오리 가족 (2026-11-11, `main`)

**main에 넣은 것**
- 내부 동물 모델 `SM_InteriorCritters.fbx`에 흰 어미 `Critter_Duck` · 노란 새끼 `Critter_Duckling` (critter_builder — 메타볼 접힌 면 펴기, 사슴 · 토끼 메시도 몇 꼭짓점 바뀜)
- 바이오스피어 백조 넷 → 오리 가족 (`Biosphere.DuckFamilies` · `DuckSpots`): 가운데 호수 어미 + 새끼 셋, 하늘 호수 어미 한 쌍 + 어미 + 새끼 둘
- 공통: `InteriorTemplateBuilder.CritterGroup` 새끼 → 앞 어미 따라감 · 헤엄 고리 크기 고름 (`SwimBlocker`, 인자 없으면 예전처럼 제자리 — 궤도 도시는 그대로)
- 체크리스트 79 · 80 · 06c 기록, BiosphereTests 7 (`DuckFamilies_SwimInWater`)

### `narrative` · `tycoon` 합칠 때
- 같은 변경 (tycoon 커밋 `cedde2da`). 씬 · TASKS · 글꼴은 tycoon에만

## M-173. 항성 발전망 내부 1차 — 꿀벌 정원 (2026-11-11, `main`)



**main에 넣은 것**

- 3단계 항성 발전망 내부 템플릿 `IT_EvoStellarGrid` · `PF_Interior_EvoStellarGrid` (Blender sg3_builder → `SM_Interior_EvoStellarGrid.fbx`, 값 = `StellarGrid`): 꽃나무 숲 · 등나무 꽃 정자 · 해바라기 · 초원 · 연못 (KWS 물) · 전망대 (위 해치) · 꿀 샘 무대 · 꿀 언덕 (속 = 벌집 홀 · 굴) · 라벤더 이랑

- 내부 동물 모델에 `Critter_Bee` · `Critter_BeeWings` (critter_builder), `InteriorBeeFlight` (고리 길 · 맴돎 · 꽃 위 쉼)

- 공통: `InteriorExteriorView` — 자기 바깥 모델을 하늘 화면에 보일 때 (`showOwnExterior`) 바깥 동물 · 꿀벌 · 나비는 숨김

- 밀랍 · 꿀 · 등나무 재질 (InteriorSetup), 식물 자리 · 주민 자리 22, StellarGridTests 4, 체크리스트 81 ~ 83 · 06c 기록

- 체험 (정자 꽃 그네 · 벌 몰래 꿀 먹기 미니게임)은 다음 단계



### `narrative` · `tycoon` 합칠 때

- 같은 변경 (tycoon 커밋 `d649f63c`). 씬 (템플릿 등록) · TASKS · 글꼴은 tycoon에만

## M-174. 항성 발전망 꼭대기 내부 모델 · 꽃나무 숲 (2026-11-11, `main`)



**main에 넣은 것**

- 공통: 템플릿 `showOwnInterior` (`InteriorTemplate.ShowOwnInterior`) — 하늘 화면에 바깥 모델 대신 자기 방 내부 모델 중 바닥 칸 천장 위로 솟은 렌더러를 1/8로 같은 자리에 (`InteriorExteriorView.ShowMirror`, `InteriorMode`가 방 → 템플릿 방을 넘김). 방 점광원도 범위 1/8 · 세기 1/64로 복제, 복제 · 복제 조명만 렌더링 레이어 7 (조명은 `UniversalAdditionalLightData.renderingLayers`)

- 항성 발전망: showOwnExterior → showOwnInterior, 왼쪽 끝 꽃나무 숲 열하나 (식물 자리 크기 = Unity 배율), 숲 가운데 아래 해치 둘 → 앞뒤 산책길 왼쪽 끝, 쉬는 큰 꽃 · 주민 자리 · 숲 조명 옮김, 미니게임 이름 "벌 몰래 꿀 먹기"

- 체크리스트 82 고침 · 84 · 85, 06c 기록, StellarGridTests 걷기 대상 (숲 안 둘)



### `narrative` · `tycoon` 합칠 때

- 같은 변경 (tycoon 커밋 `aa68ad5c`). 씬 · TASKS · 글꼴은 tycoon에만

- 메모: main 작업 폴더가 Temp 아래라 Windows 임시 파일 정리가 오래된 파일 (바이오돔 23개)을 지웠음 — 합치기 전 `git ls-files -d` 확인 · `git checkout`으로 되살림

## M-175. 항성 발전망 정자 꽃 그네 · 벌 몰래 꿀 먹기 (2026-11-12, `main`)



**main에 넣은 것**

- 항성 발전망 체험 "정자 꽃 그네": 규칙 `FlowerSwing` (진자 · 끝에서 구르기 박자 판정 · 수정 종 여섯) + 연출 `InteriorFlowerSwing` (그네 피벗 · 탄 시선 · 종 흔들림 · 반짝 · 기록)

- 항성 발전망 미니게임 "벌 몰래 꿀 먹기": 규칙 `HoneySneak` (경비 꿀벌 등 · 경고 · 돌아봄 · 속임수 · 목숨 셋 · 30숟갈) + 연출 `InteriorHoneySneak` (옆 카메라 · 곰 주민 · 꿀단지 · 표시 글 · 안내판) + `InteriorHoneyBear` (곰 팔 IK · 시치미 · 쏘임)

- 공통 조금: `InteriorBeeFlight` 경비 꿀벌 잡기 (`GuardHeld` · `GuardBuzz` · `FacingOf`, Configure 끝에 guard 인자)

- Blender: 꿀단지 따로 물체 `HoneyPot` · 안내판 기둥, 템플릿 빌더 연결 · 프리팹, StellarGridTests 9, 체크리스트 86 ~ 88 · 06c 기록



### `narrative` · `tycoon` 합칠 때

- 같은 변경 (tycoon 커밋 `38f0fce3`). 씬 · TASKS · 글꼴은 tycoon에만

## M-176. 궤도 방어망 내부 1차 — 등대 곶 해안 공간 (2026-11-12, `main`)



**main에 넣은 것**

- 3단계 궤도 방어망 내부 공간: Blender `od3_builder` → `SM_Interior_EvoOrbitalDefense.fbx` (층층 바위 곶 · 절벽 진주 계단 · 바다 동굴 · 진주 등대 바깥 나선 계단 · 하늘 다리 · 등실, 모래 해변 · 잔교 · 수정 부표 포대 · 산호 방파제 · 조수 웅덩이, KWS 바다)

- 값 `OrbitalDefense` · 템플릿 빌더 `BuildEvoOrbitalDefense` (물 셋 · 폭포 · 망원경) · 새 재질 Evo3Sand · SeaBed · Stone · Cave · 주민 자리 · 나무 자리 · 생성 자산 (IT · PF · KWS · 하늘 문 메시)

- `OrbitalDefenseTests` 3, 체크리스트 89 ~ 91 · 06c 기록



### `narrative` · `tycoon` 합칠 때

- 같은 변경 (tycoon 커밋 `7bbadf9f`). 씬 (템플릿 등록) · TASKS · 글꼴은 tycoon에만

## M-177. 궤도 방어망 내부 다시 짬 — 사용자 지적 열일곱 (2026-11-12, `main`)



**main에 넣은 것**

- `od3_builder` 다시 짬: 난간 매끈한 한 줄 · 높이 1.05 · 계단 끝 · 층계참 · 발코니 · 곶 둘레 막음, 지층 다섯 이어진 바위 + 계단 자르개, 덩굴 · 발치 바위, 오두막 (서쪽 · 창틀 · 덧창 · 문 · 굴뚝), 등대 판 아치 문간, 판석 길, 벤치 · 선베드 · 파라솔 · 포수 의자 · 등 틀, 하늘 다리 문 폭 참 · 교각, 건널 판 ↔ 포대 테 난간

- `OrbitalDefense` 해치 · 위 해치 값, `OrbitalDefenseTests` 주민 자리 도달, 나무 자리 비움, 체크리스트 92 ~ 100 · 06c 기록



### `narrative` · `tycoon` 합칠 때

- 같은 변경 (tycoon 커밋 `f5452cd1`). 씬 · TASKS · 글꼴은 tycoon에만

## M-178. 궤도 도시 내부 다시 짬 — 궤도 방어망 지적을 앞 모듈에도 (2026-11-12, `main`)



**main에 넣은 것**

- `oc_builder` 다시 짬: 다리 · 언덕 계단 난간 매끈한 한 줄 1.05, 언덕 단 가장자리 · 역 승강장 · 역 계단 난간, 다리 끝 등 기둥, 역 · 전망대 벤치, 열차 차체 · 좌석, 정지 신호등, 집 문간 · 문짝 · 휜 꽃상자 · 처마 · 굴뚝, 옹벽 덩굴 (면 따라 + 둥근 잎), 갈대 밑동, 자연석 징검돌 · 물길 작은 다리, 탑 뿌리, 정자 지붕, 보호막 수정 기둥 자리

- `OrbitalCity` 해치 둘, `InteriorPlantSpots` 궤도 도시, `ResidentSpotBaker` 아래 단 · 위 단 주민 자리, `OrbitalCityTests` 주민 자리 도달 (땅 · 옥상), 체크리스트 101 ~ 105 · 06c 기록



### `narrative` · `tycoon` 합칠 때

- 같은 변경 (tycoon 커밋 `95eab6cf`). 씬 · TASKS · 글꼴은 tycoon에만

## M-179. 바이오스피어 내부 다시 짬 — 궤도 방어망 지적을 앞 모듈에도 (2026-11-12, `main`)



**main에 넣은 것**

- `bio3_builder` 다시 짬: 덩굴 (면 따라 매끈한 줄기 + 둥근 잎, 매단 덩굴은 면 바로 밖에서), 벤치 여덟 · 정자 다섯 변 벤치 + 입구, 선착장 난간 · 등 기둥 · 금빛 띠, 하늘 다리 곧은 바닥 · 난간, 하늘 정원 · 연못 다리 난간 1.05, 들꽃, 떠 있던 그릇 띠 · 해치 고리 · 과일 · 금빛 고리 · 갈대 · 비탈 들꽃

- `BiosphereTests` 주민 자리 도달 (땅 · 하늘 정원), 체크리스트 106 ~ 108 · 06c 기록, Blender `oc_builder` 벤치 길이 인자



### `narrative` · `tycoon` 합칠 때

- 같은 변경 (tycoon 커밋 `30d19b70`). 씬 · TASKS · 글꼴은 tycoon에만

## M-180. 항성 발전망 내부 다시 짬 — 궤도 방어망 지적을 앞 모듈에도 (2026-11-12, `main`)



**main에 넣은 것**

- `sg3_builder` 다시 짬: 전망대 = 한 몸 나선 계단 (매끈한 밑면 · 바깥 밑 기둥) + 1.05 한 줄 난간 (계단 바깥 → 층계참 → 끝을 안으로 → 원판 둘레) + 계단 안쪽 난간, 정자 덩굴 = 갈비대 면 + 굵기 + 4 mm · 갈비대 · 띠 위에 얹혀 넘어감 · 곁가지는 굵은 줄기에서, 그네 다리 덩굴 · 굴대 위 가지, 널 벤치, 판석, 넘친 꿀 ("!" 방울 · 허공 꿀 줄기 대신), 국자, 갈대 밑동, 섹션마다 난수 다시 맞춤

- `StellarGrid.Queen` y 10.62 → 10.54 (꿀 언덕 높이 바뀜), `StellarGridTests` 주민 자리 도달, 체크리스트 109 ~ 112 · 06c 기록



### `narrative` · `tycoon` 합칠 때

- 같은 변경 (tycoon 커밋 `358c8f02`). 씬 · TASKS · 글꼴은 tycoon에만

## M-181. 2단계 개방형 방 아홉 다시 짬 — 궤도 방어망 지적을 앞 모듈에도 (2026-11-12, `main`)



**main에 넣은 것**

- `evo2_kit` 공용 부품: 귀퉁이 벤치 · 등 다시 짬, 새 도구 (`evo2_arc_bench` · `evo2_bench` · `evo2_screen_stand` · `evo2_flat_stone` · `evo2_armchair` · `evo2_wall_door` · `evo2_wall_window`)

- 그리드 허브 · 궤도 미러 · 융합 플랜트 · 아콜로지 · 대형 토러스 · 시민 회관 · 치안 본부 · 바이오돔 · 식량 공장 내부 모델 · 프리팹 (상자 벤치 · 떠 있는 콘솔 화면 · 허공 전구 줄 끝 · 원판 디딤돌 · 상자 안락의자 · 판 문 · 상자 창 · 꺾인 계단 손잡이 · 1.05가 아닌 손잡이), 같은 공용 부품을 쓰는 요새 포대 · 정제 콤비나트 · 방사선 장벽 · 저장 단지 · 실드 돔 다시 내보냄

- 체크리스트 113 ~ 117 · 06b 기록



### `narrative` · `tycoon` 합칠 때

- 같은 변경 (tycoon 커밋 `3ae7ebf1`). 씬 · TASKS · 글꼴은 tycoon에만

## M-182. 1단계 진화 내부 23종 다시 짬 — 궤도 방어망 지적을 1단계에도 (2026-11-12, `main`)



**main에 넣은 것**

- `evo_kit` 공용 부품 (`e1_*`): 휜 · 곧은 벤치 · 소파, 의자, 안락의자, 화면 받침, 벽을 판 문 · 창

- 연구 단지 · 거주 타워 · 복지 센터 · 문화 센터 · 태양광 어레이 · 융합 발전소 · 수소 플랜트 · 중력 거주구 · 보안청 · 축전 뱅크 · 생태 모듈 · 광물 처리 단지 · 실드 매트릭스 · 장갑 외벽 · 자동화 센터 · 조선소 내부 모델 · 프리팹 (상자 받침 + 수직 등받이 벤치 · 소파, 받침 없는 등받이 의자, 판 문 · 상자 창, 떠 있는 화면 · 유리 속 부품, 1.05가 아닌 난간)

- 체크리스트 118 ~ 122 · 06a 기록

## M-183. 기본 모듈 내부 37종 다시 짬 — 궤도 방어망 지적을 기본 모듈에도 (2026-11-12, `main`)



**main에 넣은 것**

- Interior_NewBasic · Interior_Kit blend: 가구 공용 텍스트 `furn_common` (1단계 `e1_*`와 같은 틀, 재질만 모듈 것) + 고친 빌더 21개

- 오락실 · 회전 고리 · 거주 모듈 · 상업 구역 소파 · 벤치, 관리청 · 센서 · 여객 · 단백질 · 검역소 · 방열판 · 학교 · 대피소 · 물 추출기 · 장갑 격벽 · 연료전지 · 핵융합로 · 정비 · 의무실 · 산소 · 제련소 · 창고 내부 모델 · 프리팹 (떠 있던 화면 · 의자 · 표지 · 체인 · 매단 것)

- 체크리스트 123 · 124 · 05 기록

## M-184. 궤도 방어망 2차 지적 열둘 고침 — 곶을 감는 절벽 계단 · 지층 따라 흐르는 폭포 · 선베드 누운 자리 (2026-11-13, `main`)



**main에 넣은 것**

- Interior_Evo blend (od3_builder) · 궤도 방어망 내부 모델 · 프리팹 · 템플릿: 지형을 파낸 홈 대신 곶을 감는 곡선 절벽 계단 (바위는 계단보다 위만 물러남, 돌 받침 · 진주 기둥, 층계참 끝이 풀밭 폭으로), 11열로 지층 턱마다 흘러 넘는 폭포, 덩굴 잎 바위 거리, 하늘 다리 문 앞 참 매끈하게 · 난간에 거는 흙 화분, 잔교 말뚝 = 난간 기둥, 속이 빈 배, 방파제 끝 원호 이음, 곶 윗면 벤치 · 오두막 앞마당

- `ResidentSpot.Lie` (누운 자리) · `InteriorResidents` (앉은 채 눕기) · `ResidentWander` (누운 자리는 옆으로 일어섬) · `OrbitalDefense` (해치 둘 · 폭포 자리) · 주민 자리 · 시험 (`Loungers_LieAndStandUpSideways`, 절벽 계단 단 좌표)

- 체크리스트 125 ~ 132 · 06c 기록

## M-185. 궤도 방어망 3차 다섯 — 선베드 누운 몸 맞춤 · 노 · 잔교 난간만 · 방파제 끝 턱 한 띠 · 나선 계단 낮은 단 (2026-11-13, `main`)



**main에 넣은 것**

- Interior_Evo blend (od3_builder) · 궤도 방어망 내부 모델 · 프리팹 · 템플릿: 선베드 등받이 45° · 경첩 뒤로 (누운 몸에 맞춤), 노 = 앉음판 위, 잔교 = 난간 한 줄 (말뚝은 판 밑), 방파제 끝 = 턱 한 띠가 참 둘레를 감음 · 참 윗면 = 길 높이, 나선 계단 낮은 단 탑에서 뗌

- `InteriorResidents` (누운 자리는 ResidentSeatFit 안 씀) · `OrbitalDefense` (MoleEnd · 해치 (4, 1) = MoleTop) · 누운 자리 높이 = 방석 윗면 · 시험 (누운 자리 = 방석 윗면)

- 체크리스트 133 · 134 · 06c 기록

## M-186. 궤도 방어망 체험 ① 등대 빛 돌리기 — 렌즈에서 거의 수평 빛 · 비추면 답하는 여섯 곳 (2026-11-13, `main`)



**main에 넣은 것**

- 새 `LighthouseBeam` (순수 규칙 — 천천히 돎 · 잡으면 A · D 가속, 0.5초 머문 곳이 답함, 모두 답하면 시간 · 최고 기록) · `InteriorLighthouse` (손잡이 F = 잡기 → 렌즈와 같이 돎, 답: 환하게 · 출렁 · 흔들림 · 깜빡, 안내 글 = 밝기 · 글)

- `OrbitalDefense` 등대 값 (빛 10° 아래 · 렌즈 수정 고리에서 시작 · 하늘 면 앞에서 끝 `BeamReach` · 답할 곳 여섯 = 손잡이 자리에서 회랑 끝에 가리지 않는 곳), `LightBeamFx.SetEnd`, `LightShaft` 셰이더 `_EndFade` (기본 0.14 — 다른 빛기둥은 그대로), 새 재질 `M_InteriorEvo3LighthouseBeam`

- 템플릿: 렌즈에 빛줄기 둘 · 손잡이 구슬 충돌체, 등실 유리 = 맑은 유리 · 궤도 방어망 프리팹 · 시험 `Lighthouse_*` 다섯

- 체크리스트 135 ~ 137 · 06c 기록

## M-187. 궤도 방어망 체험 ② 오로라 보호막 펼치기 — 레버 · 바다 위 오로라 막 · 별똥별 · 선베드 관람 (2026-11-13, `main`)



**main에 넣은 것**

- 새 `AuroraShieldShow` (순수 순서 — 당김 · 펼침 · 버팀 (별똥별 1.6 ~ 3.2초마다) · 접힘 · 레버 돌아옴) · `InteriorAuroraShield` (방파제 끝 레버 F, 바다 위 납작한 반구 오로라 막, 별똥별 · 수정판, 끝나면 막은 별똥별 수) · `InteriorSkyMirrorAlways` (하늘 화면 방 복제에 높이와 상관없이 — 곶 · 등대에서 칸 턱 너머 막이 직선으로 잘렸음)

- `AuroraBarrierFx.Paint` 선택 값 (fromInside · bandLift — 기본값이면 바깥 실드 그대로), `CrystalBarrierFx` 선택 값 (`_unscaled` 실제 시간 · 반짝이가 판 크기에 비례 — 바깥 0.3이면 그대로), `InteriorBenchSeats` 눈 높이 · 안내 글 선택 (기본 0.72 · "앉기"), `InteriorExteriorView` 복제 고르기

- `OrbitalDefense` 보호막 값 (가운데 · 반지름 · 레버 · 선베드 눕기 · `ShieldPoint` · `ShieldNormal` · `InsideShield` · `MeteorStart`), 템플릿: 레버 손잡이 충돌체 · 선베드 눕기 · 수정 결정 막 · 궤도 방어망 프리팹 · 시험 넷

- 체크리스트 138 ~ 140 · 06c 기록

## M-188. 궤도 방어망 미니게임 별똥별 막기 — 포수 의자 · 조준 · 프리즘 광선 · 60초 판 (2026-11-13, `main`)



**main에 넣은 것**

- 새 `StarfallGame` (순수 판 — 3 · 2 · 1 → 60초, 갈수록 자주 · 빠르게, 쏘기 간격, 맞힌 수 · 놓친 수) · `InteriorStarfall` (포수 의자 F, 마우스 조준 · 클릭 = 포 끝 수정에서 프리즘 광선, 무지개 불꽃 · 물보라, 포대 수정 기울기, 조준 십자, 최고 기록) · `ShootingStar` (별똥별 빛줄 · 머리 반짝이 — 오로라 보호막도 이것으로)

- `PrismBeamFx` 굵기 배율 `_width` (기본 1 — 바깥 포대 그대로), `OrbitalDefense` 포수 자리 · 포 끝 · 별똥별 떨어질 자리 (`StarfallTarget` · `StarfallIncoming` · `StarfallVisible`), 템플릿: 포수 의자 충돌체 · 프리즘 광선 · 궤도 방어망 프리팹 · 시험 넷

- 체크리스트 141 · 142 · 06c 기록

## M-189. 별똥별 막기 — 별똥별 길 전체가 앉은 처음 화면 안 · 화면 밖은 가장자리 세모 (2026-11-13, `main`)



**main에 넣은 것**

- `OrbitalDefense` 별똥별 고르기: 출발 · 사이 · 떨어질 자리가 모두 앉은 처음 화면 안 (`ViewHalfYaw` · `ViewHalfPitch` · `StarfallPathVisible`), 떨어질 자리 ± 30° · 6 ~ 12 m, 먼 벽 하늘에서 비스듬히 (`StarfallIncoming` rise), 처음 시선 −2°

- `InteriorStarfall`: 16번 다시 고름, 고개를 돌려 화면 밖이 된 별똥별은 가장자리 흰 세모 · 시험 (길 전체 화면 안 · 한 번에 고를 확률)

- 체크리스트 143 · 06c 기록

## M-190. 별똥별 막기 2차 — 대각선 위 30° 시선 · 하늘 높이에서 출발하는 별똥별 (2026-11-13, `main`)



**main에 넣은 것**

- `OrbitalDefense` 별똥별: 처음 시선 대각선 위 30°, 출발 = 바다 쪽 하늘 면 바로 밑 · 포수 눈에서 30 ~ 48° 위 (`StarfallStart`), 떨어질 자리 = 앞쪽 바다 (`StarfallLanding`), 출발 · 길 앞 60%만 처음 화면 안 (`StarfallPathVisible` · `InsideLowRoom` · `GunEyePoint`)

- `InteriorStarfall` 새 출발 · 떨어질 자리, `StarfallGame` 빠르기 2.2 → 3.8 m/초 · 시험 (출발 25° 넘게 위)

- 체크리스트 144 · 06c 기록

## M-191. 궤도 방어망 내부 바다 동물 — 물범 · 아기 물범 · 돌고래 · 퍼핀 · 바다거북 · 게 (2026-11-13, `main`)



**main에 넣은 것**

- `critter_builder.py` 바다 동물 여섯 (메타볼 몸 · 아틀라스 얼굴, `--sea` 미리보기) → `SM_InteriorCritters.fbx`: 색 경계 = 평면으로 곧게 자르고 Decimate 없이, 자른 다각형만 삼각형, 작은 뒤집힌 삼각형 접기, `finish` 접힌 면 수

- `OrbitalDefense` 동물 자리 (Seals · Crabs · Dolphins · Turtles · Puffins · LedgePuffins), `InteriorTemplateBuilder` 궤도 방어망 동물 묶음 · `CritterGroup` (묶음 kind 지정 · 게 양쪽 옆걸음 · 거북 헤엄 고리 막힘 검사) · `InteriorCritterModels` · `CritterSpots`, `StationArtBuilder.CritterKinds` Dolphin = Leap · Puffin = Perch

- 궤도 방어망 프리팹 다시 지음, 시험 `OrbitalDefenseTests.Critters_OnTheirSpots`, 체크리스트 145 ~ 147 · 06c 기록

## M-192. 바다 동물 바위 · 모래 닿게 — 물범이 떠 있던 것 고침 (2026-11-13, `main`)



**main에 넣은 것**

- `OrbitalDefense` 바다 동물 자리: 몸 밑 닿는 점 (물범 배 · 지느러미, 퍼핀 발바닥, 게 다리 끝)을 바위 높이 지도 위에 놓아 찾은 자리 · 높이 (어른 물범 10 cm 옆 · 5.4 cm 내림 등 — 원점 한 점만 맞춰 둥근 바위 위로 최대 11 cm 떠 있었음)

- `InteriorTemplateBuilder` 퍼핀 묶음 배율 8 → 2 (돌아볼 때 위아래 흔들림 1.2 cm → 3 mm), 궤도 방어망 프리팹 다시 지음

- 시험 `OrbitalDefenseTests.Critters_OnTheirSpots` = 닿는 점 전체 (97 %가 1.5 cm 안 · 가장 큰 틈 3 cm 미만), 체크리스트 148 · 06c 기록

## M-193. 어른 물범 뒤통수 패임 고침 (2026-11-13, `main`)



**main에 넣은 것**

- `critter_builder.py` 어른 물범: 머리 · 등 사이를 판 빼는 메타볼 (목덜미 오목)을 뺌 — 목 없는 물범은 위 · 뒤에서 패인 자국으로 보였음, 미리보기 위 · 뒤 샷 (`_top`) 더함

- `SM_InteriorCritters.fbx` 다시 내보냄 · 궤도 방어망 프리팹 다시 지음, 체크리스트 149 · 06c 기록

## M-194. 수리 사령부 내부 반딧불 고목 치유소 — 시안 1을 Unity로 (2026-11-13, `main`)



**main에 넣은 것**

- `rc3_builder` (Interior_Evo.blend) 시안 1 → `SM_Interior_EvoRepairCommand.fbx` (13.05만 삼각형, `rc_export` 검사 ALLOK): 이끼 언덕 위 진주 고목 · 줄기 속 나선 계단 → 나무집 관제실 · 꼭대기 관측대 · 도르래 구조 바구니 · 경종 · 가지 등불 열셋 · 기억 등불 다섯 · 공방 둘 · 샘 → 물길 → 연못 · 앞 빈터

- `RepairCommand` 값 · `BuildEvoRepairCommand` (빛 · 재질 대응 · 연못 · 샘 KWS 물 · LakeHit) · 주민 자리 22 · 식물 자리 없음 · `RepairCommandTests` 넷, 공용 `oc_builder` 오두막 미세 고침 (처마 테 · 꽃상자 테 끝 · 창살 · 창 유리 깊이 · 꽃 자리)

- 체크리스트 150 ~ 156 · 06c 기록 (TASKS · 글꼴 · Main.unity는 tycoon만)



## M-195. 수리 사령부 내부 — 사용자 플레이 지적 일곱 고침 (2026-11-13, `main`)



**main에 넣은 것**

- `rc3_builder` → `SM_Interior_EvoRepairCommand.fbx` (14.89만 삼각형, `rc_export` ALLOK): 그루터기 = 판근 · 나이테 단면 + 둥근 판석 마당 (길이 마당 가장자리에서 시작), 약초 밭 울타리 밖, 빨래 리넨, 고목 줄기 격자 한 몸 (등줄기 · V 골 · 판근 · 혹) · 껍질 관 뿌리 · 가지, 줄기 문틀 껍질 면에 붙임, 수레 길옆 (닫힌 바퀴 고리), 공방 장비 (서랍장 · 바이스 · 도구판 · 공구 상자 · 단지 선반 · 등 · 의자)

- 재질 `M_InteriorEvo3TreeBark` (트라이플래너 + `InteriorTextureBaker.BakeBark` 껍질 텍스처) · `Evo3Wood` · `Evo3LinenWhite/Blue/Rose` (때 없음), 빨래 양쪽 등 둘 · 약초 밭 등 (빛 21), 해치 (2,1) · 주민 자리 둘

- `InteriorKit.asset` 수리 사령부 단계 키트 등록 (옆문 패널이 기본 모듈 벽이던 원인), 체크리스트 157 ~ 163 · 06c (TASKS · 글꼴 · Main.unity는 tycoon만)



## M-196. 수리 사령부 체험 — 구조 바구니 + 경종 → 반딧불 드론 등불 쇼 (2026-11-15, `main`)



**main에 넣은 것**

- 구조 바구니 `InteriorRescueBasket` · 규칙 `RescueBasketRide` (F = 도르래 줄 한 번 당김, 멈춤쇠 · S 꾹 내려감 · 빈 바구니 부르기 · 마루 문 보이지 않는 벽 + 금빛 막대 · 걸이 줄 길이), 바구니 바닥 · 엮은 벽 충돌 상자, 당기는 줄 = 충돌 없는 따로 조각 `PullRope` (rc3_builder · SM_Interior_EvoRepairCommand.fbx)

- 경종 → 반딧불 드론 등불 쇼 `InteriorFireflyShow` · 규칙 `FireflyLanternShow` (종 흔들림 · 드론 스물넷 · 가지 등불 13개 켜짐 = 재질 칸 블록 · 잎 구름 아래 등), `RepairCommand` 바구니 · 드론 길 값, `BuildEvoRepairCommand` 연결

- `RepairCommandTests` 넷 더함 (바구니 규칙 · 쇼 순서 · 드론 길 막힘 · 연결), 체크리스트 164 ~ 168 · 06c (TASKS · 글꼴 · Main.unity는 tycoon만)



## M-197. 수리 사령부 미니게임 드론 순서 기억하기 (2026-11-15, `main`)



**main에 넣은 것**

- `InteriorDroneMemory` · 판 `DroneMemoryGame` (그루터기 F = 올라섬, 반딧불 드론이 등불 다섯을 차례로 켬, 겨눠 클릭 · 숫자 1 ~ 5로 따라 하기, 맞히면 하나씩 길어지고 빨라짐 · 틀리면 기억한 길이 · 최고 기록), `RepairCommand` 그루터기 · 드론 길 값, `BuildEvoRepairCommand` 연결 (그루터기 충돌 상자)

- 기억 등불을 그루터기 중심 부채꼴로 옮긴 `SM_Interior_EvoRepairCommand.fbx` · 주민 자리 23, `InteriorFireflyShow` 드론 만들기 · 빛무리 · 반짝이 공용 함수

- `RepairCommandTests` 둘 더함 (판 순서 · 그루터기에서 보임 · 드론 길) + 연결, 체크리스트 169 ~ 170 · 06c (TASKS · 글꼴 · Main.unity는 tycoon만)



## M-198. 수리 사령부 내부 동물 열여덟 · 연못 거북 모델 시트 (2026-11-15, `main`)



**main에 넣은 것**

- `RepairCommand` 동물 자리 (Deer · Bunnies · Ducks · Butterflies — 아기 사슴 방석 · 사슴 · 토끼 여섯 · 오리 가족 연못 · 나비 일곱), `BuildEvoRepairCommand` 동물 묶음 넷 (나비 = 외형 나비 × 4), `CritterGroup` 모델 크기 배율 (modelScale)

- 동물을 넣은 `PF_Interior_EvoRepairCommand.prefab`, `critter_builder` 연못 거북 (남생이) 모델 시트 (`--pond`, 아직 내보내지 않음 · 사용자 확인 대기) + 미리보기

- `RepairCommandTests.Critters_OnTheirSpots`, 체크리스트 171 · 06c (TASKS · Main.unity는 tycoon만)



## M-199. 수리 사령부 연못 거북 · 넓적 바위 (2026-11-15, `main`)



**main에 넣은 것**

- 연못 거북 (남생이) 모델을 더한 `SM_InteriorCritters.fbx` (`critter_builder` `build_pond_turtle`, 다른 동물 메시는 같음), `StationArtBuilder.CritterKinds` PondTurtle = Bask

- 연못 동쪽 첫 돌 테 바위를 윗면 평평한 넓적 바위로 바꾼 `SM_Interior_EvoRepairCommand.fbx` (`rc3_builder` BASK_STONE · BASK_TOP), `RepairCommand.Turtles` · `BaskStone`, 거북 묶음을 넣은 프리팹

- `RepairCommandTests.Critters_OnTheirSpots` (동물 열아홉 · 몸 밑 묻힘 · 넓적 바위 윗면), 체크리스트 172 · 06c (TASKS · Main.unity는 tycoon만)



## M-200. 사슴 접힌 면 고침 · 남은 3단계용 Interior_Evo2.blend (2026-11-15, `main`)



**main에 넣은 것**

- 사슴 · 아기 사슴 접힌 면을 편 `SM_InteriorCritters.fbx` (`critter_builder` `unfold` — 줄이기 뒤에도 접힌 면 펴기, 다른 동물 메시는 같음)

- 새 작업 파일 `BlenderWork/Interior_Evo2.blend` (남은 3단계 궤도 항만 · AI 중추부터 — `Interior_Evo.blend` 92.7 MB, GitHub 100 MB 제한), 06a 작업 파일 나눔 · 체크리스트 173



## M-201. 궤도 항만 내부 — 가리비 배 고침 · Unity 1차 (2026-11-16, `main`)



**main에 넣은 것**

- 진화 3단계 궤도 항만 "진주 조개 항구 · 인어 왕국의 항구" 내부: `SM_Interior_EvoOrbitalPort.fbx` (op3_builder, `BlenderWork/Interior_Evo2.blend`) · `OrbitalPort` 값 · `InteriorTemplateBuilder.BuildEvoOrbitalPort` · 프리팹 · 템플릿 `IT_EvoOrbitalPort` (해치 열넷 · 위 해치 셋 · 옆문 넷, 주민 자리 25) · KWS 석호 · 분수

- `InteriorFountainFx` (인어 꼬리 분수 물줄기 입자), 새 재질 산호 · 자개 · 민트 · 라일락 (`InteriorSetup`), `ResidentSpotBaker` · `InteriorPlantSpots` 등록, `InteriorKit.asset` 새 모듈 줄

- `OrbitalPortTests` 다섯, 체크리스트 174 ~ 180 · 06c



## M-202. 궤도 항만 내부 — 사용자 지적 일곱 고침 (2026-11-16, `main`)



**main에 넣은 것**

- 궤도 항만 내부 다시 내보냄 (`SM_Interior_EvoOrbitalPort.fbx` · `Interior_Evo2.blend`): 조개 뚜껑 위로 열림 · 몸 수면 위 (`OrbitalPort.ClamY`), 잔교 항만 화물 · 진주 그물 트러스 기중기, 배 앉음판 Z 겹침, 섬 계단 밑 물로 파냄, 궁전 옥좌 · 진주 보물 방, 물가 완만한 턱 · 배 길 다시

- 해안 모래: 새 재질 `M_InteriorEvo3BeachSand` · 텍스처 `T_InteriorSand_N` · `_M` (`InteriorTextureBaker.BakeSand`, `InteriorSetup`), `InteriorTriplanar` 높이 젖은 띠 (`_WetColor` · `_WetLevel` · `_WetBand` · `_WetSmoothness`, 기본 꺼짐 — 다른 재질은 그대로), `KwsWaterBuilder.Build` 투명 · 탁도 인자 (기본값 = 이전 그대로)

- `OrbitalPortTests` 둘 더 (`Clams_AboveWater` · `Beach_SandAndClearWater`), `ResidentSpotBaker` 궤도 항만 자리 다시, 체크리스트 181 ~ 189 · 06c



## M-203. 궤도 항만 내부 — 자연스러운 해안선 (2026-11-16, `main`)



**main에 넣은 것**

- 궤도 항만 내부 다시 내보냄 (`SM_Interior_EvoOrbitalPort.fbx` · `Interior_Evo2.blend`): 땅 조각을 합친 거리 지도를 흐리고 물결로 만 · 곶을 낸 해안선 (곧은 방파제 · 꺾인 해변 · 타원 섬이 자로 그은 선이었음), 곶마다 무리 지은 물가 바위, 물가 턱을 따라 내려가는 진주 계단

- `OrbitalPort.Hatches` 일곱 자리 · `ResidentSpotBaker` 궤도 항만 주민 자리 여섯 다시, 프리팹 · 템플릿 `IT_EvoOrbitalPort`

- 체크리스트 190 ~ 192 · 06c



## M-204. 궤도 항만 내부 — 바다 동물 넷 (2026-11-16, `main`)



**main에 넣은 것**

- 궤도 항만 내부 바다 동물 (궤도 방어망과 같은 `SM_InteriorCritters` 모델 · `CritterGroup`): 물범 · 아기 물범 (모래톱 물가) · 게 넷 (물가 모래 옆걸음) · 바다거북 둘 (석호, 배 길을 비키는 헤엄 고리) — `OrbitalPort.Seals · Crabs · Turtles · CourseDistance · TurtleCourseClear`, `InteriorTemplateBuilder.BuildEvoOrbitalPort`, 프리팹

- `OrbitalPortTests.Critters_OnTheirSpots`, 체크리스트 193 · 06c



## M-205. 궤도 항만 날치 모델 시트 1차 (2026-11-16, `main`)



**main에 넣은 것**

- `BlenderWork/InteriorProps/critter_builder.py`: `Critter_FlyingFish` (`--fly` = 날치 모델 시트만, 아직 내보내지 않음) · 지느러미 판 `fin_blade` · `fin_fan`, 미리보기 `preview/critter_fly_size.png` · `critter_flyingfish_*.png` · 시트 `critter_flyingfish_sheet.png`



## M-206. 궤도 항만 날치 셋 — Unity (2026-11-16, `main`)



**main에 넣은 것**

- `SM_InteriorCritters.fbx`에 `Critter_FlyingFish` (critter_builder 내보내기 · `critters.blend`, 다른 동물 모델은 그대로)

- 궤도 항만 날치 셋 (석호 활공, `CritterFx` Glide × 15): `OrbitalPort.FlyingFish · FlyingFishScale · FlyingFishGlide`, `InteriorTemplateBuilder.BuildEvoOrbitalPort`, 프리팹

- `OrbitalPortTests.Critters_OnTheirSpots` 날치 활공 길, 체크리스트 194 · 06c



## M-207. 궤도 항만 해마 가리비 배 뱃놀이 체험 (2026-11-16, `main`)



**main에 넣은 것**

- 새 `InteriorScallopRide` (배 넷 배 길 한 바퀴 · 선착장 정차 · 앉기 / 내리기 · 지나는 곳 안내 줄 · 선착장 안내판), `OrbitalPort` 배 길 표 (`CourseLoop` · `CoursePoint` · `CoursePose` · `BoatStartS` · `CourseSection` · `BoatSeat` · `BoatFeet` 등), `InteriorTemplateBuilder.BuildEvoOrbitalPort` 배 피벗 · 자리, 프리팹

- 궤도 항만 내부 다시 내보냄 (`SM_Interior_EvoOrbitalPort.fbx` · `Interior_Evo2.blend`): 이물 등불 기둥 낮춤, 진주 계단 넷 · 배 길 앞에서 끝

- `OrbitalPortTests.BoatRide_Wired` · Movers (배 = 피벗 밑), 체크리스트 195 · 06c



## M-208. 궤도 항만 뱃놀이 탑승 안내가 안 뜨던 것 고침 (2026-11-16, `main`)



**main에 넣은 것**

- `InteriorMode.LookHit`: 상호작용 시선 광선이 물 막이 보이지 않는 벽 (`_LakeHit`)은 지나감 — 선착장에서 정차한 배 자리를 바라봐도 물 막이에 먼저 맞아 "가리비 배 타기" 안내가 뜨지 않았음

- `InteriorTemplateBuilder.BuildEvoOrbitalPort` 배 자리 상자 키움 (앉음판 + 앉은 몸 자리 0.44 × 0.6 × 0.9), 프리팹

- `OrbitalPortTests.BoatRide_Wired`: 선착장 끝 세 자리에서 바라본 광선이 정차한 배 자리에 닿는지, 체크리스트 196 · 06c



## M-209. 궤도 항만 미니게임 둘 (진주 조개 잡기 · 인어 분수 진주 던지기) · 해마 시안 (2026-11-16, `main`)



**main에 넣은 것**

- 새 판 규칙 `PearlClamGame` · `FountainToss` (순수 클래스), 새 `InteriorPearlClams` (잡기 단에서 조개를 보고 F — 30초 동안 번갈아 열리는 조개 속 진주 +1 · 금빛 진주 +3 · 게 -1) · `InteriorFountainToss` (분수 물을 보고 F — 도는 빛 고리 1 · 2 · 3점에 진주 일곱 개를 보는 자리로 던짐)

- `OrbitalPort` 미니게임 자리 값 (시작 상자 · 안내판 · 경첩 축 `ClamHingeAxis` · 분수 물 반지름), `InteriorTemplateBuilder.BuildEvoOrbitalPort` 시작 상자 · 연결, 프리팹

- `OrbitalPortTests.PearlClams_Wired` · `FountainToss_Wired`, 새 `PortMinigameTests`, critter_builder `--seahorse` 해마 시안 시트 (아직 적용 안 함), 체크리스트 197 ~ 200 · 06c



## M-210. AI 중추 "수정 뇌 미로 정원" 내부 · 체험 둘 · 미니게임 둘 (빛 구슬 모으기) (2026-11-16, `main`)



**main에 넣은 것**

- 새 모델 `SM_Interior_EvoAICore.fbx` (Blender ai3_builder, `Interior_Evo2.blend`) · 템플릿 `IT_EvoAICore` · 프리팹 · 하늘 문 구멍, 새 값 `AICore`, `InteriorTemplateBuilder.BuildEvoAICore`, 키트 강조색 줄 (`InteriorKit`)

- 새 재질 생울타리 `M_InteriorEvo3Hedge` (`InteriorTextureBaker.BakeHedge` 잎 결 텍스처) · 재질 표 (생울타리 · 빛 신경 `NeuralPurple` · `NeuralGold` · 시냅스 점 `TwinkleWhite`), 주민 자리 21 (`ResidentSpotBaker`), 식물 자리 없음

- 체험 `InteriorDroneRide` (정원 드론 미로 위 한 바퀴) · `InteriorBrainShow` (책 넷 펼치면 수정 뇌 빛 쇼), 미니게임 `InteriorMazeRun` · `MazeRunGame` (막다른 길 빛 구슬 셋 → 정자) · `InteriorSynapseMemory` (시냅스 따라 켜기)

- `AICoreTests` · `AICoreMinigameTests`, 체크리스트 201 ~ 210 · 06c



## M-211. AI 중추 드론 둥지 탑 문 옮김 (계단에 막힘) · 생울타리 잎 색 텍스처 (2026-11-16, `main`)



**main에 넣은 것**

- 드론 둥지 탑 창고 문: 나선 계단이 문 높이로 앞을 가로지르던 200° → 계단 밖 북 76°, 탑 벽을 파낸 아치 문간 · 두 짝 문 · 휜 아치 테 · 쐐기돌 · 반달 디딤돌 (`SM_Interior_EvoAICore.fbx` · `Interior_Evo2.blend` · 프리팹)

- 생울타리 잎 색 텍스처 `T_InteriorHedge_A` (`InteriorTextureBaker.BakeHedge` 다시 짬) + `InteriorTriplanar` `_DETAIL_ALBEDO` 키워드 (`M_InteriorEvo3Hedge`만 켬, 다른 트라이플래너 재질은 새 속성만 저장됨), `InteriorSetup` 생울타리 값

- 체크리스트 211 · 212 · 06c



## M-212. AI 중추 생울타리 옆면 잎 덩이 굴곡 · 골 그늘 · 윗면 새순 (2026-11-16, `main`)



**main에 넣은 것**

- 생울타리 옆면 큰 잎 덩이 굴곡 (안으로만 7.5 cm) · 윗면 새순 450곳 (닫힌 잎) — `SM_Interior_EvoAICore.fbx` (꼭짓점 색 `HedgeAO`, 선형) · `Interior_Evo2.blend` · 프리팹

- `InteriorTriplanar` `_VERTEX_AO` 키워드 (꼭짓점 색을 색 · 차폐에 곱함, `M_InteriorEvo3Hedge`만 켬 — 다른 트라이플래너 재질은 새 속성만 저장됨), `InteriorSetup` 생울타리 값

- 체크리스트 213 ~ 215 · 06c



## M-213. 식물 아틀라스 · 공용 식물 재질 (URP 샘플 식물 15종) (2026-11-16, `main`)



**main에 넣은 것**

- 식물 아틀라스 `PlantAtlas` (바탕 4096 · 노멀 · 마스크 2048 — 샘플 잎 · 꽃 · 벚꽃 · 우리 색 칸 · 줄기 트림 띠, 톤 = 우리 잎 색 + 조금 만화풍) · 셰이더 `SpaceStation/Foliage` · 재질 `M_Foliage`

- `PlantMeshImporter` (식물 메시 UV를 아틀라스 칸으로 · 재질 하나로), 메시 `Art/Plants/Meshes` (URP 3D Sample Garden 원본 FBX 15), 원본 `ArtSource/Plants/URPSample` (Unity Companion License)

- 문서: 03 7-5a · 체크리스트 216

## M-214. AI 중추 정원 식물 — 꽃송이 단 등나무 덩굴 · 풀밭 식물 (2026-11-16, `main`)



**main에 넣은 것**

- 생울타리 윗면 새순 뺌 → 꽃송이 단 등나무 벽 덩굴 45 (앞 반구 보라 · 뒤 반구 금빛), 풀밭 맥문동 · 수호초 · 벚나무 덤불 10 — 자리 `AICore.Garden` (`GardenPlant`), 템플릿 `PlaceGarden`

- 꽃송이 덩굴 메시 `WisteriaVineWallBloom` · `BloomGold` (`ArtSource/Plants/make_wisteria_bloom.py`), 아틀라스 금빛 꽃송이 칸 `PlantAtlas.GoldRaceme`, `PlantMeshImporter` 판 2

- 시험 `Garden_OnFoliageWithinBudget` (삼각형 모델 + 식물 LOD0 ≤ 15만), 문서: 03 7-5a · 체크리스트 217

## M-215. AI 중추 덩굴 풍성하게 · 잘 보이게 (2026-11-16, `main`)



**main에 넣은 것**

- 꽃송이 단 등나무 덩굴 45 → 90 (면마다 1.6 ~ 2.3 m · 크기 0.62 ~ 0.82), 덩굴마다 꽃송이 열한 송이 · 크게, 아틀라스 보라 · 금빛 꽃송이 밝게 (`PlantAtlas.RacemeLift`)

- 미로 등 넷 더함 · 0.85, 삼각형 모델 + 식물 = 14.97만, 문서 03 7-5a

## M-216. 식물 자리 화분 식물 섞기 · 셰이더 시듦 (2026-11-16, `main`)



**main에 넣은 것**

- 화분 자리에 아틀라스 화분 식물 (맥문동 꽃대 · 대나무 새싹 · 작은 벚나무 덤불 — 새 `PlantKind` 셋), `InteriorPlantVariants`가 화분마다 테 · 둘레를 광선으로 재서 맞는 식물만 고름, 템플릿 식물 자리 다시 고른 결과 포함

- 시듦 = MPB `_Wilt` (누렇게 + Foliage `Droop` 처짐), 빛 비침 상한, 시험 `PlantVariantTests`, 문서 03 7-5b · 체크리스트 218

**main에서 할 것**

- `Main.unity`는 넣지 않았음 → main 장면에서 메뉴 SpaceStation/Interior/Setup (InteriorSetup)을 한 번 돌려 식물 설정 `Atlas`에 아틀라스 화분 식물을 연결 (안 하면 새 종류 자리는 우리 화분 식물로 그려짐)

## M-217. 내부 잎 조각 → 아틀라스 색 칸 + 식물 재질 (2026-11-16, `main`)



**main에 넣은 것**

- 템플릿 빌드가 진화 내부 잎 조각 (`_Leaves`)의 우리 색 잎 · 꽃잎을 아틀라스 색 칸 + `M_FoliageStill` 한 칸으로 (`InteriorFoliage`, `Generated/SM_Interior_*_Leaves`), 바뀐 진화 프리팹 11 · 시험 `InteriorFoliageTests`, 문서 03 7-5c · 체크리스트 219

## M-218. 궤도 항만 석호 수련 (2026-11-16, `main`)



**main에 넣은 것**

- 샘플 작은 수련 · 잎만 14포기를 등이 닿는 석호 물가 6곳에 (`OrbitalPort.Lilies` → 템플릿 빌드 `PlaceGarden`, 헤엄 막힘을 잰 뒤), 바뀐 궤도 항만 프리팹 · 시험 `Lilies_OnOpenWaterClearOfRides`, 문서 03 7-5d · 체크리스트 220

## M-219. 우리 식물 모델 → 아틀라스 색 칸 (2026-11-16, `main`)



**main에 넣은 것**

- plant_builder `SM_Plant*` 여덟 (화분 식물 · 나무 · 소나무 · 꽃나무와 시든 것)을 가져올 때 재질 "M_{이름}" → 아틀라스 색 칸 UV · `M_Foliage` 하나 (`PlantMeshImporter` 버전 4 — 열면 모델을 다시 가져옴), 색 칸 12 (`Art/Plants/Swatches`) · 다시 구운 아틀라스, 시험 `OurPlantModels_OnAtlasSwatches`, 문서 03 7-5e · 체크리스트 221

## M-220. 트림 — 내보내기 단계 트림 UV · 실제 크기 모서리 셰이더 (2026-11-16, `main`)



**main에 넣은 것**

- `BlenderWork/Tools/trim_uv_export.py` (지어 둔 내부 모델에 트림 UV를 붙여 다시 내보냄 · 모양 비교), 셰이더 `SpaceStation/InteriorTrim` · 재질 여덟, `InteriorTrimImporter` (16비트 묶기 · 빈 UV0 · 내부 FBX 접선 뺌 — 열면 모델을 다시 가져옴), 아콜로지 · AI 중추 FBX, 시험 `InteriorTrimTests`, 문서 06a 7-11t · 체크리스트 222

## M-221. 트림 — 진화 내부 47 · 키트 셋 트림 UV로 다시 내보내기 (2026-11-16, `main`)



**main에 넣은 것**

- 진화 내부 47 · 진화 키트 셋 FBX (트림 UV), `trim_uv_export.py` (방 여럿 · 품질 검사 · 선 고르기 · 조각 자리 · 법선 비교 · `--from-fbx` · 나눈 면 법선 그대로), 셰이더 `InteriorTrim` (면 폭 0이면 트림 아님), 시험 `InteriorTrimTests` (진화 프리팹 전부), 문서 06a 7-11t · 체크리스트 223

## M-222. 그리기 횟수 — 상태 화면 막대 묶기 (2026-11-16, `main`)



**main에 넣은 것**

- `InteriorStatusScreens` 막대를 재질마다 메시 하나로 (막대마다 렌더러이던 것), 문서 01 머리말 (프레임 출처별 측정 · 색표 합치기를 하지 않은 근거)

## M-223. 거리별 단순화 — 식물 LOD 프리팹 · 동물 Mesh LOD (2026-11-16, `main`)



**main에 넣은 것**

- plant_builder `--lod 1 · 2` · 식물 LOD FBX 열여섯, LODGroup 프리팹 `Prefabs/Interior/Plants/PF_Plant*` 여덟 (`PlantLods`, 메뉴 SpaceStation/Interior/Build Plant LOD Prefabs), 동물 `SM_InteriorCritters` Mesh LOD, `InteriorExteriorView` 창밖 · 망원경 복사본은 LOD0만 · `forceMeshLod 0`, `InteriorSetup` 식물 여덟 칸 = 프리팹, 시험 `PlantLodTests`, 문서 03 7-5f · 체크리스트 224

**main에서 따로 할 것**

- `Main.unity`는 넘기지 않음 → main 씬의 `InteriorMode._plantSettings` 여덟 칸 (Pot · PotWilted · Tree · TreeWilted · Pine · PineWilted · Blossom · BlossomWilted)을 `PF_Plant*` 프리팹으로 (SpaceStation/Interior/Setup을 돌리면 자동). 그대로 두면 지금처럼 LOD 없는 FBX를 씀 (동작은 같음)

## M-224. 충돌 메시 — 빌드에서 미리 굽기 (2026-11-16, `main`)



**main에 넣은 것**

- Player Settings `Prebake Collision Meshes` 켬 (처음 들어가는 방마다 겉껍질 충돌 메시를 굽느라 멈칫 — 궤도 도시 117 ms), 시험 `InteriorColliderTests`, 문서 01 머리말 (간이 충돌 메시 시험 — 쓰지 않음) · 체크리스트 225

## M-225. 진화 4단계 심우주 통신기지 내부 · 4단계 성운 키트 · 체험 둘 · 미니게임 둘 (2026-11-17, `main`)



**main에 넣은 것**

- Blender `Interior_Evo2.blend` (ds4_builder · evo4_kit_builder 텍스트 · 물체), `SM_Interior_EvoDeepSpaceComm.fbx` · `SM_InteriorKit_Evo4.fbx` (트림 UV), `trim_uv_export.py` TRIM에 4단계 재질 넷
- 셰이더 `InteriorTrim` 종류 7 "성운" (벽 판 테 + 옅은 별가루 — 트림 재질 여덟에 `_StarDust` 값이 새로 붙음), `MilkyRiver` UV 강 (`_UseUV`) · 별빛 번짐
- 재질 `M_InteriorEvo4*` 열셋 · `M_Accent/Paint_Evo_DeepSpaceComm`, 식물 아틀라스 색 칸 넷 (`T_PlantAtlas_A` · `_M` 다시 구움), `InteriorKit.asset` 4단계 묶음
- `DeepSpaceComm` · `BuildEvoDeepSpaceComm` · `PF_Interior_EvoDeepSpaceComm` · `IT_EvoDeepSpaceComm`, 체험 `InteriorDishSignal` · `InteriorWishArch`, 미니게임 `InteriorSignalTune` · `SignalTuneGame` · `InteriorStarCatch` · `StarCatchGame`, 공용 `InteriorHintLine`, `InteriorSetup` · `ResidentSpotBaker` · `InteriorPlantSpots` · `PlantAtlas`
- 시험 `DeepSpaceCommTests` · `DeepSpaceCommMinigameTests` · `InteriorTrimTests` (4단계 재질), 문서 06c 심우주 통신기지 · 체크리스트 226 ~ 233 · MODELING 목차

**main에서 따로 할 것**

- `Main.unity`는 넘기지 않음 — 통신기지 내부는 템플릿 · 키트 에셋만으로 동작 (씬 연결 없음). 위 해치 셋 (외형 위 연결점)은 비워 둠 — 하늘이 트인 방의 천장 해치는 단계별 연결통로 정리 때

## M-226. 심우주 통신기지 부엉이 둘 · 고슴도치 둘 — 모델 시트 2 · 내부 배치 (2026-11-17, `main`)



**main에 넣은 것**

- `critter_builder.py` `--owl` (Critter_Owl · Critter_Hedgehog — 소쩍새 · 고슴도치 사진대로 다시 만든 시트 2) → `SM_InteriorCritters.fbx` (다른 동물 모델은 그대로), `critters.blend`, 시트 미리보기 `critter_owl_*` · `critter_hedgehog_*`
- `DeepSpaceComm.Owls` · `OwlScale` · `Hedgehogs`, `BuildEvoDeepSpaceComm` 동물 묶음 둘 (부엉이 = 가운데 돔 발코니 턱 · Bask, 고슴도치 = 오른쪽 풀밭), `PF_Interior_EvoDeepSpaceComm`
- `Interior_Evo2.blend` ds4_builder 텍스트 (CRITTERS에 고슴도치 둘 — 지금 풀꽃에서 떨어진 자리라 빌드 결과 · 내부 FBX는 그대로)
- 시험 `DeepSpaceCommTests` (동물 발 넷에 부엉이 · 고슴도치, `Owls_ClearOfRailAndDome`), 문서 06c 통신기지 · 체크리스트 234 · 235

**main에서 따로 할 것**

- 없음 (`Main.unity` · 글꼴은 넘기지 않음 — 통신기지 내부는 템플릿 에셋만으로 동작)

## M-227. 심우주 통신기지 고슴도치 하나 왼쪽 풀밭으로 (2026-11-17, `main`)



**main에 넣은 것**

- `DeepSpaceComm.Hedgehogs[1]` = 별자리 광장 왼쪽 앞 풀밭 (3.15, −2.65, 광장 앞을 봄 — 사용자 "고슴도치 하나는 왼쪽 풀밭으로"), `PF_Interior_EvoDeepSpaceComm`
- `Interior_Evo2.blend` ds4_builder 텍스트 (CRITTERS 왼쪽 고슴도치 막음 0.3 — 빌드 결과 · 내부 FBX는 그대로), 06c

**main에서 따로 할 것**

- 없음

## M-228. 궤도 항만 해마 — 귀여운 해마 시안을 배 · 회전목마 · 궁전 상에 (2026-11-17, `main`)



**main에 넣은 것**

- `critter_builder.py` 해마 넷 (`Critter_SeahorseMint` · `Pink` · `Gold` · `Pearl`) → `SM_InteriorCritters.fbx`, `critters.blend`
- `Interior_Evo2.blend` op3_builder 텍스트 (옛 해마를 짓지 않고 자리만 — SH_BOAT · SH_CAR · SH_PAL) · 물체, `SM_Interior_EvoOrbitalPort.fbx` (다시 내보냄 + 트림 UV), 생성 메시 `SM_Interior_EvoOrbitalPort_Leaves` · `_SkyDoors`
- `OrbitalPort.BoatSeahorses` · `BoatSeahorse` · `BoatStartForward` · `CarouselSeahorses` · `PalaceSeahorses`, `InteriorTemplateBuilder.CritterModel`, `PF_Interior_EvoOrbitalPort`
- 시험 `OrbitalPortTests.Seahorses_Placed`, 문서 06c 궤도 항만 · 체크리스트 236 · 237

**main에서 따로 할 것**

- 없음 (`Main.unity`는 넘기지 않음)

## M-229. 진화 단계별 바깥 연결 통로 — 세라믹 캡슐 · 에어록 현관 포드 · 다리 데크 · 에어록 고리 (2026-11-17, `main`)



**main에 넣은 것**

- `BlenderWork/Connectors/connector_builder.py` (시안 `--sheet` · `--sheet2`, `--export`) · `stack_png.py` · 시안 시트 둘
- `SM_ConnectorsEvo.fbx` · 색표 `Textures/ConnectorsEvo/T_ConnectorsEvo_*` · 재질 `M_ConnectorsEvo`
- `Core/ConnectorStyle` (높은 단계 · 3단계부터 다리 데크 · 데크가 2단계 이하에 닿는 끝 = 에어록 고리 · 위아래는 기둥만) + 시험 `ConnectorStyleTests`
- `StationConnectors` 단계 한 벌 (`_stages` · `_lockMesh` · `_evoMaterial`, 간격마다 고리), `ConnectorSetup.SetupEvo` + 메뉴 `SpaceStation/Art/Setup Evo Connectors`
- 문서 04 7-11 · 체크리스트 238

**main에서 따로 할 것**

- `Main.unity`는 넘기지 않음 → main 장면을 열고 메뉴 **SpaceStation/Art/Setup Evo Connectors** 한 번 (StationConnectors에 단계 메시 · 재질 배선) 뒤 장면 저장. 안 하면 진화 통로가 기본 팔각 모양으로 그대로 (오류 없음).

## M-230. 진화 단계별 내부 통로 — 세라믹 튜브 · 얇은 우주복 현관 · 트인 문간 · 문턱판 · 다리 · 에어록 문 (2026-11-17, `main`)



**main에 넣은 것**

- `connector_builder.py --export-kit` → `SM_InteriorKit_Tubes.fbx` (단계마다 Tube · TubeCollar · TubeRing · TubeShort, Vestibule_Evo2, AirlockFrame · AirlockLeaf)
- `InteriorKitStage` 통로 칸 · `InteriorKit` 에어록 칸 · `StageNumber` · `TubeStage`, `InteriorSetup` (CreateKit이 통로 키트도 넣음) + 메뉴 `SpaceStation/Interior/Rebuild Kit Asset`, `InteriorKit.asset`
- `ConnectorStyle.DoorAt` · `ForInterior` · `IsVestibule` (+ 시험), `InteriorBuilder.BuildStageTube` · 문 종류 (트임 · 에어록 · 보통)
- 문서 04 7-11 · 체크리스트 239

**main에서 따로 할 것**

- 없음 (`InteriorKit.asset`을 같이 넘김 — main에서 키트를 다시 만들면 메뉴 Rebuild Kit Asset)

## M-231. 진화 단계별 통로 ③ 빛 기둥 승강판 — 트인 방 위로 떠오르는 길 (2026-11-17, `main`)



**main에 넣은 것**

- `connector_builder.py --export-kit`에 `KIT_SkyLiftPad_Evo2~4` · `KIT_SkyLiftRing_Evo2~4` → `SM_InteriorKit_Tubes.fbx`, 재질 `M_InteriorSkyLiftShaft` (LightShaft), `InteriorKitStage` 승강판 칸 · `InteriorKit.SkyLiftShaft` (+ `InteriorSetup.CreateKit` · 재질), `InteriorKit.asset`
- `InteriorSocket.SkyLift` (템플릿 위 문 자리 = 판 자리 · 고리 깊이), 에디터 `InteriorSkyLiftSpots` + `InteriorWalkGraph` (메뉴 `SpaceStation/Interior/Set Sky Lift Spots`, Build Templates · Build Evolved Templates 끝에도) → 진화 템플릿 18종 문 자리 (승강판 30 · 천장 해치 4)
- `InteriorSkyLift` (빛 기둥) · `InteriorBuilder.BuildSkyLift` · `InteriorHatch.Partner` · `SkyLift`, `InteriorMode` 오르기 · 내려오기 (`RideSkyLiftUp` · `RideSkyLiftDown`), `InteriorLift` 샤프트 값 읽기
- 시험 `InteriorSkyLiftTests` 3 · `DeepSpaceCommTests` 연결점 수, 문서 04 7-11 · 체크리스트 240

**main에서 따로 할 것**

- 없음 (템플릿 · 키트 에셋을 같이 넘김). 못 정한 위 연결점 14곳 (심우주 통신기지 · 정제 복합단지 · 시민 회관 돔 · 토러스 시계탑 · 보안 본부 탑)은 tycoon TASKS에서 사용자 결정 대기

## M-232. 진화 단계별 통로 ③ 2차 — 시민 회관 의료동 · 두 탑 꼭대기 방 천장 해치 (2026-11-17, `main`)



**main에 넣은 것**

- `InteriorSocket.HatchScale` (좁은 탑 방 천장 해치 0.65배), `InteriorBuilder.BuildHatch` 배율 · `InteriorHatch.Landing` (해치 도착점 = 실제 바닥, 천장 해치는 방을 지을 때 광선)
- `InteriorSkyLiftSpots`: 천장 해치 높이 2.0 ~ 4.0 · 틀 네 모서리 · 천장 장식 검사 · 엄한 → 느슨한 거리 규칙, 하늘 해치 판정 (위 천장 광선), 놓인 판 자리를 먼저 봄, `Targets` (모델 착지 자리 표, 아직 빔)
- `InteriorTemplateBuilder`: 보안 본부 감시탑 전망실 · 대형 토러스 시계탑 방 천장 해치 (0.65배), 템플릿 18종 문 자리 (시민 회관 의료동 해치 셋 · 탑 해치 둘)
- sh_builder · gt_builder 천장 빛 고리를 해치 자리에서 끊음 → `SM_Interior_EvoSecurityHQ.fbx` · `SM_Interior_EvoGrandTorus.fbx` (트림 UV 다시), `Interior_Evo.blend` · `Interior_Evo2.blend` 텍스트
- 시험 `InteriorSkyLiftTests.TowerHatches_FitUnderCeiling`, 문서 04 7-11 · 체크리스트 241

**main에서 따로 할 것**

- 없음. 통신기지 셋 · 정련 콤비나트 여섯 착지 자리는 tycoon TASKS에서 시안 대기

## M-233. 진화 단계별 통로 ③ 3차 — 정련 콤비나트 · 심우주 통신기지 승강판 착지 원판 · 주민 자리 줄임 · 해치 틀 겹침 고침 (2026-11-18, `main`)



**main에 넣은 것**

- rf_builder (`LIFT_PADS` 여섯 — 갑판 착지 원판, 앞쪽 양옆 줄등 없앰, 왼쪽 주괴 더미 · 북쪽 벤치 둘 옮김) → `SM_Interior_EvoRefineryCombine.fbx`, ds4_builder (`LIFT_PADS` 셋 — 달 돌 원판 · 은빛 테 · 별 넷, 아기 사슴 · 토끼 · 등불 · 수정 옮김, 풀꽃 흩뿌림 그대로) → `SM_Interior_EvoDeepSpaceComm.fbx` · 잎 메시, 두 FBX 트림 UV 다시, `Interior_Evo.blend` · `Interior_Evo2.blend` 텍스트
- 주민 자리: `ResidentSpotBaker` 정련 32 → 26 · 통신기지 15 → 12 (판에 밀려난 자리 뺌), `DeepSpaceComm` 아기 사슴 (왼쪽 앞 별 샘 옆) · 오른쪽 토끼 자리, 통신기지 프리팹 (동물)
- `InteriorSkyLiftSpots`: `Targets` 아홉 자리 · `TryDesigned` (모델 원판 가운데 그대로), 해치 거리 = 틀 네모 가장자리에서 판 테까지 (`FrameGap` — 가운데 거리만 보던 때 판 열 곳이 틀에 걸쳤음)
- `InteriorTemplateBuilder`: 정련 기념탑 앞 해치 0.3 m 오른쪽, 식량 공장 해치 둘을 뒤쪽 띠로 (z −1.7 → +1.7), 템플릿 여섯 (통신기지 · 정련 · 식량 공장 · 융합 플랜트 · 궤도 방어망 · 방사선 장벽) 문 자리
- 시험 `DesignedPads_SitOnModelDiscs` · 해치 틀 겹침, `KnownGaps` 비움, 통신기지 주민 자리 ≥ 12, 문서 04 7-11 · 체크리스트 242 · 243

**main에서 따로 할 것**

- 없음. 다른 방 주민 자리 줄이기 (방마다 자리 골라 빼기)는 tycoon TASKS 다음 일

## M-234. 방 20곳 주민 자리 줄임 — 길목 · 붐비는 방 (2026-11-18, `main`)



**main에 넣은 것**

- `ResidentSpotBaker.TrimmedSpots`: 고정 자리 표는 두고 굽기 때 뺄 자리 (템플릿 좌표, 3 cm 안 — 안 맞으면 경고). 기준 = 양옆 1.9 m 안 길목에 선 자리 + 걷는 넓이 100 m²당 쉬는 자리 9 넘는 방은 약 25% (서는 · 붙은 자리 먼저, 벤치 한 칸 건너), 일하는 자리 · 놀이기구 좌석 그대로
- 템플릿 20 (시민 회관 · 바이오돔 · 식량 공장 · 궤도 미러 · 그리드 허브 · 아콜로지 · 문화 센터 · 치안 본부 · 정련 콤비나트 · 방사선 차폐벽 · 융합 플랜트 · 화물 환적장 · 수리 사령부 · 보안청 · 실드 돔 · 복지 센터 · 저장 단지 · 여객 도킹 포트 · 행정 관제소 · 연구원) 561 → 441
- 시험 `ResidentSpotTrimTests`, `ResearchMazeTests` 자리 수 하한 4

**main에서 따로 할 것**

- 없음
## M-235. 승강판 자리 전체 검토 — 둘레 여유 규칙 · 13곳 옮김 (2026-11-18, `main`)

**main에 넣은 것**

- `InteriorSkyLiftSpots`: 승강판 둘레 규칙 `LiftRules` 세 단계 (판 테 `EdgeGap` 0.25 → 0.2 m · 지나갈 폭 `PassWidth` 2.8 → 2.4 m · 문 2.4 → 1.9 m → 겹치지만 않게 = 기록 "[좁은 자리]"), 느슨한 단계는 엄한 규칙에 모자란 만큼 덜 고름 (`Shortfall`), 드론 정비창 격납고 아치 문간 앞은 `Avoid` 표
- 템플릿 7 (식량 공장 · 궤도 항만 · 방사선 차폐벽 · 요새 포대 · 궤도 방어망 · 궤도 미러 · 드론 정비창): 판 13곳 옮김. 남은 좁은 자리 넷 (드론 정비창 2 · 식량 공장 3 · 4 · 방사선 차폐벽 4)은 칸 전체가 좁은 길 — 모델 착지 자리는 사용자 결정
- 시험 `SkyLifts_SitOnGround_ColumnClear_Reachable`에 판 테 겹침, 문서 체크리스트 244 · 04 7-11

**main에서 따로 할 것**

- 없음
## M-236. 남은 좁은 자리 넷 착지 원판 — 드론 정비창 옥상 · 식량 공장 귀퉁이 · 방사선 차폐벽 마당 (2026-11-18, `main`)

**main에 넣은 것**

- dd_builder (`LIFT_PADS` · `FRONT_CUT` — 옥상 관람석 앞줄 양 끝 2.95 m 비우고 착지 원판 둘, 공용 함수는 .blend 글 `rw_builder`에서), ff_builder (`LIFT_PADS` · `FAC_R` — 공장 남쪽 모서리 반지름 1.6 · `rr` 모서리마다 반지름 · 칸 수, 남쪽 등불 · 카페 끝 벤치 옮김, 2층 바닥 띠 안쪽 5 mm), rw_builder (`LIFT_PADS` — 마당 서쪽 큰 둥근 디딤돌 원판) → FBX 셋 (트림 UV), `Interior_Evo.blend` 텍스트
- InteriorTemplateBuilder: 방사선 차폐벽 (0,0,1) 아래 해치 → 찻집 서쪽 (0.8, −0.1)
- InteriorSkyLiftSpots: `Targets` 다섯 자리 (드론 정비창 둘 · 식량 공장 둘 · 방사선 차폐벽 하나), `Avoid` 표 뺌
- ResidentSpotBaker: 드론 정비창 관람석 앞줄 셋 뺌 · 옥상 서는 자리 하나 · 식량 공장 카페 끝 벤치 자리 넷 옮김
- 템플릿 · 프리팹 · 생성 메시 셋, 시험 `DesignedPads_SitOnModelDiscs` 14, 문서 체크리스트 244 · 245 · 04 7-11

**main에서 따로 할 것**

- 없음

## M-237. 융합 발전소 가운데 칸 아래 해치 — 융합로 밑에서 옆 빈 바닥으로 · 바닥 해치 시험 (2026-11-18, `main`)

**main에 넣은 것**

- InteriorTemplateBuilder: 융합 발전소 가운데 칸 (1,0,0) 아래 해치 칸 중심 → 동쪽 냉각수 구체와 융합로 사이 (3.2, −0.3) — 칸 중심은 융합로 받침 밑이라 시선이 뚜껑에 닿지 않아 위에서 내려갈 수 없었음 (승강판 플레이 확인에서 찾음)
- ResidentSpotBaker: 그 자리에 서 있던 연구원 자리 뺌 (주민 10 → 9)
- 템플릿 IT_EvoFusion (해치 오프셋 · 주민 자리 — 통째로 다시 짓지 않음), 시험 `InteriorTemplateBoundsTests.FloorHatchesAreOpen` (사용자 결정 대기 `PendingHatches` = 궤도 도시 (0,0,1) · 시민 회관 (3,0,0)), 문서 체크리스트 246 · 06a

**main에서 따로 할 것**

- 없음

## M-238. 걸린 해치 둘 옮김 · 통로 키트 트림 UV · 낮은 바닥 방 문턱 시험 (2026-11-18, `main`)

**main에 넣은 것**

- OrbitalCity.Hatches: 궤도 도시 (0,0,1) 아래 해치 (0, −2) → (−1.6, 2.9) (사슴이 뚜껑 위), InteriorTemplateBuilder: 시민 회관 라운지 (3,0,0) 아래 해치 칸 중심 → (−2.25, 0) (C자 소파 고리 안 · 구슬 밑), 템플릿 에셋 둘 같은 값
- SM_InteriorKit_Tubes.fbx 트림 UV (`trim_uv_export.py --from-fbx --write`)
- 시험 `InteriorTemplateBoundsTests`: `PendingHatches` 비움, `DoorSillsMatchTubeFloor` 더함 (열린 문 안 바닥이 통로 바닥 −1.3과 0.3 m 안) — 통신기지 · 궤도 항만 · AI 중추 · 수리 사령부는 `PendingDoorSills` (바닥 −2.08이라 문 앞 0.78 m 턱, 사용자 결정 대기)
- 문서 체크리스트 247 · 06a

**main에서 따로 할 것**

- 없음

## M-239. 심우주 통신기지 문턱 — 언덕 바닥을 문 높이 (−1.3)로 올림 (2026-11-18, `main`)

**main에 넣은 것**

- ds4_builder F −2.08 → −1.3 (`Interior_Evo2.blend`) · SM_Interior_EvoDeepSpaceComm.fbx (트림 UV) · IT / PF_Interior_EvoDeepSpaceComm · 생성 메시 둘 — 문 여덟 모두 0.78 m 턱이던 것, 배치 그대로
- DeepSpaceComm.Floor · 고정 y 값 +0.78, ResidentSpotBaker 통신기지 자리 +0.78, InteriorDishSignal.RingRise 1.25 (신호 고리가 하늘 면에 닿았음)
- InteriorTemplateBuilder.BuildEvolvedRoom(이름) — 진화 방 하나만 다시 짓기
- 시험 DoorSillsMatchTubeFloor 문 안 0.25 m 한 점 · 통신기지를 PendingDoorSills에서 뺌, DeepSpaceCommTests 신호 고리 높이
- 문서 체크리스트 247 · 06a

**main에서 따로 할 것**

- 없음

## M-240. AI 중추 문 앞 층계참 · 세 단 · 통신기지 다시 내보내기 마무리 바로잡음 (2026-11-18, `main`)

**main에 넣은 것**

- ai3_builder (`Interior_Evo2.blend`): (3,0,0) +z 문 앞 문턱 높이 층계참 + 판석 길 쪽 세 단 · 층계참 둘레 난간, 판석 길 끝 = 첫 단 → SM_Interior_EvoAICore.fbx (트림 UV) · PF_Interior_EvoAICore · 생성 메시
- SM_Interior_EvoDeepSpaceComm.fbx 다시 내보냄 (원래 마무리 — 몸체 밖 조각 clean · 꼭짓점 색 LINEAR, 잎 넓이 0 삼각형 뺌) · PF · 생성 메시
- BlenderWork/Tools/evo2_run.py, AICore.Doors 설명, AICoreTests 걷기 문 자리 = 문턱 높이, InteriorTemplateBoundsTests.PendingDoorSills에서 AI 중추 뺌
- 문서 체크리스트 248 · 249

**main에서 따로 할 것**

- 없음

## M-241. 궤도 항만 문턱 — 항구 바닥을 문 높이 (−1.3)로 올림 · 문 앞 물막이 비움 (2026-11-18, `main`)

**main에 넣은 것**

- op3_builder F −2.08 → −1.3 · door_clear (`Interior_Evo2.blend`) → SM_Interior_EvoOrbitalPort.fbx (트림 UV) · 생성 메시 셋 (잎 · 하늘 문 · KWS 물) · IT / PF_Interior_EvoOrbitalPort · M_InteriorEvo3BeachSand (젖은 모래 수위)
- OrbitalPort.Floor · 고정 y 값 +0.78, ResidentSpotBaker 궤도 항만 자리 +0.78, PendingDoorSills에서 궤도 항만 뺌
- 문서 체크리스트 249

**main에서 따로 할 것**

- 없음

## M-242. 상점 가운데 화단 옆 산책길 열기 — 벤치는 동 · 서쪽 호만 · 입간판을 가게 반대쪽 끝으로 (2026-11-18, `main`)

**main에 넣은 것**

- cm_builder (`Interior_NewBasic.blend`): 둥근 벤치 동 · 서쪽 호 넷 · 입간판 x 2.1 · 5.9 → SM_Interior_Commerce.fbx, IT_Commerce 주민 자리 다시 구움
- 문서 체크리스트 250

**main에서 따로 할 것**

- 없음

## M-243. 수리 사령부 위 옆문 앞 층계참 · 세 단 — 낮은 바닥 방 문턱 끝 (2026-11-18, `main`)

**main에 넣은 것**

- rc3_builder (`Interior_Evo2.blend`): 위 옆문 앞 마루 띠 가운데 층계참 0.25 m + 세 단 (디딤 0.24 · 폭 2.2 m) → SM_Interior_EvoRepairCommand.fbx (트림 UV) · PF · 생성 메시 둘
- RepairCommand.Doors 설명, RepairCommandTests 걷기 문 자리 = 문턱 높이, InteriorTemplateBoundsTests.PendingDoorSills 비움
- 문서 체크리스트 249

**main에서 따로 할 것**

- 없음

## M-244. 모든 면 연결 ⓪-1 — 실내 문이 있는 면은 바깥 통로도 꼭 생기게 (2026-11-18, `main`)

**main에 넣은 것**

- ConnectorDepthBaker: 템플릿 열린 문 자리 면은 여러 높이 광선 · 기본 깊이로 꼭 통로, 나머지는 예전대로
- 모듈 데이터 10종 면 깊이 (열린 면 32)

**main에서 따로 할 것**

- 없음

## M-245. 모든 면 연결 ⓪-2 · ① 1차 — 비어 있는 둘레 면에 저절로 문 (2026-11-18, `main`)

**main에 넣은 것**

- Editor/InteriorAutoDoors (Build 안, 하늘 구멍보다 먼저 · 하늘이 막으면 되돌림), InteriorTemplateBuilder 연결
- 진화 방 다시 지음 (새 문 17면) · 템플릿 · 프리팹 · 생성 메시 · 모듈 면 깊이, 외형 연결점 시험 셋

**main에서 따로 할 것**

- 없음

## M-336. 주민 추방 공통 고리 (2026-11-24, `main` — narrative 26f2af26 '공통 대기'에서 옮김, REVIEW_1115 5번)

**main에 넣은 것**

- `Simulation/ExileSystem.cs` (새, 세이브 키 `exile`): 미리보기 · 추방 · 떠난 주민 기록 (최대 300) · 귀환 고르기, 이벤트 `Exiled` · `Returned`, 미리보기 문구 고리 `PreviewSuffix`
- 규칙 `StationRule.Exile = 1024` (규칙을 정하는 쪽이 없으면 늘 열림) · `PolicyData` enum 끝에 7개 (Count 20) · `PolicyConfig` 추방 값 4개 · 정책 4종 (추방령 · 사면 · 이주 지원 · 귀환 허가) · `PolicyConfig.asset` 정책 12종
- `ResidentRoster`: `ProblemOf` (집 없음 · 불평꾼 · 힘든 집) · `TraitWeightScale` · `ArrivalTemplate` · `MarkLeaving` · `PopulationSimulation.LossIntervalMultiplier` · `ImmigrationSystem` 규모 × 정책
- 명단 [내보내기] → 확인 (ESC 취소) · 이름 옆 '문제' 표시, 명단 칸 너비 (특성 176 · 집 180 · 보정 48)
- 메뉴 SpaceStation/Grade Rules/Setup Exile Policies · 시험 `ExileTests` 12

### `tycoon` 합칠 때
- [ ] **해금 선택 규칙 (`IStationRules`)이 `Exile`을 모르면 닫힘** → 엔드리스는 늘 열리게 `Allows(StationRule.Exile)` = true (REVIEW: 개별 추방은 늘 가능)
- [ ] 정책 창에 정책이 12종으로 늘어남 (`PolicyConfig` 공용) — 엔드리스 정책 칸 · 등급별 목록에 넣을지 정함
- [ ] `PolicyConfig.asset`에 `_expansionSlots: 1`이 새로 적힘 (기본값이라 동작 같음)
- [ ] 추방 대가에 판 값을 더할 때 `ExileSystem.Exiled` · `PreviewSuffix`에 붙임 (서사판 = 긴장도 · 코어 축)
- [ ] EditMode 시험 · 봇 기준선 확인 (봇은 추방하지 않음 — 결과 같아야 함)

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (26f2af26) — 2026-11-24 d02dc189로 합침 (글자 충돌 = BALANCE.md 하나, 서사판 8번은 서사판 값만)

## M-337. 탐사 틀 공통 고리 (2026-11-24, `main` — narrative da1793a3 '공통 대기' 기준 파일째, CONNECT_1121 M8)

**main에 넣은 것**

- main에 탐사 파일이 없었음 → 스크립트 다섯 + 시험 하나를 .meta째 (GUID 유지): `Data/ExplorationConfig` · `Simulation/ExplorationSystem` · `UI/ExplorationPanel` · `UI/ExplorationView` · `UI/OreVeinMesh` · `Tests/EditMode/ExplorationFrameTests`
- 신호를 정하는 쪽 `IExploreSignals` (묶음 번호 · 종류 · 거리 · 방향 · 이름) · 닿음 판정 `ReachRule` · 매장량 칸 `ExploreSite.Reserve` · 난파선 로그 `NextWreckLog()` — 장 틀 (Chapters · RecordArchive · CorePersonality) 참조 없음
- 서사판 난파선 모델 · 재질 · `ExplorationConfig.asset` · `ExplorationTests`는 옮기지 않음 (서사판 것)

### `tycoon` 합칠 때
- [ ] **붙이는 곳이 없음** — 광맥에 쓰려면 `AddSystem(new ExplorationSystem(...))` + 신호를 정하는 쪽 (엔드리스 = 광맥) + `ExplorationConfig` 에셋을 따로
- [ ] `ExplorationPanel` · `ExplorationView`는 게임 씬에 놓아야 보임 (서사판은 Main.unity에 있음)
- [ ] 센서 = `ExplorationConfig.Sensor` 모듈 하나 (CONNECT R11 '감지 태그 모듈 전체'는 엔드리스가 고리를 넓힐 것), 닿음 = `ReachRule` (채굴 태그 모듈이 맞닿음)

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (da1793a3) — 2026-11-24 d02dc189로 합침 (글자 충돌 = BALANCE.md 하나, 서사판 8번은 서사판 값만)

## M-338. 외부 위협 1차 X1a — 단계형 습격 (2026-11-24, `main` — narrative 0952ee05에서 옮김, REVIEW_1115 6번 · CONNECT X1 · X4)

**main에 넣은 것**

- `Data/RaidFleetConfig.cs` · `Simulation/RaidFleetSystem.cs` (새, 세이브 포함): 정찰 → 함대 → 기함, 함선 체력, 포탑 격추 반격, 기함 꺾음 = 그 세력 습격 1200초 멈춤, 420초 안에 못 꺾으면 마지막 큰 포격, 규모 = 바깥 모듈 수 (`SizeScale`)
- 규칙 `StationRule.FleetRaid = 2048` · `ContactConfig._fleet` · `ContactSystem.RaidOverride` · `BeginBoardingRaid` · `MeteorShowerSystem.EndRaid` · `BeginRaid(…, toward)`
- 시험 `RaidFleetTests` 7 · 꺼져 있을 때 난수 순서 그대로

### `tycoon` 합칠 때
- [ ] `ContactConfig.asset`에 `_fleet`을 넣어야 시스템이 붙음 (아직 아무 판도 안 넣음)
- [ ] 해금 선택 규칙이 `FleetRaid`를 모르면 닫힘 = 지금 습격 그대로 — 엔드리스가 지구급에서 열지 정함
- [ ] `BeginRaid`에 인자 하나가 끝에 더해짐 (기본값이면 예전과 같은 난수)

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (0952ee05) — 2026-11-24 d02dc189로 합침 (글자 충돌 = BALANCE.md 하나, 서사판 8번은 서사판 값만)

## M-339. 외부 위협 1차 X1b — 비장의 카드 (2026-11-24, `main` — narrative 1eb15a99에서 옮김)

**main에 넣은 것**

- `RaidFleetSystem.TrumpCard` (방주 방패 · 궤도 포격) · `TrumpChoicePending` · `ChooseTrump` · `UseArkShield` · `UseOrbitalStrike(발사대)` · `CanUseTrump` · `CanLaunchFrom`
- `ContactSystem.BeginBoardingAt` · `BoardingTag` · `BoardingFinished` (특별한 침입 = 못 막아도 파손 · 금속 손실 없음, 세이브에 태그 · 코어 -2 복원) · `MeteorShowerSystem.RaidBlocker` · `RaidFocus` · `RaidFocusShare`
- 시험 5개 더 (`RaidFleetTests` 12)

### `tycoon` 합칠 때
- [ ] 고르기 창 · [비장의 카드] 버튼 · 발사대 고르기는 아직 없음 (X1c 화면 작업) — 함대 습격을 열면 `TrumpChoicePending`이 참으로 남음 (고르지 않아도 습격은 그대로)

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (1eb15a99) — 2026-11-24 d02dc189로 합침 (글자 충돌 = BALANCE.md 하나, 서사판 8번은 서사판 값만)

## M-340. 외부 위협 1차 X1c 습격 함대 모델 시안 (2026-11-24, `main` — narrative e9d78198에서 옮김)

**main에 넣은 것**

- `BlenderWork/RaidFleet/raidfleet_builder.py` · 시트 셋 (`preview/sheet_*.png`): 정찰선 · 호위함 · 기함 × 무법 선단 · 상인 연합 · 학술 함대 (세력마다 같은 틀 + 색 · 장식), 기함 14칸
- 사용자 승인 전 시안 — FBX · Unity 연결 없음

**main에서 따로 할 것**

- 없음 (승인 뒤 FBX · 화면 연결을 새 M 번호로)

## M-364. 묶음 선택 · 옮기기 (CONNECT_1121 M7, 2026-11-27, `main` — tycoon과 같은 코드)

결정 (사용자 2026-11-27): Shift+클릭 + 가지 통째로 / 모양 그대로 한 덩어리 / 묶음 밖 모듈이 끊기면 경고만, 놓기는 허용.

**main에 넣은 것**

- `StationGrid.TryMoveGroup` (모두 옮긴 뒤 모듈마다 `ModuleMoved`) · `PeekGroupMove` (판정용으로 잠깐 옮기고 되돌림, 알림 · `Version` 그대로) · `GroupMove` (대표 중심 회전 · 면에 붙이기)
- `StationConnectivity.CollectReachable` · `CollectBranch` (가지 = 빼면 코어에서 끊기는 쪽) · `PlacementRules.SupportsOthers(grid, module, group)` · `PlacementResult.BreaksSupport` (enum 끝에 더함)
- `StationSimulation.CheckGroupMovable` · `GetGroupMoveCost` · `EvaluateGroupMove(out cut)` · `TryMoveGroup` · `CollectBranch` — 판정에 칸 제한(`InZone`)도
- `StationConnectors.MoveFor`: 옛 칸에 들어온 다른 묶음 모듈의 통로도 다시 이음
- `ModuleSelectionController`: `Group` · `IsGroup` · `GroupChanged` · `GroupNotice` · `ToggleInGroup`(Shift+클릭) · `SelectBranch`(G) · `SetGroup`, 묶음이면 철거 키 막음
- `BuildController.BeginGroupMove` · `MovingGroup` · `GroupCut` · `GroupCost` · `GroupMoveEnded` (고스트 여럿 · 묶음 속 도킹 접근로)
- `SelectionActionsPanel` 묶음 모드 (`_branchButton` · `_branchLabel`, 없으면 G 키만) · `StatusBar` 묶음 안내 · 끊김 경고 · `HudText` · `GameAction.SelectBranch` (G, 끝에 더함) · 고정 안내 "Shift + 왼쪽 클릭"
- 메뉴 SpaceStation/Move/Setup Branch Button · 시험 `GroupMoveTests` 6

**main에서 따로 할 것**

- [ ] main 장면(`Main.unity`)에 메뉴 SpaceStation/Move/Setup Branch Button 한 번 (정보 창 넷째 줄 [가지 선택]) — 이 PC에선 main을 Unity로 열지 않아 csc 컴파일 검사만 함

### `narrative` 합칠 때
- [x] 같은 메뉴를 서사판 장면에서 한 번 (2026-11-30 narrative 866110c8 — 정보 창 [가지 선택])
- [ ] 서사판에서 `BuildZone`이 켜진 장(4장 위기)에서 묶음 옮기기가 칸 제한을 지키는지 확인 (서사판 14-8 전체 플레이 확인 때)

### `tycoon` 합칠 때
- [x] 같은 코드 (tycoon에서 만들어 에디터 플레이 · EditMode로 확인), 타이쿤 장면엔 버튼 있음

## M-365. 인접 태그 틀 + 기존 규칙 재현 (CONNECT_1121 3번 ① · A2 · A4 · A8, 2026-11-27, `main` — tycoon과 같은 코드)

**main에 넣은 것**

- `AdjacencyTag` (태그 에셋 39개 `Data/Adjacency/Tags/AT_*`, A8 ① ~ ④) · `ModuleData._adjacencyTags` (기본 36종 모두) · `AdjacencyRule._targetTag` · `_neighborTag` (`AppliesTo` · `Matches(target, neighbor)` · `CouldNeighbor` · `TargetName` · `NeighborName` · `TagRelation`)
- `AdjacencySystem`: 태그로 대상 · 이웃 판정, `AppliedAdjacency.Target` (태그 규칙의 설명 · 아이콘), `FindProductionBooster(target, candidates)`, `Describe(rule, target, …)` · `EffectResource(rule, target)`
- 지금 12개 + 서사판 거주 타워 2개 규칙에 태그 관계 (모듈 칸 그대로 → 수치 · 결과 같음). 거주 타워 쪽은 태그 없음 (진화 모듈 태그 상속은 3번 ⑥)
- 메뉴 SpaceStation/Adjacency/Setup Tags (CONNECT A8) · 시험 `AdjacencyTagTests` 5

**main에서 따로 할 것**

- 없음 (데이터는 tycoon에서 만든 에셋을 같은 GUID로 옮김. main에서만 다른 모듈 다섯 — 손상 통제실 · 의료실 · 휴게실 · 회전 링 · 실드 — 은 태그 줄을 파일 끝에 붙임, Unity가 다음 저장 때 순서를 맞춤)

### `narrative` 합칠 때
- [x] `AdjacencyRules.asset`은 서사판 쪽 규칙이 더 있으면 메뉴 Setup Tags를 한 번 (태그는 그 쪽 모듈이 가질 때만 닮) — 2026-11-30 narrative 866110c8 (태그 39 · 모듈 36 · 규칙 14)

### `tycoon` 합칠 때
- [x] 같은 코드 · 데이터 (tycoon에서 만들어 봇 60분 × 3판 결과가 바꾸기 전과 같음을 확인 · EditMode)

## M-366. 단계별 내부 상황 틀 U1 (CONNECT_1121 A6, 2026-11-27, `main` — tycoon과 같은 코드)

결정 (사용자 2026-11-27): 단계별 상황을 먼저 — 트인 방 버그(벽 없는 곳 벽 상황)는 따로 안 고치고 단계별 상황으로 사라지게, 1 ~ 4단계 한 번에. 원형 표 = CONNECT_1121 A6.

**main에 넣은 것**

- `IncidentKind` 11개 (끝에 더함) · `IncidentCatalog` (`KindsForStage` · `StageOf` · `LossOf`) · `IncidentLoss` (Drain · Production · Damage · Air · Mood)
- `StationInteriorOutcomes.MissIncident`: 손실 종류로 나눔 (지금 넷은 그대로, 새 상황은 다시 씀 · 만들거나 전력을 쓰지 않는 방의 생산 손실 = 만족도만)
- `InteriorIncidentRules.Pick(kinds, …)` (기존 `Pick(bool, …)`은 기본 넷에서 — 결과 같음) · `Title` · `Hint` 새 상황
- `InteriorIncidents.KindsFor` (방 단계 상황 가운데 만든 것만, 1단계는 그 전까지 기본 넷) · `InteriorSpots.Walls`: 2단계 이상 방은 벽 자리 없음
- 시험 2

**main에서 따로 할 것**

- 없음. U2 ~ U4 전까지 2단계 이상 방은 사고 · 환풍구 부탁이 없음 (현장 수리는 예전 연출)

### `narrative` 합칠 때
- [ ] 서사판에 진화 모듈 방이 있는 장이면 같은 동작 (트인 방 조용함 → U2 ~ U4로 채움)

## M-367. 단계별 내부 상황 U2 ② 장식 조명 꺼짐 (CONNECT_1121 A6, 2026-11-27, `main` — tycoon과 같은 코드)

결정 (사용자 2026-11-27): 2단계 셋 = 기구 멈춤 · 조명 · 소품, 조명은 "전체가 꺼지고 분전함 2 ~ 3곳".

**main에 넣은 것**

- `InteriorIncidents.Stage.cs` (단계 상황 놓기 · 움직임 · 정리 틀 + 장식 조명 꺼짐) · `InteriorIncidents.Settings.DecoBox` · `DecoHold`
- 방 장식 발광(모듈 포인트 빛 · 전구 · 얼음빛, 하늘 껍질 뺌) 6% · 방 조명 · 조명 판 40% (`InteriorAtmosphere.SetIncidentDim`, `InteriorMode`가 이어 줌) → 분전함을 하나 고칠 때마다 그만큼 밝아짐, 다 고치면 해결 · 분전함은 내려가 사라짐
- 분전함 자리: 벽 · 난간에 등을 대고 문 앞에 설 바닥 · 옆 틈 · 문길 밖 (`InteriorSpots.NearDoor` · `IgnoredForSpots`)
- `InteriorSpots`: 바닥을 높여 지은 방 (시작 자리가 칸 바닥보다 0.5 ~ 3m 높음 = 요새 하나)은 그 높이를 걷는 바닥으로 — 요새에 바닥 자리가 하나도 안 잡히던 문제 (주민 부탁 물건 · 상자도)
- 모델 `BlenderWork/InteriorProps/stage_incident_builder.py` → `Art/Models/Interior/Incident/SM_IncDecoBox.fbx` · 메뉴 SpaceStation/Interior/Setup Stage Incidents (CONNECT A6) · 씬 `Main.unity` 사고 설정에 `DecoBox` 연결 (같은 GUID라 글로 넣음)
- 안내 글: 장식 조명 꺼짐 = "조명 분전함을 찾아 고쳐 주세요"

**main에서 따로 할 것**

- 없음 (씬 연결까지 넣음 — main Unity에서 열어 분전함이 비어 있으면 위 메뉴 한 번)

### `narrative` 합칠 때
- [x] 서사판 씬도 같은 메뉴 (Setup Stage Incidents)로 분전함 연결 — 2026-11-30 narrative 866110c8 (단계 상황 소품 12)

## M-368. 단계별 내부 상황 U2 ① 놀이기구 · 쇼 멈춤 (CONNECT_1121 A6, 2026-11-27, `main` — tycoon과 같은 코드)

**main에 넣은 것**

- `InteriorIncidents.Ride.cs`: 2단계 방의 탈것 · 쇼 · 대표 장치 16종을 꺼 둠 (각 기구의 OnDisable이 제자리에 세우고 타던 사람을 내려 줌 — 방을 나갈 때와 같은 길) · 사람 손 장식은 `InteriorOrbit.SpeedScale`로 천천히 멈춤 (물고기 · 구름 · 거품 · 플라스마 · 기체 · 흐름 · 돌은 그대로) · 그 기구가 만든 좌석 · 버튼은 `InteriorInteractable.Blocked` = "운행 정지" · 바닥 운행 조작반 (레버 6 · 경고등 6, 차단기 규칙 `TripPattern` · `Press` 그대로) → 다 올리면 바로 다시 움직임
- `InteriorIncidents.Settings.RideConsole` · 메뉴 Setup Stage Incidents에 한 줄 · 씬 `Main.unity` 연결 (같은 GUID라 글로 넣음)
- `TrySpawn`: 뽑힌 상황을 그 방에 못 놓으면 같은 방의 다른 상황부터 (기본 방도 — 벽 자리가 없어 누출을 못 놓으면 다른 사고) · 말풍선 자리 `BubbleAt` (바닥 소품 위)
- 모델 `SM_IncRideConsole.fbx` (stage_incident_builder.py)

**main에서 따로 할 것**

- 없음

### `narrative` 합칠 때
- [x] 서사판 씬도 같은 메뉴 (Setup Stage Incidents)로 조작반 연결 — 2026-11-30 narrative 866110c8

## M-369. 단계별 내부 상황 U2 ③ 놀이 소품 흩어짐 (CONNECT_1121 A6, 2026-11-27, `main` — tycoon과 같은 코드)

**main에 넣은 것**

- `InteriorIncidents.Toys.cs`: 2단계 방 바닥 2 ~ 3곳에 놀이 소품 (공 · 별 쿠션 · 고리) + 바구니 하나 → 주워(F) 바구니에 넣기(F), 한 번에 하나만 (`InteriorInteractable.Blocked`로 까닭 표시) → 다 담으면 해결 · 바구니는 담긴 채 작아지며 사라짐 · 소품마다 작은 빛 (어두운 방에서 찾게)
- `InteriorIncidents.Settings.Toys` · 메뉴 Setup Stage Incidents에 한 줄 · 씬 `Main.unity` 연결 (같은 GUID라 글로 넣음) · 모델 `SM_IncToys.fbx` (stage_incident_builder.py — `tube`에 고정 기준 방향 `up` 더함, 다른 소품 모양은 그대로)
- 소리는 예정 자리 (줍기 = `CratePickup`, 넣기 = `OportPlop`)
- U2 2단계 셋 끝 (M-367 · M-368 · M-369)

**main에서 따로 할 것**

- 없음

### `narrative` 합칠 때
- [x] 서사판 씬도 같은 메뉴 (Setup Stage Incidents)로 바구니 · 소품 연결 — 2026-11-30 narrative 866110c8

## M-370. 단계별 내부 상황 U3 3 · 4단계 (CONNECT_1121 A6, 2026-11-27, `main` — tycoon과 같은 코드)

결정 (사용자 2026-11-27, 셋 다 추천안): 물길 막힘 = 물가 물꼬 판 · 등불 순서 = 새 바닥 등불 4개 길이 고정 · 신호 흐트러짐 = 다이얼 2개 칸 맞추기.

**main에 넣은 것**

- `InteriorIncidents.Garden.cs`: 3단계 물길 막힘 (물 있는 방 — 물가 물꼬 판, 바퀴 셋 · 눈금 다섯, 상황 동안 폭포 메시 · 물보라 · 분수가 멈춤) · 등불 순서 · 4단계 별빛 등불 (등불 넷이 한 줄 · 안 되면 모아 놓고 순서대로 깜빡 → 같은 순서로 F, 틀리면 다시 보여 줌) · 덩굴 웃자람 (2 ~ 3곳 F 길게) · 신호 흐트러짐 (다이얼 둘 · 화면 목표 · 지금 파형)
- 규칙 `InteriorIncidentRules.NotchTargets` · `TurnNotch` · `NotchesSolved` · `LampOrder` · `PressLamp` + 시험 2 · `InteriorWaterfallFx.LandingCount` · `InteriorFountainFx.SetFlowing`
- `InteriorSpots.RaisedFloor`: 바닥을 낮춰 지은 층도 (AI 중추 −0.75m · 수리 사령부 −0.78m — 바닥 자리가 0이었음, 요새 +1.85m와 함께)
- `Settings` 다섯 칸 · 메뉴 Setup Stage Incidents 다섯 줄 · 씬 연결 (같은 GUID라 글로) · 모델 다섯 (stage_incident_builder.py — `leaf` 잎 도우미 더함)

**main에서 따로 할 것**

- 없음

### `narrative` 합칠 때
- [x] 서사판 씬도 같은 메뉴로 다섯 소품 연결 — 2026-11-30 narrative 866110c8

## M-371. 단계별 내부 상황 U4 1단계 (CONNECT_1121 A6, 2026-11-28, `main` — tycoon과 같은 코드)

결정 (사용자 2026-11-28, 셋 다 추천안): 홀로 패널 = 칸 6개 2 × 3 · 냉각 코어 = F 길게 한 번 · 정비 로봇 = 바닥 받침 로봇 팔. 이것으로 1 ~ 4단계 48곳 모두 그 단계 상황 (② 단계별 상황 끝).

**main에 넣은 것**

- `InteriorIncidents.Tech.cs`: 1단계 홀로 패널 오류 (벽 홀로 판 6칸 중 2 ~ 3칸 경고 = 밝은 주황 깜빡 + 어두운 '!' → 경고 칸만 F, 틀리면 투사 막대 스파크 · 칸 번쩍 · 처음으로 — 차단기 규칙 그대로) · 냉각 코어 과열 (유리 카트리지 주황 맥동 · 김 · 온도 막대 · 경고등 → F 길게 한 번, 필터 시간) · 정비 로봇 멈춤 (바닥에서 올라온 로봇 팔이 축 늘어짐 · 머리 등 깜빡 · 팔꿈치 스파크 → F 길게 2초 → 일어나 일하고 접혀 내려감)
- 발광 칸: 모델 재질 `M_IncGlow`를 `Art/Materials/FX/M_IncGlow.mat` (반투명 · 발광 URP Lit, 메뉴가 만듦)으로 바꿔 끼우고 블록으로 물들임
- 로봇 팔 = 관절 계층 FBX (Blender bake 끔 + Unity `bakeAxisConversion` — 메뉴 `StageIncidentSetup.FixJointedImport`가 켬): 뿌리가 90° 돌아 있어 빈 받침 아래에 넣고, 관절 축은 놓을 때 월드 위 · 오른쪽을 관절 로컬로 바꿔 둠
- `Settings` 일곱 칸 (`HoloPanel` · `CoolantCore` · `RobotArm` · `Glow` · `BotHold` · `HoloHeight` · `CoolantHeight`) · 메뉴 Setup Stage Incidents 세 줄 + 발광 재질 · 씬 연결 (같은 GUID라 글로) · 모델 셋 (stage_incident_builder.py — IncHoloPanel · IncCoolantCore · IncRobotArm)
- 소리는 빌린 자리 (홀로 웅 · 승강기 버튼 · 끓음 · 필터 교체 · 지직 · 수리 시작 · 서보) — 새 소리는 사운드 작업 때

**main에서 따로 할 것**

- 없음 (tycoon에서 1단계 방 23곳 × 셋 = 69번 놓임 · 모두 바라보고 F로 해결 · EditMode 726, main은 csc 컴파일 검사)

### `narrative` 합칠 때
- [x] 서사판 씬도 같은 메뉴로 세 소품 · 발광 재질 연결 (로봇 팔 FBX의 `bakeAxisConversion`은 메타 파일에 들어 있음) — 2026-11-30 narrative 866110c8

## M-372. 위치 표시 ③ (CONNECT_1121 3번, 2026-11-28, `main` — tycoon과 같은 코드)

결정 (사용자 2026-11-28, 셋 다 추천안): 테두리 + 화면 끝 화살표 · 상황 동안 늘 · 상황 + 주민 부탁.

**main에 넣은 것**

- `InteriorFocusMarker` (새 파일, 화면 UI만): 대상 둘레 네 모서리 테두리 (숨 쉬듯 벌어졌다 좁혀지며 밝아졌다 어두워짐 — 색만이 아니라 밝기 · 움직임), 화면 밖 · 등 뒤 · 가장자리 48px 띠면 꺾쇠 화살표, 글 한 줄 (화면 안에 머물고 화살표와 안 겹침), 모든 조각에 어두운 그림자
- `InteriorIncidents.TryGetFocus` (새 파일 `InteriorIncidents.Focus.cs`): 지금 손댈 것 — 여러 개 고치는 상황은 안 고친 것 중 가장 가까운 것 (분전함 · 덩굴 · 소품), 들고 있으면 바구니, 소화기를 안 들었으면 소화기, 등불은 한 줄 전체, 나머지는 소품
- `InteriorRequests.TryGetFocus`: 화분 · 환풍구 · 가져다주기 물건 (안 들었으면 물건 방, 방을 아직 안 지었으면 그 방 가운데) · 주민
- `InteriorBuilder.TryGetWayPoint`: 열린 통로로 이어진 방을 넓이 우선으로 찾아 다음 방으로 가는 가장 가까운 옆문 가운데 (문 높이), 위아래로만 이어졌으면 이 방 이동 장치
- `InteriorMode`: `_focus` (BuildOverlay에서 맨 아래 층) · `LateUpdate` → `UpdateFocusMarker` (상황 = 주황 · 부탁 = 청록, 다른 방이면 문 + "○○ 쪽 문" · "○○ 지나 △△" · "△△ · 위아래 이동 장치", 패드 · 목적지 판 · 들고 나는 중 숨김)

**main에서 따로 할 것**

- 없음 (tycoon에서 플레이 확인 — 같은 방 · 돌아섬 · 옆방 문 · 부탁 · EditMode 726, main은 csc 컴파일 검사)

### `narrative` 합칠 때
- [ ] 서사판 내부에도 같은 코드라 그대로 (침입 드론은 지금 대상 아님 — 사용자 결정)

## M-373. 새 관계 ④ V1 — 효과 종류 14 + 관계 틀 (CONNECT_1121 3번, 2026-11-28, `main` — tycoon과 같은 코드, 데이터는 tycoon만)

결정 (사용자 2026-11-28): 바깥 먼저 4단위 · 잘 짓기와 막 짓기 차이 10 ~ 20% · 놓친 사고는 나쁜 이웃 옆에서만 한 번 번짐 · 곁가지 안쪽 얼굴은 셋만.

**main에 넣은 것 (코드만)**

- `AdjacencyEffect` 끝에 14 (충방전 속도 · 번지기까지 시간 · 서비스 정원 · 이민선 승객 · 역병 유입 · 수리 시간 · 화물 양 · 연구 속도 · 정책 대기 · 격추 · 피격 · 튕김 · 통신 세기 · 해독 속도) — 번호 유지
- `AdjacencyEffects` (새 파일): 더하는 값 · 낮을수록 좋음 · 이름 · 아이콘 모양 · 그 모듈에 뜻이 있는지 (`Relevant` — 기존 셋은 늘 참)
- `AdjacencyRule`: `_anyTarget` ("아무 방 ← …") · `Create` · `AdjacencyRuleSet.EditorSetRules` · `AdjacencyTag.Members` (설명 괄호 속 모듈)
- `AdjacencySystem`: 종류별 합 (`Multiplier` · `Addend` · `Value`), 설명 (태그 뒤 모듈 이름 · 모든 모듈 관계는 "옆 모듈마다")
- 시스템 연결 (`AdjacencyLookup` 또는 `Sim.Adjacency`): 파손 (번짐 · 수리 시간 · 피격) · 방어 (격추 · 손상 통제실 둘레) · 서비스 정원 · 화물 · 유성우 피격 · 튕김 · 이민선 승객 · 정책 대기 · 통신 세기 · 해독 · 배터리 충방전 · 연구 속도 — **규칙이 없으면 × 1 · + 0이라 결과 그대로** (tycoon 봇 재확인 바이트까지 같음)
- main에 없는 것: 역병 유입 (`PlagueSystem`이 main에 없음 — `StationSimulation.PlagueChanceScale`만 있고 쓰는 곳 없음)
- `AdjacencyRelationSetup` (새 메뉴 Setup Relations): 엔드리스 관계 37개 표 — **캠페인 규칙 묶음(거주 타워 규칙이 있으면) 멈춤**. main 데이터는 그대로 (A4 — 통합 밸런싱 때)
- 봇: `BalanceBot.IgnoreAdjacency` (비교용) · 새 효과 자리 점수 · 제련 가공 짝을 건설 목록에서 태그로 · `BalanceRunSettings.IgnoreAdjacency`
- 시험 `AdjacencyRelationTests` 6 (실제 관계 표는 태그 · 모듈 파일만 봄 — main에서도 통과)

**main에서 확인**: csc 컴파일 (런타임 · 에디터 · EditMode 시험) — 플레이 · 봇은 tycoon에서 (EditMode 732).

## M-374. 새 관계 ④ V2 — 기본 사고 넷의 안쪽 얼굴 (CONNECT_1121 3번, 2026-11-28, `main` — tycoon과 같은 코드, 데이터는 tycoon만)

결정 (사용자 2026-11-28, 넷 다 추천안): 누출 좋은 이웃 = 옆방 문가 차단 밸브 · 연구소 옆 = 틀려도 그대로 · 환기 경보 잦음 = 그 방 확률 2배 · 원인 · 결과 한 줄 = 알림 줄 + 말풍선 둘째 줄. 놓친 사고는 나쁜 이웃 옆에서만 그 방으로 한 번 번짐 (V1 때 결정).

**main에 넣은 것 (코드만)**

- `InnerFace` (안쪽 얼굴 14 — 비트) · `AdjacencyEffect.InnerOnly` (바깥 수치 없는 "안쪽만" 관계) · `AdjacencyRule._inner` · `AdjacencySystem.InnerFor` · `FindInnerRule` · 건설 메뉴 설명 "안: …"
- `IncidentMiss` + `StationSimulation.MissIncident(…, mods)` (손실 없음 · 절반 · 만족도 지킴 · 물 회수) — 규칙이 없으면 예전 그대로
- `InteriorIncidents.Neighbors.cs` (새 파일): 이웃 판정 · 사고 변형 (옆방 차단 밸브 · 문 옆 소화기 · 불길 두 곳 · 스위치 하나 · 틀려도 그대로 · 실드가 받쳐 줌 · 환기구만 · 필터 두 장 · 방사선 경보 · 잦음) · 원인/결과 한 줄 · 번짐 · 좁은 방 자리 고르기 (`MountPick`)
- `InteriorIncidents.cs`: 사고마다 처리 시간 (`Window`), `Activate` (원인 한 줄), 번짐 (놓침 뒤 그 방에 같은 사고), 말풍선 둘째 줄, 해결 · 놓침 한 줄 · `InteriorIncidents.Focus.cs` (가까운 쪽 밸브 · 소화기 · 불길, 옆방이면 그 방)
- `InteriorIncidentRules.TripPattern(rng, count)`
- 시험 `AdjacencyRelationTests` +2

**main에서 확인**: csc 컴파일 (런타임 · 에디터 · EditMode 시험) — 플레이는 tycoon에서 (꾸민 시험 정거장, EditMode 734). main 데이터 = 캠페인 규칙 그대로라 안쪽 얼굴이 없음 (통합 밸런싱 때).

## M-375. 새 관계 ④ V3 — 현장 수리 · 부탁 · 소음 민원 (CONNECT_1121 3번, 2026-11-28, `main` — tycoon과 같은 코드, 데이터는 tycoon만)

결정 (사용자 2026-11-28, 추천안): 소음 민원 = 옆 소음원 · 활기 방 문가 벽에 흡음 덮개 달기.

**main에 넣은 것 (코드만)**

- `InnerFace` V3 아홉 (수리 빨리 · 지점 하나 적게 · 옆방 물건 · 이 방에서 · 말동무 보상 ↑ · 보상 ↑ · 가벼움 · 보상 ↓ · 소음 민원)
- `RequestKind.Noise` (끝에 더함) · `ResidentRequestRules.Pick(water, fetch, fix, noise, …)` (예전 호출 그대로) · Title · Ask · Thanks
- `StationSimulation.CompleteResidentRequest(…, scale)` — 만족도 · 연구 포인트 확률에 곱함 (기본 1 = 예전 그대로)
- `InteriorRequests`: 이웃 관계 → 소음 민원 (흡음 덮개 = 환풍구 모델 연보라, 시끄러운 방의 문가) · 옆방 물건 · 보상 배율 · 가벼움 · 위치 표시 · 패드 표시
- `InteriorFieldRepair`: 손상 지점 −1 · F 60% · 안내 한 줄
- 시험 `AdjacencyRelationTests` +1

**main에서 확인**: csc 컴파일 — 플레이는 tycoon에서 (주민 14명 꾸민 시험 정거장, EditMode 735). main 데이터 = 캠페인 규칙 그대로라 안쪽 얼굴이 없음.

## M-376. 새 관계 ④ V4 — 상태 화면 · 곁가지 셋 (CONNECT_1121 3번, 2026-11-28, `main` — tycoon과 같은 코드, 데이터는 tycoon만) — ④ 끝

결정 (사용자 2026-11-28, 추천안): 구조 프레임 통로 비상 공구함 = 들면 다음 일 하나 빨리 · 관제소 지도 = 코어 옆일 때만.

**main에 넣은 것 (코드만)**

- `InteriorSituations` (새 파일): 지금 사고 · 첫 부탁 요약 · `NextStep` · `HasInner` — `InteriorMode.LateUpdate`가 채움
- `InteriorEmergencyKit` (새 파일): 구조 프레임(완충 태그) 방 바닥에 비상 공구함 · 들면 `InteriorInteractable.Work` 일 하나를 F 50%
- `InteriorMode.UpdateHold`: 공구함 배율 · 안내 · 다 쓰면 알림
- `InteriorWayfinding`: 표지판 둘째 줄 "! 사고 · …" / "! 부탁 · …" 깜빡임
- `InteriorStatusScreens.AppendNeighborLines`: 이웃 · 도움 · 위험 줄 (최대 6)
- `InteriorStationMap`: `InnerFace.MapAlerts`면 사고 방 '!' · 부탁 방 '?'
- 사고 · 현장 수리 상호작용에 `Work`, 사고 알림 "옆 통로에 비상 공구함", 조사 고침 ("수원이")

**main에서 확인**: csc 컴파일 — 플레이는 tycoon에서 (EditMode 735). main 데이터 = 캠페인 규칙 그대로 (관제소 지도 표시 · 안쪽 얼굴 없음). 비상 공구함은 안쪽 얼굴이 있는 관계 표에서만 (`AdjacencySystem.HasInnerFaces` — main 캠페인엔 안 나옴), 허브 표지판 상황 표시는 표시만이라 main에도.

## M-377. 열 온기 ⑤ W1 — 모듈마다 알맞은 온도 (CONNECT_1121 3번, 2026-11-28, `main` — tycoon과 같은 코드, 값은 tycoon만)

결정 (사용자 2026-11-28, 추천안): 온기 구간 열 0.5 ~ 4 · 전력 -20% · 생산 +15% · 칸 단위 열이 열릴 때 함께 · 서늘함 한도 = 보통의 절반 · 데이터 센터 발열 1.

**main에 넣은 것 (코드만)**

- `HeatPowerConfig` (새 파일 — 따뜻함 · 서늘함 모듈 목록 · 온기 구간 · 효과 · 안쪽 얼굴 · 배전 범위 값)
- `HeatSystem.Comfort` (null = 예전 그대로): 모듈마다 한도 `LimitOf` (서늘함 = 절반) · `IsWarm` · `PowerDemandMultiplier` · 생산 배율에 온기 +15% · 배치 미리보기 `PreviewHeatAt` · `PreviewSource` · 글 `PreferenceText` · `StateText` · `PreviewText`
- `ResourceSimulation.Tick(…, powerMultipliers, …)` (모듈별 전력 소비 배율, null = 1) · `StationModuleStats.PowerMultipliers`
- 표시: `HeatMapView` 온기 상자 · "♨ 온기" 라벨 · 상태 줄 (main의 방사선 줄과 합침) · 과열은 모듈 한도로 · `InteriorHeatBoard` · 정보 창 · 건설 메뉴 · 배치 안내 한 줄
- 봇 `ThermalScore` (관계를 보는 봇만, 설정이 없으면 0) · 시험 `HeatTests` +4

**main에서 확인**: csc 컴파일 — 플레이 · 봇 측정은 tycoon에서 (EditMode 739). main에는 설정 에셋 · 씬 연결이 없어 열은 예전 그대로 (캠페인 5장 열은 통합 밸런싱 때). 데이터 센터 발열도 tycoon 데이터만.

## M-378. 열 온기 · 과부하 ⑤ W2 — 방의 온도 · 배전 범위 (CONNECT_1121 3번, 2026-11-28, `main` — tycoon과 같은 코드, 값은 tycoon만) — ⑤ 끝

결정 (사용자 2026-11-28, 추천안): 배전 범위 = 발전 모듈 · 배터리에서 3칸 · 대전력 = 전력 5 이상 (A11 안쪽만).

**main에 넣은 것 (코드만)**

- `HeatSystem.Rooms` (새 파일, `HeatSystem`은 partial): `IsCoolRoom` (방열판이 맞닿은 방) · `IsHeavyBasic` (전력 ≥ 기준 · 발열원 · 레시피 결과 제외) · `IsPowerSource` · `InReach` · `IsOverloaded` · 글 `OverloadText` · `OverloadPreviewText` · 상태 화면 `AppendRoomLines`
- 사고: `KindWeight` · `Biased(…, room)` (환기 ×2 · 과열 방 화재 ×2 · 배전 범위 밖 차단기 ×2 · 서늘한 방 차단기 ×0.5, 환기만이면 예전 목록 그대로) · 과열 방 = 불길 두 곳 · 배전 범위 밖 = 스위치 +1 · 원인 · 해결 한 줄
- 부탁 `Request.Warm`: 따뜻한 방 = F 시간 배율 · 보상 배율 ("♨ 따뜻한 방이라 보상 ↑")
- 상태 화면 맨 앞에 방의 온도 · 배전 줄 · 정보 창 배전 줄 · 배치 안내 배전 줄
- 시험 `HeatTests` +3

**main에서 확인**: csc 컴파일 — 플레이는 tycoon에서 (EditMode 742). 설정(`Comfort`)이 없으면 모두 꺼짐 — main 캠페인은 그대로. 봇 보고서 "열 · 배전 (끝)" 줄은 tycoon만 (main 봇엔 열 설정 연결 · 광맥 줄이 없음).

## M-379. 집 환경 줄 — 한도를 넘으면 글자로도 (CONNECT_1121 7번 ①, 2026-11-28, `main` — tycoon과 같은 코드)

tycoon이 M-120 · M-122 · M-124 (칸 단위 방사선 · 폭풍 · 안내)를 받아 국가급 해금 선택 "방사선 차폐"로 열면서 (tycoon `MERGE_NOTES_TYCOON` 7번 ①) 플레이 확인에서 찾은 것.

**main에 넣은 것 (코드만)**

- `SelectionActionsPanel.HomeEnvironmentLine`: 방사선 · 열이 한도를 넘으면 숫자 뒤에 " 넘음" (전에는 주황 / 초록 색으로만 — 사용자 색약 규칙). 정보 창 너비 때문에 한도 숫자는 넣지 않음 (한도는 위쪽 안내 줄 "방사선 높은 집 N (한도 4 …)")

**main에서 확인**: csc 컴파일 — 플레이는 tycoon에서 (핵융합로 옆 집 "집 환경 방사선 5 넘음").

### `tycoon` 합칠 때
- [x] 2026-11-28 같은 코드 (tycoon 7번 ① 커밋).

## M-380. 판이 정하는 가동률 고리 (CONNECT_1121 7번 ③, 2026-11-28, `main` — tycoon과 같은 코드, 쓰는 쪽은 tycoon만)

tycoon 대륙급 공급 사슬 (사용자 결정 2026-11-28: 고급 모듈이 금속 · 식량 · 물을 계속 먹어야 제 성능, 끊기면 효율만 떨어짐)이 서비스 · 방어 모듈의 효과까지 낮추려고 넣은 공통 고리. 생산은 이미 있는 `ModuleProductionScale`(M-362)을 씀.

**main에 넣은 것 (코드만)**

- `StationSimulation.ModuleStrengthScale` (`Func<ModuleInstance, float>`, null = 1) · `StrengthScaleOf(module)`
- `StationModuleStats`: 가동률 `Strength` (서비스 정원 · 방어 · 화물 · 모듈 효율 표시) · 연구 속도 보너스 (`ResearchSpeedBonus` 합) · 수리 슬롯 (`RepairSlots` × 배율 내림)에 곱함

**main에서 확인**: csc 컴파일 — main 캠페인은 고리를 쓰지 않음 (null = 예전 그대로). 플레이 · 시험은 tycoon (`SupplyChainTests` · EditMode 770).

### `tycoon` 합칠 때
- [x] 2026-11-28 같은 코드 (tycoon 7번 ③ 커밋).

## M-381. 판이 더하는 만족도 상한 · 방문 간격 · 습격 · 평판 고리 (CONNECT_1121 7번 ④, 2026-11-28, `main` — tycoon과 같은 코드, 쓰는 쪽은 tycoon만)

tycoon 지구급 상징 모듈 '항성 프리즘' (사용자 결정 2026-11-28: 1종 · 3단계 진화 넷 합성 · 가동 중 전체 보너스 + 엔드리스 시작 · 그레이박스 먼저)이 쓰는 공통 고리. 상징 모듈 정의 · 에셋은 tycoon만 (main 레시피 목록에는 없음).

**main에 넣은 것 (코드만)**

- `StationSimulation.SatisfactionCapBonus` (`Func<float>`, null = 0) → `StationModuleStats.RefreshNeeds`의 정책 상한에 더함
- `ContactSystem.IntervalScale` (`Func<float>`, null = 1 — 다음 방문까지 시간에 곱함, 바닥 0.05) · `RaidChanceBonus` (`Func<float>`, null = 0 — 무법 선단을 경계할 때 습격 확률에 더함) · `AdjustReputation(faction, delta)` (경쟁 세력은 그대로)

**main에서 확인**: csc 컴파일 — main 캠페인은 고리를 쓰지 않음 (null = 예전 그대로). 플레이 · 시험은 tycoon (`SymbolTests` · EditMode 776).

### `tycoon` 합칠 때
- [x] 2026-11-28 같은 코드 (tycoon 7번 ④ 커밋). tycoon `RecipeSetup`에는 4단계 상징 정의 `StellarPrism` · `SymbolId` · `SetupSymbolOnly` · 칸 목록 두 줄이 더 있음 (main에서 RecipeSetup을 고치면 합칠 때 그 줄들을 살릴 것).

## M-382. 외부 위협 1차 X1c · X1d — 함대 세부 전투 · 함선 모델 · 바깥 표시 · 포수석 (2026-11-28, `main` — tycoon과 같은 코드)

결정 (사용자 2026-11-28): 범위 = 포수 의자까지 / 정찰선 = 부서짐으로 파괴 · 호위함 = 단계별 손상 · 기함 = 파츠별 무력화 ("가장 마지막 단계의 엔드 컨텐츠 — 키워 온 노력과 시간에 맞는 큰 재미를 주는 디테일") / 모델을 가져오기 전에 파츠 분할 / 지구급 정거장에서도 위협을 느낄 크기 / 기함 6파츠 (주포 둘 −35% 씩 · 방패 발생기 선체 피해 −60% · 격납고 = 침입 드론 · 엔진 = 물러가지 못함 · 함교 = 체력) / 함선 크기 = 정거장 긴 변 × 0.8 (최소 30칸) · 호위함 1/5 · 정찰선 1/12 / M-340 시안 승인.

**main에 넣은 것**

- `RaidFleetConfig` 세부 전투 칸 (`_detailedCombat` **기본 꺼짐** — 켜지 않으면 M-338 · M-339와 같음) · 손상 단계 포격 기여 (0.7 · 0.4) · 파츠 체력 비율 · 주포 −35% · 방패 0.4배 · 파츠에 갈 확률 0.6 · 포수석 (피해 1.5 · 식는 시간 0.6초 · 조준 허용 2.5°) · `EditorSetDetailed`
- `RaidFleetSystem`: `RaidPart` · `RaidShip.Parts` · `DamageStage` · `DamagePart` · `DamageHull` · `FirepowerScale` · `PartAlive` · `ShieldUp` · `PartDestroyed` 이벤트 · 엔진이 꺾이면 남은 시간 멈춤 · 격납고가 꺾이면 드론 없음 · 궤도 포격은 방패 무시
- `MeteorShowerSystem.RaidHitScale` (습격 포격 파 크기 = 포격 기여, null = 예전 그대로)
- 새 파일: `Building/RaidFleetView` (습격 방향에 늘어섬 · 다가옴 · 손상 연기 / 불 · 파츠 폭발 · 방패 거품 · 부서짐 · 물러감 · 카메라 최대 거리) · `UI/RaidFleetPanel` (카드 고르기 = 가운데, 전투 중 = 왼쪽 위) · `Editor/RaidFleetArtSetup` (재질 27 · 모델 가져오기 설정 · 연기 재질) · `Interior/InteriorGunnerSeat` · 시험 `RaidFleetDetailTests`
- `InteriorExteriorView.RenderExterior` (바깥 아무 자리에서 그림 — 포수석) · `InteriorStarfall` (궤도 방어망 '별똥별 막기' 의자 = 습격 중 포수석)
- `InteriorTemplateBuilder.GunnerSeat` + 방어 포탑 · 방어 포대 · 요새 포대 · 궤도 방어망 프리팹 다시 지음 (IT_* 템플릿 에셋은 그대로 — 예전 하늘 승강판 자리 유지) · 요새 포대 하늘 문 메시 (지금 코드로 다시 만들어짐)
- 모델: `Art/Models/Raid/SM_Raid_{Scout,Escort,Flagship}_{Outlaw,Merchant,Scholar}.fbx` (파츠 `Part_*`) + 재질 · `Art/Models/Interior/SM_Prop_GunnerSeat.fbx` · `Art/Materials/FX/M_RaidSmoke.mat` · `BlenderWork/RaidFleet/raidfleet_builder.py --parts` · `BlenderWork/InteriorProps/gunner_builder.py`

**main에서 확인**: csc 컴파일 (main_rt · Editor · EditMode 시험). 플레이 · 시험은 tycoon (EditMode · 포수석 넷 보고 F → 쏘기 → ESC).

**main에서 따로 할 것 (서사판 몫)**

- 씬 연결: 정거장 아래 `RaidFleetView` (모델 목록 = `RaidFleetArtSetup.Setup()`, 연기 · 불꽃 · 방패 재질) · `RaidFleetPanel` · 캠페인 습격 설정에서 `_detailedCombat`을 켤지 (7장)

### `tycoon` 합칠 때
- [x] 2026-11-28 같은 코드 (tycoon 외부 위협 1차 커밋). tycoon만: `TycoonSetup.SetupRaidFleet` · 방문 세력 해금 선택 = `Contact | FleetRaid` · 역병 · 비리 창 위치.

## M-383. 자유 건설 공통 고리 · 진화 모듈 건설 탭 · 진화 썸네일 (12-12, 2026-11-29, `main` — tycoon과 같은 코드, 쓰는 쪽은 tycoon만)

결정 (사용자 2026-11-29, CONNECT 9번 · 모두 추천안): 타이쿤 새 게임 "자유 건설" = 난이도 화면 넷째 칸 · 진화 모듈 건설 메뉴에 바로 · 저장 자원 가득 · 비용 없음 · 전력 그대로 · 위기 끔 / 약하게 (노멀 × ½) / 보통 · 게임 오버 없음 · 규칙 모두 열림 · 한도 없음. 판을 여는 쪽 (`SandboxSystem` · 메인 메뉴 칸 · 시뮬레이션 호스트)은 tycoon만.

**main에 넣은 것 (모두 기본값 = 예전 그대로)**

- `ResourceSimulation.Unlimited` (비용 늘 냄 · 안 깎임 · 저장 자원 틱마다 가득) · `SynthesisSystem.AllRecipesOpen` · `StationProgression.NoLimits` · `DamageSystem.Immune` · `GameSession.NoGameOver` · `EventScheduler.Suppressed` (`Held` = 튜토리얼 멈춤 또는 Suppressed) · `MeteorShowerSystem.IntervalScale` · `StationSimulation.FreeBuild`
- `DifficultyPreset.ForSandbox` · `SandboxCrisis` · `GameStartOptions.Sandbox` · `SandboxCrisis` · 저장 정보 `SaveMeta.Sandbox` · `SandboxCrisis` (예전 저장 = false)
- 건설 메뉴: `ModuleCategory.EvolvedPower` ~ `EvolvedDefense` ("진화 생산" 등, 에셋에는 쓰지 않음) · `BuildCategories.TabOf` (null = 모듈 분류) · `BuildController` (FreeBuild 판이면 레시피 결과를 목록에 · 진화 탭) · `BuildMenu.FitWidth` (버튼 줄이 화면보다 길면 줄여 맞춤 — 진화 탭 14 ~ 15개)
- 화면 글: `ResourcePanel` (FreeBuild면 한도 대신 "자유 건설 · 위기 …") · `StatusBar` (한도 없음이면 한도 증가 안내 끔) · `RaidFleetPanel` (Suppressed면 비장의 카드 고르기 숨김)
- 진화 모듈 썸네일 48 (`Art/UI/Thumbs/TH_Evo_*`, 진화 ModuleData `_icon`) + 도구 `EvolvedThumbnails` (메뉴 SpaceStation/UI/Build Evolved Thumbnails — 미리보기 장면에서 찍음, 아이콘 없는 것만)

**main에서 확인**: csc 컴파일 (main_rt · Editor · EditMode). 플레이 · 시험은 tycoon (메인 메뉴 → 자유 건설 → 게임, EditMode 806 · `SandboxTests` 8).

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드 (tycoon d349155c). tycoon만: `SandboxSystem` · `SimulationHost` 판 설정 · `MainMenuController` 넷째 칸 · `PlagueSystem` · `CorruptionSystem` `ChanceScale` · `SandboxTests` · 상징 모듈 썸네일. 진화 ModuleData 에셋은 브랜치마다 값이 달라 `_icon` 줄만 맞춤.

## M-384. 도전 과제가 듣는 알림 고리 (12-13, 2026-11-29, `main` — tycoon과 같은 코드, 듣는 쪽은 tycoon만)

결정 (사용자 2026-11-29): 엔드리스 도전 과제 40개 (숨은 과제 8 · 메인 메뉴 목록 · 달성 알림 · 판을 넘어 누적 · 보상 없음 · 자유 건설 판은 꺼짐, 목록 = tycoon docs/achievements.md). 판정 · 기록 · 화면은 tycoon만.

**main에 넣은 것 (알림만 — 동작은 그대로)**

- `SocialCrisisSystem.Chosen` (선택지를 고름) · `InteriorInteractable.AnyCompleted` / `NotifyCompleted` (내부 상호작용이 끝남 — 내부 모드가 부름) · `InteriorMode.AnyEntered` · `AnyRequestCompleted` · `InteriorStarfall.RoundEnded` (막은 수) · `InteriorFireworkShow.ShowFinished` (관람석에서 끝까지) · `InteriorGunnerSeat.PartDestroyed` (포수석 탄으로 파츠를 꺾음)

**main에서 확인**: csc 컴파일 (main_rt · Editor · EditMode). 플레이 · 시험은 tycoon.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드. tycoon만: `AchievementConfig` · `AchievementBook` · `AchievementTracker` · `AchievementSetup` · Resources/AchievementConfig.asset · 메인 메뉴 [도전 과제] · `CorruptionSystem.Chosen` · `AchievementTests`.

## M-385. 8번 X-레이 지도 (내부 1인칭) · 습격 창 자리 (2026-11-29, `main` — tycoon과 같은 코드)

결정 (사용자 2026-11-29): 젤다 신수 X-레이 지도처럼 3D 축소 모형 + 빛나는 외곽선 + 옅은 면 / 작은 지도 늘 보임 + 키로 크게 / 플레이어 = 서 있는 그 자리의 붉은 형광 작은 점 (떠 있는 핀 X) / 손상 모듈 = 붉은색 + 밝기 깜빡임.

**main에 넣은 것**

- 새 파일 `Interior/InteriorXRayMap`: 패드 홀로그램 메시 (`PadHoloSet`)로 정거장 모든 모듈을 먼 자리 (0, 6000, 0)에 쌓고 전용 카메라 → 화면. 작게 = 자원 창 아래 끝을 따라감 (천천히 돎) · 크게 (M) = 화면 높이 82 % · 맨 위 · 뒤 어둡게 · 끌어서 돌리기 · 휠 확대 · 시점 · 이동 멈춤 · M / ESC 작게 (ESC는 지도만 닫음). 지금 방 밝게 · 같은 층 보통 · 다른 층 흐리게 · 사고 · 부탁 = 하늘빛 깜빡임 · 손상 = 붉은색 깜빡임 + 글자. 바닥 격자 · 테두리 꺾쇠
- `KeyBindings`: `GameAction.XRayMap` (M, 내부 전용 — 바깥 M = 옮기기와 문맥이 다름)
- `InteriorMode`: 들어갈 때 만들고 (패드 다음) 나올 때 없앰
- `InteriorBuilder.WorldToCellPoint` (반올림 없는 칸 좌표)
- `RaidFleetPanel`: 습격 중 자리 (24, -96) → (24, -200) (펼친 관리 메뉴와 겹쳤음)

**확인 (tycoon)**: 방 6개 (1 ~ 3층) 가운데 · 네 귀퉁이 30자리로 옮겨 점이 그 방 모형 · 그 층에 찍히는지 (상대 위치 오차 6 % 이내), M 크게 → 시점 멈춤 · ESC = 지도만 닫힘 · 내부 그대로. main = csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드 (tycoon 8번 X-레이 지도 커밋 0b770632 · 5a110466 · 372e59c8 · b1942866 · 6cbd3fdc).

## M-386. 8번 HUD 개편 H1 ~ H13 · H9 문구 통일 (2026-11-29, `main` — tycoon과 같은 코드)

결정 (사용자 2026-11-29, "글이 너무 많다" 피드백): 자원 창 = 글자 라벨 → 아이콘 + 묶음 접기 (요구치끼리 · 자원끼리) · 경고 = 접힌 카드 줄 · 모듈 창 = 고른 모듈 옆 + 등장 효과 + 글자 극도로 줄임 · 인접 효과마다 전용 아이콘 · 위아래 장치 목적지 = X-레이 지도 · 사고 = 사고 + 도구 아이콘 하나 (가운데 문구는 남기고 다듬음) · 지도에 도구 아이콘 · 조작 안내 = 키 모양 + 한 단어 (익힌 키는 사라짐) · 체험 중 HUD 숨김 · 체험 설명 = 키 모양 + 한 단어 + 진행 칩 (설명은 처음만) · 엘리베이터 버튼 = 층 숫자 + 지금 층 불빛 · 문구 통일 (체험에서 나오는 말 = "체험 종료" · 경고 이름 = "징후" · 남은 시간 = 분:초 · 키 이름 = "Esc").

**main에 넣은 것**

- H4 `HudArtBuilder`: 아이콘 아틀라스 22 → 62 (인접 13 · 사고 15 · 요구 7 · 성장 · 집 가득 · 도킹 · 분리 · 노후, 메뉴 Build Hud Icons = 아이콘만) + `Art/UI/HUD_Icons.png · .asset` (tycoon에서 구운 것 그대로), `AdjacencyEffects.IconName` 새 이름
- H6 `InteriorIncidentRules.IconName` · `InteriorIncidents.TryGetActiveKind` · 가운데 문구 = 아이콘 (150 %) + "방 이름에 · 사고 · 힌트" (말머리 정리), `InteriorMode` 위 방 표지 = 사고 아이콘 하나 (260 %) + 다른 방이면 방 이름 + 남은 시간
- H8 새 파일 `UI/ControlHints` (키 모양 칸 · 몇 번 쓴 조작은 사라짐 · PlayerPrefs "hint.*"), `StatusBar` · `InteriorMode` 안내 줄
- H10 새 파일 `Interior/InteriorExperienceOverlay` + 체험 안내 화면 27곳 → 켜져 있으면 자원 창 · 작은 X-레이 지도 · 걷기 안내 숨김
- H1 `ResourcePanel` 다시 짬: 묶음 넷 (등급 요구 · 전력 · 자원 · 주민) ▼ / ▶ 접기 (PlayerPrefs "rp.fold.*"), 경고 칩 늘 보임, 주민 요구 = 아이콘 + 채움 / 필요 (넷마다 줄바꿈), 설명은 툴팁
- H2 새 파일 `UI/WarningCards` (칩 = 아이콘 · 짧은 이름 · 남은 시간, 하나만 펼침, 내부 = 칩만, 펼친 상자는 4:3에서 자원 창을 피함): `PolicyPanel` 파업 · `ContactPanel` 방문 · 침입 · `RaidFleetPanel` 비장의 카드 (H12 새 시스템 선택 · 역병 · 비리 칩은 tycoon만 — 그 창이 main에 없음)
- H3 `SelectionActionsPanel`: 고른 모듈 옆을 따라감 (화면 밖이면 왼쪽 · 건설 바 위) + UiTween 등장, 글자 → 아이콘 + 값
- H11 새 파일 `UI/ExperienceHints` (Keys · Chip · Intro "exp.intro.*") → 체험 16곳 키 줄 · 진행 칩 · 처음만 설명
- H13 `InteriorLiftButton`: 버튼 판에 층 숫자 (부르기 = ▲▼) + 지금 층 굵게 · 점 · 짙은 색 (움직이는 중 깜빡임) + "지금 이 층" 안내 (HUD 글꼴)
- H7 `InteriorIncidents.TryGetToolSpots` + `InteriorXRayMap` Context.ToolSpots: 사고 자리 · 쓸 도구 자리에 아이콘이 떠서 깜빡임
- H5 `InteriorTransitPanel.SetVisualHidden` + `InteriorXRayMap.ShowDestinations / HideDestinations`: 장치 앞 F = 지도 크게 · 갈 수 있는 방만 밝게 · 고른 방 깜빡임 · "→ 이름" + 키 줄
- H9 새 파일 `Core/TimeText` (남은 시간 = "분:초"), 체험에서 나오는 말 = "체험 종료" (옛 체험의 "F  내리기" · "ESC = 내려오기" 줄도 키 모양으로), 파업 조짐 → 징후, ESC → Esc (스크립트 · 튜토리얼 데이터 · Main · MainMenu 씬 글자)

**확인 (tycoon)**: 3번 슬롯 판 (모듈 144) — 자원 창 접기 클릭 · 경고 카드 바깥 · 내부 · 4:3 · 모듈 옆 창 · 체험 중 숨김 · 지도 도구 아이콘 둘 · 목적지 고르기 (S 눌러도 지도 그대로 · Esc 닫기) · 내부 키 안내 · 낮밤 "1:58". main = csc 컴파일 3종.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드 (tycoon 8번 HUD 커밋 c56e83bc · 478b67e3 · cabe74df · 8ae9ac17 · d939facc · aff6ad56 · 8d941481 · f1f28a17 · dd747654 · 6292e2a1 · 73a515db · c0182d33 · 98e9bffc · f46a02e4 · c1078dd8 · d655924a). tycoon만: `UnlockChoicePanel` (H12 칩) · `PlaguePanel` · `CorruptionPanel` 칩 · 그 두 시스템의 "분:초" 알림.

## M-387. 8번 HUD H13 엘리베이터 층 글자 크기 (2026-11-29, `main` — tycoon과 같은 코드)

- `InteriorLiftButton.ShownBounds`: 층 글자를 충돌체 (누르기 쉽게 넓힌 상자) 대신 보이는 메시 크기로 잼 — 부르기 버튼은 바탕판 + 누르는 판 두 덩이라 작은 쪽 (누르는 판) 위에. 글자 칸 = 판의 70 %, 지금 층 점 = 55 % 크기 (전엔 글자가 버튼보다 크게 앞에 떠 바라볼 때 안내 글을 가림)

**확인 (tycoon)**: 3번 슬롯 드론 정비창 — 1층 부르기 버튼 정면 (● ▲▼가 누르는 판 안) · 칸 안 버튼 1 ~ 3 (지금 층 "● 1" 짙은 남색 굵게 · 나머지 흐린 숫자, 버튼 밖으로 안 나감). main = csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-388. 엘리베이터 층 글자 다시 짬 — 튀지 않게 (2026-11-29, `main` — tycoon과 같은 코드)

사용자 (2026-11-29): "글자가 이리 튀고 저리 튀고 도형이 갑자기 옆에 튀어나와 있고 굉장히 이상하다" (M-387까지의 자동 크기 + 앞에 붙는 점 + ▲▼ 도형).

- `InteriorLiftButton`: 글자 크기는 가장 넓은 글 ("8" · "호출")로 한 번 재고 고정 (자동 크기 끔 → 글이 바뀌어도 크기 · 자리 그대로), 지금 층 = 같은 숫자를 짙은 남색 · 나머지 = 옅은 회색 (밝기 차이 — 색약), 움직이는 중 = 목적지 숫자만 짙게 ↔ 옅게 깜빡임, 부르기 버튼 = "호출" (▲▼ 도형 뺌), 글자 판 = 버튼 메시의 가장 얇은 축 = 앞면 · 위에 가까운 축 = 세로 (`FacePlane`, 부르기 버튼은 누르는 판 덩이)
- `InteriorLift.Target` (가는 중인 층)

**확인 (tycoon)**: 3번 슬롯 — 엘리베이터 4곳 (드론 정비창 · 식량 공장 · 아콜로지 · 대형 토러스 — 치안 본부는 그 판에서 내부가 안 만들어져 빠짐) 버튼 22개 글자 방향 · 버튼에 붙음 검사 어긋남 0, 드론 정비창 부르기 버튼 · 칸 안 1 ~ 3 · 3층으로 가는 중 화면. main = csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-389. 체험 중 걷기 안내 숨김 고침 (8번 HUD H10, 2026-11-29, `main` — tycoon과 같은 코드)

- `InteriorMode`: 패드 들기에 따라 걷기 안내를 켜고 끄는 줄이 매 프레임 다시 켜서 H10 체험 숨김이 걷기 안내에는 안 먹던 것 — 체험 중 (`_experienceHud`)이면 숨김.

**확인 (tycoon)**: 3번 슬롯 저장 단지 안에서 체험 안내를 띄우면 걷기 안내 꺼짐 · 지우면 다시 켜짐. main = csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-390. 자동화 센터 · AI 중추 레시피 = 유지보수 분야 (버그, 2026-11-29, `main` — tycoon과 같은 코드)

- 1레벨뿐인 '정비 자동화' 분야에 붙어 공개 레벨 (그림자 = 설정 오프셋 + 단계)에 못 닿아 일반 플레이에서 영영 안 열리던 것 → PHASESET 계통표 (유지보수 | 자동화 | 정비 베이 + 연구소 → 자동화 센터 → AI 중추)대로 **유지보수** 분야. `RecipeSetup` 두 줄 · `RC_AutomationCenter` · `RC_AICore` (`_researchCategory` 6 → 0)
- 시험 `SynthesisTests.RecipeAssets_RevealLevelIsReachable`: 모든 레시피의 담당 분야가 공개 레벨까지 올라가는지 (main 오프셋 4 · tycoon 오프셋 1 모두)
- 자동화 단계 (자동 정비 → 정비 규칙 확장 → 자동 수리 → 연구 대기열)는 tycoon 8번 ④ 편의성 성장 때.

**확인 (tycoon)**: 레시피 시험 3개 통과 (새 시험 포함). main = csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-391. 체험 안내 상자 = HUD 테크 틀 + 글자 고정 · 'F …' 안내 아래로 · 방 제목 = 지금 층 (2026-11-29, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-29, 개선 제안 1차): 체험 · 미니게임 안내 상자가 HUD 창과 달리 밋밋한 어두운 네모 + 글자 자동 크기로 튐 → 테크 틀 + 고정 / 'F …' 안내가 조준점 바로 아래라 대상을 가림 → 화면 아래 고정 자리 / 방 제목 둘째 줄 '방 N개 연결' → 지금 층.

- 새 파일 `UI/ExperienceHintFit` (글자 24 고정 · 너비 1000 통일 · 높이만 줄 수에 맞춰 위로 — 아래 끝 고정) + `ExperienceHints.Frame(Image back)` (HUD 테크 패널 `HoloUi.TechPanel` + 맞춤). 체험 안내 상자 27곳 (InteriorHintLine 포함)이 상자를 만든 뒤 `Frame(back)`
- `InteriorMode`: 'F …' 안내 = 아래 가운데 (0, 236) (조준점 아래 -66이었음), 방 제목 = `SetRoomTitle` · `FloorLine` (정거장 층 1F · 2F · B1 = `InteriorTransitRoutes.FloorLabel`, 정거장 방이 모두 한 층이면 한 줄, 층이 바뀌면 바로)

**확인 (tycoon)**: 3번 슬롯 드론 정비창 — 부르기 버튼을 바라봐도 'F 엘리베이터가 이 층에 있어요'가 아래에 떠 버튼이 보임, 제목 '드론 정비창 / 1F', 안내 상자 두 줄 · 세 줄 (테크 틀 · 글자 24 고정 · 위로만 늘어남). main = csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-392. 묶음 옮기기 = 묶음 전체로 통로 · 인접 미리보기 (2026-11-29, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-29, 개선 제안 2차): 묶음을 옮길 때 통로 · 인접 효과 미리보기가 대표 모듈 하나만 (통로는 아예 꺼짐 · 옛 자리도 이웃으로 셈) → 묶음 전체로.

- `ConnectorLayout.ForGroup` (묶음 모듈들이 만드는 통로, 묶음끼리 한 번만) · `StationConnectors.ShowGroupPreview` (묶음을 `PeekGroupMove`로 잠깐 옮겨 둔 채 계산 · 고스트 — 단계 모양도 옮겨 둔 칸 기준, 자리가 바뀔 때만 다시)
- `AdjacencySystem.PreviewGroup` + `GroupAdjacencyPreview` · `StationSimulation.PreviewGroupAdjacency`: 묶음 모듈마다 새 자리에서 받을 효과 + 묶음 밖 이웃 (옛 · 새 자리) 효과 변화 (줄면 음수 중첩)
- `BuildController`: `GroupOrigins` · `GroupRotations` · `GroupTargetVersion` 공개, 묶음이면 `ShowGroupPreview` (전엔 `HidePreview`)
- `AdjacencyPreviewMarkers`: 묶음 모드 — 옮긴 모듈은 새 자리 위, 이웃은 제자리 위에 아이콘
- `StatusBar`: 옮기기 · 묶음 옮기기 줄도 H8 키 모양 + 한 단어
- 시험 `AdjacencyTests.PreviewGroup_CountsWholeGroupAndOldNeighbors`

**확인 (tycoon)**: 인접 · 옮기기 시험 23 + 새 시험 통과, 3번 슬롯 묶음 2개를 코어 위로 → 통로 고스트 2 · 옛 이웃 효과 변화 아이콘. main = csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-393. 새 시스템 처음 안내 카드 (2026-11-29, `main` — 공통 틀 · 공통 시스템, 판 전용은 partial)

사용자 결정 (2026-11-29, 개선 제안 2차): 11-26 뒤 몰린 새 시스템에 안내가 없었음 → 처음 나올 때 작은 카드 한 장, 눌러서 닫기만.

- 새 파일 `UI/SystemIntroCards` (`Offer(id, icon, title, line, keys)` — 한 번만 · 눌러서만 닫힘 · 차례로 · 내부에 있는 동안은 기다림) · `UI/SystemIntroTriggers` (partial, `RuntimeInitializeOnLoadMethod`로 `SimulationHost`에 붙음): 묶음 선택 · 열 관리 · 배전 범위 · 함대 습격. 판 전용 시스템은 `partial void CheckEdition` (main = 없음, tycoon = `SystemIntroTriggers.Tycoon.cs` 광맥 · 비리 · 공급 사슬)

**확인 (tycoon)**: 3번 슬롯 — 카드 두 장 차례로 · 눌러 닫기 · 기록. main = csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드. tycoon만: `SystemIntroTriggers.Tycoon.cs`.

## M-394. 사고 말풍선 = 두 건물 그림 사이 원인 아이콘 (2026-11-29, `main` — tycoon과 같은 코드)

사용자 제안 (2026-11-29, 개선 제안 2차 "글 줄이기"): 말풍선 둘째 줄 원인 문장 ("옆방 열 · 불길 두 곳") 대신 두 건물 그림 사이에 원인 아이콘.

- `SpeechBubble.SetRow(left, middle, right)`: 글 위 그림 줄 (SpriteRenderer 두 장 = 모듈 그림 · 가운데 TMP = 원인 아이콘), 말풍선 크기에 넣음
- `InteriorIncidents.WriteCause`: 첫 원인의 그림 (`Incident.CauseFrom` 이웃 방 · `CauseIcon` · `CauseHelps`) — 열 inc_fire · 배전 power · 방사선 warning · 먼지 inc_filter (해) / 밸브 inc_leak · 소화기 inc_fire · 차단기 inc_breaker · 녹지 inc_filter (도움), 해 = warning 세모 · 도움 = satisfaction (모양으로 — 색약)
- `BubbleText`: 그림 줄이 있으면 원인 글 줄 없음. 가운데 알림 줄의 원인 문장은 그대로

**확인 (tycoon)**: 드론 정비창 안에서 [연료전지] → 불 · 세모 → [드론 정비창] 말풍선 미리보기. main = csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-395. 방 안 상태 화면 · 건설 메뉴 인접 설명 = 아이콘 칩 (2026-11-29, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-29, 개선 제안 2차 "글 줄이기"): 방 상태 화면 (최대 6줄 · 5초마다 넘김) · 건설 메뉴 인접 설명 문장 → 아이콘 + 짧은 값.

- `InteriorStatusScreens`: 모듈 칩 줄 + 이웃 · 열 칩 줄 (8개 이하면 넘김 없음, `<nobr>` 칩), `HeatSystem.AppendRoomLines` = 칩 (♨ 온기 · 과열 ▲ · 서늘 · 배전 범위 밖)
- `AdjacencySystem.Chip` · `InnerChips` · `DescribeRuleChipsFor` (+ `SideOf`) — `DescribeRulesFor` 문장은 그대로, `BuildMenu` 툴팁만 칩판
- `HudTheme.IconName(ResidentNeed)` (ResourcePanel의 요구 아이콘 표를 옮김)
- 시험: InteriorStatusScreensTests · HeatTests · AdjacencyRelationTests 기대값을 칩으로
- 주의: Simulation이 `SpaceStation.UI.HudTheme.Icon` (`<sprite name=…>` 글)을 부름 — 같은 어셈블리, 의존 방향만 바뀜

**확인 (tycoon)**: 시험 49 통과, 식량 공장 상태 화면 · 수경 농장 건설 툴팁 화면. main = csc 컴파일 (ResourcePanel · HeatTests는 판마다 달라 바뀐 부분만 패치).

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-396. 건설 메뉴 툴팁 나머지 = 아이콘 칩 (2026-11-29, `main` — tycoon과 같은 변경)

사용자 (2026-11-29): "건설 메뉴 설명 창 아래의 문장들도 묶어서 아이콘으로 간소화".

- `HudText.ModuleTooltip` 칩 줄 (이름 · 칸 · 비용 · 전력 / 생산 → 소비 · 입력 보호 · 식단 / 특성 칩 한 줄 4개까지, 나쁜 특성 · 제약은 warning 아이콘 함께), `AppendPowerChips` · `AppendFlowChips` · `AppendTraitChips`
- `HeatSystem.PreferenceChip` (전 PreferenceText — 열 규칙 열리기 전만 흐리게 "(열 열린 뒤)"), `BuildMenu`가 머리말 없이 붙임. 레시피 창의 `ModuleEffects` 문장은 그대로
- 시험: HudTextTests (농장 두 칩 줄 · 모든 모듈 짧은 칩만), HeatTests (열 선호 칩)

**확인 (tycoon)**: 시험 19 통과. main = csc 컴파일 (HudText · HeatSystem · 시험 둘은 판마다 달라 바뀐 부분만 패치).

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 변경.

## M-397. 연구 화면 ① 데이터 틀 — 정팔면체 · 통합 연구 (다리) (2026-11-29, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-29, 연구 화면 ④ 질문 12개): 설계 = tycoon `docs/DESIGN_research_screen.md` (11단계 중 ①). 화면 · UI 없음.

- 새 파일 `Simulation/ResearchOctahedron` (분야 6 = 꼭짓점, 이웃 4 · 정반대 · 다리 자리 12 · 지구본 배치 `Layout(가운데, 들어온 분야)` · `Step` — 건설 위 · 유지보수 아래 · 생산 → 거주환경 → 방어 → 에너지)
- 새 파일 `Data/BridgeResearchData` (분야 쌍 · 답 칩 · 1차 · 2차 단계 = 조건 레벨 3 / 6 · 비용 레벨 4 / 7 · 효과 · 효과가 걸리는 규칙) + `Editor/BridgeResearchSetup` (메뉴 SpaceStation/Research/Setup Bridges → BR_ 7개 + `ResearchExpansionConfig._bridges`)
- `ResearchStat` 끝에 9개 (OreVeinReach · WarmRangeMax · GridRangeBonus · SpreadDelaySeconds · SpreadDamage · EvacuationShare · ServiceHubRelay · FrameExposureScale · PowerPriorityAuto = 31 ~ 39)
- `ResearchEffects` 다리 층 (`SetBridges` · `GetBridge`, 레벨 · 연계 값과 따로) + 읽을 자리 (아직 읽는 규칙 없음 = ⑥ · ⑦)
- `ResearchExpansionSystem` 다리 시작 · 진행 · 완료 · 취소 (`BridgeCompleted`, 시작 못 하는 까닭 `LevelTooLow` · `PreviousTierMissing` 끝에), 일반 슬롯 (레벨 → 연계 → 다리), 세이브 칸 `Bridges` · `BridgeProjects` 끝에 (버전 그대로)
- 시험 `ResearchBridgeTests` 12

**확인 (tycoon)**: EditMode 60 통과, 3번 슬롯 불러와 다리 7 · 효과 기본값 · 오류 0. main = csc 컴파일 (ResearchCategoryData · ResearchEffects · ResearchExpansionSystem · ResearchExpansionConfig.asset은 판마다 달라 바뀐 부분만).

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드. tycoon `ResearchStat`에 M-127 값 셋이 이름만 먼저 들어가 있음 (main과 같은 번호) — 합칠 때 겹치면 main 쪽 줄 하나로.

## M-398. 연구 화면 ② 화면 틀 · 우주 배경 · 회전 (2026-11-29, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-29): 배경 = C안 (지금 스카이박스, 홀로 UI와 닮은 듯 우주의 넓음), Q1 지구본, Q2 T 하나에 [연구 | 합성] 탭, Q3 열린 동안 시간 = 설정 (기본 흐름).

- 새 파일 `UI/ResearchScreen` · `UI/ResearchSkyBackdrop` (먼 자리 (0, 6500, 0) 하늘 카메라 → RT, `SkyOffset` 하늘 비틀기) · `Simulation/ResearchScreenRotation` (+ `ResearchScreenTurn`) · `Core/PauseWhileOpen` · `Editor/ResearchScreenMenu` (숨은 스위치) · 시험 `ResearchScreenTests` 15
- `HudWindows.FullScreen` — `OrbitCameraController` · `BuildController` · `ModuleSelectionController` · `SynthesisController` · `SelectionActionsPanel` · `HeatMapView`가 읽고 멈춤
- `HoloUi.CornerBrackets` (`InteriorXRayMap` 테두리도 이것으로, 모양 같음), `SystemIntroCards`는 화면 전체 창이 열린 동안 기다림
- `GameSettings.ResearchPause` + `SettingsPanel` 게임 탭 "연구 화면이 열린 동안", `ResearchPanel` (스위치 · 새 화면 만들기 · 옛 창에도 일시정지), `RecipePanel` (스위치가 켜지면 K를 넘김 · `TrackerObject`)
- **아직 숨은 스위치** (기본 꺼짐 = 옛 창 그대로) — ③에서 기본으로

**확인 (tycoon)**: EditMode 68 통과, 3번 슬롯 플레이 (열기 · 회전 · 카메라 막힘 · HUD 되돌림 · 일시정지 설정 · 장면 바뀜 · FPS 93.7 → 88.6 · 4:3). main = csc 컴파일 (HeatMapView · SynthesisController · RecipePanel은 판마다 달라 바뀐 줄만).

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-399. 연구 화면 ② 후속 — 경보 배너 위로 · 하늘 흔들림 · 돌 때 별 · 시작 가능 배지 (2026-11-29, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-29, ② 정할 것): 조기 경보 배너 = 연구 화면 위로, 창 키 Y · O · U = 그대로 (그 창으로 넘어감), 배경 = 아주 느린 흔들림 + 돌 때 가까운 별, [관리] 연구 칸 = 시작 가능 수 숫자 배지.

- `EarlyWarningView`: 연구 화면이 열린 동안 배너 묶음을 탭 머리 왼쪽 칸으로 옮기고 줄임, 정거장 위 "운석 예상" 숨김 (`ResearchScreen`이 `EarlyWarning` 앞 순서에 끼움)
- `ResearchSkyBackdrop.Drift` (±3° · ±2°, 열 때 0부터) · 새 `UI/ResearchTurnStars` (돌 때만 보이는 듬성듬성한 별 한 겹)
- 새 `Simulation/ResearchStartable.Count` (다음 레벨 + 연계, 다리는 `includeBridges` — ⑥ 전 기본 뺌) · `HudLauncher.Entry.Count` (일반 숫자 배지) · `ResearchPanel` 연구 칸 배지 + 추적기 줄 "시작 가능 N (T)"
- 시험 5 (배지 · 흔들림 · 별 · 배너 자리)

**확인 (tycoon)**: EditMode 60 통과, 3번 슬롯 플레이 (배지 "9+" · 접힌 메뉴 아래 추적기 줄 · 유성우 배너 자리 · 돌 때 별). main = 일곱 파일 모두 두 판이 같아 그대로 + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-400. 연구 화면 ③-가 — 스킬트리 줄기 · 노드 · 흐르는 빛 · 카드 (2026-11-29, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-29, ③ 모양): 인크리멘탈 스킬트리 — A 줄기와 가지 · 노드 = 작은 숫자 + 진행 테 · 켜진 선에 빛이 흐름.

- 새 파일 `Simulation/ResearchTreeModel` · `UI/ResearchNodeGraphic` · `UI/ResearchTreeLayout` · `UI/ResearchTreeLayer` · `UI/ResearchNodeCard` · `UI/ResearchActions` · 시험 `ResearchTreeTests` 18
- `ResearchScreen`: ②의 네모 탭 → 층 두 장 (줄기 8 + 둥근 이웃 4), 층 미끄러짐, 카드, 1 ~ 8 · Enter · Esc, 완료 연출, 열린 동안 아래 알림 줄을 화면 맨 아래 띠로
- `ResearchView` (옛 창): 시작 · 취소 · 까닭 · 할인 글을 `ResearchActions`로 (동작 · 글 그대로)
- `SettingsPanel` 게임 탭 "연구 화면 [옛 창 (기본) / 새 화면 (만드는 중)]", `ResearchStartable.CountIn` (분야별), `StatusBar` (열린 동안 1 ~ 9를 건설 칸 써 봄으로 세지 않음)
- 기본은 아직 옛 창 (연계 · 정비 자동화가 새 화면에 오기 전까지)

**확인 (tycoon)**: EditMode 91 통과, 3번 슬롯 플레이 (줄기 · 켜짐 · 진행 중 고정 카드 · 알림 줄 자리). main = csc 컴파일 (ResearchView · StatusBar는 판마다 달라 바뀐 줄만).

### `tycoon` 합칠 때
- [x] 2026-11-29 같은 코드.

## M-401. 연구 화면 ③-나 — 정팔면체 모형 · 맞은편 이동 · 연구 칩 줄 (2026-11-30, `main` — tycoon과 같은 코드)

- 새 파일 `UI/ResearchOctaModel` (모형 RT 카메라 · 메시 · 다리 모서리 밝기 · 꼭짓점 아이콘 클릭) · `UI/ResearchChipRow` (연구소 · 레시피 · 포인트 칩) · 시험 `ResearchOctaTests`
- `ResearchScreenTurn`: `PressOpposite` · `PressToward` · 칸마다 시간, 맞은편 길 = 굴림 없는 길 (`OppositeRoute = NoRoll`)
- `ResearchTreeLayout`: 모형 · 칩 줄 자리 (화면 비율마다), `ResearchScreen`: 모형 · 칩 연결 + 열 때 떠 있던 툴팁 닫기
- `InteriorMode.PadTuning` (읽기 전용 한 줄 — 모형이 패드 홀로그램 재질을 씀)

**확인 (tycoon)**: EditMode 103 통과, 3번 슬롯 플레이 (모형 · 칩 줄 · 맞은편 두 칸 · 툴팁). main = 다섯 파일 모두 두 판이 같아 그대로 + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드.

## M-402. 연구 화면 ④ — 레시피 가지 · [합성] 탭 · 재료 이사 비용 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-29 Q2): T 하나에 [연구 | 합성] 탭 + 레시피 더블클릭으로 합성 탭의 그 항목.

- 새 파일 `Simulation/ResearchRecipeBranch` · 시험 `ResearchRecipeTests` 10
- 레시피 가지 (줄기 오른쪽 네모 · 상태 · ×N · 해금 선택 배지 = 공통 규칙 판정) · 레시피 카드 ([해금 연구 시작] · [취소]) — `ResearchTreeModel` · `ResearchNodeGraphic` · `ResearchTreeLayer` · `ResearchTreeLayout` · `ResearchNodeCard` · `ResearchActions` (StartRecipe · CancelRecipe · RecipeReason · RecipeLockText)
- `RecipePanel.Dock / Undock / PlaceDocked / ShowRecipe` (붙은 동안만 [← 연구 (Backspace)] · 안내 글 두 줄 · "재료를 옮겨 오면" 줄), `ResearchScreen` 오가기 (`ResearchScreenNav`), `ResearchPanel.ToggleSynthesisScreen` ([관리] 합성 칸 · K)
- `StationConstruction.GetIngredientMoveCost` · `StationSimulation.GetIngredientMoveCost` (묶음 옮기기와 같은 더하기) + `GroupMoveTests` 1
- 기본은 아직 옛 창 (스위치 꺼짐 = 옛 합성 창 그대로)

**확인 (tycoon)**: EditMode 120 통과, 3번 슬롯 플레이 (옛 합성 창 그대로 · 가지 · 합성 탭 · Backspace · 안내 글 겹침 고침). main = csc 컴파일 (판 그림자 공개 값이 4라 가지는 Lv.5 ~ 8 줄, StationConstruction · StationSimulation · RecipePanel은 판마다 달라 바뀐 줄만).

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드.

## M-403. 연구 화면 ⑤ 공통 몫 — 왼쪽 위 줄 끼움 자리 (2026-11-30, `main` — 해금 줄 자체는 tycoon 전용)

- `ResearchScreen` = partial + 끼움 자리 `ITopLeftRow` · `partial void CreateTopLeftRow` — main은 구현이 없어 **지금 화면 그대로**, tycoon은 `ResearchScreen.Tycoon.cs`가 해금 줄 (`UnlockRowView`)을 붙임
- `ResearchTreeLayout` 왼쪽 위 줄 자리 · 배너 칸 (`StackTopRow` · `TopRow*` · `NoticeColumnAt`), `EarlyWarningView.ResearchFit` 3인자 (줄이 없거나 접혀 있으면 M-399 값 그대로), `ResearchTreeLayer.SetMarkedRule` (막는 노드 숨쉬기) · `ResearchNodeGraphic` 표시 숨쉬기, `ResearchRecipeBranch.GatedBy`
- 시험 공통 2 (`ResearchTreeTests.Layout_TopLeftRowSlot_StackAndNoticeColumn` · `ResearchRecipeTests.Branch_GatedBy_StageRuleMarksSquares`)

**확인 (tycoon)**: EditMode 140 통과, 3번 슬롯 플레이. main = 여덟 파일 모두 두 판이 같아 그대로 + csc 컴파일 (tycoon 전용 파일 없이).

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `ResearchScreen.Tycoon.cs` · `UnlockRowView.cs` · `UnlockChoiceSystem` 기록 · `UnlockRowTests` · `UnlockChoiceTests` 추가분.

## M-404. 연구 화면 ⑥ — 다리 그리기 · 효과 셋 (열 회수 · 피해 통제 공통, 원거리 채굴은 tycoon) (2026-11-30, `main`)

사용자 결정 (2026-11-29): Q5 2차 = 같은 규칙 값 키움 · Q6 가안 그대로 · Q7 비용 = Lv.4 / Lv.7 값 + 일반 슬롯 · Q8 빈 다리 = 점선 + 지나는 레시피 그림.

- 새 파일 `Simulation/ResearchBridgeModel` · `UI/ResearchBridgeView` · 시험 `ResearchBridgeScreenTests`
- 효과 층: `ResearchEffects.SetBridges(mods, rules)` · `BridgeRuleOpen` · `StationSimulation.EffectRuleOpen` (규칙 닫힘 = 효과 없음), `ResearchExpansionSystem` 규칙 넘김 · `SetBridgeProgress`
- 효과를 읽는 곳: `HeatSystem.WarmMax` (열 회수) · `DamageSystem` 확산 시간 · `StationEventEffects` 번진 피해 · `StationMeteors` 알림 글 (피해 통제) · `ExplorationSystem.ReachRadiusRule` 고리 · `ExplorationView` 범위 선 · `BalanceBot` (온기 판정)
- 화면: 마름모 · 빈자리 그림 · 다리 카드 (`ResearchNodeCard` · `ResearchActions.StartBridge / CancelBridge`) · 배지 · 추적기 (`ResearchStartable` 기본 = 다리 포함, 새 화면 스위치일 때)
- 다리가 없으면 결과 = 지금 그대로 (기본값 = 밸런스 값)

**확인 (tycoon)**: EditMode 206 통과, 3번 슬롯 플레이 (다리 시작 → 완료 → 켜짐 · 효과 · 알림 · 모형 모서리). main = csc 컴파일 (BalanceBot · HeatSystem · ResearchEffects · ResearchExpansionSystem · StationSimulation은 3-way, StationMeteors는 main의 자동 수리 문구를 살리고 확산 시간만 효과 값으로).

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `OreVeinSystem` 원거리 채굴 · `OreVeinTests` 1.

## M-405. 연구 화면 ⑥ 정할 것 반영 — 지나는 레시피에서 지구급 뺌 · 범위 선 십자 고리 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-30): 빈 다리 그림에서 지구급 상징 모듈은 빼기 · 원거리 채굴은 곧은 방향으로만 (tycoon).

- `ResearchBridgeCross.SymbolStage` (= 4): 4단계 레시피는 지나는 레시피에서 뺌 — main은 4단계가 심우주 통신기지뿐이고 어느 쌍에도 안 걸려 **화면 그대로**
- `ExplorationSystem.ReachCross` (기본 꺼짐) · `ExplorationView` 범위 선 십자 (`LayoutCross` — 축 빛줄 + 팔 끝 한 칸 틀): 서사판은 켜지 않아 **상자 그대로**
- 시험 `ResearchBridgeScreenTests` 둘 고침 (지구급 시험 레시피 · 실제 판 쌍마다 4단계 없음)

**확인 (tycoon)**: EditMode 213 통과, 3번 슬롯 플레이 (원거리 채굴 전 · 후 범위 선). main = 네 파일 모두 두 판이 같아 그대로 + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `OreVeinSystem` 곧은 방향 · `ReachCross` 켬 · `OreVeinTests` 추가분.

## M-406. 연구 화면 ⑦ — 다리 효과 넷 중 공통 셋 (부하 분산 · 대피 훈련 · 구역 계획) (2026-11-30, `main` — 외곽 설계는 tycoon 전용)

사용자 결정 (2026-11-30): 대피 = 임시 거처 · 시간 제한 없음 / 부하 분산 = 규칙 없이 늘 효과 / 구역 계획 = 모든 서비스.

- 부하 분산: `HeatSystem.GridRange` (= `Comfort.GridRange` + `GridRangeBonus`)를 판정 · 정보 창 · 배치 안내 · 방 칩 · 안쪽 사고 글 · 처음 알림 카드가 읽음, `BR_LoadBalancing` 규칙 Heat → None · 1차 글 "끄는 순서 자동 (준비 중)" (`BridgeResearchSetup` 같이). main은 `Comfort`가 없으면 배전 범위 0 그대로
- 대피 훈련: 새 `Simulation/EvacuationSystem` + `PopulationSimulation.OvercrowdingAllowance` 고리 (기본 0), 글 `EarlyWarningView` · `ResourcePanel`
- 구역 계획: `NeedsSystem` 서비스 반경 허브 중계 (`RelayedHabitats` · `RelayedServed`), 글 `HudText` · `StatusBar`
- `StationSimulation` 대피 시스템 붙이기, `ResearchEffects` 주석
- 시험 `ResearchBridgeEffectTests` 4
- 다리가 없으면 결과 · 글 · 세이브 = 지금 그대로

**확인 (tycoon)**: EditMode 921 통과, 3번 슬롯 플레이 (다리 넷 2차, 오류 0). main = 여덟 파일은 두 판이 같아 그대로 + 다섯 (ResearchEffects · StationSimulation · HudText · StatusBar · ResourcePanel)은 3-way 충돌 없음 + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: 외곽 설계 (`GrowthThreatSystem` · `GrowthThreatConfig._shellModules` · `TycoonSetup` · `UnlockChoicePanel` · `OreVeinSystem` 정보 줄 잇기) · `ResearchBridgeHullTests` 2.

## M-407. 연구 화면 ⑧ — 해 봄 기록 · 연계 연구 틀 · 연계 효과 · 연계 가지 화면 (2026-11-30, `main` — tycoon과 같은 코드, 에셋 8개는 tycoon)

사용자 결정 (2026-11-30): 해 본 뒤 그 분야가 줄 레벨에 닿을 때 켜짐 (설정 `_experienceWaitsForRow` — 코드 기본 끔, tycoon 에셋만 켬) · 도중에 해 보면 시작 비용 전액 환급 · 냉각 순환 판마다 다르게 (main `LR_CoolingLoop`은 그대로) · 궤도 감시는 예보가 있을 때만 · 비상 연결 유예 중 모두 그대로 + 3D 밝기 깜빡임 + 내부 글 · 해 본 순간 알림.

- 새 파일 `Simulation/ExperienceLog` (기록 키 아홉 — 현장 수리 · 사고 · 요청 · 광맥 · 가지 끊김 · 2단계 탑승 · 승진 · 미니게임 · 드론) · `Interior/InteriorExperienceMarks` · `Simulation/ResearchLinkedBranch` · `UI/ResearchLinkedView` · `UI/PointerHoverRelay` · `Editor/ResearchLinkedDevMenu` · 시험 `ResearchExperienceTests` · `LinkedEffectsTests` · `ResearchLinkedScreenTests`
- `LinkedResearchData` 새 칸 (종류 · 해 봄 키 · 횟수 · 조건 글 · 줄 · 준비 중 · 구간) — 옛 에셋은 모듈 가동형 그대로, `ResearchExpansionConfig` 구간 표, `ResearchExpansionSystem` 해 봄형 규칙 · 알림, `ResearchActions` · 옛 창 `ResearchView` 조건 줄
- 연계 효과: `ResearchEffects` 새 값 (탐광 · 비상 연결 · 자재 회수 · 궤도 감시 · 상담 창구, `ResearchStat` 40 ~ 47 끝에), 비상 연결 = `StationSimulation.IsRunning` (연결 판정은 그대로) · `ModuleView` 깜빡임 · 내부 글, 자재 회수 = `BalanceConfig._demolishRefundCap` (기본 0.9), 상담 창구 = `ResidentRoster.ComplaintOf` · 주민 명단 아이콘
- 새 연구 화면: 줄기 왼쪽 연계 가지 (방패 노드 · 해 봄 알약 · 카드 · 완료 연출), 분야 이름 Lv.2 줄 아래로 (약 20 px)
- main에는 해 봄형 연계 에셋이 없어 **게임 결과 그대로** (기록만 쌓임), 봇 `UseBracketLinked = false`

**확인 (tycoon)**: EditMode 965 통과, 새 화면 연계 가지는 3번 슬롯 녹화 화면으로. main = 67 파일 같은 판이라 그대로 + 8 파일 3-way + 둘 (ResearchEffects = M-127 값 뒤에 ⑧ 묶음 · StationSimulation = M-51 튜토리얼 줄 뒤에 `TickDisconnectGrace`) 손으로 + csc 컴파일. Unity가 다시 저장한 글꼴 · 설정 (main 창을 영상 녹화 때 열어서)도 같이.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `LR_*` 8 에셋 · `ResearchExpansionConfig` 목록 · 구간 표 · `LinkedResearchSetup` · `OreVeinSystem` 탐광 · `SupplyChainSystem` · `SymbolSystem` · `BalanceConfig.asset` 상한 칸 · `LinkedResearchTycoonTests` · `OreVeinTests`.

## M-408. 연구 화면 ⑨ — AutomationSystem · 자동화 줄 · 서사판 자동 수리 (M-125) 합침 · 새 연구 화면이 기본 (2026-11-30, `main` — tycoon과 같은 코드, 자동화 연계 에셋 셋은 tycoon)

사용자 결정 (2026-11-30 오후): 범위 = 자동화 센터 · 정비 공창 둘레 (tycoon 6칸) + AI 중추 가동이면 정거장 전체 · 학습 경로 = 뇌 미로 + 시냅스 둘 다 · **main의 M-125 자동 수리를 ⑨ 규칙으로 합침** · **새 연구 화면을 바로 기본으로**.

- 새 파일 `Simulation/AutomationSystem` (정비 규칙 = 지금 `MaintenanceAutomation` 그대로 · 분류 규칙 칸 2·3 · 자동 수리 규칙, 세이브는 기본값이면 칸 없음) · `Simulation/ResearchAutomationRow` · `UI/AutomationRowView` · `UI/AutomationSettingsCard` (① 칸 카드 = 옛 창 자동화 설정) · 시험 `AutomationSystemTests`
- `ResearchStat` 48 ~ 50 끝에, `ResearchExpansionConfig` `_automationReach` · `_automationHub`, `MaintenanceAutomation.ThresholdFor` 고리, 새 화면 왼쪽 아래 자동화 줄
- **M-125 합침**: `MaintenanceAutomation`의 옛 자동 수리 고리 (`RepairDamaged` · `_toRepair`)를 지우고 `AutoRepair` · `AutoRepairCount` · `AutoRepairActive`는 ⑨ 규칙을 가리킴 (`AutomationSystem.AutoRepairGranted` = 판이 연구 없이 엶 · 정거장 전체). 서사판 `ChapterSystem`의 `AutoRepair = true` · 옛 창 단추 · 세이브 칸 · 운석 알림 글은 그대로 씀.
  - **서사판에서 바뀌는 것**: 자동 수리가 **자원 보호선을 지킴** (예전 = 무시). 예전 그대로가 필요하면 `ChapterSystem.OnAttached`에 `Sim.AutomationRules.AutoRepairKeepsReserve = false;` 한 줄 — **서사판 세션이 정할 일**. 급한 순서는 같음 (같으면 배치 순서로 고정).
- **새 연구 화면이 기본**: `ResearchPanel.UseNewScreen` 키 `research.screen2` · 기본 새 화면 (옛 키 안 읽음 — 옛 창을 골랐던 PC도 새 화면), 설정 "연구 화면 [새 화면 (기본) / 옛 창]", 옛 창은 설정에서 고르면 그대로.
  - **서사판 주의**: 새 화면에는 아직 판 고리 상태 줄 (`IResearchGate.Status`, 예 "기록 조각 N")과 `ShowAutomationRow` · `ShowBridges` 고리가 없음 → 서사판 세션이 인터페이스에 칸을 더할지 정할 일 (지금은 깨지지 않게 손대지 않음).

**확인 (tycoon)**: EditMode 980 통과. main = 21 파일 같은 판 + 5 파일 3-way + `MaintenanceAutomation` (주석 충돌 + M-125 합침 패치) + `ResearchTests` M-125 시험 확인 줄 + csc 컴파일. main 시험 실행은 못 함 (main 창 없음) — 서사판 세션이 돌려 볼 것.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드 (M-125 합침은 main만 — tycoon엔 M-125 없음). tycoon만: `LR_AutoRuleExpansion` · `LR_AutoRepair` · `LR_LearningPath` · `ResearchExpansionConfig` 자동화 칸 · `LinkedResearchSetup` · `LinkedResearchTycoonTests`.

### `narrative` 합칠 때
- [x] 2026-11-30 M-406 ~ M-408 함께 합침 (`ecbc74e7`) · 서사판 Unity EditMode 전체 1016 통과 (main에서 못 돌린 시험)
- [x] `StationSimulation` 충돌: **자동화 규칙 (⑨)을 장 시스템보다 먼저** 붙임 — 옛 이름 `Automation.AutoRepair`는 규칙이 없으면 조용히 무시돼, 장 시스템이 먼저면 캠페인 자동 수리가 꺼진 채였음 (시험 `ChapterTests.Campaign_AutoRepair_GrantedOn_IgnoresReserve`)
- [x] 자동 수리 보호선: 사용자 결정 2026-11-30 = **예전처럼 무시** (`ChapterSystem.OnAttached` 한 줄)
- [x] 새 화면 판 고리: 상태 칩 ("기록 조각 N") · `ShowBridges` 고리 = 공통 대기 13번 `b36355da`, 서사판 = 다리 숨김 (사용자 결정 — 캠페인 연구는 기록 조각 중심). `ShowAutomationRow`는 만들지 않음 (자동화 줄은 서사판에도 그대로 — 옛 창 자동화 단추 자리)

## M-409. 연구 화면 ⑩-1 — 연구 대기열 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-30): 무료 몫 알림 칩은 "시작 가능 N" 줄 대신 · 앞 칸이 자원을 모으면 뒤 칸도 기다림 · 조건 미달은 넣게 두고 돌 때 건너뜀 · 표시 = 노드 배지 + 학습 경로 칸 n/3 + 추적기 줄.

- 새 파일 `Simulation/ResearchQueueRule` (`AutomationSystem` 규칙 끝 — 레벨 · 연계 · 다리, 슬롯이 비면 앞에서부터 시작, 보호선 지킴, 학습 경로 + AI 중추일 때만 돎) · `UI/ResearchQueueUi` · 시험 `ResearchQueueTests` 11
- 무료 몫 = 연구소가 쉬면 알림 칩 (`ResearchExpansionConfig._idleLabNoticeGrade`, **main 기본 −1 = 없음** — 서사판이 쓰려면 값만), 모델 넷 `Queued` 차례 · 카드 [대기열에 넣기 / 빼기]
- 끈 상태 = 결과 · 세이브 그대로 (`Off_SameTimeseries_NoSaveState`)

**확인 (tycoon)**: EditMode 991 통과. main = 굳혀 둔 패치 (`port10.py apply`, 17 파일 같은 판 + `ResearchEffects` 주석 3-way) + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `_idleLabNoticeGrade` = 1 (소형) · `LR_LearningPath` "(준비 중)" 뗌 · `LinkedResearchSetup` · `LinkedResearchTycoonTests`.


## M-410. 연구 화면 ⑨ · ⑩-1 화면 확인 손질 — 설정 카드 · 대기열 배지 · 알림 카드 · 조작 안내 · 한글 줄바꿈 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 답 (2026-11-30 화면 확인 뒤): 자동화 설정 카드 "지저분해 보임 → 간략하고 가시성 좋게" · 대기열 = 배지 + 노드 점선 테 · 알림 = 오른쪽 자원 패널 아래 카드 + 조작 안내가 잘 안 보인다는 평 → 같이 개선 · 한글 낱말 단위 줄바꿈 켜고 전체 점검.

- `AutomationSettingsCard` 다시 짬 (표 꼴, 글자 최소 13 px, 닫힌 규칙 2 · 3 = 한 줄, 높이 327 그대로) · 글 함수 `RuleName` · `ClosedLine` · `FooterText` · `ReserveSub` · `WaitShort` (옛 창이 부르는 `ReserveText` · `WaitText` 그대로)
- 대기열 배지 = 밝은 칩 + 굵은 숫자 (`ResearchQueueUi.Tag` = "1", 글 속 차례는 `Order` = "①") + 담긴 노드 모양 점선 테 (`ResearchNodeGraphic` QueueRing)
- 새 `UI/NoticeCards` · `UI/TextBacking`. `StatusBar.MessageShown` (정적 이벤트) · `CardsTakeOver` — 연구 화면이 열린 동안 아래 알림 줄 대신 자원 창 아래 카드
- `ControlHints.Cap` 흰 글 · 밝은 상자, HUD 안내 줄 17 px + 글 뒤 판
- **`Assets/TextMesh Pro/Resources/TMP Settings.asset` `m_UseModernHangulLineBreakingRules: 1`** — 게임 전체 한글이 낱말 단위로 줄바뀜. 서사판 대사 · 장 소개 글도 줄바꿈 자리가 바뀜 (낱말 가운데서 끊기던 것이 없어짐 — 칸이 좁은 곳은 한 줄이 늘 수 있음, 서사판 화면 확인 몫). 점검으로 고친 곳: 주민 명단 요약 한 줄 다섯 · 정책 효과 `<nobr>`.

**확인 (tycoon)**: EditMode 998 통과, 3번 슬롯 플레이 (설정 카드 · 배지 · 점선 테 · 알림 카드 ×2 · HUD 안내 판 · 주민 명단 · 정책 · 외부 접촉). main = port8 (12 복사 + `PolicyPanel` · `StatusBar` 3-way) + TMP 설정 한 줄 + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드.


## M-411. 연구 화면 ⑩-2 — 다음 위험 예고 (2026-11-30, `main` — tycoon과 같은 코드)

- 새 파일 `Core/CopyableRandom` (System.Random 참조 구현 그대로 — 같은 씨앗 = 같은 수열, 복사본을 굴려도 원래 수열 그대로) · `Interior/InteriorIncidents.Forecast` · 시험 `IncidentForecastTests` 7
- 내부 사고 난수를 `CopyableRandom`으로, 방 순서 · 종류 뽑기를 `InteriorIncidentRules`의 순수 함수로 (`OrderRooms` · `Predict` · `KindWeight` · `FrequentKinds`) — 뽑는 수 · 순서 그대로 (시험 `OrderRooms_SameDrawsAsOldCode` · `Forecast_OnOff_SameIncidentTimeline_PredictsNextSpawn`)
- 무료 몫 "사고 잦음" 칩 (방 상태 화면 `InteriorStatusScreens`) = `ResearchExpansionConfig._incidentNoticeGrade` (**main 기본 −1 = 없음**, 서사판이 쓰려면 값만) · 기준 무게 `_incidentFrequentWeight`
- 연구 몫 = `ResearchStat.IncidentForecast` (사고 대응 훈련) → "다음 사고 {종류} m:ss" 칩. main에는 이 효과를 주는 연계 연구 에셋이 없음 (tycoon `LR_IncidentDrill`) → 화면 그대로
- 개발 메뉴 (`ResearchLinkedDevMenu`): Incident Drill 해 봄 · 다음 사고 10초 뒤 · 예고 로그
- 끈 상태 = 결과 · 세이브 그대로 (`Off_SameTimeseries_NoSaveState`)

**확인 (tycoon)**: EditMode 998 통과. main = port8 (12 복사 + `ResearchCategoryData` · `ResearchEffects` 3-way) + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `LR_IncidentDrill` "(준비 중)" 뗌 · `_incidentNoticeGrade` = 2 (중형) · `LinkedResearchSetup` · `LinkedResearchTycoonTests`.


## M-412. 알림 카드 = 평소 화면도 · 조작 안내 가시성 2차 · 기본 모듈 14종 건설 칸 그림 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 (2026-11-30): 평소 화면 알림도 자원 창 아래 카드로 · "조작 안내가 잘 안 보인다더라" · "늦게 만든 기본 모듈들 건설 칸에 그림이 없음".

- 새 `UI/HudNotices` (연구 창 `ResearchPanel`이 시작할 때 만듦): 상태 표시줄 알림을 늘 오른쪽 자원 창 아래 카드로 — **아래 가운데 알림 줄은 이제 안 뜸** (`StatusBar.CardsTakeOver` = 카드 담당이 있으면). 연구 화면은 바닥만 정함 (`HudNotices.BottomOverride`). 서사판 장 소개 · 대사 화면은 따로라 그대로, 서사판 알림 (`ShowMessage`를 거치는 것)은 모두 카드로 감.
- 조작 안내: HUD 안내 18 px · 접힌 줄 "[H] 조작 안내 보기" (전 85 % 회색) · 묶음 안내 키 칸 꼴 · 글 뒤 판 진하게 + 둥근 틀 (`HoloUi.SharedButton`) · "`" 키 칸 = "~" (`ControlHints.CapLabel`)
- 썸네일 14 (`Art/UI/Thumbs/TH_*` — 관리국 · 통신 중계소 · 상업 · 연결 허브 · 데이터 센터 · 여객 도킹 포트 · 단백질 배양실 · 검역소 · 방사선 대피소 · 방열판 · 학교 · 센서 배열 · 구조 프레임 · 물 추출기) + `MD_*` `_icon` (`MD_Radiator`는 tycoon 방사선 칸 충돌 → main 칸 그대로 · 아이콘만) · 메뉴 SpaceStation/UI/Build Missing Module Thumbnails · 시험 `ModuleIconTests` (모델 있는 모듈은 모두 그림 — main도 빈 것 없음)
- `Scenes/Main.unity`는 tycoon의 레이아웃 재계산 변경이라 옮기지 않음.

**확인 (tycoon)**: EditMode 999 통과, 3번 슬롯 플레이. main = port8 (복사 + 3-way, 충돌 둘 = 위) + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드.


## M-413. 조작 안내 C안 — 진한 판 + 밝은 테두리 + 밝은 키 칸 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 (2026-11-30): "내부에 들어가면 모듈 색 때문에 또 안 보일 것" → 비교 그림 셋 중 C안.

- `ControlHints.Key` (링크 "key" + 어두운 굵은 글) — **`TextBacking` 키 칸 모드 판이 붙은 글에만** (판이 없으면 어두운 글만 남음). `ControlHints.Line`은 이제 `Key`를 씀 → `Line`을 부르는 곳은 상태 표시줄 · 1인칭 내부 안내 둘 (둘 다 판 붙임). 서사판이 `Line`을 다른 글에 쓰면 그 글에도 `TextBacking.Attach(label, keycaps: true)`.
- `TextBacking` keycaps 모드: 꽉 찬 단색 판 (0.94) + `Outline` 테두리 + 링크 자리마다 밝은 키 칸 (판의 자식 = 판 위 · 글 뒤)
- 1인칭 내부 안내 글 = 회색 → 밝은 글 + 판 (`InteriorMode`), 연구 화면 안내 키 묶음 (↑↓←→ · WASD 한 칸씩)
- 카드 · 단추 속 키 (`ControlHints.Cap`)는 그대로.

**확인 (tycoon)**: EditMode 999 통과, 바깥 HUD · 바이오스피어 계단 위 화면. main = port8 (4 복사 + `StatusBar` 3-way) + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드.


## M-414. 알림 카드 위에 올 칸 등록 — 캠페인 장 카드 아래로 이어 붙임 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-30): 서사판 장 카드 (`ChapterView`, 정거장 패널 바로 아래 · 폭 430)와 M-412 알림 카드가 같은 자리에 겹침 → **장 카드 아래로 이어 붙임** (오른쪽 세로 줄 = 정거장 패널 → 장 카드 → 알림 카드, 자리가 모자라면 보이는 알림 수가 줄어듦 · 최소 1장).

- `HudNotices.RegisterAbove(RectTransform)` / `UnregisterAbove` — 자원 창과 같은 세로 줄 (가로로 겹침) · 자원 창 아래에 있는 칸 가운데 가장 낮은 아래 끝 밑으로 쌓음. 꺼졌거나 CanvasGroup 알파 0 (결과 창이 HUD를 투명하게 할 때)인 칸은 셈하지 않음. 등록이 없으면 지금 그대로 (타이쿤 · main).
- 순수 계산 `HudNotices.StackTop` · 시험 `HudNoticesTests` 3.

### `narrative` 합칠 때 (서사판 세션 몫 — 한 줄씩)
- [x] `ChapterView.BuildCard()` 끝에 `HudNotices.RegisterAbove(_card);` (장 카드 = 그 CanvasGroup가 붙은 `_card`), `OnDestroy`에 `HudNotices.UnregisterAbove(_card);` → 3장 지점 등에서 알림 (예: 저장 불러옴)이 장 카드 아래에 뜨는지 확인. 장 카드 오른쪽 아래 버튼 · 안내가 있으면 그 칸도 같은 방법으로 등록.
  - 2026-11-30 서사판: 두 줄 넣음. 플레이 확인 메뉴 4 (3장 위기 15초 전)에서 위기 시작 알림 카드 ("대이주: 토끼 6명 · 0:20 뒤 도착")가 장 카드 바로 아래에 붙음 (겹치지 않음). '바로 맞이하기' 단추는 장 카드 안이라 따로 등록 안 함 · 오른쪽 위에 붙는 서사판 칸은 장 카드 하나뿐. 시험 17 (HudNotices · 장 · 글꼴) 통과

**확인 (tycoon)**: 시험 15 통과 (HudNoticesTests · ModuleIconTests · ResearchQueueTests). main = port8 (3 복사) + csc 컴파일.


## M-415. 연구 화면 ⑩-3 — 수리 자동 우선순위 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-30, 모두 추천안): 확산 임박 = 파괴까지 남은 시간 · 규칙 고르는 곳 = 연구 카드 + HUD 목록 머리 · 목록은 눌러서 펼침 · 우선 수리 (R · [우선])는 규칙이 있어도 맨 앞 고정.

- 새 파일 `Simulation/RepairPriority` (규칙 셋 = 확산 임박 · 코어 가까움 · 거주 먼저, 무료 목록 판정) · `UI/RepairPriorityUi` · `UI/DamageListView` (왼쪽 위 파손 칩 → 펼친 목록, 연구 추적기 아래 · `TrackerHeight`에 들어감) · 시험 `RepairPriorityTests` 8
- `ResearchStat.RepairPriorityRules` = **51** (끝에 덧붙임 — main 열거도 51), `DamageSystem` 대기열 줄 세우기 (규칙 없음 = 들어온 순서 그대로 · 우선 수리 고정 `Pinned` · 세이브 칸은 규칙이 기본이고 고정이 없으면 없음), `AutomationSystem` 자동 수리 순서가 규칙을 따름
- 무료 몫 등급 = `ResearchExpansionConfig._repairListGrade` (**main 기본 −1 = 없음**, 서사판이 쓰려면 값만). 연구 몫 = main에 이 효과를 주는 연계 에셋 없음 (tycoon `LR_RepairOrder`) → 화면 · 결과 그대로
- 개발 메뉴: Damage: Break 3 Modules · Repair Order: Mark Experience
- 끈 상태 = 결과 · 세이브 그대로 (`Off_SameTimeseries_NoSaveState` · `AutoRepairSort_OffKey_SameAsOldComparison`)

**확인 (tycoon)**: EditMode 1011 통과, 3번 슬롯 플레이 (칩 · 목록 · [수리] · 수리 순서 카드). main = port8 (17 복사 + `ResearchCategoryData` · `ResearchEffects` 3-way) + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `LR_RepairOrder` · `_repairListGrade` = 2 (중형) · `LinkedResearchSetup.FeatureDefs` · `LinkedResearchTycoonTests`.


## M-416. 연구 화면 ⑩-4 — 전력 배분 우선순위 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-30, 모두 추천안): 카드에서 "차례대로 끄기"를 골라야 돎 (기본 = 지금 고르게 낮춤) · 끄지 않음 = 코어 · 발전 · 배터리 · 생명 유지 (산소 · 물 · 식량 생산) · 기본 차례 = 산업 → 방어 → 생활 → 생산 · 부하 분산 미리 끄기 = 차례대로 끄기를 고른 판에서만.

- 새 파일 `Simulation/PowerPriority` (순수 판정 — 끄기 · 다시 켜기 · 예측) · `Simulation/PowerPrioritySystem` · `UI/PowerPriorityUi` · `UI/PowerPriorityCard` (자원 창 전력 줄 · 경고 칩을 누르면 자원 창 왼쪽 카드, 꽉 찬 단색 바탕 · 폭 388) · 시험 `PowerPriorityTests` 13
- `ResourceSimulation` 자원 틱 고리 (꺼짐 = 부르지 않음), `StationModuleStats` · `StationSimulation` (꺼진 모듈 = 전력 · 생산 · 소비 · 슬롯 0, 연결 · 수용 · 저장 그대로), `ModuleView` (기존 멈춤 모습), `SelectionActionsPanel` 정보 창 "꺼짐 · 전력 배분", `ResourcePanel` 칩 "끔 N"
- 무료 몫 등급 = `ResearchExpansionConfig._powerOrderGrade` (**main 기본 −1 = 없음**). 연구 몫 = ⑦ 부하 분산 1차 `PowerPriorityAuto` (20초 앞 예측으로 미리 끔, 배터리 10 % 남김) — 서사판은 다리를 숨겨 (M-408 뒤 서사판 몫) 그대로
- `BR_LoadBalancing` 1차 글 "배전 범위 3 → 4칸 · 끄는 순서 자동" ("(준비 중)" 뗌, `BridgeResearchSetup` 같은 글)
- 끈 상태 = 결과 · 세이브 그대로 (`Off_SameTimeseries_NoSaveState`, 세이브 칸 `power-priority`는 고른 판만)

**확인 (tycoon)**: EditMode 1024 통과, 3번 슬롯 플레이 (카드 · 차례대로 끄기 → 부족 때 산업 21 · 방어 5 꺼짐 · 다시 차오름). main = port8 (17 복사 + 4 3-way, 충돌 0) + `BR_LoadBalancing` (main 판 = 바꾸기 전 판) + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `_powerOrderGrade` = 2 (중형) · `LinkedResearchSetup` · `LinkedResearchTycoonTests`.


## M-417. 연구 화면 ⑩-5 — 이민선 예보 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-30, 모두 추천안): 자리 = 자원 창 인구 줄 끝 · 더 일찍 = 도착 30초 전 알림 카드 · 어긋나면 "지금 그대로면" 예보 (결과 그대로) · 못 내리면 "▲ 2/4명" + 경고 카드.

- 새 파일 `Simulation/ImmigrationForecast` · `UI/ImmigrationForecastUi` · 시험 `ImmigrationForecastTests` 5
- `ResearchStat.ImmigrationForecast` = **52** (끝에 덧붙임 — main 열거도 52), `ImmigrationSystem` (main의 `IArrivalSchedule` 그대로 3-way) · `ResidentRoster` 명단 난수 = `CopyableRandom` (씨앗 없음 = System.Random()과 같은 수열, 봇은 `ResidentRandom01` 그대로) → 복사본으로 새 주민 특성을 미리 굴림 (결과 · 세이브 그대로)
- 무료 몫 등급 = `ResearchExpansionConfig._immigrationForecastGrade` (**main 기본 −1 = 없음**), 알림 초 `_immigrationNoticeSeconds`. 연구 몫 = tycoon `LR_OnTimeService` (main에 없음 → 화면 그대로). 서사판 도착 일정 (`IArrivalSchedule`)을 쓰는 판에서 예보가 맞는지는 서사판 확인 몫.
- 개발 메뉴: On-Time Service: Mark Experience · Immigration: Next Ship In 35 Seconds · Immigration: Log Forecast

**확인 (tycoon)**: EditMode 1029 통과, 3번 슬롯 플레이 (인구 줄 끝 "0:35 · ▲ 0/4명"). main = port8 (12 복사 + 5 3-way, 충돌 0) + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `LR_OnTimeService` · `_immigrationForecastGrade` = 4 (도시) · `LinkedResearchSetup` · `LinkedResearchTycoonTests`.


## M-418. 연구 화면 ⑩-6 — 원격 현장 수리 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-30, 모두 추천안): 단추 = 정보 창 수리 줄 아래 · 다시 쓰기 = 게임 시간 · 키 없음 (단추만) · 원격은 해 봄으로 세지 않음.

- 새 파일 `Simulation/RemoteRepairSystem` · `UI/RemoteRepairUi` · 시험 `RemoteFieldRepairTests` 5
- `ResearchStat.RemoteFieldRepair` (45, ⑧부터 있음) → `StationSimulation.TryRemoteFieldRepair` = 1인칭 현장 수리 완료와 같은 함수 (수리비 × 현장 비율 · 무료 수리권 · 바로 복구), `StationRepairs` 해 봄 기록 인자 (기본 = 지금 그대로), 다시 쓰기 `ResearchExpansionConfig._remoteRepairCooldown` 90초, 세이브 칸 `remote-repair`는 기다리는 중일 때만
- `SelectionActionsPanel` 수리 줄 아래 한 줄 (실행할 때 코드로 만듦 — 씬 작업 없음), `ResearchNodeCard` 현장 교범 카드 두 줄. main에는 현장 교범 연계 에셋이 없어 (tycoon `LR_FieldManual`) 화면 그대로.

**확인 (tycoon)**: EditMode 1034 통과, 3번 슬롯 플레이 (정보 창 [원격 현장 수리 · 비용 · 바로 복구]). main = port8 (11 복사 + 3 3-way, 충돌 0) + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `LR_FieldManual` "(준비 중)" 뗌 · `_remoteRepairCooldown` 값 · `LinkedResearchSetup` · `LinkedResearchTycoonTests`.


## M-419. 연구 화면 ⑩-7 — 방어 목표 우선순위 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-30): 운석 쪽은 차례만 (격추 확률 그대로) · 큰 것 먼저 = 방패 발생기 → 함교 · 기함 파츠 = 주포 → 방패 → 격납고 → 엔진 → 함교 · 노림 표시 = 정보 창 + 습격 창 줄 **+ 3D 조준 테 (다음 M에서)**.

- 새 파일 `Simulation/DefensePriority` · `Simulation/DefensePrioritySystem` · `UI/DefensePriorityUi` · 시험 `DefensePriorityTests` 6
- `ResearchStat.DefensePriorityRules` = **53** (main 열거도 53), `RaidFleetSystem` 반격 대상 (규칙 없음 = 옛 길 · 난수 순서 그대로) · `StationMeteors` · `DefenseSystem` 튕김 · 격벽 차례, `SelectionActionsPanel` · `RaidFleetPanel` "노림" 줄, 무료 몫 등급 `_defenseTargetGrade` (**main 기본 −1 = 없음**). main에는 요격 교범 에셋이 없어 (tycoon `LR_InterceptManual`) 규칙 그대로.

**확인 (tycoon)**: EditMode 1040 통과, 3번 슬롯 플레이 (기함 습격 → 습격 창 · 포탑 정보 창 노림 줄). main = port8 (18 복사 + 4 3-way, 충돌 0) + csc 컴파일.

### `tycoon` 합칠 때
- [x] 2026-11-30 같은 코드. tycoon만: `LR_InterceptManual` · `_defenseTargetGrade` = 6 (대륙) · `LinkedResearchSetup` · `LinkedResearchTycoonTests`.


## M-420. 연구 화면 ⑩-7 후속 — 3D 조준 테 (2026-11-30, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-30): 노림 표시에 3D 조준 테 · 기본 기함 (파츠 무작위) = 살아 있는 파츠마다 옅은 작은 테 · 반격할 포탑 없음 = 테 숨김 + 습격 창 · 포탑 정보 창 "반격할 포탑 없음".

- `Building/RaidFleetView` 조준 테 (빌보드 고리 · 호 넷 · 돎 · 밝기 숨쉬기 — 기존 `_flashMaterial` + MaterialPropertyBlock, 새 셰이더 · 에셋 · 씬 변경 없음, 바깥 궤도 카메라에서만), 대상 = `RingTargetsFor` = 노림 줄과 같음, `DefensePriority.CanCounter` · `TurretCount`, `DefensePriorityUi` 두 줄 글, 개발 메뉴 로그. 무료 몫 등급 (`_defenseTargetGrade`, main 기본 −1) 전이면 테 없음 → main 화면 그대로.

**확인 (tycoon)**: EditMode 1041 통과 (DefensePriorityTests 7). main = port8 (5 복사, 모두 같은 판) + csc 컴파일. 테 크기 · 굵기 · 밝기 화면 확인은 남음.

## M-421. 연구 화면 ⑩-8 — 명소 등록 · 정거장 행사 + 고른 모듈 정보 글 줄바꿈 (2026-12-01, `main` — tycoon과 같은 코드)

사용자 결정 (2026-11-30): 연구 둘로 나눔 (명소 등록 = 해 봄형 · 탄 탈것 종류마다 이민선 승객 +1 / 정거장 행사 = 문화 센터 계통 모듈 가동형 · 명소 등록 뒤), 명소 = 드론 정비창 · 요새 포대, 행사 중 예보가 뜨면 바로 끝, 바깥 연출 = 있는 불꽃 · 드론 쇼를 세게 (소리 없음).

- 새 `ResearchStat` 둘 (끝에 덧붙임): `StationEvents` = 54 · `ImmigrantPerRide` = 55. 새 파일 `Simulation/LandmarkEventSystem` (판정 · 명령 · 틱 · 세이브 + 탈것 기록 · 승객) · `UI/LandmarkEventUi` · 시험 `LandmarkEventTests` 10.
- 연계 연구 공통 칸 둘: `LinkedResearchData._lineModules` (계통 — 이 중 하나가 가동이면 가동으로 셈) · `_afterLinked` (선행 — 끝나기 전 = `PreviousTierMissing` · 대기열은 조건 기다림). 옛 에셋은 둘 다 비어 있어 판정 그대로.
- 탈것 기록: 탑승 순간 `InteriorMode`가 그 방 모듈을 `ride:2:<모듈 에셋 이름>` 키로 남김 (명소 등록 연구가 있는 판에서만). 승객 + = `ImmigrationSystem.PassengersFor` 끝에 정수로 (예보 ⑩-5와 실제 도착이 같은 값).
- 정보 창: 명소 정보 창 수리 줄 아래 (파손이면 원격 현장 수리 줄 아래) [정거장 행사 열기] 한 줄, 행사 중 = 상태 줄 + 흐린 단추, 쉬는 명소 = 가동률 · 생산 · 수리 슬롯 0. 연출 = `FireworkFx.Festival` · `DroneShowFx.Festival` (켜고 끄기 = `StationController`, 새 셰이더 · 에셋 없음).
- **고른 모듈 정보 글 줄바꿈** (`SelectionActionsPanel` 시작 때 `_title` = 줄바꿈): 화면 확인에서 ⑩-4 "꺼짐 · 전력 배분 (… 다시 켜져요)" 줄이 창 오른쪽 밖으로 넘쳐 자원 창을 덮었음. 세로 레이아웃 그룹이 글 높이를 정하므로 긴 줄은 두 줄 + 창이 아래로 늘어남 (장갑 파손 · 비상 연결 같은 옛 긴 줄도 함께). 서사판 화면에도 같은 효과.
- main = 판 데이터 (`ResearchExpansionConfig` 명소 목록 · 연계 에셋)가 없어 명소 등록 · 정거장 행사가 꺼진 채 → 결과 · 세이브 · 봇 그대로 (끈 상태 시험 `Off_SameTimeseries_NoSaveState`).

**확인 (tycoon 72786785)**: EditMode 1052 통과. 3번 슬롯 화면 확인 (연구 카드 둘 · 행사 단추 · 행사 중 상태 · 드론 쇼 세게 · 이민선 승객 "(명소 +N)"). 화면 확인에서 정거장 행사 줄을 5로 고정 (tycoon 메뉴 데이터만 — main 영향 없음). main = port18 (고친 공통 24 + 새 3, 3-way 6) + csc 컴파일 (main_rt · Editor · Tests 오류 0).

## M-422. ⑩ 화면 확인 답 반영 — 연구 카드 · 건설 바 · 탭 진한 판, 조준 테 조준점, "해 봄" → "체험" (2026-12-01, `main` — tycoon과 같은 코드)

사용자 결정 (2026-12-01, ⑩-8 화면 확인 뒤): 연구 화면 카드 = 꽉 찬 진한 바탕 · 조준 테 = "크기를 줄이더라도 조준점을 가져가야 하는 위치를 알려주는 느낌으로" 굵고 밝게 · 기함 실드가 아래 UI를 덮은 듯 보인 것 = 건설 바 · 탭만 진하게 · "해 봄" 표기가 어색 → "체험 완료" 식으로.

- `UI/ResearchNodeCard` `AddSolidBack`: 고정 · 안내 카드 틀 안쪽 (8 px 들임)에 단색 판 (틀 선 아래) — 테크 틀 채움 그림 가운데가 반투명이라 카드 아래 노드 표시가 글 위로 비쳤음.
- 새 `UI/SolidBacking` (대상 단추의 형제 판 — 바로 앞 순서라 대상 뒤에 그려짐, 자리 · 크기를 따라감, 레이아웃 그룹에서 빠짐) + `UI/BuildMenu` `AddSolidBacks` (바 안쪽 맨 앞 진한 판 · 탭마다 뒤 판). HUD는 화면 덮개라 그리는 순서는 맞았고, 건설 바 바탕 (알파 0.82) · 홀로 단추 그림이 반투명해 밝은 3D가 비쳤던 것. 고른 탭의 밝은 채움은 판 위에 그대로. 나머지 HUD 판 (자원 창 · 추적기 칩 · 알림 카드)은 그대로 (사용자 고른 범위). **서사판 화면에도 같은 효과.**
- `Building/RaidFleetView` 조준 테: 반지름 = 대상 구 × `RingReach` 0.55 (전 1.08) · 화면 하한 4.5 % (옅은 테 3 %) · 굵기 반지름 14 % (전 6 %) · 밝기 × `RingBoost` 1.4 · 숨쉬기 바닥 0.6 · 호 가운데마다 안쪽 눈금 넷 (`RingTickLength`). 몸체 위에 그리기는 안 함.
- 연계 연구 화면 글 "해 봄" → "체험": 체험 완료 · 체험 n/m · 체험형 · "직접 체험하면 무료로 켜짐" · 알림 "체험 완료: ○○ 켜짐" / "체험 완료: ○○ · 분야 Lv.N에 닿으면 켜짐" (`ResearchExpansionSystem` · `ResearchActions` · `ResearchNodeCard` · `ResearchNodeGraphic` 범례 · 옛 창 `ResearchView`). 코드 이름 · 주석 · 개발 메뉴 로그는 그대로. 시험 3개 파일 기대 글 함께 (`LinkedEffectsTests` — 켜짐 알림과 대기 알림이 둘 다 "체험 완료:"로 시작해 "닿으면"으로 가름). **서사판이 "해 봄" 글을 따로 쓰는 곳이 있으면 맞출 것.**

**확인 (tycoon b17c0550)**: EditMode 1052 통과. 3번 슬롯 화면 확인 (정거장 행사 카드 "조건" 줄 깨끗 · 조준 테 작은 조준점 · 기함 실드 앞 건설 바 · 탭 안 비침). main = port8 (복사 10 · 3-way 2 · 충돌 0) + csc 컴파일 (main_rt · Editor · Tests 오류 0).

### `narrative` 합칠 때 (M-415 ~ M-422)
- [x] 2026-12-01 서사판에 합침 (충돌 0). 서사판 몫 확인:
  - M-417 이민선 예보: 서사판은 `_immigrationForecastGrade`가 없음 (= −1) · 정시 운행 연계 에셋 없음 → 예보 · 도착 전 알림이 꺼진 채 (3장 방주선 `IArrivalSchedule`과 맞출 화면 없음). 서사판에서 켜려면 그때 3장 방주선 일정과 맞는지 확인.
  - M-422 "해 봄" → "체험": 서사판 전용 코드 · 데이터에 "해 봄" 화면 글 없음 (남은 "해 봄"은 공통 코드의 주석 · 툴팁 · 개발 메뉴 로그 · 시험 메시지).
  - M-415 · M-416 · M-418 ~ M-421 무료 몫 등급 = 서사판도 없음 (−1) · 다리는 판 고리가 숨김 (M-430) → 서사판 화면 · 결과 그대로. M-421 정보 글 줄바꿈 · M-422 건설 바 진한 판은 서사판 화면에도 같이.
  - 서사판 EditMode 1089 통과.


## M-423. 레시피 공개 레벨 시험 — 같은 분야 자료가 여럿이면 가장 높은 레벨 (2026-12-01, `main` — narrative 1f4d1976 '공통 대기'에서 옮김)

**main에 넣은 것**

- `SynthesisTests.RecipeAssets_RevealLevelIsReachable` (M-390 시험) 한 줄: 분야별 최대 레벨을 에셋마다 덮어쓰던 것을 가장 높은 값으로. 서사판 기록 연구 (4갈래 · 4레벨)가 기본 분야 번호를 같이 써서, 에셋 읽는 순서에 따라 최대 Lv4로 보여 실패했음.
- main은 기록 연구가 없어 결과 같음.

### `tycoon` 합칠 때
- [ ] 없음 (EditMode에서 같은 시험 통과만)

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (1f4d1976) — 2026-12-01 main 합침

## M-424. 종족 기술 통로 '요격 눈' — `ResidentTrait.Spotter` · 포탑 격추 배율 (2026-12-01, `main` — narrative 8c84aa96 '공통 대기'에서 옮김)

**main에 넣은 것**

- `ResidentTrait` 끝에 `Spotter` (개인 특성 정의 없음 — 손재주 · 방열 · 달램과 같은 종족 기술 통로)
- `ResearchEffects.TraitInterceptMultiplier` (기본 1) → `TurretInterceptMultiplier`에 곱함 (상한 `TurretMaxIntercept` 그대로) · `StationSimulation.ApplyResidentEffects` 한 줄
- 시험 `DefenseTests.Turret_SpotterMultiplier_RaisesIntercept_CapStays`
- narrative 커밋의 `Data/SpeciesData.cs` 한 줄 (기술 이름 '격추 확률')은 main에 그 파일이 없어 (서사판 종족) 빼고 옮김

### `tycoon` 합칠 때
- [ ] 쓰는 판이 없으면 배율 1 = 결과 그대로 (봇 기준선 같음)
- [ ] `ResidentTrait`에 값을 더할 때는 `Spotter` 뒤에 (에셋은 번호로 저장)

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (8c84aa96, 서사판 고양이 종족 기술) — 2026-12-01 main 합침

## M-425. 판이 정하는 '빈 정거장' 고리 — `GameSession.EmptyStationAllowed` (2026-12-01, `main` — narrative 6e502716 '공통 대기'에서 옮김)

**main에 넣은 것**

- `GameSession.EmptyStationAllowed` (`Func<bool>`, null = 예전 그대로) · `AllowsEmptyStation`: 허락하는 동안 인구 0은 게임 오버가 아님
- `StationSimulation.EvaluateFailure` 앞 두 줄: 허락된 빈 정거장 (인구 0)이면 실패 시계 (산소 · 만족도 · 코어 붕괴)를 멈춤
- 시험 `ProgressionTests.GameSession_EmptyStationAllowed_NoPopulationGameOver`

### `tycoon` 합칠 때
- [ ] 없음 (붙이지 않으면 예전 그대로 — 인구 0 = 게임 오버)

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (6e502716, 7장 위기 '홀로 남은 AI') — 2026-12-01 main 합침

## M-426. 새 시스템 안내 카드 — 시간을 잠근 창이 떠 있는 동안 기다림 (2026-12-01, `main` — narrative f29f7de5 '공통 대기'에서 옮김, M-393 후속)

**main에 넣은 것**

- `SystemIntroCards.Blocked`: 연구 화면 · 내부 말고도 `SimulationClock.InputLocked` (일시정지 메뉴 · 게임 결과 · 장 결과 창 · 연출)인 동안 숨기고 기다림 — 서사판 7장 플레이 확인에서 '열 관리' 카드가 장 결과 창 · 마지막 화면 위에 겹쳤음

### `tycoon` 합칠 때
- [ ] 일시정지 메뉴 · 게임 결과 창이 떠 있는 동안 안내 카드가 기다렸다가 닫힌 뒤 뜨는지 (화면 확인 한 번)

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (f29f7de5) — 2026-12-01 main 합침

## M-427. 내부 둘러보기 연출 고리 · 불러오는 동안 게임 오버 판정 안 함 (2026-12-01, `main` — narrative 3e2181b7 '공통 대기'에서 옮김)

**main에 넣은 것**

- `InteriorMode.Tour(방 목록, 방마다 초, 멈춤)` · `Touring`: 조작 없이 정한 방들을 1인칭으로 지나감 (들어가기 화면 · 안내 · 방 제목 · 지도 · Esc 나가기 없음, 끝나면 잠금 · 시점을 부르기 전 그대로). 도전 과제 '들어감'에 세지 않고, 나온 뒤 마지막 방을 선택하지 않음 (서사판 14-7 '홀로 남은 코어' 엔딩 컷이 씀)
- `StationStateSerializer.Restore`: 복원하는 동안 `Session.NoGameOver`를 켜고 다 복원한 뒤 마지막 `Tick(0)`에서 판정 — 주민 0명으로 끝난 판을 불러오면 빈 정거장을 허락하는 장 기록이 복원되기 전에 '인구 0' 게임 오버가 났음. 빈 정거장을 허락하지 않는 판은 예전처럼 게임 오버 (시험은 서사판 `ChapterSevenTests` — 장 데이터가 있어야 해서 main에는 옮기지 않음)

### `tycoon` 합칠 때
- [ ] `Tour`는 부르지 않으면 예전 그대로 (엔드리스는 안 써도 됨)
- [ ] 불러오기 시험 (`SaveTests` 등) 통과 확인 — 게임 오버 판정이 복원 중간이 아니라 `Restore` 끝 `Tick(0)`에서

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (3e2181b7) — 2026-12-01 main 합침

## M-428. 내부 '정전' 조명 모드 (2026-12-01, `main` — narrative 673b7960 '공통 대기'에서 옮김)

**main에 넣은 것**

- `RoomLightMode.Blackout` · `InteriorMoodTuning.BlackoutBelow` (씬 값, 기본 0 = 쓰지 않음): 전력 효율이 이 값보다 낮으면 방 조명 꺼짐 · 붉은 비상등 맥박 · 경보음 (`InteriorAtmosphere.IsAlarm` · `SetEmergency` 색 · `PulseBlackout`)
- 파손 방은 파손 연출이 먼저, 비활성 방은 호박색 비상등 그대로
- 시험 `InteriorMoodTests` 2

### `tycoon` 합칠 때
- [ ] 기본 0이라 엔드리스 씬은 예전 그대로 — 쓰려면 씬 `InteriorMoodTuning.BlackoutBelow`에 값 (서사판 = 0.4)

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (673b7960, 14-7b '정전의 밤' — 서사판 씬 0.4) — 2026-12-01 main 합침

## M-429. 내부 템플릿 조립을 다른 편집기 코드에서 부르게 (2026-12-01, `main` — narrative 040bd4a2 '공통 대기'에서 옮김)

**main에 넣은 것**

- `InteriorTemplateBuilder`: `Build` · `OneCellSockets` · `LightSpec` · `OrbitSpec` · `F` · `Socket`을 internal로 (같은 편집기 어셈블리에서만)
- `Build(…, modulePath)`: 모듈 데이터가 `Data/Modules` 밖에 있을 때 그 경로 (서사판 추모관 = `Data/Chapters`), 없으면 예전과 같음 — 동작 변화 없음

### `tycoon` 합칠 때
- [ ] 없음

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (040bd4a2, 14-7c 추모관 내부) — 2026-12-01 main 합침

## M-430. 새 연구 화면에 판 고리 상태 칩 · 판 고리가 통합 연구 (다리)를 숨김 (2026-12-01, `main` — narrative b36355da '공통 대기'에서 옮김, M-408 메모 채움)

**main에 넣은 것**

- 연구 칩 줄 (`ResearchChipRow`, `MaxChips` 4): 판 고리 상태 (`IResearchGate.Status`, 서사판 "기록 조각 N")가 있으면 포인트 앞에 칩 하나 (이름 없는 칩 = 값만)
- `IResearchGate.ShowBridges` · `ResearchSystem.ShowBridges`: false면 `ResearchExpansionSystem.Bridges` = 빈 목록 · `CanStart` = Unknown (화면 · 셈 · 봇이 모두 목록을 봄). 고리가 없으면 늘 보임 = 타이쿤 · 봇 그대로
- 시험 `ResearchTests.Gate_HidesBridges` · `ResearchBridgeTests.Gate_HidesBridges_EmptyList_CannotStart` (FakeGate에 칸 더함)
- 빈 다리 자리 (점선 마름모 · 지나는 레시피 그림)는 화면 틀이라 남음 (서사판 사용자 결정 2026-11-30 "그대로 둠")

### `tycoon` 합칠 때
- [ ] `IResearchGate`를 구현한 다른 클래스가 있으면 `ShowBridges` 한 줄 (main에는 시험 FakeGate뿐)
- [ ] 연구 칩 줄이 넷까지 — 타이쿤은 판 고리가 없어 칩 수 그대로

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (b36355da · 서사판 몫 f9396f6e `RecordArchiveSystem.ShowBridges` = false) — 2026-12-01 main 합침

## M-431. 서사판 공통 대기 옮김 기록 (2026-12-01, `main`)

- MERGE_PENDING 6 ~ 13번 → M-423 ~ M-430 (cherry-pick 8, 충돌 1 = `SpeciesData.cs` (서사판 전용 파일)를 뺌)
- MERGE_NOTES M-364 · M-365 · M-367 ~ M-371의 `narrative 합칠 때` 칸 체크 (2026-11-30 서사판 씬에 Setup Branch Button · Setup Tags · Setup Stage Incidents — M-364의 4장 칸 제한 확인만 남음)
- SPLIT 6번 고리 줄 다섯 (요격 눈 · 빈 정거장 · 둘러보기 · 정전 · 판 고리 다리 숨김)
- BALANCE: 새 공통 값 없음 (요격 눈 배율 값 = 서사판 종족 데이터, 정전 기준 = 씬 값 기본 0)

**확인**: main 워크트리 스크립트를 이 PC Unity의 컴파일 명령 (rsp)으로 — 게임 467 · 편집기 71 · 시험 128 파일, 세 어셈블리 오류 0. 같은 코드의 시험은 서사판에서 EditMode 1089 통과. main에서 Unity 시험 · 봇은 못 돌림 (이 PC Unity = narrative) → 엔드리스 PC가 받을 때 EditMode · 봇 기준선 확인 (위 각 항목 `tycoon` 합칠 때).

## M-432. 봇 측정 도구 — 다리 구매 스위치 · 요약에 연계 연구 · 다리 단계 한 줄 (2026-12-01, `main` — tycoon c59d32c9와 같은 내용)

- `BalanceBot.UseBridges` (기본 false = 기준선 그대로): 두 분야가 단계 레벨에 닿고 일반 슬롯이 비면 다리 다음 단계를 삼 (레벨 연구와 같은 비용 · 전력 보호선, 결정마다 하나).
- 한 판 결과에 끝 연계 연구 완료 (그중 체험형) · 다리 단계 합 · 봇이 시작한 연계 · 다리 수 → summary.txt 한 줄 "연구 화면 (끝): …" (연구 확장이 없거나 0이면 줄 없음, timeseries · summary.csv 그대로).
- main판은 측정 도구 모양이 달라 (이어 재기 `_carry` · tycoon 전용 광맥 · 공급 칸 없음) 손으로 같은 내용만 넣음 (`BalanceBotExpansion`은 3-way 그대로).
- 측정 결과는 tycoon BALANCE 55번: 연구 화면 작업 직전 커밋 (bd706ef1)과 지금 코드 (체험형 연계 뺌 · 봇이 구간 연계 · 다리 안 삼)의 120분 × 12판 timeseries가 바이트 같음 = 연구 화면 ① ~ ⑩ 코드는 안 쓰면 결과 그대로. **서사판 봇 기준선도 같은 이유로 그대로일 것** (서사판 측정은 서사판 세션 몫).

## M-433. 연구 화면 ⑪-1 — 남은 연계 연구 넷 (전문가 조합 · 항로 개설 · 방어 편대 · 근접 방어 준비 중) (2026-12-01, `main` — tycoon 4b9e4ece와 같은 코드)

설계 2-3 표 그대로 (정할 것은 답 기다림 — 지금 코드 = 각 A).

- 새 `ResearchStat` 둘 (끝에 덧붙임): `CargoIntervalMultiplier` = 56 · `SpecialistAdjacentShare` = 57. 새 파일 `Simulation/SpecialistGuild` · `UI/SpecialistGuildUi` · `UI/CargoRouteUi` · 시험 `LinkedRemainderTests` 6.
- 연계 연구 공통 칸 `LinkedResearchData._moduleCount` (필요 모듈이 몇 개 가동해야 하는지, 옛 에셋 = 1 = 판정 그대로).
- **전문가 조합**: 직함 (선임 · 수석)이 있는 기술자 · 원예가 · 정비공의 집과 면이 맞닿은 모듈이 그 직업의 정거장 전체 효과 (`StationSimulation.ApplyResidentEffects` — 수리 시간 · 식량 생산 · 노후 속도)를 50 % 더 받음 (집 자신은 빼고 · 모듈마다 직업당 한 번). 정보 창 "전문가 이웃: …" 줄. 체험 키 = 승진 기록 (`ExperienceKeys.Promotion`) 3회.
- **항로 개설**: 통신 중계소 3개 가동 중일 때만 연구 · 효과, 화물선 간격 × 0.8 · 금속 차례 양 × 0.8 (시간당 그대로, R11), 보급선은 그대로. 화물 터미널 정보 창 · 1인칭 화물 안내판 글.
- **방어 편대 · 근접 방어**: 기존 `_comingSoon` 빈자리 (그리기만).
- main = 판 데이터 (연계 에셋)가 없어 넷 다 꺼진 채 → 결과 · 세이브 · 봇 그대로 (끈 상태 시험 둘).

**확인 (tycoon)**: EditMode 1059 통과 (새 7). 3번 슬롯 화면 확인 (거주환경 Lv.5 방패 셋 · 전문가 조합 카드 · 항로 개설 카드 "통신 중계소 3개 가동 필요 (지금 1)" · 방어 Lv.8 빈자리 둘 · 정보 창 "전문가 이웃"). main = port19 (복사 · 3-way 4 · 새 4, 충돌 0) + csc 컴파일 오류 0.

## M-434. 연구 화면 ⑪-1 사용자 결정 반영 — 전문가 조합 = 집에서 가장 가까운 일터와 그 둘레 (2026-12-01, `main` — tycoon 39818786과 같은 코드)

사용자 결정 (2026-12-01): 맞닿음 기준 = 일터 둘레, 일터 = 집에서 가장 가까운 맞는 모듈 · 승진 3회 · 화물선만 · 시간당 금속 그대로 · 모듈마다 직업당 한 번 · 선임 · 수석 · 과학자 제외.

- `Simulation/SpecialistGuild`: 직함 있는 직업 주민마다 맞는 **가동 중** 모듈 가운데 집에서 가장 가까운 것 (모듈 칸 사이 가장 짧은 맨해튼 거리, 같으면 그리드 목록 앞)이 일터. 일터 자신 + 면이 맞닿은 모듈이 그 직업 효과 50 % 더 (집 기준은 버림). 계통 판정 = 물려받은 기능: 원예가 = 식량 생산 모듈 · 정비공 = 수리 슬롯이 있는 모듈 · 기술자 = 손상 통제 범위가 있는 모듈. 일터가 파손 · 끊김 · 합성 중이면 다음 인구 틱에 다음으로 가까운 곳으로.
- 정보 창 "전문가 일터 (원예가): 식량 생산 +x%" / "전문가 일터 옆: …", 연구 카드 "전문가 일터 n곳".
- main = 연계 에셋이 없어 그대로 (끈 상태 시험).

**확인 (tycoon)**: EditMode 1059 통과. 3번 슬롯 수경 농장 정보 창 확인 (일터 10곳). main = port8 (복사 8 · 3-way 3 · 충돌 0) + csc 컴파일 오류 0.

## M-435. 연구 화면 ⑪-2 — 연구 포인트 출처별 기록 (얻음 · 씀 알림) (2026-12-01, `main` — tycoon 2a4c9111의 공통 몫)

- `Simulation/SupplyCrateSystem`: 출처 `ResearchPointSource` (상자 줍기 · 상자 자동 회수 · 중간 등급 · 난파선 · 등급 보상 · 주민 요청 · 그 밖) · 쓴 곳 `ResearchPointUse` (레벨 할인 · 레시피 해금 · 그 밖), 알림 `ResearchPointsGained` · `ResearchPointsSpent`, 함수 `GainResearchPoints` · `SpendResearchPoints` (안에서 `SetCounts` 한 번 — 값 · `Changed` 횟수는 예전과 같음, 실제로 바뀐 양만 알림, 세이브 칸 없음). `SetCounts`를 직접 부르면 기록 없음 (세이브 복원 · 수리권만).
- 얻는 자리: `StationInteriorOutcomes` (상자 줍기 · 주민 부탁 · 자동 회수) · `ExplorationSystem` (난파선), 쓰는 자리: `StationResearchCommands` (레벨 할인) · `ResearchExpansionSystem` (레시피 해금) — 모두 한 줄씩, 같은 값.
- 시험 `ResearchPointLedgerTests` 3 (공통 몫 — tycoon에는 등급 보상 · 중간 등급 시험이 partial 파일로 하나 더).
- 측정 도구의 출처별 요약 줄은 tycoon만 (main 측정 도구는 모양이 달라 옮기지 않음 — 서사판이 쓰려면 `BalanceRun`에서 두 알림을 들으면 됨).

**확인**: tycoon EditMode 1063 통과. main = port8 (복사 · 3-way 1) + 측정 도구 두 파일은 main 판 그대로 + csc 컴파일 오류 0.

## M-436. 연구 화면 ⑪-3 패드 연구 탭에 다리 · 연계 줄 + ⑪-4 옛 연구 창 정리 (2026-12-01, `main` — tycoon e602e337과 같은 코드)

- **⑪-3**: 1인칭 패드 연구 탭 (`UI/ResearchView` = 패드 전용 몸체)에 분야 목록 끝 "통합 연구" 줄 → 다리 7줄 (단계 · 진행 · [N차 시작] / [취소], 판정 = 새 화면과 같은 `ResearchBridgeModel.FillBridge`) · 분야 칸 [레벨] [연계 n] → 연계 줄 (상태 · 체험 n/m · [연구 시작] / [취소], `ResearchLinkedBranch`). 판 고리: 연계 = `ShowLinked` 끄면 숨김, 다리 = `ex.Bridges`를 그대로 써서 판 고리가 숨기면 (M-430) 줄 없음. 새 `UI/ResearchPadLists` · 시험 `ResearchPadTests` 3. 13px 미만 · 저절로 작아지던 글 고침.
- **⑪-4**: 옛 창 몫 지움 — `ResearchPanel.UseNewScreen` · `NewScreenKey` (PlayerPrefs `research.screen2` · `research.newScreen`은 이제 아무도 안 읽음) · 설정 게임 탭 "연구 화면" 줄 · 개발 메뉴 New Research Screen. T · [관리] · K · 알림 칩은 모두 새 연구 화면. `ResearchView`는 패드 탭으로 남고 `FormatTime` · `WaitText` · `Reason`은 공통 코드 (RecipePanel · StatusBar · 추적기 · 시험)가 계속 씀. **서사판 전용 파일에는 옛 창 스위치 사용처가 없음** (서사판 ChapterSetup은 ResearchPanel 글꼴 · 스프라이트 칸만 읽음) — 서사판 화면도 새 연구 화면만.
- 씬 · 프리팹 수동 작업 없음 (옛 창은 실행 중에 코드로만 만들었음).

**확인 (tycoon)**: EditMode 1066 통과. 1인칭 패드 연구 탭 화면 확인 (통합 연구 "단계 0/14 · 시작 가능 7" → 다리 7줄 [1차 시작] · 유지보수 연계 줄 "체험형 · Lv.3 줄 · 체험 0/1"). main = port20 (복사 · 3-way 2 · 새 2, 충돌 0) + csc 컴파일 오류 0.

## M-437. 패드 바로가기 — [관리] 메뉴 각 창을 1인칭 패드에서 바로 · 패드 연구 = 새 연구 화면 (화면 가득) (2026-12-01, `main` — tycoon 4c76eaee의 공통 몫)

- **사용자 결정**: 패드에서 연구 = 새 연구 화면을 화면 가득 (패드 안에 작게 넣지 않음) · 패드에서 [관리] 메뉴 창이 모두 조작되고 각 창에 바로 들어가게.
- 패드 탭 = [관리] [건설] (연구 · 주민 탭 지움) + 바로가기 줄 (`Interior/PadShortcuts` 새): 칸 = 바깥 [관리] 메뉴에 등록된 것 그대로 (`HudLauncher.Entries`, 하드코딩 없음 — main · 서사판은 탐사 · 코어 기록이 메뉴에 있으면 그대로 줄에 나옴), 확대 중 창 키 (연구 T · 주민 Y · 합성 K · 정책 O · 외부 접촉 U).
- 여는 길 하나 `HudLauncher.Open(entry)` (`Opening` = 1인칭에서 숨긴 창 패널을 잠깐 켬 → 칸의 `Click`) · 덮임 판정 하나 `HudLauncher.AnyOpen`: 덮은 동안 패드 치움 · 걷기 · 시점 멈춤 · 커서 풀림 · 1인칭 화면 글 · 지도 숨김 · 뒤의 3D를 어둡게 (`InteriorWindowDim`), Esc = 그 창만 닫음. 창 키 검사 = `InputGate.WindowKeysBlocked` (`WindowFocus`).
- 지움: 패드 전용 연구 몸체 — `UI/ResearchView` = 정적 도우미 셋 (`FormatTime` · `WaitText` · `Reason`)만, `UI/ResearchPadLists` · 시험 `ResearchPadTests`. **main 판 패드 정비 자동화의 [자동 수리] 단추도 몸체와 함께 없어짐** (새 화면 자동화 카드의 [자동 수리]는 규칙이 열렸을 때만 — 사용자 결정 대기, tycoon `docs/DESIGN_research_screen.md` "패드 바로가기 정할 것" 3).
- 확인 중 고친 공통 버그: 내부에서 모듈 창이 패드 위에 겹쳐 뜸 (11-29 H3부터 모듈 창이 `SelectionAnchor` 아래라 `InteriorMode` 숨김 목록이 못 찾음) → 한 단계 아래까지 찾음.
- **서사판 세션 할 일**: 서사판 전용 `CoreLogPanel`의 Esc 검사가 `InputGate.Blocked`라 1인칭에서 바로가기로 연 코어 기록이 Esc로 닫히지 않음 (닫기 단추 · 바로가기는 됨) → 그 줄을 `InputGate.WindowKeysBlocked`로 바꿀 것. `PlayTourDirector`의 패드 장면이 연구 · 주민 탭을 쓰면 [관리] 탭 + 바로가기로 바꿀 것.
  - [x] 2026-12-01 서사판에서 함: `CoreLogPanel` Esc = `InputGate.WindowKeysBlocked` (+ 칸 `Owner`) · `PlayTourDirector` 패드 장면 = [건설] → [관리] + 바로가기 '주민'을 열고 Esc. 1인칭 화면 확인 (3장 지점): 바로가기 줄 = 기록 복원 · 주민 · 정책 · 코어 기록, 코어 기록을 열면 패드가 치워지고 어두운 판 → Esc = 코어 기록만 닫힘 (패드 확대 그대로). 서사판 [관리] 메뉴 칸은 코어 기록 하나뿐 (탐사는 main 쪽에서 고침). EditMode 1114 통과.
- 씬 · 프리팹 수동 작업 없음.

**확인 (tycoon)**: EditMode 1075 통과 (새 `PadShortcutTests` 10). 1인칭 화면: 바로가기 줄 → 연구 화면 화면 가득 · Esc = 패드 확대 그대로 · 주민 창 + 어두운 판. main = port21 (복사 14 · 3-way 4 · 새 2 · 지움 2, 충돌 0) + csc 컴파일 오류 0.
- **사용자 결정 (2026-12-01, M-437 뒤)**: 안에서도 바깥 [관리] 단추 그대로 · 창 키는 패드 확대 중에만 · main [자동 수리] 단추 = 없어진 채 (서사판 확인). 지운 것은 `ResearchView`의 단추와 자동 처리 안내 줄뿐 — 판이 연구 없이 여는 길 (`AutomationSystem.AutoRepairGranted` · `MaintenanceAutomation.AutoRepair` 설정)과 세이브 저장 · 복원 (`StationStateSerializer` Automation.AutoRepair)은 그대로 있어 서사판 `ChapterSystem`이 캠페인 시작 때 자동 수리를 여는 길은 바뀌지 않음.

## M-438. 진화 모듈 홀로그램 — 패드 · X-레이 지도에 모듈 85종 모두 (격자로 줄여 굽기) (2026-12-01, `main` — tycoon 5a83481b와 같은 코드 · 에셋)

- **사용자 지적**: 패드 홀로그램 · X-레이 지도에서 기본 모듈 말고는 제대로 안 보임 — 홀로그램 메시 묶음 `Art/Models/Interior/PadHoloSet.asset`이 11-13에 22종만 구워져 있었음 (그 뒤 진화 49 · 기본 14 = 패드에서 안 보임 · X-레이 지도에서 칸마다 상자).
- 새 `Interior/HoloDecimate` (순수 로직: 정점을 격자로 묶어 삼각형 한도 아래로 — 6000 + 칸마다 200 · 최대 1만, 진화 1 ~ 15만 → 4 ~ 9천) · `Editor/InteriorPadSetup.BakeHoloSet` (꺼진 부품 뺌 · 줄인 면에서 선 · Color32 · 노멀 · 탄젠트 없음) · 시험 `HoloDecimateTests` 4. 에셋 22 MB 그대로.
- 에셋은 tycoon에서 구운 것 그대로: 타이쿤 전용 `MD_Evo_StellarPrism` 칸은 main에서 빈 참조라 건너뜀 (영향 없음). **서사판 전용 모듈이 생기면 main에서 메뉴 SpaceStation/Interior/Wire Pad를 다시 돌릴 것** (지금 main 모듈 = tycoon과 같음, 항성 프리즘만 없음).
  - [x] 2026-12-01 서사판 확인: `Data/Modules` 안의 서사판 전용 모듈 없음 (서사판 전용 = 추모관 `MD_Memorial` 하나, `Data/Chapters`에 있어 굽기 메뉴가 읽지 않는 자리 — 패드 · X-레이 지도에서 예전처럼 칸 상자) → 다시 굽지 않음.
- 씬 · 프리팹 손 작업 없음.

**확인 (tycoon)**: 시험 통과, 3번 슬롯 (진화 48종) 궤도 도시 안 패드 홀로그램 · X-레이 지도에 진화 모듈 모양. main = 파일 복사 + csc 컴파일 오류 0.

## M-439. 패드 홀로그램 위로 방 폭포가 회색 판처럼 덮이던 것 — 홀로그램 재질 그리는 순서 되살림 (2026-12-01, `main` — tycoon 5ff94bb9와 같은 재질 · 코드)

- 사용자 지적: 궤도 도시 안 패드 홀로그램 가운데 회색 판. 원인 = 방의 폭포 (`SpaceStation/WaterFalls`, Transparent+10)가 홀로그램 (3000)보다 나중에 그려져 뒤 배경 · 모형 위를 덮음. 홀로그램 재질은 11-13부터 Transparent+50을 뜻했지만 renderQueue만 적어 URP 재질 정리가 Transparent + `_QueueOffset` (0)으로 되돌렸었음.
- `Art/Materials/Interior/M_PadHoloFill` · `M_PadHoloLine` = `_QueueOffset` 50 (3050, 패드 글자 3100보다 앞) · `Editor/InteriorPadSetup.HoloMaterial`도 오프셋으로. 물 · 유리 등 다른 방 투명 재질이 홀로그램 위에 덮이던 경우도 같이 풀림.

**확인 (tycoon)**: 3번 슬롯 궤도 도시 안 패드 — 회색 판 사라지고 가려졌던 가운데 모듈 보임. main = 파일 복사 (에디터 코드 + 재질 두 개).

## M-440. 새 시스템 안내 카드가 모듈 정보 창을 피함 — 1인칭에서 나온 직후 '묶음 선택' 카드가 수리 · 재건축 · 옮기기 단추 위에 겹치던 것 (2026-12-01, `main` — tycoon e0fdfc1f와 같은 코드)

> **되돌림 (2026-12-01, 사용자 결정)**: "새 시스템 안내 카드라 기존 자리에 고정된 게 맞다 · 수리 단추를 조금 가리는 건 문제 아님" → 코드 (`IntroCardPlacement` · `SystemIntroCards` 자리 피하기 · 시험)를 모두 되돌림. `SystemIntroCards`는 M-440 전 main 판 그대로 (시간을 잠근 창 동안 기다림 포함). 서사판 쪽도 할 일 없음. 아래는 기록으로만.

- 서사판 세션이 알려 준 공통 화면 문제. 타이쿤판 3번 슬롯에서 재현: 1인칭에서 나오면 카메라가 그 모듈을 화면 가운데로 잡고 모듈 정보 창 (11-29 H3부터 고른 모듈 옆을 따라감)이 그 옆, `SystemIntroCards`는 늘 가운데 위 (세로 64 %) → 정보 창 윗부분 · [수리] 단추 위에 겹침.
- 새 `UI/IntroCardPlacement` (순수 로직): 보이는 정보 창과 겹치면 기본 자리 → 창 위 → 창 아래 → 창 왼쪽 → 창 오른쪽 가운데 겹치지 않는 첫 자리 (모두 겹치면 가장 덜 겹치는 자리), 모든 자리는 위 배너 · 자원 창 줄 (화면 84 % 위)과 아래 건설 바 · 조작 안내 줄 (22 % 아래)을 비운 띠 안. `SystemIntroCards`는 처음 띄울 때 고르고, 그 뒤엔 지금 자리가 창과 겹칠 때만 다시 고름 (카메라를 움직여도 카드가 매번 튀지 않게).
- `SystemIntroCards`의 main 쪽 수정 (시간을 잠근 창이 떠 있는 동안도 기다림, 서사판 7장 확인 11-30)은 그대로 — tycoon에도 같이 받아 두 판 파일이 같아짐. 시험 `IntroCardPlacementTests` 5.

**확인 (tycoon)**: 3번 슬롯 거주 모듈 들어갔다 나온 직후 — 전 = 카드 x 620 ~ 1300 · y 614 ~ 769가 정보 창 (x 1079 ~ 1439 · y 417 ~ 862)과 겹침, 뒤 = 카드가 창 아래 (y 247 ~ 402, 조작 안내 줄 위)로. main = 3-way (충돌 0) + csc 컴파일 오류 0.

## M-441. 건설 탭 넘기기 안내 — 흐린 "\` / Shift+\`" → 조작 안내 줄과 같은 키 칸 "[~] 다음 탭 [Shift+~] 이전" (2026-12-01, `main` — tycoon 06af92f3와 같은 코드)

- 사용자: 탭 오른쪽 끝의 14px 회색 "\` / Shift+\`"가 글 조각처럼 보임 → `UI/BuildMenu.RefreshTabHint` = `ControlHints.Key` 키 칸 (\` = ~) + 짧은 말, `TextBacking` 키 칸 모드 (C안: 진한 판 · 밝은 테두리 · 밝게 채운 키 칸, 바로 위 조작 안내 줄과 같은 모양), 16px, 칸 너비 = 글에 맞춤 (씬 LayoutElement 110 고정이면 잘림).
- 씬 손 작업 없음 (실행 중 코드로). 서사판도 같은 건설 탭이라 같이 바뀜.

**확인 (tycoon)**: 3번 슬롯 건설 탭 줄 화면. main = 파일 복사 + csc 컴파일 오류 0.

## M-442. 함대 습격 배 체력 = 규모 배율의 몫 (`RaidFleetConfig._hpScaleShare`) (2026-12-02, `main` — tycoon b5f8a954와 같은 코드)

- 엔드리스 X1 ⑥ 봇 측정 (tycoon BALANCE 57번): 정거장 크기 배율을 키우니 (엔드리스 설정만) 배 체력도 같은 배율로 커져 포탑으로 배를 거의 못 꺾음 → 사용자 결정 "체력은 배율의 절반만". 공통 `Data/RaidFleetConfig`에 `_hpScaleShare` (0 ~ 1, **기본 1 = 전과 같음**) · `HpScale(scale)` = 1 + (배율 − 1) × 몫, `Simulation/RaidFleetSystem.AddShips`가 씀 (기함 파츠는 기함 최대 체력의 비율이라 같이 따라감). 시험 `RaidHpScaleTests` 2.
- **main · 서사판 결과 그대로** (설정 기본값 1, 서사판 RaidFleetConfig 에셋은 손대지 않음). 엔드리스 값 (tycoon 에셋만): 몫 0.5 · 크기 상한 6 · 전체 상한 8 · 기함 쉼 600초 · 적대 기준 −40.

**확인 (tycoon)**: 습격 시험 28 통과. main = 파일 복사 + csc 컴파일 오류 0.

## M-443. 모듈 정보 창 [들어가기] 단추에도 단축키 칸 (V) (2026-12-03, `main` — tycoon 7614a658과 같은 코드)

- 사용자: 다른 단추 (수리 R · 정비 F …)에는 단축키 칸이 있는데 [들어가기]만 없었음 → `SelectionActionsPanel`이 글에 "(키)"를 붙임 (`HoloButtonFx`가 오른쪽 위 칸으로 옮김). 키를 바꾸면 따라감. 씬 손 작업 없음.

**확인 (tycoon)**: 3번 슬롯 거주 모듈 선택 — R · F · B · X · M · V · G 칸 모두 켜짐. main = 파일 복사 + csc 컴파일 오류 0.

## M-448. 기본 모듈 내부 바깥 창 늘리기 — 창이 없던 8곳 + 학교 · 행정 관제소 (2026-12-06, `main` — tycoon 84b859b1과 같은 파일)

- 사용자 (2026-10-29 요청 · 2026-12-06 결정): 범위 "8곳 + 학교 · 행정 관제소", 모양 "기능이 보이는 창". 바깥 창 (Window) 면적이 0이던 상업 구역 · 통신 중계소 · 데이터 센터 · 단백질 배양실 · 검역소 · 방열판 · 방사선 차폐실 · 물 추출기 + 적던 학교 · 행정 관제소에 벽 창 · 천창 (`BlenderWork/Tools/window_add.py` — 빌더 `WIN_WALLS` · `WIN_CEIL` + int_common `wall_window` · `ceiling_window`, `Interior_NewBasic.blend` 빌더 글에 표시 `WIN1206`). 상업 구역 아트리움 유리 → Window.
- 통신 중계소 템플릿 `showOwnExterior` (`InteriorTemplateBuilder` 한 줄 — 천창 너머 자기 바깥 모델). 방열판 날개 (옆면 가운데 = 문 자리) · 물 추출기 탑 (방 부피 안)은 창으로 못 비춰 켜지 않음.
- 바뀐 것: 내부 FBX 10 · 프리팹 10 · `IT_CommRelay` · `Interior_NewBasic.blend` · 문서 05 끝 · 체크리스트 268 (tycoon 271).

**확인 (tycoon)**: 빌드 검사 비다양체 0 · 새 같은 평면 겹침 0 · 창 말고 다른 조각 면 수 같음, 내부 관련 EditMode 120 통과, 플레이에서 방 10곳 창마다 서서 본 사진. main = 파일 복사 (위 파일은 이 작업 전 두 판이 같았음) + 빌더 한 줄 patch.

## M-449. 예전 기본 방 6곳 바깥 창 · 천창 + 메뉴 Build Basic Templates (2026-12-06, `main` — tycoon 1d4a059a와 같은 파일)

- 사용자 (2026-12-06 "기존 기본 모듈 창 늘리기", M-448 이어서): 장갑 격벽 (벽이 장갑판으로 다 덮여 가운데 두꺼운 틀 천창) · 핵융합로 (토카막 위 앞 · 뒤 높은 창 + 솔레노이드 기둥 양옆 천창) · 태양광 (남쪽 창 — 가운데는 이미 패널이 보이는 유리 천장) · 연료 전지 (천창 둘) · 의무실 (가운데 천창) · 거주 (복도 조명 양옆 긴 천창 둘). `Interior_Kit.blend` 빌더 글 + `window_add.py` 옵션 (유리 조각이 없던 빌더 · 거주 `_common`).
- `InteriorTemplateBuilder`: 새 메뉴 **SpaceStation/Interior/Build Basic Templates** (처음 기본 방만 — 전체 Build Templates는 진화 · 새 기본까지 다시 지음). 다시 지으면 손대지 않은 방 프리팹은 순서만 바뀜 (되돌림), 코어 · 농장 IT는 나중 도구가 더한 연결점이 빠지므로 되돌릴 것.
- 의무실 · 태양광 프리팹: 위아래 이동 장치 벽 자리에 남아 있던 상태 화면 자리 (11-20 가구는 뺐는데 프리팹에 남음)가 다시 지으며 빠짐.

**확인 (tycoon)**: 빌드 검사 비다양체 0 · 새 같은 평면 겹침 0 · 창 말고 다른 조각 면 수 같음, 내부 관련 EditMode 120 통과, 플레이에서 6곳 창마다 서서 본 사진. main = 파일 복사 (작업 전 두 판이 같았음) + 빌더 patch.

## M-453. 4번 검증 고칠 거리 — 사건 알림 이름 · Esc 겹침 · 알림 위 칸 (2026-12-07, `main` — tycoon과 같은 파일)

- 처음 보는 Claude 세션 판정 뒤 (PLAYCHECK_CONNECT 12번 고칠 거리 · 사용자 결정 "알림 · 조작" 묶음):
  - `StationEventEffects`: 산소 누출 · 태양 폭풍 알림에 사건 이름 ("산소 누출 · 저장 산소 -61.7 (55% 유출)") — 숫자만 떠서 무슨 일인지 몰랐음 (판 1 · 2)
  - `InputGate.NoteSelectionEnded` · `SelectionEndedWithin` + `ModuleSelectionController` · `BuildController` (선택 · 배치가 끝날 때 적고, Esc로 풀면 `ConsumeEscape`) + `PauseMenu.EscapeGraceSeconds` (1초): 선택을 풀려던 Esc · 철거 뒤 Esc가 일시정지 메뉴(저장 창까지)를 열었음 (판 0 · 1 · 2)
  - `HudNotices.TryAboveBottom`: 알림 위 칸으로 등록된 칸 (튜토리얼 카드)의 아래 끝 — 같은 세로 줄의 다른 칸 (1인칭 작은 지도)이 그 아래로 비킴 (사용자 고른 B1). tycoon은 `TutorialView`가 카드를 등록하고 `InteriorXRayMap`이 씀
  - `SelectionActionsPanel`: 수리 · 정비 · 재건축 단추가 금속이 모자라도 눌리고 " · 부족" 글 (`Short`) → 누르면 이유 알림 (꺼진 단추를 눌러도 아무 말이 없었음, 판 1)
  - `ModuleFocus`: 파손 · 열 표시를 누르면 화면 밖 (가장자리 12% 띠 포함) 모듈일 때만 카메라가 감 (보이는 모듈까지 휙 옮겨 가 헷갈림, 판 0 · 1 · 3)
  - `TimeControlPanel`: 멈춘 동안 재개될 배속 단추를 반쯤 밝게 (멈추면 모두 꺼져 2배속인 줄 몰랐음, 판 1)
  - `ControlHints.Line`: 키 글자에 `|`가 있으면 키 칸을 여럿 ("휠 드래그|Q|E" — tycoon 안내 줄 회전에 Q · E)
- 서사판에 합칠 때: 위 파일들은 바닥 파일 그대로라 충돌 없음. 서사판 장 카드가 `HudNotices.RegisterAbove`를 쓰면 1인칭 작은 지도도 그 아래로 감 (같은 줄일 때) — 원하지 않으면 지도 쪽에서 장 카드를 빼기
- [x] narrative에 합침 (2026-12-25 · 서사판 장 카드도 알림 위 칸에 들어 있음 — 1인칭에서는 장 카드를 숨기므로 작은 지도는 제자리)

**확인 (tycoon)**: EditMode 전체 통과, 에디터 플레이에서 메뉴 · 튜토리얼 카드 · 알림 카드 · 안의 작은 지도 자리 사진. EditMode 1099 통과. main = 파일 복사 (열 파일 모두 이 작업 전 두 판이 같은 blob) — 새로 부르는 것은 같은 묶음 안 (`InputGate`)과 `GameEventData.DisplayName` · `HudText.Orange` (main에도 있음)뿐

## M-454. 받침 보기 — 고른 모듈이 받치는 모듈 깜빡임 · 파손 표시 받침 수 (2026-12-07, `main` — tycoon f21527d6과 같은 파일)

- 4번 검증 뒤 "보이게 하기" ② (사용자 고른 X1 + X3): 받치던 모듈이 부서져 통째로 끊긴 판이 네 판 모두 · "어디가 이어져 있는지 한눈에 안 보였다"
  - `ModuleView.SetSupportPreview`: 선택 테두리 재질에 흰빛 (HDR 2.1 · 2.2 · 2.4) 밝기만 약 1.6초 주기로 오르내림 (가장 밝을 때 선택 테두리의 70%) — 선택 = 멈춘 테두리 · 노후 = 호박색, 색이 아니라 깜빡임 · 밝기로 구분
  - `ModuleSelectionController.RefreshSupportPreview`: 모듈 하나를 고르면 `CollectBranch` (부서지면 코어와 끊길 모듈)에 켬 — 고를 때 · 묶음 · 배치 (`Grid.ModulePlaced`) · 옮김 (`ModuleMoved`) · 철거마다 다시, 코어 · 묶음 선택은 끔. `SupportedCount`
  - `DamageMarkers`: 파손 표시에 "받침 · 부서지면 N개 끊김" (1초마다 다시 셈)
  - [가지 선택] → [받침 고르기 (G) · 부서지면 N개 끊김 / 받치는 모듈 없음] (`SelectionActionsPanel`), 키 설정 글 (`KeyBindings`) · 처음 안내 (`SystemIntroTriggers`) · 알림 글 (`ModuleSelectionController`)도 "받침"
- 서사판에 합칠 때: 바닥 파일 그대로라 충돌 없음 (서사판 안내 줄 · 튜토리얼 글에 "가지 선택"이 따로 있으면 맞출 것)
- [x] narrative에 합침 (2026-12-25)

**확인 (tycoon)**: 에디터 플레이에서 모듈 다섯 줄 → 첫 모듈을 고르면 뒤 넷이 흰 테두리로 깜빡임 · 단추 "부서지면 4개 끊김" · 파손 표시 "받침 · 부서지면 4개 끊김" (사진), EditMode 1104 통과. main = 파일 복사 (여섯 파일 모두 작업 전 두 판이 같은 blob), 새로 부르는 `CollectBranch` · `Grid.ModuleMoved` · `TryGetView` · `HudText.Yellow`는 main에도 있음

## M-455. 모듈 창 · 배치 미리보기에 안쪽 얼굴 한 줄 "안: …" (2026-12-07, `main` — tycoon 9411ec81과 같은 파일)

- 4번 검증 뒤 "보이게 하기" ③ (판정 4 "바깥 배치 때문에 안이 달라졌다고 알았나" = 불합격): 인접 관계의 안쪽 얼굴 (CONNECT A5 · A8, M-373 ~ 376)이 1인칭 안에서만 보였음
  - `SelectionActionsPanel.InnerLine(InnerFace)` · `InnerLine(IReadOnlyList<AppliedAdjacency>)`: "안: 소음 민원 · 화재 때 문 옆 소화기 하나 더 외 N" — 나쁜 것 (`AdjacencyEffects.BadInner`) 먼저 · 주황, 좋은 것 초록, 글이 뜻을 말함 (색만 X)
  - 모듈 창: 인접 줄 아래 (`AdjacencySystem.InnerFor` — 사고 변형과 같은 판정, 안쪽만 관계 · 허브 건너편 포함), 두 가지 + "외 N"
  - tycoon 배치 미리보기 (`StatusBar`, tycoon만)도 같은 함수 — 서사판 미리보기에 붙이려면 그쪽 상태 표시줄에서 `InnerLine(_previewSelf)`
- [x] narrative에 합침 (2026-12-25)

**확인 (tycoon)**: 거주 모듈 옆 정비 베이 · 의료실 · 연료전지 → 모듈 창 "안: 화재 때 문 옆 소화기 하나 더 · 놓친 사고의 만족도 손실 막음 …" (사진), EditMode 1104 통과. main = 파일 복사 (작업 전 두 판이 같은 blob), 새로 부르는 `InnerFor` · `InnerHit` · `BadInner` · `InnerText`는 main에도 있음

## M-456. 검증용 빌드 "뒤에서 조작" — 가상 마우스 · 키보드 + 명령 파일 (2026-12-07, `main` — tycoon과 같은 파일)

- 사용자 (2026-12-07): 검증 판이 판 내내 게임 창을 앞으로 가져오고 진짜 커서를 움직임 → 창이 뒤에 있어도 조작되게 (PLAYCHECK_CONNECT 4번 "뒤에서 조작")
  - 새 `PlayCheck/PlayCheckRemote`: 검증용 빌드 (`PlayCheckLog.Enabled`) + 실행 인자 `-remoteinput`일 때만 생김. 진짜 마우스 · 키보드를 끄고 (다시 꽂혀도) 가상 장치를 현재 장치로, Input System background 동작 = IgnoreFocus (영상 녹화용 `Teaser.VirtualInput`과 같은 방식 — 그건 에디터 전용이라 따로)
  - 명령 = `{persistentDataPath}/PlayCheck/remote/*.cmd` (이름 순서 · 한 줄 한 명령: hover · click · wheel · key · look · drag · text · shot · wait) → 다 하면 `.done`에 결과. 좌표 = `shot` 그림 픽셀 (왼쪽 위 0,0). `text`는 선택된 TMP 입력 칸에 바로 넣음 (가상 키보드는 IMGUI 글자 이벤트를 만들지 않음)
  - 도우미 `tools/playcheck/gameinput.ps1` (-Launch · -Shot · -Click · -Wheel · -Tap · -Hold · -Look · -MDrag · -Drag · -Text · -Close)
  - 시험 `PlayCheckRemoteTests` (키 이름)
- 제품 빌드 · 일반 실행에는 아무 영향 없음 (제품 이름이 다르거나 인자가 없으면 생기지 않음)
- [x] narrative에 합침 (2026-12-25) (검증 판을 서사판으로 돌릴 때만 필요)

**확인 (tycoon)**: 검증용 빌드를 `-remoteinput`으로 켜고 메모장을 앞에 둔 채 메뉴 클릭 · 튜토리얼 1단계 (가운데 끌기 · 휠 · W) · Esc · 끄기 요청 → 끝 질문에 한글 입력 · [건너뛰기]. 앞 창 · 커서 그대로

## M-459. 건설 미리보기 — 빈 곳을 가리키면 가장 가까운 붙일 자리에 (2026-12-07, `main` — tycoon과 같은 파일)

- 검증 판 6 · 7 (PLAYCHECK_CONNECT §13): 모듈을 고른 뒤 빈 곳을 가리키면 미리보기가 안 떠 "안 지어진다"고 헤맴 (모듈 면을 가리켜야만 떴음) → 사용자 고른 A (2026-12-07)
  - `BuildController.TrySnap`: 레이가 모듈 면에 안 닿으면 커서에서 화면 거리 `_snapMaxPixels` (280) 안의 가장 가까운 붙일 자리에 미리보기 · 클릭하면 거기 지음 (옮기기 M도 같음, 묶음 옮기기는 그대로)
  - 자리 목록 = 모듈 칸마다 여섯 면의 빈 칸 → `AnchorOnFace` · 도킹은 옆면만 (`DockRotationFor` = 예전 `AutoOrientDock`) · 공간 규칙을 통과한 것만 (비용 · 해금 · 개수 · 튜토리얼로 막힌 자리는 빨간 미리보기로 이유), 격자 버전 · 고른 모듈 · 회전 · 옮기는 모듈이 바뀔 때만 다시 셈
  - 커서 → 미리보기 사이 옅은 점 (`UpdateSnapLine` — 고스트 재질 · 색, 접근로 칸처럼 작은 상자), 선택 해제 · HUD 위면 숨김
- 서사판에 합칠 때: 바닥 파일 그대로라 충돌 없음
- [x] narrative에 합침 (2026-12-25)

**확인 (tycoon)**: 검증용 빌드 새 게임에서 태양광을 고르고 코어 왼쪽 · 오른쪽 아래 빈 곳을 가리킴 → 가까운 면에 초록 미리보기 + 점, 빈 곳 클릭 = 그 자리에 지음 (모듈 1 → 2), Esc = 미리보기 · 점 사라짐. EditMode 전체 통과. main = 파일 복사 (작업 전 두 판이 같은 blob), 새로 부르는 `PlacementRules.AnchorOnFace` · `DockFrontWorld` · `GridDirections.Faces` · `PlacementResult` 값은 main에도 있음

## M-462. 진화 태그 표의 공유 틀 — 진화 목록 · 단계 배율 · 진화 주거 수용 비율 · 진화 전용 규칙 (2026-12-07, `main` — tycoon과 같은 파일)

- CONNECT 11번 (5번 진화 48종 태그 표, 사용자 결정 2026-12-07 — 넷 다 추천안). **값은 tycoon 규칙 묶음에만** — main · 서사판 규칙 묶음은 진화 목록이 비어 지금과 같음
  - `AdjacencyRuleSet`: 진화 목록 `EvolvedAdjacencyProfile` (모듈 · 단계 · 다시 받지 않는 태그 쌍 `AdjacencyTagPair`) · 단계 배율 (1 · 1.5 · 2 · 2.5) · 진화 주거 수용 비율 (0.08) · `Applies` (= `AppliesTo` + 진화 전용 규칙 + 안 받는 관계) · `StageMultiplier` · `EditorSetEvolved`
  - `AdjacencyRule._evolvedOnly` ("진화 모듈만" — 모듈을 콕 집은 기본 규칙이 따로 있는 관계를 진화 모듈에 넓힐 때), `Create(..., evolvedOnly)`
  - `AdjacencySystem`: 규칙 판정을 모두 `_rules.Applies`로 · `ScaleFor` (진화 주거가 받는 수용 효과 = 값 × 기본 수용 × 비율 / 그 밖의 좋은 효과 = 이웃 진화 모듈의 단계 배율 / 나쁜 효과 = 1) · `AppliedAdjacency.Scale` · `NeighborAdjacencyPreview.Scale` (`Total`에 곱함, 0 = 1) · 중첩 상한이 있으면 센 이웃부터 (`TopAverage`)
  - 시험 `EvolvedAdjacencyTests` 5 (안 받는 관계 · 단계 배율 · 벌칙 그대로 · 주거 비율 · 진화 전용 · 목록 없으면 예전 그대로)
- tycoon만: `Editor/EvolvedAdjacencySetup` (레시피에서 태그 · 단계 · 안 받는 관계 계산 → 진화 모듈 48개 태그 + 규칙 묶음, 진화 전용 규칙 둘) — 관계 설정 메뉴 (`AdjacencyRelationSetup`)가 규칙 목록을 통째로 다시 쓰므로 그 뒤에 다시 돌림
- 서사판에 합칠 때: 바닥 파일 그대로라 충돌 없음. 서사판 진화 모듈에 태그를 줄 때는 tycoon `EvolvedAdjacencySetup`을 가져가 서사판 규칙 묶음에 돌리면 됨 (통합 밸런싱 때)
- [x] narrative에 합침 (2026-12-25 · 진화 목록이 비어 전과 같음)

## M-464. 외부 위협 2차 ① 함선 격추 누적 (2026-12-07, `main` — tycoon 032f0097과 같은 파일)

- CONNECT 12번 (외부 위협 2차 — 방어 갈래 조건 "방어 줄기 Lv 8 + 함선 격추 누적 20"): 지금까지 격추 수를 세는 저장 값이 없었음 (`_fleetsHeld`는 기함을 잡으면 0)
  - `RaidFleetSystem.KillScore` — 함선이 꺾일 때 (`DamageShip`) 정찰선 · 함대 · 호위함 1, 기함 `RaidFleetConfig.FlagshipKillScore` (5). 판 내내 쌓이고 저장 (`State.KillScore`)
  - 시험 `RaidFleetTests.KillScore_Accumulates_KeepsAfterFlagship_AndSaves`
- 서사판에 합칠 때: 바닥 파일 그대로라 충돌 없음
- [x] narrative에 합침 (2026-12-25 · 격추는 세지만 화면에 안 보임 (갈래를 닫음))

## M-465. 외부 위협 2차 ② 방어 갈래 — 요격형 · 보호막형 · 반격형 (2026-12-07, `main` — tycoon ce01b6cf과 같은 파일)

- CONNECT 12번 (사용자 결정 2026-12-07): 방어 줄기의 유일한 갈림길, 조건 = 방어 연구 Lv 8 + 함선 격추 누적 20 (M-464), 한 번 고르면 나머지는 닫힘 · 저장
  - 새 `Simulation/DefenseBranch` (열거 · 이름 · 설명) · `UI/DefenseBranchUi` (방어 줄기 끝 노드 카드 — 조건 전 "격추 N/20" · 세 갈래 [굵게 = 미리 보기] · 첫 단추 [이 갈래로 정하기] · 셋째 단추 [갈래 바꾸기], 요격 교범 규칙 고르기와 같은 꼴)
  - `RaidFleetSystem`: `Branch` · `DefenseLevel` · `CanChooseBranch` · `ChooseBranch` · 저장 (`State.Branch`) · `HandleResolved` (요격형 = 반격 피해 × 2, 보호막형 = 실드가 빗겨낸 습격 포탄 30% 되튐 — 주사위는 보호막형일 때만이라 다른 판 난수 그대로) · 포수 의자 `GunnerCooldown` (요격형 연사 0.4초) · `GunnerDamageScale` (보호막형 관통 ×1.5) · `GunnerSplash` (반격형 범위 50%) · `SquadronDamageMultiplier` (반격형 ×1.5, ③ 편대용)
  - `DefenseSystem.InterceptBonus` (요격형 +15%p, 포탑이 덮는 곳만 · 상한 그대로) · `ShieldRadiusBonus` (보호막형 +1)
  - `RaidFleetConfig` 방어 갈래 묶음 (값 전부) · `ResearchNodeCard` · `ResearchScreen` (카드 단추) · `InteriorGunnerSeat`
  - 시험 `RaidFleetTests.Branch_NeedsDefenseLevelAndKills_ChosenOnce_AppliesAndSaves` (시험 도우미 `Sim`이 연구 분야를 받음)
- 서사판에 합칠 때: 바닥 파일 그대로라 충돌 없음 (서사판에서 갈래를 코어 성격 축과 묶을지 = CONNECT 7번)
- [x] narrative에 합침 (2026-12-25 · **닫음** (사용자 2026-12-25: 7장은 외부 위협 1차까지만) — 공통 기본값이 켜짐이라 `RaidFleetCampaign.asset`의 `_branchLevel` = 99 (방어 연구에 없는 레벨) · 시험 `CampaignFleet_SecondStageStaysClosed`)

## M-466. 외부 위협 2차 ③ 방어 편대 (2026-12-07, `main` — tycoon 72f71fde과 같은 파일)

- CONNECT 12번 (사용자 결정 2026-12-07): 규모 = 가동 중인 조선소 수 · 자동 + 집중 목표 · 기함 일제 사격에 잃고 조선소가 다시 만듦
  - `RaidFleetSystem`: `SquadronCapacity` (`RaidFleetConfig.SquadronResearch` 연계 연구가 켜져 있으면 `ResearchExpansion.RunningModuleCount` (최대 3) × 2, 연구가 비면 0 = main · 서사판은 지금과 같음) · `SquadronShips` · `SquadronRebuildLeft` · `SquadronFocus` · `SetSquadronFocus` · `TickSquadron` (모자라면 160초마다 한 척 · 습격 포격 중 / 기함 단계에 2초마다 0.5 × 척 수 × 반격형 1.5 → 집중 목표 또는 노림 규칙) · `Bombard` (기함 일제 사격마다 25%로 한 척 잃음 — 편대가 있을 때만 주사위) · 반격형 = 침입 드론 막음 (`SquadronBlocksDrones`) · 반격 대상 고르기를 `HitByRule`로 뺌 (반격 · 편대 같은 길) · 저장 (`State.Squadron` · `SquadronRebuild` · `SquadronFocus`)
  - `RaidFleetConfig` 편대 묶음 (연계 연구 · 조선소당 2척 · 최대 3동 · 피해 0.5 · 간격 2초 · 손실 25% · 재건 160초) · `EditorSetSquadronResearch`
  - `RaidFleetPanel.AppendSquadron`: 습격 창 둘째 줄 "방어 편대 4/6척 · 집중 호위함 2 · 다시 만드는 중 1:20 · 드론 막음" (편대가 없으면 줄 없음)
  - 시험 `RaidFleetTests.Squadron_SizeFromShipyards_RebuildsAndAttacks`
- tycoon만: `LR_DefenseSquadron` 준비 중 뗌 · 설명 · tycoon `RaidFleetConfig.asset` 연결 (`LinkedResearchSetup` · `LinkedResearchTycoonTests`)
- 서사판에 합칠 때: 바닥 파일 그대로라 충돌 없음 — 서사판에서 편대를 열려면 서사판 설정 에셋에 연계 연구를 연결
- [x] narrative에 합침 (2026-12-25 · 편대 연구 비움 = 안 열림)

## M-467. 외부 위협 2차 ④ 편대 3D · 함선을 눌러 집중 목표 (2026-12-08, `main` — tycoon f888ede6과 같은 파일)

- CONNECT 12번 (사용자 결정 2026-12-07 "자동 + 집중 목표 지정"): 편대가 바깥 화면에 보이고, 함선을 눌러 집중 목표를 고름
  - `RaidFleetSystem`: 알림 `SquadronFired` (집중 목표 번호 · -1 = 노림 규칙, 피해 직전) · `SquadronShipLost` (기함 일제 사격 잃음 — `LoseSquadronShip` 한 길) · 개발용 `DevFillSquadron` · `DevLoseSquadronShip` (판정 · 난수 순서 그대로)
  - `RaidFleetView` (`[DefaultExecutionOrder(-10)]`): 편대함 = 정거장 배 모형 (`AmbientSpace.CreateShip`) · 가동 조선소 (편대 연계 연구의 필요 · 계통 모듈)에서 나와 정거장과 함대 사이 V자 진형 · 공격마다 쌍발 궤적 (차가운 흰빛) · 잃으면 기함 주포 궤적 → 폭발 → 흩어짐 · 규모가 줄거나 습격이 끝나면 조선소로 돌아감 / 편대 규모 > 0이면 함선을 눌러 `SetSquadronFocus` (`InputGate.ConsumeClick` — 모듈 선택으로 안 넘어감) · 집중 표 = 네모 모서리 넷 (조준 테의 둥근 호와 모양으로 구분) · 마우스가 올라간 함선 = 같은 표 옅게 / 편대 연구가 비면 (main · 서사판 지금 설정) 규모 0 → 아무것도 안 보이고 클릭도 그대로
  - `AmbientSpace.CreateShip` · `ShipModelLength` (배 만들기를 공개 — 기존 보급선 · 화물선 · 지나가는 배는 그대로)
  - `RaidFleetPanel`: 집중 줄 글 "함선을 눌러 집중 목표" · "(다시 누르면 풀림)"
  - 개발 메뉴 `Dev - Squadron: Ready Now (Research + Fill)` · `Dev - Squadron: Lose One (Flagship Salvo)` · 방어 기록에 편대 줄
  - 시험 `RaidFleetTests.Squadron_SizeFromShipyards_RebuildsAndAttacks`에 알림 두 줄 (노림 규칙 = -1 · 집중 목표 번호)
- 서사판에 합칠 때: 바닥 파일 그대로라 충돌 없음
- [x] narrative에 합침 (2026-12-25 · 편대 규모 0 = 안 보임)

## M-468. 외부 위협 2차 ⑤ 개발 메뉴 · 타이쿤판 PC 이전 기록 (2026-12-08, `main` — tycoon 311afbd0 · c229ecb2와 같은 파일)

- `RaidFleetSystem.DevSetKillScore` (개발 메뉴 · 확인용 — 판정 · 저장 그대로) · 개발 메뉴 `Dev - Defense Branch: Ready (Defense Lv + Kills)` (방어 연구를 갈래 레벨까지 · 격추 점수를 조건까지 → 연구 화면 갈래 카드 확인)
- `HANDOFF.md` 5번: 타이쿤판 개발 PC (mbc) → 원래 PC (wlstn)로 옮김 — 옮길 것 · 원래 PC 준비 (타이쿤판은 따로 작업 폴더) · 멈춘 자리
- `CONNECT_1121.md` 12번 진행 줄: ⑤ 화면 확인 · 봇 준비 · ⑥ 결정 (습격이 엔드리스 단계마다 커짐 · 프리즘 빛 반격 · 정예 기함)
- 봇 쪽 (`BalanceBotExpansion.UseSquadron` · `BalanceRun.StepRaidTwo` · `BalanceRunner.RaidTwoLine`)은 tycoon만 — main 봇 파일과 이미 다름
- 서사판에 합칠 때: 충돌 없음
- [x] narrative에 합침 (2026-12-25)

## M-469. 외부 위협 2차 ⑤ 봇 측정 결과 · ⑥ 엔드리스 2차 (정예 기함 · 빛 반격 · 습격 배율) (2026-12-22, `main` — tycoon da0bd1e5 · 3aad4b94와 같은 파일)

- `RaidFleetSystem`: `EndlessScale` (습격 배율 고리 — 정거장 크기 · 방문 배율 상한 위에 곱함) · `EliteFlagship` (정예 기함 고리) · `FireBeam(모듈, 피해)` (포탑 반격과 같은 노림 대상을 한 번 침) · 알림 `PartRevived` · `BeamFired`. **고리를 끼우지 않는 판은 예전 그대로** (난수 순서도 같음) — 지금 끼우는 곳은 타이쿤판 `SymbolSystem`뿐
- `RaidFleetConfig`: 정예 기함 파츠 체력 ×1.5 · 방패 발생기 90초 뒤 한 번 되살아남 · 격추 점수 +5 · **갈래 격추 조건 20 → 12** (사용자 결정 2026-12-22, tycoon 150분 × 6판에서 20은 평균 120분에야 닿음 — 설정 에셋이 있으면 에셋 값이 우선)
- `RaidFleetView`: 정예 기함 장식 띠 · 빛 금색 · 방패 되살아남 · 프리즘 빛기둥 (`_beamMaterial`이 비면 맞은 자리만) · `LightBeamFx.Configure` · `SetLevel` · `RaidFleetPanel` "정예" · "(N초 뒤 되살아남)"
- `FontCoverageTests`: 보간 문자열 안에 또 든 문자열도 읽음 (정예 알림의 줄표가 네모로 나온 것을 놓쳤던 자리)
- 봇 · `SymbolSystem` · `SymbolConfig` · `TycoonSetup`은 tycoon만
- 확인: tycoon EditMode 1139 모두 통과 · 플레이 화면 확인 / main은 컴파일만 확인 (Unity로 열지 않음)
- 서사판에 합칠 때: 충돌 없음 예상. 정예 기함 · 빛 반격을 쓰려면 고리를 따로 끼워야 함
- [x] narrative에 합침 (2026-12-25 · 정예 기함 · 빛 반격 고리 안 끼움)

## M-470. 주민 부탁 환풍구가 기둥 뒤에 걸리던 것 (2026-12-22, `main` — tycoon과 같은 파일)

- 증상 (검증 판 2 · 3, PLAYCHECK_CONNECT 고칠 거리 "12단계 부탁 표시가 코어 안 기둥 뒤"): 환풍구 자리 = 좌표 씨앗이라 코어는 매 판 같은 벽 가운데, 방 가운데 쪽에서 보면 바로 앞 기둥에 가림. 위치 표시 테두리는 기둥 위에 겹쳐 보여 기둥에 대고 F를 누르게 됨
- `InteriorSpots.MostSeen` (새): 벽 자리 후보 앞 12개 중 처음 서는 자리 둘레 8곳 + 갈 수 있는 바닥에서 가장 잘 보이는 것 · `Sight`를 거리 / 가림(`Unblocked`)으로 나눔 (판정 그대로)
- `InteriorRequests.FindVentSpot`이 씨앗 첫 자리 대신 이것을 씀 — 사고 · 현장 수리 자리는 그대로
- 확인: tycoon 플레이에서 코어 환풍구 = 처음 서는 자리에서 1.3 m · F로 끝남 / main은 컴파일만 확인
- 서사판에 합칠 때: 충돌 없음 예상 (튜토리얼 · 1장 안내의 부탁도 같은 길)
- [x] narrative에 합침 (2026-12-25)

## M-471. 근접 방어 연구 = 방어 갈래 반격형을 여는 또 다른 길 (2026-12-22, `main` — tycoon과 같은 파일)

- 결정 (사용자 2026-12-22): 격추 누적을 채우면 세 갈래 모두, 모자라도 연계 연구 "근접 방어" (침입 드론을 직접 1회 끄면 바로 완료 · 안 껐으면 줄 레벨에서 비용을 내고 연구)를 마치면 **반격형만**. 방어 연구 레벨은 둘 다 필요
- `RaidFleetConfig._closeDefenseResearch` (비우면 예전 그대로) · `RaidFleetSystem.CanChoose(갈래)` · `BranchKillsReached` · `CloseDefenseDone` · `CanChooseBranch` = 하나라도 열림
- 연구 카드 (`DefenseBranchUi`): 닫힌 갈래 = "잠김 (함선 격추 N/M)" · 열린 것이 하나면 [갈래 바꾸기] 없음 · 시험 `CloseDefense_OpensCounterOnly_WithoutKills`
- tycoon만: `LR_CloseDefense` 준비 중 풀림 · 타이쿤 `RaidFleetConfig.asset` 연결
- 확인: tycoon EditMode 1140 모두 통과 · 플레이에서 카드와 [이 갈래로 정하기] 마우스 입력 / main은 컴파일만 확인
- 서사판에 합칠 때: 충돌 없음 예상. 근접 방어를 쓰려면 `RaidFleetCampaign.asset`에 연구를 연결 (비우면 격추로만)
- [x] narrative에 합침 (2026-12-25 · 근접 방어 연구 비움 = 안 열림)

## M-472. 위치 표시가 모퉁이를 가리킴 · 승강기 목적지 미리 고름 (2026-12-23, `main` — tycoon과 같은 파일)

- 결정 (사용자 2026-12-22): "모퉁이 표시에 승강기 목적지 표시 더해서". 까닭 = 사용자 플레이에서 안에서 코어 쪽 문 찾기가 오래 걸림
- 문 · 승강기 · 사고 자리가 벽에 가렸으면 걸어가는 길의 모퉁이를 "이쪽으로"로 가리킴 (`InteriorFocusGuide` · `InteriorSpots.Corner` · `InteriorWalkField`). 보이면 예전처럼 목표 테두리
- 같은 방으로 가는 문이 여럿이면 보이는 것 중 가까운 것, 다 가렸으면 걸어서 가까운 것
- 문 앞에 서면 (앞뒤 1.5 m · 옆 1.2 m) 문 너머 안쪽을 가리킴 (`InteriorMode.UpdateFocusMarker`) — 전에는 화살표가 발밑의 문을 가리켰음
- 승강기 지도 (`InteriorTransitPanel` · `InteriorTransitRoutes`): 사고 난 곳 또는 그쪽으로 가는 층이 골라진 채 열리고 "사고 난 곳" 표시
- `InteriorBuilder.TryGetWayPoint`의 `doors`가 (문 자리, 나가는 방향) 목록으로 바뀜
- 확인: tycoon EditMode 모두 통과 · 플레이에서 실제 키 · 마우스 입력으로 가려진 자리에서 여섯 길 / main은 컴파일만 확인
- 서사판에 합칠 때: `InteriorMode` · `InteriorXRayMap`은 판마다 달라 충돌할 수 있음
- [x] narrative에 합침 (2026-12-25 · 충돌 없음)

## M-473. 판이 연구 · 등급 없이 여는 편의 (2026-12-25, `main` — narrative 1f11935e '공통 대기'에서 옮김)

**main에 넣은 것**

- `ResearchEffects.SetBoardUnlocks(무료 몫, 효과)` · `BoardOpened` · `BoardValue`: 판이 통째로 넣음 (세이브 없음 — 여는 쪽이 불러온 뒤 다시 넣음). 효과는 레벨 · 연계 값이 없을 때만 읽힘
- 새 enum `Data/ConvenienceFeature` (연구소 쉼 알림 · 사고 잦음 칩 · 파손 목록 · 전력 끄는 차례 · 이민선 예보 · 노림 표시) — 여섯 곳의 무료 몫 판정이 등급보다 먼저 `BoardOpened`를 봄
- 습격 창 노림 줄 아래 [규칙 바꾸기] (`RaidFleetPanel`, 방어 목표 규칙이 켜졌을 때만)
- 시험 `BoardUnlocksTests` 3
- 확인: main은 컴파일만 (게임 · 편집기 · 시험 어셈블리 오류 0) · narrative EditMode 1161 모두 통과

### `tycoon` 합칠 때
- [ ] 아무도 부르지 않으면 예전 그대로. 단 방어 목표 규칙이 켜진 판은 습격 창에 [규칙 바꾸기]가 새로 보임 — 화면 확인

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (1f11935e, D-21 '코어가 배운다'가 장마다 엶)

## M-474. 봇 측정 고리 넷 (2026-12-25, `main` — narrative 553b7ea9 '공통 대기'에서 옮김)

**main에 넣은 것** (`Editor/Balance/BalanceBot.cs`)

- `ShowerBlocksFor`: 유성우 예보 한 번에 장갑 격벽으로 막을 수 (null = 6)
- `DecoyArmor`: 평소 외곽 미끼 장갑 격벽 (기본 켬)
- `ResearchFirst`: 성향 순서보다 먼저 할 연구 분야 (남은 단계가 있으면 그 몫을 기다림)
- `HoldForUpkeep`: 참이면 정비비를 못 낸 때처럼 새 건설 대신 저축 · `NightDeficit` (읽기)
- 연구 시작은 같은 동작을 `TryStartResearch`로 뺌

### `tycoon` 합칠 때
- [ ] 비우면 예전과 같음. `BalanceBot.cs`가 판마다 달라 충돌할 수 있음 — 합친 뒤 같은 시드의 `timeseries.csv`가 전과 같은지 비교

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (553b7ea9, 캠페인 봇이 채움)

## M-475. 봇 합성 상한 고리 (2026-12-25, `main` — narrative 611860f0 '공통 대기'에서 옮김)

**main에 넣은 것** (`Editor/Balance/BalanceBotExpansion.cs`)

- `BalanceBot.SynthesisCap`: 레시피마다 진화 모듈을 몇 개까지 합성할지 (진행 중 합성 포함, null = 1)

### `tycoon` 합칠 때
- [ ] 비우면 예전과 같음 (레시피마다 1). M-474와 함께 같은 시드 비교

### `narrative` 합칠 때
- [x] 같은 내용이 이미 있음 (611860f0, 캠페인 봇이 치안이 모자라면 보안청을 하나씩 더)
