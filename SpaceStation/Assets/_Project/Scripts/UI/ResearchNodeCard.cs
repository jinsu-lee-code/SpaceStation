using System;
using System.Collections.Generic;
using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>효과 칩 글: ResearchStat + 값 → "아이콘 짧은 말 값" (그 레벨의 최종값, 옛 창 설명 줄과 같은 데이터).</summary>
    public static class ResearchStatText
    {
        private const char Nb = ' '; // 칩 안 공백 (U+00A0은 글꼴에 없어 네모로 나옴 — 칩은 <nobr>로 묶어 줄이 끊기지 않게)

        private enum Kind
        {
            Percent,      // 0.25 = 25 %
            Multiplier,   // 0.95 = -5 %, 1.5 = +50 %
            PercentPoint, // 0.1 = +10 %p
            Count,        // +N
            Cells,        // +N칸
            Seconds,      // N초
            SecondsAdd,   // +N초 (⑧ 레벨 값에 더하는 초)
            Flag,         // 켜짐
            Plain,        // N
        }

        /// <summary>그 값의 짧은 이름이 표에 있는지 (없으면 칩에 enum 이름이 그대로 나옴 — 시험이 모든 값을 봄).</summary>
        public static bool HasLabel(ResearchStat stat)
        {
            Describe(stat, out string label, out _);
            return label != stat.ToString();
        }

        public static string Chip(ResearchModifier m, string fallbackIcon)
        {
            Describe(m.Stat, out string label, out var kind);
            return $"<nobr>{HudTheme.Icon(ResearchStatIcons.Icon(m.Stat, fallbackIcon))}{Nb}{label}{Nb}{Value(kind, m.Value)}</nobr>";
        }

        private static string Value(Kind kind, float v)
        {
            switch (kind)
            {
                case Kind.Percent: return $"{v * 100f:0.#}%";
                case Kind.Multiplier:
                    float p = (v - 1f) * 100f;
                    return Mathf.Abs(p) < 0.05f ? "0%" : p > 0f ? $"+{p:0.#}%" : $"-{-p:0.#}%";
                case Kind.PercentPoint: return v >= 0f ? $"+{v * 100f:0.#}%p" : $"-{-v * 100f:0.#}%p"; // ⑧ 재건축비 -10%p
                case Kind.Count: return v >= 0f ? $"+{v:0.#}" : $"-{-v:0.#}";
                case Kind.Cells: return $"+{v:0.#}칸";
                case Kind.Seconds: return $"{v:0.#}초";
                case Kind.SecondsAdd: return v >= 0f ? $"+{v:0.#}초" : $"-{-v:0.#}초";
                case Kind.Flag: return v > 0.5f ? "켜짐" : "꺼짐";
                default: return $"{v:0.#}";
            }
        }

        private static void Describe(ResearchStat stat, out string label, out Kind kind)
        {
            switch (stat)
            {
                case ResearchStat.RepairCostRate: label = "수리비"; kind = Kind.Percent; return;
                case ResearchStat.RepairDuration: label = "수리"; kind = Kind.Seconds; return;
                case ResearchStat.DecayMultiplier: label = "노후 속도"; kind = Kind.Multiplier; return;
                case ResearchStat.DurabilityEfficiencyFloor: label = "노후 효율 최저"; kind = Kind.Percent; return;
                case ResearchStat.RebuildCostMultiplier: label = "재건축비"; kind = Kind.Multiplier; return;
                case ResearchStat.DefenseRadiusBonus: label = "실드 · 포탑 반경"; kind = Kind.Cells; return;
                case ResearchStat.HitImmunityChance: label = "파손 면역"; kind = Kind.Percent; return;
                case ResearchStat.RicochetChance: label = "튕김 명중"; kind = Kind.Percent; return;
                case ResearchStat.TurretInterceptMultiplier: label = "격추"; kind = Kind.Multiplier; return;
                case ResearchStat.TurretMaxIntercept: label = "격추 상한"; kind = Kind.Percent; return;
                case ResearchStat.LifeSupportProductionMultiplier: label = "산소 · 물 · 식량"; kind = Kind.Multiplier; return;
                case ResearchStat.AdjacencyBonusBoost: label = "좋은 인접"; kind = Kind.PercentPoint; return;
                case ResearchStat.MiningBonus: label = "채굴 금속"; kind = Kind.Count; return;
                case ResearchStat.MinPowerEfficiency: label = "최소 효율"; kind = Kind.Percent; return;
                case ResearchStat.SolarMultiplier: label = "태양광"; kind = Kind.Multiplier; return;
                case ResearchStat.BatteryMultiplier: label = "배터리"; kind = Kind.Multiplier; return;
                case ResearchStat.SatisfactionCapBonus: label = "만족 상한"; kind = Kind.Count; return;
                case ResearchStat.ServiceRadiusBonus: label = "의료 · 휴게 반경"; kind = Kind.Cells; return;
                case ResearchStat.HousingBonus: label = "수용"; kind = Kind.Count; return;
                case ResearchStat.BuildCostMultiplier: label = "건설비"; kind = Kind.Multiplier; return;
                case ResearchStat.DemolishRefundRate: label = "철거 환급"; kind = Kind.Percent; return;
                case ResearchStat.StorageBonusAdd: label = "창고 한도"; kind = Kind.Count; return;
                case ResearchStat.MaintenanceAutomation: label = "자동 정비"; kind = Kind.Flag; return;
                case ResearchStat.EarlyWarningSeconds: label = "조기 경보"; kind = Kind.Seconds; return;
                case ResearchStat.MeteorTargetPreview: label = "맞을 곳 표시"; kind = Kind.Flag; return;
                case ResearchStat.ResidentLifeConsumption: label = "주민 소비"; kind = Kind.Multiplier; return;
                case ResearchStat.RelayPowerBonus: label = "통신"; kind = Kind.Count; return;
                case ResearchStat.ServiceRadiusExtra: label = "서비스 반경"; kind = Kind.Cells; return;
                case ResearchStat.HeatOutputMultiplier: label = "발열"; kind = Kind.Multiplier; return;
                case ResearchStat.SecurityRadiusExtra: label = "치안 반경"; kind = Kind.Cells; return;
                case ResearchStat.TensionCalmBonus: label = "긴장 완화"; kind = Kind.Count; return;
                case ResearchStat.OreVeinReach: label = "광맥 닿는 거리"; kind = Kind.Cells; return;
                case ResearchStat.WarmRangeMax: label = "온기 위 끝"; kind = Kind.Plain; return;
                case ResearchStat.GridRangeBonus: label = "배전 범위"; kind = Kind.Cells; return;
                case ResearchStat.SpreadDelaySeconds: label = "확산까지"; kind = Kind.Seconds; return;
                case ResearchStat.SpreadDamage: label = "번진 피해"; kind = Kind.Plain; return;
                case ResearchStat.EvacuationShare: label = "미리 대피"; kind = Kind.Percent; return;
                case ResearchStat.ServiceHubRelay: label = "허브 중계"; kind = Kind.Count; return;
                case ResearchStat.FrameExposureScale: label = "노출 무게"; kind = Kind.Multiplier; return;
                case ResearchStat.PowerPriorityAuto: label = "전력 배분 자동"; kind = Kind.Flag; return;
                // ⑧ 연계 연구 첫 묶음 (2026-11-30) — enum 이름이 카드에 그대로 나오지 않게
                case ResearchStat.VeinRespawnDelay: label = "새 광맥 신호까지"; kind = Kind.Seconds; return;
                case ResearchStat.DisconnectGrace: label = "끊겨도 가동"; kind = Kind.Seconds; return;
                case ResearchStat.DemolishRefundExtra: label = "철거 환급"; kind = Kind.PercentPoint; return;
                case ResearchStat.RebuildCostExtra: label = "재건축비"; kind = Kind.PercentPoint; return;
                case ResearchStat.EarlyWarningExtra: label = "조기 경보"; kind = Kind.SecondsAdd; return;
                case ResearchStat.RemoteFieldRepair: label = "원격 현장 수리"; kind = Kind.Flag; return;
                case ResearchStat.IncidentForecast: label = "다음 사고 예고"; kind = Kind.Flag; return;
                case ResearchStat.ResidentComplaintCause: label = "불만 원인 표시"; kind = Kind.Flag; return;
                // ⑨ 자동화 줄 (2026-11-30)
                case ResearchStat.AutomationRuleSlots: label = "정비 규칙 칸"; kind = Kind.Count; return;
                case ResearchStat.AutoRepair: label = "자동 수리"; kind = Kind.Flag; return;
                case ResearchStat.ResearchQueueSlots: label = "연구 대기열 칸"; kind = Kind.Plain; return;
                // ⑩-3 수리 자동 우선순위 (2026-11-30)
                case ResearchStat.RepairPriorityRules: label = "수리 순서 규칙"; kind = Kind.Flag; return;
                // ⑩-5 이민선 예보 (2026-11-30)
                case ResearchStat.ImmigrationForecast: label = "이민선 예보"; kind = Kind.Flag; return;
                // ⑩-7 방어 목표 우선순위 (2026-11-30)
                case ResearchStat.DefensePriorityRules: label = "방어 목표 규칙"; kind = Kind.Flag; return;
                // ⑩-8 정거장 행사 (2026-11-30)
                case ResearchStat.StationEvents: label = "정거장 행사"; kind = Kind.Flag; return;
                case ResearchStat.ImmigrantPerRide: label = "탈것마다 이민선 승객"; kind = Kind.Count; return;
                // ⑪-1 남은 연계 연구 (2026-12-01)
                case ResearchStat.CargoIntervalMultiplier: label = "화물선 간격"; kind = Kind.Multiplier; return;
                case ResearchStat.SpecialistAdjacentShare: label = "맞닿은 모듈 직업 효과"; kind = Kind.Percent; return;
                default: label = stat.ToString(); kind = Kind.Plain; return;
            }
        }
    }

    /// <summary>고정 카드 버튼 상태 (셋째 단추 = 연구 포인트 할인, ④ 레시피 카드에서는 [합성 탭]).</summary>
    public struct ResearchCardButtons
    {
        public bool Start, StartEnabled, Cancel, CancelArmed, Point, PointOn;
        public string PointText;
        /// <summary>시작 단추 글 (null = "연구 시작", ④ 레시피 = "해금 연구 시작").</summary>
        public string StartText;
        /// <summary>⑩-1 대기열 단추 (셋째 단추 자리 — 연구 포인트 단추와 함께 나오지 않음, <see cref="ResearchQueueUi.Apply"/>) · 글.</summary>
        public bool Queue;
        public string QueueText;
    }

    /// <summary>
    /// 연구 화면 ③ 안내 카드 (마우스 올림) · 고정 카드 (클릭) — ④ 레시피 · ⑥ 다리 · ⑧ 연계 방패도 같은 틀 (내용 글만 따로) (docs/DESIGN_research_screen.md 1-6): 테크 틀 (<see cref="HoloUi.TechPanel"/>, 처음 안내 카드와 같은 꼴),
    /// 아이콘 + 이름 / 효과 칩 / 조건 칩 (등급 · 인구 · 필요 레벨) / 비용 칩 (자원 · 전력 · 시간 · 포인트) / 막힌 까닭 한 줄 (경고 아이콘 + 글 — 색만 X) / 키 줄.
    /// 고정 카드 = 같은 내용 + [시작] · [취소] · [연구 포인트] 단추 (Q4: 고르기 + [시작]) + "시작 비용은 취소해도 돌려받지 않습니다" 작은 줄.
    /// 안내 카드는 마우스를 받지 않음 (카드가 노드 마우스를 가로채 깜빡이지 않게). 글은 바뀔 때만 다시 쓰고 크기를 맞춤.
    /// </summary>
    public sealed class ResearchNodeCard
    {
        public const float Width = 420f;
        private const float Pad = 20f;
        private const float ButtonHeight = 44f, NoteHeight = 22f;
        private const float BodySize = 16f;
        /// <summary>④ 그림 칩 줄 (슬롯을 주는 모듈): 높이 · 칩 사이 · 가장 많이.</summary>
        public const float PictureHeight = 34f, PictureGap = 6f;
        public const int MaxPictures = 5;

        private readonly RectTransform _rect;
        private readonly TMP_Text _text, _note;
        private readonly Button _start, _cancel, _point;
        private readonly TMP_Text _startLabel, _cancelLabel, _pointLabel;
        // ⑩-1 대기열 단추 (셋째 단추 자리)
        private Button _queue;
        private TMP_Text _queueLabel;
        private readonly bool _pinned;
        private readonly HoloUi _ui;
        private string _shownText, _shownNote;
        private ResearchCardButtons _shownButtons;
        private bool _hasButtons;
        // ④ 그림 칩 (모듈 그림 + 이름)
        private RectTransform _pictureRow;
        private readonly List<(RectTransform Rect, Image Icon, TMP_Text Name)> _pictures = new List<(RectTransform, Image, TMP_Text)>();
        private readonly List<ModuleData> _pictureData = new List<ModuleData>();

        public RectTransform Rect => _rect;
        public bool Visible => _rect.gameObject.activeSelf;
        public Vector2 Size => _rect.sizeDelta;
        /// <summary>카드가 보고 있는 노드 (0 = 없음, 레벨 1 ~ 8 · ④ <see cref="ResearchTreeLayer.RecipeKey"/> + 번호 · ⑥ <see cref="ResearchTreeLayer.BridgeKey"/> + 쪽 · ⑧ <see cref="ResearchTreeLayer.LinkedKey"/> + 번호).</summary>
        public int Level { get; set; }

        private ResearchNodeCard(HoloUi ui, RectTransform rect, TMP_Text text, TMP_Text note, Button start, Button cancel, Button point, bool pinned)
        {
            _ui = ui;
            _rect = rect;
            _text = text;
            _note = note;
            _start = start;
            _cancel = cancel;
            _point = point;
            _pinned = pinned;
            _startLabel = start != null ? start.GetComponentInChildren<TMP_Text>() : null;
            _cancelLabel = cancel != null ? cancel.GetComponentInChildren<TMP_Text>() : null;
            _pointLabel = point != null ? point.GetComponentInChildren<TMP_Text>() : null;
        }

        /// <param name="queue">⑩-1 대기열 단추 (넣기 · 빼기 · ④ 카드 = 비우기)</param>
        /// <summary>카드 안쪽 불투명 판 색 · 틀 안쪽으로 들인 폭 (틀의 깎인 모서리 밖으로 나가지 않게).</summary>
        public static readonly Color SolidBackColor = new Color(0.02f, 0.06f, 0.1f, 0.97f);
        public const float SolidBackInset = 8f;

        /// <summary>
        /// 꽉 찬 진한 바탕 (2026-12-01 사용자 고른 안): 테크 틀 채움 그림은 가운데가 반투명이라 카드 아래 노드 표시가 글 위로 비쳤음 (정거장 행사 카드 "조건" 글자) →
        /// 틀 안쪽에 단색 판을 깔음 (채움 위 · 틀 선 아래 — 틀 · 번짐 · 빗금 모양은 그대로).
        /// </summary>
        private static void AddSolidBack(RectTransform card)
        {
            var solid = HoloUi.Decorative(HoloUi.Rect("SolidBack", card));
            HoloUi.Stretch(solid, new Vector2(SolidBackInset, SolidBackInset), new Vector2(-SolidBackInset, -SolidBackInset));
            var frame = card.Find("Frame");
            if (frame != null)
                solid.SetSiblingIndex(frame.GetSiblingIndex()); // 틀 선 바로 아래
            else
                solid.SetAsFirstSibling();
            var image = solid.gameObject.AddComponent<Image>();
            image.sprite = null;
            image.type = Image.Type.Simple;
            image.color = SolidBackColor;
            image.raycastTarget = false;
        }

        public static ResearchNodeCard Create(HoloUi ui, RectTransform parent, bool pinned, Action start = null, Action cancel = null, Action point = null, Action queue = null)
        {
            var rect = HoloUi.Rect(pinned ? "PinnedCard" : "HoverCard", parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(Width, 200f);
            var accent = HudTheme.Accent;
            ui.TechPanel(rect.gameObject, new Color(0.03f, 0.08f, 0.12f, 0.94f), new Color(accent.r, accent.g, accent.b, pinned ? 0.85f : 0.6f), null, pinned ? 0.3f : 0.18f); // 고정 카드 = 테두리 · 번짐이 더 밝음 (밝기로 구분)
            AddSolidBack(rect);
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = pinned; // 안내 카드는 마우스를 받지 않음
            group.interactable = pinned;
            var back = rect.GetComponent<Image>();
            if (back != null)
                back.raycastTarget = pinned;

            var text = ui.Label(rect, "", BodySize, TextAlignmentOptions.TopLeft, wrap: true);
            text.lineSpacing = 4f;
            HoloUi.Place(text.rectTransform, new Vector2(Pad, -Pad), new Vector2(Width - 2f * Pad, 100f));

            TMP_Text note = null;
            Button s = null, c = null, p = null, q = null;
            if (pinned)
            {
                note = ui.Label(rect, "", 13f, TextAlignmentOptions.MidlineLeft, wrap: true);
                s = ui.TechButton(rect, "연구 시작", 16f, () => start?.Invoke());
                c = ui.TechButton(rect, "취소", 16f, () => cancel?.Invoke());
                p = ui.TechButton(rect, "", 13f, () => point?.Invoke());
                q = ui.TechButton(rect, ResearchQueueUi.AddText, 16f, () => queue?.Invoke()); // ⑩-1 셋째 단추 자리 (연구 포인트 단추와 함께 나오지 않음)
                foreach (var b in new[] { s, c, p, q })
                {
                    var rt = (RectTransform)b.transform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
                }
                Place(s, new Vector2(-Pad, Pad), new Vector2(150f, ButtonHeight));
                Place(c, new Vector2(-Pad, Pad), new Vector2(150f, ButtonHeight));
                Place(p, new Vector2(-Pad - 158f, Pad), new Vector2(170f, ButtonHeight));
                Place(q, new Vector2(-Pad - 158f, Pad), new Vector2(170f, ButtonHeight));
                q.gameObject.SetActive(false);
                var nrt = note.rectTransform;
                nrt.anchorMin = nrt.anchorMax = nrt.pivot = new Vector2(0f, 0f);
                nrt.anchoredPosition = new Vector2(Pad, Pad + ButtonHeight + 6f);
                nrt.sizeDelta = new Vector2(Width - 2f * Pad, NoteHeight);
            }
            rect.gameObject.SetActive(false);
            var card = new ResearchNodeCard(ui, rect, text, note, s, c, p, pinned);
            card._queue = q;
            card._queueLabel = q != null ? q.GetComponentInChildren<TMP_Text>() : null;
            return card;
        }

        private static void Place(Button b, Vector2 position, Vector2 size)
        {
            var rt = (RectTransform)b.transform;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        public void Show(bool on)
        {
            if (_rect.gameObject.activeSelf != on)
                _rect.gameObject.SetActive(on);
        }

        public void SetPosition(Vector2 center) => _rect.anchoredPosition = new Vector2(Mathf.Round(center.x), Mathf.Round(center.y));

        /// <summary>내용 (글이 바뀔 때만 다시 쓰고 높이를 맞춤). 반환 = 크기가 바뀌었는지.</summary>
        public bool SetContent(string text, string note, ResearchCardButtons buttons)
        {
            bool changed = false;
            if (text != _shownText)
            {
                _shownText = text;
                _text.SetText(text);
                changed = true;
            }
            if (_pinned)
            {
                if (note != _shownNote)
                {
                    _shownNote = note;
                    _note.SetText(note ?? "");
                }
                if (!_hasButtons || !Same(buttons, _shownButtons))
                {
                    _hasButtons = true;
                    _shownButtons = buttons;
                    SetActive(_start, buttons.Start);
                    _start.interactable = buttons.StartEnabled;
                    _startLabel.SetText(buttons.StartText ?? "연구 시작");
                    SetActive(_cancel, buttons.Cancel);
                    _cancelLabel.SetText(buttons.CancelArmed ? "<b>취소 확인</b> (Enter)" : "취소");
                    SetActive(_point, buttons.Point && !buttons.Queue);
                    if (buttons.Point)
                        _pointLabel.SetText(buttons.PointText ?? "");
                    if (_queue != null) // ⑩-1
                    {
                        SetActive(_queue, buttons.Queue);
                        if (buttons.Queue)
                            _queueLabel.SetText(buttons.QueueText ?? ResearchQueueUi.AddText);
                    }
                    changed = true;
                }
            }
            if (changed)
                Fit();
            return changed;
        }

        private static bool Same(ResearchCardButtons a, ResearchCardButtons b)
            => a.Start == b.Start && a.StartEnabled == b.StartEnabled && a.Cancel == b.Cancel && a.CancelArmed == b.CancelArmed
               && a.Point == b.Point && a.PointOn == b.PointOn && a.PointText == b.PointText && a.StartText == b.StartText
               && a.Queue == b.Queue && a.QueueText == b.QueueText;

        private static void SetActive(Button b, bool on)
        {
            if (b.gameObject.activeSelf != on)
                b.gameObject.SetActive(on);
        }

        /// <summary>
        /// ④ 글 아래 그림 칩 줄 (모듈 그림 + 이름 — 레시피 슬롯이 0일 때 "슬롯을 주는 모듈"). null · 빈 목록 = 없음. 바뀔 때만 다시 놓고 크기를 맞춤.
        /// </summary>
        public void SetPictures(IReadOnlyList<ModuleData> modules)
        {
            int n = modules != null ? Mathf.Min(modules.Count, MaxPictures) : 0;
            bool changed = n != _pictureData.Count;
            for (int i = 0; !changed && i < n; i++)
                changed = _pictureData[i] != modules[i];
            if (!changed)
                return;
            _pictureData.Clear();
            for (int i = 0; i < n; i++)
                _pictureData.Add(modules[i]);
            if (n > 0 && _pictureRow == null)
            {
                _pictureRow = HoloUi.Rect("Pictures", _rect);
                HoloUi.Place(_pictureRow, new Vector2(Pad, -Pad), new Vector2(Width - 2f * Pad, PictureHeight));
            }
            float chip = n > 0 ? (Width - 2f * Pad - (n - 1) * PictureGap) / n : 0f;
            for (int i = 0; i < Mathf.Max(n, _pictures.Count); i++)
            {
                if (i >= _pictures.Count)
                    _pictures.Add(CreatePicture(i));
                var p = _pictures[i];
                bool on = i < n;
                if (p.Rect.gameObject.activeSelf != on)
                    p.Rect.gameObject.SetActive(on);
                if (!on)
                    continue;
                HoloUi.Place(p.Rect, new Vector2(i * (chip + PictureGap), 0f), new Vector2(chip, PictureHeight));
                var data = _pictureData[i];
                p.Icon.sprite = data.Icon;
                p.Icon.enabled = data.Icon != null;
                p.Name.SetText(data.DisplayName);
            }
            if (_pictureRow != null && _pictureRow.gameObject.activeSelf != n > 0)
                _pictureRow.gameObject.SetActive(n > 0);
            Fit();
        }

        private (RectTransform, Image, TMP_Text) CreatePicture(int index)
        {
            var rt = HoloUi.Rect($"Picture{index}", _pictureRow);
            var back = rt.gameObject.AddComponent<Image>();
            back.sprite = _ui.ButtonSprite;
            back.type = Image.Type.Sliced;
            back.color = new Color(0.02f, 0.06f, 0.1f, 0.85f);
            back.raycastTarget = false;
            var icon = HoloUi.Rect("Icon", rt);
            icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0f, 0.5f);
            icon.anchoredPosition = new Vector2(4f, 0f);
            icon.sizeDelta = new Vector2(PictureHeight - 6f, PictureHeight - 6f);
            var image = icon.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            var name = _ui.Label(rt, "", 13f, TextAlignmentOptions.MidlineLeft);
            var nrt = name.rectTransform;
            nrt.anchorMin = Vector2.zero;
            nrt.anchorMax = Vector2.one;
            nrt.offsetMin = new Vector2(PictureHeight + 2f, 0f);
            nrt.offsetMax = new Vector2(-3f, 0f);
            name.enableAutoSizing = true; // 칩이 좁으면 (넷 · 다섯) 글을 줄임
            name.fontSizeMin = 9f;
            name.fontSizeMax = 13f;
            return (rt, image, name);
        }

        private void Fit()
        {
            float w = Width - 2f * Pad;
            float h = Mathf.Ceil(_text.GetPreferredValues(_shownText ?? "", w, 0f).y) + 4f;
            _text.rectTransform.sizeDelta = new Vector2(w, h);
            if (_pictureData.Count > 0 && _pictureRow != null)
            {
                _pictureRow.anchoredPosition = new Vector2(Pad, -(Pad + h + 4f));
                h += PictureHeight + 8f;
            }
            float foot = 0f;
            if (_pinned)
            {
                bool buttons = _shownButtons.Start || _shownButtons.Cancel || _shownButtons.Point || _shownButtons.Queue;
                bool note = !string.IsNullOrEmpty(_shownNote);
                if (buttons)
                    foot += ButtonHeight + 8f;
                if (note)
                    foot += NoteHeight + 2f;
                if (_note.gameObject.activeSelf != note)
                    _note.gameObject.SetActive(note);
                var nrt = _note.rectTransform;
                nrt.anchoredPosition = new Vector2(Pad, Pad + (buttons ? ButtonHeight + 6f : 0f));
            }
            _rect.sizeDelta = new Vector2(Width, Pad * 2f + h + foot);
            HoloUi.RefitDecor(_rect);
        }

        // ---------------- 내용 글 ----------------

        /// <summary>
        /// 카드 글 (레벨 노드 하나): 첫 줄 = 아이콘 + 분야 이름 Lv + 상태, 효과 칩 + 설명 (+ 판 고리 한 줄), 조건 칩 · 비용 칩 (켜짐이 아니면), 막힌 까닭, 키 줄.
        /// 다음 레벨의 판정 · 비용 · 까닭은 모델 (= 옛 창과 같은 판정)을 그대로 씀.
        /// </summary>
        public static string Content(StationSimulation sim, ResearchTreeModel model, int level, bool pinned, bool usePoint, bool cancelArmed)
        {
            var node = model.Node(level);
            if (node == null)
                return "";
            var data = model.Data;
            string field = ResearchStatIcons.FieldName(data, model.Category);
            string fieldIcon = ResearchStatIcons.Field(data, model.Category);
            var sb = new StringBuilder(512);
            sb.Append(HudTheme.Icon(ResearchStatIcons.FirstEffect(node.Data, fieldIcon))).Append(" <b>").Append(field).Append(" Lv.").Append(level).Append("</b>  <size=82%>")
              .Append(StateText(node)).Append("</size>");
            if (node.Data == null)
            {
                sb.Append($"\n<size=88%><color={HudText.Muted}>이 레벨은 아직 준비 중입니다</color></size>");
                return sb.ToString();
            }

            // 효과
            var mods = node.Data.Modifiers;
            if (mods != null && mods.Count > 0)
            {
                sb.Append('\n');
                for (int i = 0; i < mods.Count; i++)
                {
                    if (i > 0)
                        sb.Append(HudText.ChipGap);
                    sb.Append(ResearchStatText.Chip(mods[i], fieldIcon));
                }
            }
            if (!string.IsNullOrEmpty(node.Data.Description))
                sb.Append($"\n<size=84%><color={HudText.Muted}>{node.Data.Description}</color></size>");
            string gateNote = sim.Research.Gate?.Note(data, level); // M-19 판 고리 한 줄
            if (!string.IsNullOrEmpty(gateNote))
                sb.Append($"\n<size=84%>{gateNote}</size>");

            string enterQueue = null;
            if (node.State != ResearchNodeState.Lit)
            {
                AppendConditions(sb, sim, node, level);
                AppendCost(sb, sim, node, level == model.NextLevel && ResearchActions.PointUsable(sim, usePoint));
                if (!string.IsNullOrEmpty(node.Reason) && node.State != ResearchNodeState.Researching && node.State != ResearchNodeState.Paused) // 멈춤 까닭은 첫 줄에
                    sb.Append($"\n{HudTheme.Icon("warning")} <color={HudText.Orange}>{node.Reason}</color>");
                // ⑩-1 연구 대기열 (담긴 차례 · 넣으면 · 가득 참)
                var entry = ResearchQueueUi.LevelEntry(model, level);
                bool now = level == model.NextLevel && node.CanStartNow;
                var mode = ResearchQueueUi.Mode(sim, entry, now);
                sb.Append(ResearchQueueUi.CardLine(sim, entry, mode, now));
                enterQueue = ResearchQueueUi.EnterText(mode, now);
            }
            if (DefenseBranchUi.IsBranchNode(sim, model, level)) // 외부 위협 2차 ② 방어 갈래 (줄기 끝)
                sb.Append(DefenseBranchUi.CardLines(sim));
            sb.Append($"\n<size=78%><color={HudText.Muted}>{KeyLine(node, pinned, cancelArmed, enterQueue)}</color></size>");
            return sb.ToString();
        }

        /// <summary>
        /// 고정 카드 단추 상태 (다음 레벨만 시작 · 취소, 포인트는 보유하고 시작 전일 때만 — 옛 창과 같음).
        /// ⑩-1: 지금 시작할 수 없는 레벨 (다음 레벨 · 앞 레벨이 연구 중이거나 대기열에 담긴 그다음 레벨)에 [대기열에 넣기] · 담긴 레벨에 [대기열에서 빼기] (셋째 단추 자리).
        /// </summary>
        public static ResearchCardButtons Buttons(StationSimulation sim, ResearchTreeModel model, int level, bool usePoint, bool cancelArmed)
        {
            var node = model.Node(level);
            var b = new ResearchCardButtons();
            if (node == null || node.Data == null)
                return b;
            if (level == model.NextLevel)
            {
                bool researching = node.State == ResearchNodeState.Researching || node.State == ResearchNodeState.Paused;
                b.Cancel = researching;
                b.CancelArmed = researching && cancelArmed;
                b.Start = !researching;
                b.StartEnabled = node.Check == ResearchStartResult.Ok;
                b.Point = !researching && sim.Supply.ResearchPoints > 0;
                b.PointOn = ResearchActions.PointUsable(sim, usePoint);
                b.PointText = b.Point ? ResearchActions.PointButtonText(sim, usePoint) : null;
            }
            if (node.State != ResearchNodeState.Lit)
                ResearchQueueUi.Apply(ref b, ResearchQueueUi.Mode(sim, ResearchQueueUi.LevelEntry(model, level), level == model.NextLevel && node.CanStartNow));
            else if (DefenseBranchUi.CanPick(sim, model, level)) // 외부 위협 2차 ② 방어 갈래: 첫 단추 = 정하기 · 셋째 단추 = 미리 보기 바꾸기
            {
                b.Start = true;
                b.StartEnabled = true;
                b.StartText = DefenseBranchUi.PickText;
                b.Queue = DefenseBranchUi.CanCycle(sim, model, level); // 근접 방어로 반격형만 열렸으면 바꿀 것이 없음
                b.QueueText = DefenseBranchUi.CycleText;
            }
            return b;
        }

        /// <summary>고정 카드 작은 줄: 시작 전 = 돌려받지 않음, 취소 확인 중 = 경고.</summary>
        public static string Note(ResearchTreeModel model, int level, bool cancelArmed)
        {
            var node = model.Node(level);
            if (node == null || node.Data == null || level != model.NextLevel)
                return null;
            if (node.State == ResearchNodeState.Researching || node.State == ResearchNodeState.Paused)
                return cancelArmed
                    ? $"{HudTheme.Icon("warning")} <color={HudText.Orange}>한 번 더 Enter = 취소 · 진행률과 시작 비용을 잃습니다</color>"
                    : $"<color={HudText.Muted}>취소하면 진행률과 시작 비용을 잃습니다</color>";
            return $"<color={HudText.Muted}>{ResearchActions.NoRefundLine}</color>";
        }

        // ---------------- ④ 레시피 카드 ----------------

        /// <summary>
        /// 레시피 네모 카드 글: 첫 줄 = 아이콘 + 이름 + 상태, 둘째 줄 = 단계 · 결과 모듈, 해금 = 재료 · 정거장 개수 / 그림자 = 해금 연구 비용 (자원 + 연구 포인트 + 전력 + 시간) ·
        /// 막힌 까닭 (합성 창과 같은 글) · 슬롯이 없으면 "슬롯을 주는 모듈" (그림은 <see cref="SetPictures"/>), 합성 잠김 (해금 선택 · 등급) 한 줄, 키 줄.
        /// 재료 · 결과 효과는 합성 창과 같이 해금 뒤에만 보임 (그림자 = 이름 + 실루엣).
        /// </summary>
        public static string RecipeContent(StationSimulation sim, ResearchTreeModel model, ResearchRecipeNode node, bool pinned, bool cancelArmed)
        {
            if (node == null || node.Recipe == null)
                return "";
            var r = node.Recipe;
            bool hidden = node.State == RecipeNodeState.Hidden;
            var sb = new StringBuilder(512);
            sb.Append(HudTheme.Icon("module")).Append(" <b>").Append(hidden ? "공개 전 레시피" : r.DisplayName).Append("</b>  <size=82%>")
              .Append(RecipeStateText(node)).Append("</size>");
            string field = ResearchStatIcons.FieldName(model != null ? model.Data : null, model != null ? model.Category : r.ResearchCategory);
            if (hidden)
                sb.Append($"\n<size=84%><color={HudText.Muted}>{r.Stage}단계 진화 · {field} Lv.{node.RevealLevel} 완료 시 그림자로 공개</color></size>");
            else
            {
                string cells = r.Result != null ? $" · {r.Result.CellOffsets.Count}칸" : "";
                sb.Append($"\n<size=84%><color={HudText.Muted}>{r.Stage}단계 진화 · 결과 {(r.Result != null ? r.Result.DisplayName : "?")}{cells}</color></size>");
            }

            if (node.State == RecipeNodeState.Unlocked)
            {
                sb.Append($"\n<size=82%><color={HudText.Muted}>재료</color></size>  ");
                bool first = true;
                foreach (var ing in r.Ingredients)
                {
                    if (ing.Module == null)
                        continue;
                    if (!first)
                        sb.Append(" + ");
                    first = false;
                    sb.Append("<nobr>").Append(ing.Module.DisplayName).Append(" ×").Append(ing.Count).Append("</nobr>");
                }
                if (node.Count > 0)
                    sb.Append($"\n<size=82%><color={HudText.Muted}>정거장에</color></size>  {node.Count}개");
            }
            else if (!hidden)
            {
                sb.Append($"\n<size=82%><color={HudText.Muted}>재료 · 결과 효과는 해금 연구를 마치면 공개됩니다</color></size>");
                AppendRecipeCost(sb, sim, node);
                if (node.State == RecipeNodeState.Shadow && !string.IsNullOrEmpty(node.Reason))
                    sb.Append($"\n{HudTheme.Icon("warning")} <color={HudText.Orange}>{node.Reason}</color>");
                if (node.NoSlots)
                    sb.Append($"\n<size=82%><color={HudText.Muted}>레시피 연구 슬롯을 주는 모듈 (합성해 가동하면 슬롯)</color></size>");
            }
            if (node.RuleClosed)
                sb.Append($"\n{HudTheme.Icon("warning")} <color={HudText.Orange}>합성은 {ResearchActions.RecipeLockText(sim, r)}</color>");
            sb.Append($"\n<size=78%><color={HudText.Muted}>{RecipeKeyLine(node, pinned, cancelArmed)}</color></size>");
            return sb.ToString();
        }

        /// <summary>레시피 고정 카드 단추: 그림자 · 시작 가능 = [해금 연구 시작], 연구 중 · 멈춤 = [취소], 공개 뒤 = [합성 탭] (셋째 단추).</summary>
        public static ResearchCardButtons RecipeButtons(ResearchRecipeNode node, bool cancelArmed)
        {
            var b = new ResearchCardButtons();
            if (node == null || node.Recipe == null)
                return b;
            bool researching = node.State == RecipeNodeState.Researching || node.State == RecipeNodeState.Paused;
            b.Cancel = researching;
            b.CancelArmed = researching && cancelArmed;
            b.Start = node.State == RecipeNodeState.Shadow || node.State == RecipeNodeState.Startable;
            b.StartEnabled = node.CanStartNow;
            b.StartText = "해금 연구 시작";
            b.Point = node.State != RecipeNodeState.Hidden;
            b.PointText = b.Point ? $"합성 탭 ({KeyBindings.Label(GameAction.Recipes)})" : null;
            return b;
        }

        /// <summary>레시피 고정 카드 작은 줄 (해금 연구 = 돌려받지 않음 · 취소 확인).</summary>
        public static string RecipeNote(ResearchRecipeNode node, bool cancelArmed)
        {
            if (node == null)
                return null;
            if (node.State == RecipeNodeState.Researching || node.State == RecipeNodeState.Paused)
                return cancelArmed
                    ? $"{HudTheme.Icon("warning")} <color={HudText.Orange}>한 번 더 Enter = 취소 · 진행률과 시작 비용을 잃습니다</color>"
                    : $"<color={HudText.Muted}>취소하면 진행률과 시작 비용을 잃습니다</color>";
            if (node.State == RecipeNodeState.Shadow || node.State == RecipeNodeState.Startable)
                return $"<color={HudText.Muted}>{ResearchActions.NoRefundLine}</color>";
            return null;
        }

        private static string RecipeStateText(ResearchRecipeNode node)
        {
            switch (node.State)
            {
                case RecipeNodeState.Hidden: return $"<color={HudText.Muted}>공개 전</color>";
                case RecipeNodeState.Shadow: return $"<color={HudText.Yellow}>그림자</color>";
                case RecipeNodeState.Startable: return $"<color={HudTheme.GreenHex}>해금 연구 가능</color>";
                case RecipeNodeState.Researching:
                    return $"<color={HudTheme.AccentHex}>해금 연구 {node.Progress * 100f:0}% · 남은 {ResearchActions.FormatTime(node.RemainingSeconds)}</color>"
                           + (node.Rate < 0.999f ? $" <color={HudText.Yellow}>(전력 {node.Rate * 100f:0}%)</color>" : "");
                case RecipeNodeState.Paused:
                    return $"{HudTheme.Icon("pause")} <color={HudText.Orange}>멈춤 {node.Progress * 100f:0}% ({node.Reason})</color>";
                default: return $"<color={HudTheme.GreenHex}>해금</color>";
            }
        }

        /// <summary>해금 연구 비용 칩: 자원 (모자라면 경고 아이콘) · 연구 포인트 · 전력 · 시간 (합성 창 그림자 상세와 같은 값).</summary>
        private static void AppendRecipeCost(StringBuilder sb, StationSimulation sim, ResearchRecipeNode node)
        {
            var cost = node.Cost;
            sb.Append($"\n<size=82%><color={HudText.Muted}>해금 연구</color></size>  ");
            if (cost == null)
            {
                sb.Append("무료");
                return;
            }
            var res = sim.Resources;
            for (int i = 0; i < cost.StartCost.Count; i++)
            {
                var a = cost.StartCost[i];
                if (i > 0)
                    sb.Append(HudText.ChipGap);
                bool lacking = !res.Unlimited && ResourceSimulation.IsStock(a.Type) && res.GetStock(a.Type) < a.Amount;
                string chip = $"{HudTheme.Icon(a.Type)} {a.Amount:0.#}";
                sb.Append(lacking ? $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>{chip}</color></nobr>" : $"<nobr>{chip}</nobr>");
            }
            if (cost.ResearchPoints > 0)
            {
                if (cost.StartCost.Count > 0)
                    sb.Append(HudText.ChipGap);
                bool lacking = sim.Supply.ResearchPoints < cost.ResearchPoints;
                string chip = $"<color={HudText.Muted}>포인트</color> {cost.ResearchPoints}";
                sb.Append(lacking ? $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>포인트 {cost.ResearchPoints}</color></nobr>" : $"<nobr>{chip}</nobr>");
            }
            sb.Append(HudText.ChipGap).Append($"<nobr>{HudTheme.Icon(ResourceType.Power)} +{cost.PowerDemand:0}</nobr>");
            sb.Append(HudText.ChipGap).Append($"<nobr><color={HudText.Muted}>시간</color> {TimeText.Clock(cost.Duration)}</nobr>");
        }

        private static string RecipeKeyLine(ResearchRecipeNode node, bool pinned, bool cancelArmed)
        {
            string k = ControlHints.Cap(KeyBindings.Label(GameAction.Recipes));
            bool hidden = node.State == RecipeNodeState.Hidden;
            if (!pinned)
                return $"{ControlHints.Cap("클릭")} 고르기" + (hidden ? "" : $"   {ControlHints.Cap("더블클릭")} 합성 탭");
            bool researching = node.State == RecipeNodeState.Researching || node.State == RecipeNodeState.Paused;
            string tab = hidden ? "" : $"   {k} 합성 탭";
            if (researching)
                return (cancelArmed ? $"{ControlHints.Cap("Enter")} 취소" : $"{ControlHints.Cap("Enter")} 취소 확인") + tab + $"   {ControlHints.Cap("Esc")} 닫기";
            if (node.State == RecipeNodeState.Shadow || node.State == RecipeNodeState.Startable)
                return $"{ControlHints.Cap("Enter")} 해금 연구 시작" + tab + $"   {ControlHints.Cap("Esc")} 닫기";
            return tab.TrimStart() + (hidden ? "" : "   ") + $"{ControlHints.Cap("Esc")} 닫기";
        }

        // ---------------- ⑥ 다리 카드 ----------------

        /// <summary>통합 연구가 답하는 중심 문장의 답 (설계 2-2 "넓게 · 촘촘하게 · 단단하게 · 미리 알고").</summary>
        public static string AnswerText(BridgeAnswer answer)
        {
            var sb = new StringBuilder(64);
            void Add(BridgeAnswer flag, string word)
            {
                if ((answer & flag) == 0)
                    return;
                if (sb.Length > 0)
                    sb.Append(HudText.ChipGap);
                sb.Append("<nobr>정거장을 <b>").Append(word).Append("</b></nobr>");
            }
            Add(BridgeAnswer.Wide, "넓게");
            Add(BridgeAnswer.Dense, "촘촘하게");
            Add(BridgeAnswer.Sturdy, "단단하게");
            Add(BridgeAnswer.Foresight, "미리 알고");
            return sb.ToString();
        }

        /// <summary>
        /// 다리 카드 글 (⑥, 안내 · 고정): 첫 줄 = 다리 아이콘 + 이름 + 답 칩, 단계마다 (1차 = 안 마름모 · 2차 = 바깥 테) 상태 + 효과 글 (<see cref="BridgeTier.Description"/>),
        /// 다음 단계의 조건 칩 (두 분야 Lv · 앞 단계) · 비용 칩 (분야 A의 Lv.4 / Lv.7 값 — 자원 · 전력 · 시간, 연구 포인트 없음은 작은 줄 <see cref="BridgeNoRefundLine"/>),
        /// 효과 규칙이 닫혀 있으면 한 줄, 막힌 까닭, 지나는 레시피, 키 줄. 빈 다리 자리 = 두 분야 + "아직 없음" + 지나는 레시피 (그림은 <see cref="BridgePictures"/>).
        /// 카드를 짧게 (다리 자리는 화면 위 · 아래 끝 · 좌우 가운데라 둘레가 좁음 — 1920 왼쪽 다리 둘레 약 280).
        /// </summary>
        public static string BridgeContent(StationSimulation sim, ResearchBridgeNode node, bool pinned, bool cancelArmed)
        {
            if (node == null)
                return "";
            var research = sim?.Research;
            var dataA = research?.Find(node.Center);
            var dataB = research?.Find(node.Neighbor);
            string pair = $"{HudTheme.Icon(ResearchStatIcons.Field(dataA, node.Center))} {ResearchStatIcons.FieldName(dataA, node.Center)} × " +
                          $"{HudTheme.Icon(ResearchStatIcons.Field(dataB, node.Neighbor))} {ResearchStatIcons.FieldName(dataB, node.Neighbor)}";
            var sb = new StringBuilder(768);
            if (node.IsEmpty)
            {
                sb.Append(HudTheme.Icon("research")).Append(" <b>빈 다리 자리</b>  <size=82%>").Append($"<color={HudText.Muted}>준비 중</color>").Append("</size>");
                sb.Append($"\n<size=84%><color={HudText.Muted}>{pair}</color></size>");
                sb.Append($"\n<size=84%><color={HudText.Muted}>이 두 분야를 잇는 통합 연구는 아직 없습니다</color></size>");
                AppendCross(sb, node, "두 분야를 함께 지나는 레시피", true);
                sb.Append($"\n<size=78%><color={HudText.Muted}>{(pinned ? $"{ControlHints.Cap("Esc")} 닫기" : $"{ControlHints.Cap("클릭")} 고르기")}</color></size>");
                return sb.ToString();
            }
            var bridge = node.Bridge;
            // 첫 줄 = 아이콘 + 이름 + 답 칩 (두 분야는 화면에서 마름모가 잇는 두 노드, 상태는 단계 줄마다 — 카드를 짧게: 다리 자리는 화면 위 · 아래 끝 · 좌우 가운데라 자리가 좁음)
            sb.Append(HudTheme.Icon(string.IsNullOrEmpty(bridge.Icon) ? "research" : bridge.Icon)).Append(" <b>").Append(bridge.DisplayName).Append("</b>");
            string answer = AnswerText(bridge.Answer);
            if (answer.Length > 0)
                sb.Append("  <size=82%>").Append(answer).Append("</size>");

            // 단계마다 (1차 = 안 마름모, 2차 = 바깥 테): 상태 + 효과 글 (BridgeTier.Description — 효과 칩은 글과 같은 말이라 줄임)
            for (int t = 1; t <= 2; t++)
            {
                var tier = node.Tier(t);
                if (tier == null || tier.Data == null)
                    continue;
                sb.Append($"\n<b>{t}차</b> <size=82%><color={HudText.Muted}>({(t == 1 ? "안" : "바깥 테")})</color> {TierStateText(tier)}</size>");
                if (!string.IsNullOrEmpty(tier.Data.Description))
                    sb.Append($"\n<size=84%>{tier.Data.Description}</size>");
            }

            var next = node.Next;
            var running = node.Running;
            if (next != null)
            {
                AppendBridgeConditions(sb, sim, node, next, dataA, dataB);
                AppendBridgeCost(sb, sim, next);
            }
            if (node.RuleClosed)
                sb.Append($"\n{HudTheme.Icon("warning")} <color={HudText.Orange}>{ResearchActions.BridgeRuleText(node.Rule)}</color>");
            if (next != null && running == null && !string.IsNullOrEmpty(next.Reason))
                sb.Append($"\n{HudTheme.Icon("warning")} <color={HudText.Orange}>{next.Reason}</color>");
            AppendCross(sb, node, "지나는 레시피", false);
            // ⑩-1 연구 대기열 (담긴 단계 · 다음에 넣을 단계 — 1차 연구 중에 2차를 넣을 수 있음)
            var entry = ResearchQueueUi.BridgeEntry(sim, node);
            bool now = ResearchQueueUi.BridgeCanStartNow(node, entry);
            var mode = ResearchQueueUi.Mode(sim, entry, now);
            sb.Append(ResearchQueueUi.CardLine(sim, entry, mode, now));
            string enterQueue = running == null ? ResearchQueueUi.EnterText(mode, now) : null; // 연구 중 = Enter는 취소 확인
            sb.Append($"\n<size=78%><color={HudText.Muted}>{BridgeKeyLine(node, pinned, cancelArmed, enterQueue)}</color></size>");
            return sb.ToString();
        }

        /// <summary>
        /// 다리 고정 카드 단추: 다음 단계 = [N차 연구 시작] (지금 못 하면 흐림), 진행 중 · 멈춤 = [취소], 연구 포인트 단추 없음 (포인트를 받지 않음). 빈자리 = 없음.
        /// ⑩-1 (sim이 있으면): [N차 대기열에 넣기] · [대기열에서 빼기] (셋째 단추 자리 — 1차 연구 중에도 2차를 넣을 수 있음).
        /// </summary>
        public static ResearchCardButtons BridgeButtons(ResearchBridgeNode node, bool cancelArmed, StationSimulation sim = null)
        {
            var b = new ResearchCardButtons();
            if (node == null || node.IsEmpty)
                return b;
            var running = node.Running;
            b.Cancel = running != null;
            b.CancelArmed = running != null && cancelArmed;
            var next = node.Next;
            b.Start = running == null && next != null;
            b.StartEnabled = b.Start && next.CanStartNow;
            b.StartText = next != null ? $"{next.Tier}차 연구 시작" : null;
            if (sim != null)
            {
                var entry = ResearchQueueUi.BridgeEntry(sim, node);
                ResearchQueueUi.Apply(ref b, ResearchQueueUi.Mode(sim, entry, ResearchQueueUi.BridgeCanStartNow(node, entry)), entry.IsValid ? $"{entry.Step}차 {ResearchQueueUi.AddText}" : null);
            }
            return b;
        }

        /// <summary>다리 고정 카드 작은 줄 (시작 전 = 돌려받지 않음, 진행 중 = 취소하면 잃음 · 취소 확인).</summary>
        public static string BridgeNote(ResearchBridgeNode node, bool cancelArmed)
        {
            if (node == null || node.IsEmpty)
                return null;
            if (node.Running != null)
                return cancelArmed
                    ? $"{HudTheme.Icon("warning")} <color={HudText.Orange}>한 번 더 Enter = 취소 · 진행률과 시작 비용을 잃습니다</color>"
                    : $"<color={HudText.Muted}>취소하면 진행률과 시작 비용을 잃습니다 (마친 단계는 그대로)</color>";
            return node.Next != null ? $"<color={HudText.Muted}>{BridgeNoRefundLine}</color>" : null;
        }

        /// <summary>다리 시작 전 작은 줄 (연구 포인트를 받지 않음 + 돌려받지 않음 — 카드 한 줄 안).</summary>
        public const string BridgeNoRefundLine = "연구 포인트 없음 · 시작 비용은 돌려받지 않습니다";

        /// <summary>
        /// 빈 다리 자리 카드의 그림 칩 = 지나는 레시피의 결과 모듈 (공개된 것만 — 공개 전은 글로만 "공개 전 레시피"). 다리가 있는 자리는 글 한 줄만 (카드를 짧게).
        /// 할당 없음 (results를 비우고 채움).
        /// </summary>
        public static void BridgePictures(ResearchBridgeNode node, List<ModuleData> results)
        {
            results.Clear();
            if (node == null || !node.IsEmpty)
                return;
            for (int i = 0; i < node.Cross.Count && results.Count < MaxPictures; i++)
            {
                var r = node.Cross[i];
                if (r != null && r.Result != null && i < node.CrossState.Count && node.CrossState[i] != RecipeState.Hidden && !results.Contains(r.Result))
                    results.Add(r.Result);
            }
        }

        private static void AppendCross(StringBuilder sb, ResearchBridgeNode node, string title, bool sayNone)
        {
            if (node.Cross.Count == 0)
            {
                if (sayNone)
                    sb.Append($"\n<size=82%><color={HudText.Muted}>두 분야를 함께 지나는 레시피도 아직 없습니다</color></size>");
                return;
            }
            sb.Append($"\n<size=82%><color={HudText.Muted}>{title}</color></size>  ");
            int hidden = 0;
            bool first = true;
            for (int i = 0; i < node.Cross.Count; i++)
            {
                var r = node.Cross[i];
                bool shown = r != null && i < node.CrossState.Count && node.CrossState[i] != RecipeState.Hidden;
                if (!shown)
                {
                    hidden++;
                    continue;
                }
                if (!first)
                    sb.Append(" · ");
                first = false;
                sb.Append("<nobr>").Append(r.DisplayName).Append("</nobr>");
            }
            if (hidden > 0)
                sb.Append(first ? "" : " · ").Append($"<nobr><color={HudText.Muted}>공개 전 레시피 {hidden}</color></nobr>");
        }

        private static string TierStateText(ResearchBridgeTier tier)
        {
            switch (tier.State)
            {
                case ResearchNodeState.Lit: return $"<color={HudTheme.GreenHex}>완료</color>";
                case ResearchNodeState.Researching:
                    return $"<color={HudTheme.AccentHex}>연구 중 {tier.Progress * 100f:0}% · 남은 {ResearchActions.FormatTime(tier.RemainingSeconds)}</color>"
                           + (tier.Rate < 0.999f ? $" <color={HudText.Yellow}>(전력 {tier.Rate * 100f:0}%)</color>" : "");
                case ResearchNodeState.Paused:
                    return $"{HudTheme.Icon("pause")} <color={HudText.Orange}>멈춤 {tier.Progress * 100f:0}% ({tier.Reason})</color>";
                case ResearchNodeState.Startable:
                    return tier.CanStartNow ? $"<color={HudTheme.GreenHex}>시작 가능</color>" : $"<color={HudText.Orange}>시작 가능 · 지금은 못 함</color>";
                case ResearchNodeState.Empty: return $"<color={HudText.Muted}>준비 중</color>";
                default: return $"<color={HudText.Muted}>아직</color>";
            }
        }

        /// <summary>다음 단계 조건 칩: 두 분야 Lv.N (지금 Lv) · 2차는 1차 완료 (채운 것 = 흐림, 아닌 것 = 경고 아이콘 + 주황).</summary>
        private static void AppendBridgeConditions(StringBuilder sb, StationSimulation sim, ResearchBridgeNode node, ResearchBridgeTier tier,
            ResearchCategoryData dataA, ResearchCategoryData dataB)
        {
            sb.Append($"\n<size=82%><color={HudText.Muted}>조건</color></size>  ");
            void Add(bool met, string text, bool first)
            {
                if (!first)
                    sb.Append(HudText.ChipGap);
                sb.Append(met ? $"<nobr><color={HudText.Muted}>{text}</color></nobr>" : $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>{text}</color></nobr>");
            }
            // 채운 쪽 = "분야 Lv.N", 못 채운 쪽 = 경고 + "(지금 M)" (칩 줄이 카드 한 줄 안에 들게)
            Add(tier.CenterMet, $"{ResearchStatIcons.FieldName(dataA, node.Center)} Lv.{tier.RequiredLevel}{(tier.CenterMet ? "" : $" (지금 {node.CenterLevel})")}", true);
            Add(tier.NeighborMet, $"{ResearchStatIcons.FieldName(dataB, node.Neighbor)} Lv.{tier.RequiredLevel}{(tier.NeighborMet ? "" : $" (지금 {node.NeighborLevel})")}", false);
            if (tier.Tier > 1)
                Add(tier.PreviousDone, $"{tier.Tier - 1}차 완료", false);
        }

        /// <summary>다음 단계 비용 칩: 자원 (모자라면 경고 아이콘) · 전력 · 시간 + "연구 포인트 없음".</summary>
        private static void AppendBridgeCost(StringBuilder sb, StationSimulation sim, ResearchBridgeTier tier)
        {
            sb.Append($"\n<size=82%><color={HudText.Muted}>비용</color></size>  ");
            if (!tier.HasCost)
            {
                sb.Append($"<color={HudText.Muted}>비용을 읽을 분야가 없음</color>");
                return;
            }
            var res = sim.Resources;
            if (tier.Cost.Count == 0)
                sb.Append("무료");
            for (int i = 0; i < tier.Cost.Count; i++)
            {
                var a = tier.Cost[i];
                if (i > 0)
                    sb.Append(HudText.ChipGap);
                bool lacking = !res.Unlimited && ResourceSimulation.IsStock(a.Type) && res.GetStock(a.Type) < a.Amount;
                string chip = $"{HudTheme.Icon(a.Type)} {a.Amount:0.#}";
                sb.Append(lacking ? $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>{chip}</color></nobr>" : $"<nobr>{chip}</nobr>");
            }
            sb.Append(HudText.ChipGap).Append($"<nobr>{HudTheme.Icon(ResourceType.Power)} +{tier.PowerDemand:0}</nobr>");
            sb.Append(HudText.ChipGap).Append($"<nobr><color={HudText.Muted}>시간</color> {TimeText.Clock(tier.Duration)}</nobr>"); // 비용 = 분야 A의 Lv.4 / Lv.7 연구 값 (Q7), 연구 포인트 없음 = 작은 줄
        }

        private static string BridgeKeyLine(ResearchBridgeNode node, bool pinned, bool cancelArmed, string enterQueue = null)
        {
            if (!pinned)
                return $"{ControlHints.Cap("클릭")} 고르기";
            if (node.Running != null)
                return cancelArmed ? $"{ControlHints.Cap("Enter")} 취소   {ControlHints.Cap("Esc")} 닫기" : $"{ControlHints.Cap("Enter")} 취소 확인   {ControlHints.Cap("Esc")} 닫기";
            if (enterQueue != null) // ⑩-1
                return $"{ControlHints.Cap("Enter")} {enterQueue}   {ControlHints.Cap("Esc")} 닫기";
            if (node.Next != null)
                return $"{ControlHints.Cap("Enter")} {node.Next.Tier}차 시작   {ControlHints.Cap("Esc")} 닫기";
            return $"{ControlHints.Cap("Esc")} 닫기";
        }

        // ---------------- ⑧ 연계 방패 카드 ----------------

        /// <summary>해 봄형 카드 한 줄 (설계 2-3 · 사용자 결정 Q12 — 노드의 손 배지와 같은 말).</summary>
        public const string ExperienceFreeLine = "직접 체험하면 무료로 켜짐"; // 2026-12-01 사용자: "해 봄" 표기가 어색 → "체험"

        /// <summary>
        /// 연계 방패 카드 글 (⑧, 안내 · 고정): 첫 줄 = 효과 아이콘 + 이름 + 상태 (해 봄 대기 = "해 봄 완료 · Lv.N에 닿으면 켜짐"), 둘째 줄 = 연계 연구 · 분야 Lv.N 줄 · 종류,
        /// 효과 칩 (<see cref="ResearchStatText"/>) + 효과 글 (데이터 <see cref="ResearchLevel.Description"/>), 조건 칩 (해 봄 n/m + 조건 글 · 분야 Lv.N, 또는 필요 모듈 + 가동 여부),
        /// 비용 칩 (구간 비용 · 전력 · 시간 — 끝났거나 해 봐서 무료로 켜질 것은 뺌), 해 봄형 = "직접 해 보면 무료로 켜짐" 한 줄, 효과 꺼짐 · 막힌 까닭, 키 줄.
        /// 준비 중 = 이름 + "준비 중" + 효과 글만.
        /// </summary>
        public static string LinkedContent(StationSimulation sim, ResearchTreeModel model, ResearchLinkedNode node, bool pinned, bool cancelArmed)
        {
            if (node == null || node.Linked == null)
                return "";
            var l = node.Linked;
            var data = model != null ? model.Data : null;
            var category = model != null ? model.Category : l.Category;
            string field = ResearchStatIcons.FieldName(data, category);
            string fieldIcon = ResearchStatIcons.Field(data, category);
            var level = l.Level;
            var sb = new StringBuilder(640);
            sb.Append(HudTheme.Icon(ResearchStatIcons.FirstEffect(level, fieldIcon))).Append(" <b>").Append(l.DisplayName).Append("</b>  <size=82%>")
              .Append(LinkedStateText(node)).Append("</size>");
            string kind = node.IsExperience ? "체험형" : "모듈 가동형";
            sb.Append(l.Category == ResearchCategory.Automation // ⑨ 자동화 줄 (분야 줄기가 아니라 왼쪽 아래 줄)
                ? $"\n<size=84%><color={HudText.Muted}>자동화 줄 · {kind}</color></size>"
                : $"\n<size=84%><color={HudText.Muted}>연계 연구 · {field} Lv.{node.RowLevel} 줄 · {kind}</color></size>");
            var mods = level != null ? level.Modifiers : null;
            if (node.State != LinkedNodeState.ComingSoon && mods != null && mods.Count > 0)
            {
                sb.Append('\n');
                for (int i = 0; i < mods.Count; i++)
                {
                    if (i > 0)
                        sb.Append(HudText.ChipGap);
                    sb.Append(ResearchStatText.Chip(mods[i], fieldIcon));
                }
            }
            if (level != null && !string.IsNullOrEmpty(level.Description))
                sb.Append($"\n<size=84%><color={HudText.Muted}>{level.Description}</color></size>");
            if (node.State == LinkedNodeState.ComingSoon)
            {
                sb.Append($"\n<size=84%><color={HudText.Muted}>이 연구는 아직 준비 중입니다</color></size>");
                return sb.ToString();
            }

            bool done = node.State == LinkedNodeState.Active || node.State == LinkedNodeState.Inactive;
            if (!done)
                AppendLinkedConditions(sb, node, field, data);
            else if (ResearchExpansionSystem.NeedsModule(l)) // 모듈 가동형 (⑨ 처리 모듈을 정해 둔 해 봄형도): 효과는 그 모듈이 가동 중일 때만
                AppendLinkedModule(sb, node);
            if (RepairPriorityUi.CanCycle(sim, node)) // ⑩-3 수리 순서 (끝남): 고른 규칙 · 설명 (고르기 = 셋째 단추 [순서 바꾸기])
                sb.Append(RepairPriorityUi.CardLines(sim));
            if (RemoteRepairUi.CardShown(sim, node)) // ⑩-6 현장 교범 (끝남): 원격 현장 수리를 지금 쓸 수 있는지 / 다시 쓰기까지 · 쓰는 곳
                sb.Append(RemoteRepairUi.CardLines(sim));
            if (DefensePriorityUi.CanCycle(sim, node)) // ⑩-7 요격 교범 (끝남): 고른 방어 목표 규칙 · 설명 (고르기 = 셋째 단추 [규칙 바꾸기])
                sb.Append(DefensePriorityUi.CardLines(sim));
            if (LandmarkEventUi.CardShown(sim, node)) // ⑩-8 정거장 행사 (켜짐): 지금 열 수 있는지 / 행사 중 · 다시 열기까지 · 여는 곳 · 값
                sb.Append(LandmarkEventUi.CardLines(sim));
            if (LandmarkEventUi.RideCardShown(sim, node)) // ⑩-8 명소 등록 (켜짐): 지금 더하는 이민선 승객 · 가동 중인 탄 탈것 종류
                sb.Append(LandmarkEventUi.RideCardLines(sim));
            if (SpecialistGuildUi.CardShown(sim, node)) // ⑪-1 전문가 조합 (켜짐): 직업마다 맞닿은 모듈 수 · 더 받는 값
                sb.Append(SpecialistGuildUi.CardLines(sim));
            if (CargoRouteUi.CardShown(sim, node)) // ⑪-1 항로 개설 (끝남): 지금 화물선 간격 배율 · 터미널 수 (효과 꺼짐이면 까닭 줄이 따로)
                sb.Append(CargoRouteUi.CardLines(sim));
            bool free = node.State == LinkedNodeState.ExperienceWaiting;
            if (!done && !free)
                AppendLinkedCost(sb, sim, node);
            if (node.IsExperience && !done && !free)
                sb.Append($"\n<size=82%><color={HudText.Yellow}>{ExperienceFreeLine}</color> <color={HudText.Muted}>(연구 중에 체험하면 시작 비용을 돌려받음)</color></size>");
            if (node.State == LinkedNodeState.Inactive && !string.IsNullOrEmpty(node.Reason))
                sb.Append($"\n{HudTheme.Icon("warning")} <color={HudText.Orange}>{node.Reason}</color>");
            else if (!done && !free && node.State != LinkedNodeState.Researching && node.State != LinkedNodeState.Paused && !string.IsNullOrEmpty(node.Reason))
                sb.Append($"\n{HudTheme.Icon("warning")} <color={HudText.Orange}>{node.Reason}</color>"); // 멈춤 까닭은 첫 줄에
            string enterQueue = null;
            if (!done && !free) // ⑩-1 연구 대기열 (담긴 차례 · 넣으면 · 가득 참) — 해 봐서 무료로 켜질 것은 넣지 않음
            {
                var entry = ResearchQueueUi.LinkedEntry(node);
                var mode = ResearchQueueUi.Mode(sim, entry, node.CanStartNow);
                sb.Append(ResearchQueueUi.CardLine(sim, entry, mode, node.CanStartNow));
                enterQueue = ResearchQueueUi.EnterText(mode, node.CanStartNow);
            }
            sb.Append($"\n<size=78%><color={HudText.Muted}>{LinkedKeyLine(node, pinned, cancelArmed, enterQueue)}</color></size>");
            return sb.ToString();
        }

        /// <summary>
        /// ⑩-1 ④ 학습 경로 칸 카드 (대기열을 익힌 뒤, 안내 · 고정): 첫 줄 (아이콘 + 이름 + 상태) · 둘째 줄 (자동화 줄 · 연구 대기열) + 대기열 목록 (<see cref="ResearchQueueUi.ListText"/>) + 키 줄.
        /// 효과 칩 · 설명 · 효과 조건 줄은 뺌 — 목록이 들어가도 자동화 칸 카드 자리 시험 크기 (420 × 327) 안에 들게 (멈춤은 목록 첫 줄 · 칸 아래 모듈 그림이 말함).
        /// </summary>
        public static string QueueGiverContent(StationSimulation sim, ResearchLinkedNode node, bool pinned)
        {
            if (node == null || node.Linked == null)
                return "";
            var l = node.Linked;
            var sb = new StringBuilder(512);
            sb.Append(HudTheme.Icon(ResearchStatIcons.FirstEffect(l.Level, "research"))).Append(" <b>").Append(l.DisplayName).Append("</b>  <size=82%>")
              .Append(LinkedStateText(node)).Append("</size>");
            sb.Append($"\n<size=84%><color={HudText.Muted}>자동화 줄 · 연구 대기열</color></size>");
            sb.Append(ResearchQueueUi.ListText(sim));
            sb.Append($"\n<size=78%><color={HudText.Muted}>{(pinned ? $"{ControlHints.Cap("Esc")} 닫기" : $"{ControlHints.Cap("클릭")} 고르기")}</color></size>");
            return sb.ToString();
        }

        /// <summary>
        /// 연계 고정 카드 단추: 시작 전 = [연구 시작] (지금 못 하면 흐림), 연구 중 · 멈춤 = [취소], 셋째 단추 없음 (연구 포인트를 받지 않음). 준비 중 · 끝남 · 해 봐서 무료로 켜질 것 = 없음.
        /// ⑩-1 (sim이 있으면): 지금 시작할 수 없으면 [대기열에 넣기] · 담겼으면 [대기열에서 빼기] (셋째 단추 자리).
        /// </summary>
        public static ResearchCardButtons LinkedButtons(ResearchLinkedNode node, bool cancelArmed, StationSimulation sim = null)
        {
            var b = new ResearchCardButtons();
            if (node == null || node.Linked == null)
                return b;
            bool researching = node.State == LinkedNodeState.Researching || node.State == LinkedNodeState.Paused;
            b.Cancel = researching;
            b.CancelArmed = researching && cancelArmed;
            b.Start = LinkedCanAsk(node.State);
            b.StartEnabled = b.Start && node.CanStartNow;
            if (sim != null && node.State != LinkedNodeState.Active && node.State != LinkedNodeState.Inactive && node.State != LinkedNodeState.ExperienceWaiting)
                ResearchQueueUi.Apply(ref b, ResearchQueueUi.Mode(sim, ResearchQueueUi.LinkedEntry(node), node.CanStartNow));
            if (RepairPriorityUi.CanCycle(sim, node)) // ⑩-3 수리 순서 (끝남) = 셋째 단추 자리 [순서 바꾸기] (화면 QueuePinned가 받음)
            {
                b.Queue = true;
                b.QueueText = RepairPriorityUi.CycleText;
            }
            if (DefensePriorityUi.CanCycle(sim, node)) // ⑩-7 요격 교범 (끝남) = 셋째 단추 자리 [규칙 바꾸기] (화면 QueuePinned가 받음)
            {
                b.Queue = true;
                b.QueueText = DefensePriorityUi.CycleText;
            }
            return b;
        }

        /// <summary>연계 고정 카드 작은 줄 (시작 전 = 돌려받지 않음, 연구 중 = 취소하면 잃음 · 취소 확인).</summary>
        public static string LinkedNote(ResearchLinkedNode node, bool cancelArmed)
        {
            if (node == null)
                return null;
            if (node.State == LinkedNodeState.Researching || node.State == LinkedNodeState.Paused)
                return cancelArmed
                    ? $"{HudTheme.Icon("warning")} <color={HudText.Orange}>한 번 더 Enter = 취소 · 진행률과 시작 비용을 잃습니다</color>"
                    : $"<color={HudText.Muted}>취소하면 진행률과 시작 비용을 잃습니다</color>";
            return LinkedCanAsk(node.State) ? $"<color={HudText.Muted}>{ResearchActions.NoRefundLine}</color>" : null;
        }

        /// <summary>그 상태에서 [연구 시작]을 보일지 (시작 가능 · 지금은 못 함 · 모듈 필요 · 줄 레벨 전 — 못 하면 흐림, 까닭은 카드 글).</summary>
        public static bool LinkedCanAsk(LinkedNodeState state)
            => state == LinkedNodeState.Startable || state == LinkedNodeState.Blocked || state == LinkedNodeState.NeedsModule || state == LinkedNodeState.LevelTooLow;

        private static string LinkedStateText(ResearchLinkedNode node)
        {
            switch (node.State)
            {
                case LinkedNodeState.ComingSoon: return $"<color={HudText.Muted}>준비 중</color>";
                case LinkedNodeState.Active: return $"<color={HudTheme.GreenHex}>켜짐</color>";
                case LinkedNodeState.Inactive: return $"<color={HudText.Orange}>완료 · 효과 꺼짐</color>";
                case LinkedNodeState.ExperienceWaiting:
                    return node.RowReached
                        ? $"<color={HudTheme.GreenHex}>체험 완료 · 곧 켜짐</color>"
                        : $"<color={HudTheme.GreenHex}>체험 완료 · Lv.{node.RowLevel}에 닿으면 켜짐</color>";
                case LinkedNodeState.Startable: return $"<color={HudTheme.GreenHex}>시작 가능</color>";
                case LinkedNodeState.Blocked: return $"<color={HudText.Orange}>시작 가능 · 지금은 못 함</color>";
                case LinkedNodeState.Researching:
                    return $"<color={HudTheme.AccentHex}>연구 중 {node.Progress * 100f:0}% · 남은 {ResearchActions.FormatTime(node.RemainingSeconds)}</color>"
                           + (node.Rate < 0.999f ? $" <color={HudText.Yellow}>(전력 {node.Rate * 100f:0}%)</color>" : "");
                case LinkedNodeState.Paused:
                    return $"{HudTheme.Icon("pause")} <color={HudText.Orange}>멈춤 {node.Progress * 100f:0}% ({node.Reason})</color>";
                default: return $"<color={HudText.Muted}>아직</color>";
            }
        }

        /// <summary>
        /// 조건 칩: 해 봄형 = 해 봄 n/m + 조건 글 (해 보면 무료라 막힘이 아님 — 다 해 봤으면 "해 봄 완료") · 분야 Lv.N (지금 M), 모듈 가동형 = 모듈 이름 가동 중 (채운 것 = 흐림, 아닌 것 = 경고 아이콘 + 주황).
        /// ⑨ 줄을 정해 둔 모듈 가동형 = 줄 칩 + 모듈 칩, 처리 모듈을 정해 둔 해 봄형 = 해 봄 · 줄 칩 + 모듈 칩. 줄이 한 단계짜리 연구 (자동화 줄 = 정비 자동화)면 "○○ 완료 / 먼저".
        /// </summary>
        private static void AppendLinkedConditions(StringBuilder sb, ResearchLinkedNode node, string field, ResearchCategoryData data)
        {
            sb.Append($"\n<size=82%><color={HudText.Muted}>조건</color></size>  ");
            var l = node.Linked;
            bool any = false;
            if (node.IsExperience)
            {
                string what = string.IsNullOrEmpty(l.ExperienceText) ? "" : $" · {l.ExperienceText}";
                sb.Append(node.HasExperience
                    ? $"<nobr><color={HudTheme.GreenHex}>체험 완료</color>{what}</nobr>"
                    : $"<nobr>체험 {node.ExperienceHave}/{node.ExperienceNeed}{what}</nobr>");
                any = true;
            }
            if (node.IsExperience || l.Row > 0)
            {
                if (any)
                    sb.Append(HudText.ChipGap);
                bool single = data != null && data.MaxLevel <= 1 && node.RowLevel <= 1; // ⑨ 한 단계짜리 연구가 줄 (정비 자동화)
                string lv = single ? $"{field} 완료" : $"{field} Lv.{node.RowLevel}";
                sb.Append(node.RowReached
                    ? $"<nobr><color={HudText.Muted}>{lv}</color></nobr>"
                    : single ? $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>{field} 먼저</color></nobr>"
                    : $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>{lv} (지금 {node.FieldLevel})</color></nobr>");
                any = true;
            }
            if (l.AfterLinked != null) // ⑩-8 선행 연계 연구 (정거장 행사 = 명소 등록 뒤): 마침 = 흐림 · 아니면 경고 + 글 (색만으로 X)
            {
                if (any)
                    sb.Append(HudText.ChipGap);
                string after = l.AfterLinked.DisplayName;
                sb.Append(node.AfterDone
                    ? $"<nobr><color={HudText.Muted}>{after} 완료</color></nobr>"
                    : $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>{after} 먼저</color></nobr>");
                any = true;
            }
            if (ResearchExpansionSystem.NeedsModule(l))
            {
                if (any)
                    sb.Append(HudText.ChipGap);
                AppendModuleChip(sb, node);
            }
        }

        /// <summary>끝난 모듈 가동형: 효과 조건 줄 (모듈 가동 중 = 흐림 · 아니면 경고).</summary>
        private static void AppendLinkedModule(StringBuilder sb, ResearchLinkedNode node)
        {
            sb.Append($"\n<size=82%><color={HudText.Muted}>효과 조건</color></size>  ");
            AppendModuleChip(sb, node);
        }

        private static void AppendModuleChip(StringBuilder sb, ResearchLinkedNode node)
        {
            string name = ResearchActions.ModuleName(node.Linked); // ⑩-8 계통 모듈이 있으면 "문화 센터 계통", ⑪-1 가동 수가 정해졌으면 "통신 중계소 3개"
            string now = node.Linked.ModuleCount > 1 && !node.ModuleActive ? $" (지금 {node.ModuleRunning})" : ""; // ⑪-1 모자란 수를 글로 (색만으로 X)
            sb.Append(node.ModuleActive
                ? $"<nobr><color={HudText.Muted}>{HudTheme.Icon("module")} {name} 가동 중</color></nobr>"
                : $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>{HudTheme.Icon("module")} {name} 가동 필요{now}</color></nobr>");
        }

        /// <summary>비용 칩: 구간 비용 (모자라면 경고 아이콘) · 전력 · 시간 (옛 창 · 시스템과 같은 값 — <see cref="ResearchExpansionSystem.StartCost(LinkedResearchData)"/>).</summary>
        private static void AppendLinkedCost(StringBuilder sb, StationSimulation sim, ResearchLinkedNode node)
        {
            sb.Append($"\n<size=82%><color={HudText.Muted}>비용</color></size>  ");
            var res = sim.Resources;
            if (node.Cost.Count == 0)
                sb.Append("무료");
            for (int i = 0; i < node.Cost.Count; i++)
            {
                var a = node.Cost[i];
                if (i > 0)
                    sb.Append(HudText.ChipGap);
                bool lacking = !res.Unlimited && ResourceSimulation.IsStock(a.Type) && res.GetStock(a.Type) < a.Amount;
                string chip = $"{HudTheme.Icon(a.Type)} {a.Amount:0.#}";
                sb.Append(lacking ? $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>{chip}</color></nobr>" : $"<nobr>{chip}</nobr>");
            }
            sb.Append(HudText.ChipGap).Append($"<nobr>{HudTheme.Icon(ResourceType.Power)} +{node.PowerDemand:0}</nobr>");
            sb.Append(HudText.ChipGap).Append($"<nobr><color={HudText.Muted}>시간</color> {TimeText.Clock(node.Duration)}</nobr>");
        }

        private static string LinkedKeyLine(ResearchLinkedNode node, bool pinned, bool cancelArmed, string enterQueue = null)
        {
            bool researching = node.State == LinkedNodeState.Researching || node.State == LinkedNodeState.Paused;
            if (!pinned)
                return $"{ControlHints.Cap("클릭")} 고르기" + (node.State == LinkedNodeState.Startable ? $"   {ControlHints.Cap("Enter")} 시작" : "");
            if (researching)
                return cancelArmed ? $"{ControlHints.Cap("Enter")} 취소   {ControlHints.Cap("Esc")} 닫기" : $"{ControlHints.Cap("Enter")} 취소 확인   {ControlHints.Cap("Esc")} 닫기";
            if (enterQueue != null) // ⑩-1
                return $"{ControlHints.Cap("Enter")} {enterQueue}   {ControlHints.Cap("Esc")} 닫기";
            if (LinkedCanAsk(node.State))
                return $"{ControlHints.Cap("Enter")} 시작   {ControlHints.Cap("Esc")} 닫기";
            return $"{ControlHints.Cap("Esc")} 닫기";
        }

        private static string StateText(ResearchLevelNode node)
        {
            switch (node.State)
            {
                case ResearchNodeState.Empty: return $"<color={HudText.Muted}>준비 중</color>";
                case ResearchNodeState.Lit: return $"<color={HudTheme.GreenHex}>완료</color>";
                case ResearchNodeState.Researching:
                    return $"<color={HudTheme.AccentHex}>연구 중 {node.Progress * 100f:0}% · 남은 {ResearchActions.FormatTime(node.RemainingSeconds)}</color>"
                           + (node.Rate < 0.999f ? $" <color={HudText.Yellow}>(전력 {node.Rate * 100f:0}%)</color>" : "");
                case ResearchNodeState.Paused:
                    return $"{HudTheme.Icon("pause")} <color={HudText.Orange}>멈춤 {node.Progress * 100f:0}% (연구소 부족)</color>";
                case ResearchNodeState.Startable:
                    return node.CanStartNow ? $"<color={HudTheme.GreenHex}>시작 가능</color>" : $"<color={HudText.Orange}>시작 가능 · 지금은 못 함</color>";
                default: return $"<color={HudText.Muted}>아직</color>";
            }
        }

        private static void AppendConditions(StringBuilder sb, StationSimulation sim, ResearchLevelNode node, int level)
        {
            int n = 0;
            var line = new StringBuilder(128);
            void Add(bool met, string text)
            {
                if (n++ > 0)
                    line.Append(HudText.ChipGap);
                line.Append(met ? $"<nobr><color={HudText.Muted}>{text}</color></nobr>" : $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>{text}</color></nobr>");
            }
            if (level > 1)
                Add(node.PreviousDone, $"Lv.{level - 1} 완료");
            if (node.RequiredGrade > 0)
            {
                int grade = Mathf.Min(node.RequiredGrade, sim.Progression.GradeCount - 1);
                Add(node.GradeMet, $"{HudTheme.Icon("grade")} {sim.Progression.GetGrade(grade).DisplayName} 등급");
            }
            if (node.RequiredPopulation > 0)
                Add(node.PopulationMet, $"{HudTheme.Icon("population")} 인구 {node.RequiredPopulation}명");
            if (n > 0)
                sb.Append($"\n<size=82%><color={HudText.Muted}>조건</color></size>  ").Append(line);
        }

        private static void AppendCost(StringBuilder sb, StationSimulation sim, ResearchLevelNode node, bool discounted)
        {
            sb.Append($"\n<size=82%><color={HudText.Muted}>비용</color></size>  ");
            var res = sim.Resources;
            if (node.Cost.Count == 0)
                sb.Append("무료");
            for (int i = 0; i < node.Cost.Count; i++)
            {
                var a = node.Cost[i];
                if (i > 0)
                    sb.Append(HudText.ChipGap);
                bool lacking = !res.Unlimited && ResourceSimulation.IsStock(a.Type) && res.GetStock(a.Type) < a.Amount;
                string chip = $"{HudTheme.Icon(a.Type)} {a.Amount:0.#}";
                sb.Append(lacking ? $"<nobr>{HudTheme.Icon("warning")}<color={HudText.Orange}>{chip}</color></nobr>" : $"<nobr>{chip}</nobr>");
            }
            sb.Append(HudText.ChipGap).Append($"<nobr>{HudTheme.Icon(ResourceType.Power)} +{node.PowerDemand:0}</nobr>");
            sb.Append(HudText.ChipGap).Append($"<nobr><color={HudText.Muted}>시간</color> {TimeText.Clock(node.Duration)}</nobr>");
            if (discounted)
                sb.Append($"\n<size=82%><color={HudText.Yellow}>연구 포인트 -{sim.Balance.ResearchPointDiscount * 100f:0}% 적용</color></size>");
        }

        /// <param name="enterQueue">⑩-1 Enter가 대기열 단추를 누를 때 그 글 (<see cref="ResearchQueueUi.EnterText"/>), 아니면 null</param>
        private static string KeyLine(ResearchLevelNode node, bool pinned, bool cancelArmed, string enterQueue = null)
        {
            bool researching = node.State == ResearchNodeState.Researching || node.State == ResearchNodeState.Paused;
            if (!pinned)
                return $"{ControlHints.Cap("클릭")} 고르기" + (node.State == ResearchNodeState.Startable ? $"   {ControlHints.Cap("Enter")} 시작" : "");
            if (researching)
                return cancelArmed ? $"{ControlHints.Cap("Enter")} 취소   {ControlHints.Cap("Esc")} 닫기" : $"{ControlHints.Cap("Enter")} 취소 확인   {ControlHints.Cap("Esc")} 닫기";
            if (enterQueue != null)
                return $"{ControlHints.Cap("Enter")} {enterQueue}   {ControlHints.Cap("Esc")} 닫기";
            if (node.State == ResearchNodeState.Startable)
                return $"{ControlHints.Cap("Enter")} 시작   {ControlHints.Cap("Esc")} 닫기";
            return $"{ControlHints.Cap("Esc")} 닫기";
        }
    }
}
