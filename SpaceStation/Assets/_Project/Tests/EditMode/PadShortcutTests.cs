using System.Collections.Generic;
using NUnit.Framework;
using SpaceStation.Core;
using SpaceStation.Interior;
using SpaceStation.UI;
using UnityEngine;

namespace SpaceStation.Tests
{
    /// <summary>
    /// 패드 바로가기 (사용자 결정 2026-12-01: 패드 연구 = 바깥과 같은 새 연구 화면을 화면 가득 + [관리] 메뉴 각 파트에 패드에서 바로 접속):
    /// 바로가기 줄 = 관리 메뉴 칸 그대로 (<see cref="PadShortcuts.Shown"/> · <see cref="PadShortcuts.Label"/> · <see cref="PadShortcuts.ByShortcut"/>),
    /// 여는 길 = 메뉴와 같은 <see cref="HudLauncher.Open(HudLauncher.Entry)"/>, 덮임 판정 하나 = <see cref="HudLauncher.AnyOpenIn"/>,
    /// 덮은 동안 1인칭 입력 · 커서 · 화면 글 · 창 키 규칙 + 닫히면 패드 상태 (들림 · 확대) 그대로 (<see cref="PadCover"/>). 공통 (main · tycoon).
    /// </summary>
    public class PadShortcutTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _created)
            {
                if (go != null)
                    Object.DestroyImmediate(go);
            }
            _created.Clear();
        }

        private GameObject Panel(string name, bool active)
        {
            var go = new GameObject(name);
            go.SetActive(active);
            _created.Add(go);
            return go;
        }

        [Test]
        public void AnyOpen_OpenWindowOfShownPanelOnly()
        {
            bool open = false;
            var closed = new HudLauncher.Entry { Name = "주민", IsOpen = () => false };
            var research = new HudLauncher.Entry { Name = "연구", IsOpen = () => open };
            var list = new List<HudLauncher.Entry> { closed, research, new HudLauncher.Entry { Name = "IsOpen 없음" } };
            Assert.IsFalse(HudLauncher.AnyOpenIn(list), "모두 닫힘");
            open = true;
            Assert.IsTrue(HudLauncher.AnyOpenIn(list), "패널을 모르면 IsOpen만");
            Assert.IsFalse(HudLauncher.AnyOpenIn(null));
            Assert.IsFalse(HudLauncher.AnyOpenIn(new List<HudLauncher.Entry>()));

            // 패널이 꺼진 채 열린 창 (1인칭 내부에서 숨겨 둔 창이 저절로 열림) = 보이지 않으므로 덮지 않음
            var hidden = Panel("PolicyPanel", false);
            research.Owner = hidden.transform;
            Assert.AreSame(hidden, research.OwnerObject);
            Assert.IsFalse(HudLauncher.AnyOpenIn(list), "꺼진 패널의 창은 덮지 않음");
            hidden.SetActive(true); // 패드 바로가기가 잠깐 켬
            Assert.IsTrue(HudLauncher.AnyOpenIn(list));

            // 패널을 적지 않은 칸 (판 전용 창) = Click의 대상이 패널
            var other = Panel("ExplorationPanel", false);
            var probe = new HudLauncher.Entry { Name = "탐사", IsOpen = () => true, Click = other.transform.DetachChildren };
            Assert.AreSame(other, probe.OwnerObject, "Owner가 없으면 Click 대상");
            Assert.IsFalse(HudLauncher.AnyOpenIn(new List<HudLauncher.Entry> { probe }));
            other.SetActive(true);
            Assert.IsTrue(HudLauncher.AnyOpenIn(new List<HudLauncher.Entry> { probe }));
            Assert.IsNull(new HudLauncher.Entry { Click = () => { } }.OwnerObject, "대상이 패널이 아니면 모름");
        }

        [Test]
        public void Entries_NoMenu_Empty()
        {
            // 에디트 모드 = 관리 메뉴 없음 (장면 밖): 빈 목록 · 덮임 없음
            Assert.AreEqual(0, HudLauncher.Entries.Count);
            Assert.IsFalse(HudLauncher.AnyOpen);
        }

        [Test]
        public void Open_SameRoadAsMenu_OpeningThenClick()
        {
            var order = new List<string>();
            var entry = new HudLauncher.Entry { Name = "연구", Click = () => order.Add("click") };
            void Opening(HudLauncher.Entry e) => order.Add(e == entry ? "opening" : "other");
            HudLauncher.Opening += Opening;
            try
            {
                HudLauncher.Open(entry);
                HudLauncher.Open(null); // 없음 = 아무것도 안 함
            }
            finally
            {
                HudLauncher.Opening -= Opening;
            }
            CollectionAssert.AreEqual(new[] { "opening", "click" }, order, "숨긴 창 패널을 켠 뒤 메뉴 칸과 같은 Click");
        }

        [Test]
        public void Shown_FollowsMenuOrderAndVisibility()
        {
            bool policies = false;
            var entries = new List<HudLauncher.Entry>
            {
                new HudLauncher.Entry { Name = "연구" },
                new HudLauncher.Entry { Name = "주민", Visible = () => true },
                new HudLauncher.Entry { Name = "정책", Visible = () => policies },
                new HudLauncher.Entry { Name = "시스템" },
            };
            var shown = new List<HudLauncher.Entry> { new HudLauncher.Entry() }; // 지난 내용은 비움
            PadShortcuts.Shown(entries, shown);
            CollectionAssert.AreEqual(new[] { "연구", "주민", "시스템" }, Names(shown), "열리지 않은 칸 (정책 슬롯 전)은 없음");
            policies = true;
            PadShortcuts.Shown(entries, shown);
            CollectionAssert.AreEqual(new[] { "연구", "주민", "정책", "시스템" }, Names(shown), "메뉴 순서 그대로");
            PadShortcuts.Shown(null, shown);
            Assert.AreEqual(0, shown.Count);
        }

        [Test]
        public void Label_TextNotColor()
        {
            int startable = 3;
            bool pending = false;
            var research = new HudLauncher.Entry { Name = "연구", Count = () => startable };
            var systems = new HudLauncher.Entry { Name = "시스템", Attention = () => pending };
            Assert.AreEqual("연구 <b>3</b> (T)", PadShortcuts.Label(research, "T"), "숫자 = 메뉴 숫자 배지와 같은 수, 키 = 글 끝");
            startable = 12;
            Assert.AreEqual("연구 <b>9+</b> (T)", PadShortcuts.Label(research, "T"));
            startable = 0;
            Assert.AreEqual("연구 (T)", PadShortcuts.Label(research, "T"), "0 = 숫자 없음");
            Assert.AreEqual("시스템", PadShortcuts.Label(systems, null), "키 없는 칸 = 괄호 없음");
            pending = true;
            Assert.AreEqual("<b>!</b> 시스템", PadShortcuts.Label(systems, ""), "고를 것 = '!' 글자 (색만으로 가르지 않음)");
            Assert.AreEqual("", PadShortcuts.Label(null, "T"));
            foreach (var text in new[] { PadShortcuts.Label(research, "T"), PadShortcuts.Label(systems, null) })
            {
                StringAssert.DoesNotContain("—", text);
                StringAssert.DoesNotContain("−", text);
                StringAssert.DoesNotContain("≈", text);
            }
        }

        [Test]
        public void ByShortcut_WindowKeyOpensItsEntry()
        {
            var research = new HudLauncher.Entry { Name = "연구", Shortcut = GameAction.Research };
            var roster = new HudLauncher.Entry { Name = "주민", Shortcut = GameAction.Roster };
            var systems = new HudLauncher.Entry { Name = "시스템" }; // 키 없음
            var shown = new List<HudLauncher.Entry> { research, roster, systems };
            Assert.AreSame(roster, PadShortcuts.ByShortcut(shown, a => a == GameAction.Roster));
            Assert.AreSame(research, PadShortcuts.ByShortcut(shown, a => a == GameAction.Research));
            Assert.IsNull(PadShortcuts.ByShortcut(shown, a => a == GameAction.Policies), "줄에 없는 칸 (정책이 아직 안 열림) = 없음");
            Assert.IsNull(PadShortcuts.ByShortcut(shown, a => false));
            Assert.IsNull(PadShortcuts.ByShortcut(null, a => true));
        }

        [Test]
        public void Width_SplitsRow()
        {
            const float row = 856f - 32f;
            Assert.AreEqual((row - PadShortcuts.Gap * 5f) / 6f, PadShortcuts.Width(row, 6), 1e-3f, "여섯 칸 (타이쿤 = 연구 · 주민 · 합성 · 정책 · 외부 접촉 · 시스템)");
            Assert.Greater(PadShortcuts.Width(row, 6), 120f, "'! 외부 접촉 (U)'가 들어가는 너비");
            Assert.AreEqual(PadShortcuts.MaxWidth, PadShortcuts.Width(row, 2), 1e-3f, "적으면 최대 너비");
            Assert.AreEqual(0f, PadShortcuts.Width(row, 0));
        }

        /// <summary>1인칭 쪽이 덮임 하나로 정하는 것 (커서 · 멈춤 · 패드 모습 · 1인칭 키 · 화면 글).</summary>
        private static (bool Cursor, bool Frozen, bool Pad, bool Keys, bool Overlay) FirstPerson(PadCover cover, bool raised, bool zoomed, float raise)
        {
            bool c = cover.Covered;
            return (PadShortcuts.CursorFree(c, zoomed), PadShortcuts.PlayerFrozen(c, zoomed), PadShortcuts.PadShown(c, raised, raise),
                PadShortcuts.FirstPersonKeys(c), PadShortcuts.OverlayShown(c));
        }

        [TestCase(true, true, 1f, TestName = "Cover_ZoomedPad_ClosesBackToZoomed")]
        [TestCase(true, false, 1f, TestName = "Cover_HeldPad_ClosesBackToHeld")]
        [TestCase(false, false, 0f, TestName = "Cover_LoweredPad_ClosesBackToWalking")]
        public void Cover_OpenThenClose_RestoresPadState(bool raised, bool zoomed, float raise)
        {
            var cover = new PadCover();
            Assert.IsFalse(cover.Update(false), "창 없음 = 그대로");
            var before = FirstPerson(cover, raised, zoomed, raise);
            Assert.AreEqual(zoomed, before.Cursor, "창 없음: 커서 = 패드 확대일 때만 풀림");
            Assert.IsTrue(before.Keys);
            Assert.IsTrue(before.Overlay);

            // 바로가기로 창을 엶 → 다음 프레임 처음에 덮임
            Assert.IsTrue(cover.Update(true), "덮임 시작 = 한 번 알림");
            Assert.IsTrue(cover.Covered);
            var open = FirstPerson(cover, raised, zoomed, raise);
            Assert.IsTrue(open.Cursor, "창 조작 = 커서 풀림");
            Assert.IsTrue(open.Frozen, "걷기 · 마우스 시점 멈춤");
            Assert.IsFalse(open.Pad, "패드는 창 뒤로 치움");
            Assert.IsFalse(open.Keys, "패드 키 · F · Esc 나가기 쉼 (Esc = 창 닫기)");
            Assert.IsFalse(open.Overlay, "방 이름 · 안내 줄 · 조준점이 창 위로 비치지 않음");
            Assert.IsFalse(cover.Update(true), "열린 동안 = 알림 없음");

            // 창을 닫음 (Esc · T · [닫기]) → 패드 상태는 건드리지 않았으므로 그 전과 같음
            Assert.IsTrue(cover.Update(false), "걷힘 = 한 번 알림");
            Assert.AreEqual(before, FirstPerson(cover, raised, zoomed, raise), "들림 · 확대 그대로 (커서 · 멈춤 · 패드 모습 · 키 · 화면 글)");
        }

        [Test]
        public void WindowKeys_OpenOverInteriorOnly()
        {
            bool blocked = InputGate.Blocked, focus = InputGate.WindowFocus;
            try
            {
                InputGate.Blocked = false;
                InputGate.WindowFocus = false;
                Assert.IsFalse(InputGate.WindowKeysBlocked, "바깥 = 창 키 받음");
                InputGate.Blocked = true; // 1인칭 내부 (늘 켜짐) · 일시정지 메뉴
                Assert.IsTrue(InputGate.WindowKeysBlocked, "내부에서 창이 없으면 창 키 막힘 (건설 · 선택도 막힘)");
                InputGate.WindowFocus = true; // 패드 바로가기로 연 창이 덮음
                Assert.IsTrue(InputGate.Blocked, "건설 · 선택 · 정거장 카메라는 그대로 막힘");
                Assert.IsFalse(InputGate.WindowKeysBlocked, "창은 Esc · 창 키를 받음");
            }
            finally
            {
                InputGate.Blocked = blocked;
                InputGate.WindowFocus = focus;
            }
        }

        [Test]
        public void ReturnPanels_AfterAllClosedAndDelay()
        {
            Assert.IsFalse(PadShortcuts.ReturnPanels(true, 2, 1f, 0.35f), "창이 열려 있으면 그대로");
            Assert.IsFalse(PadShortcuts.ReturnPanels(false, 0, 1f, 0.35f), "빌린 패널 없음");
            Assert.IsFalse(PadShortcuts.ReturnPanels(false, 2, 0.1f, 0.35f), "닫힘 효과 중");
            Assert.IsTrue(PadShortcuts.ReturnPanels(false, 2, 0.35f, 0.35f));
        }

        private static List<string> Names(List<HudLauncher.Entry> list)
        {
            var names = new List<string>();
            foreach (var e in list)
                names.Add(e.Name);
            return names;
        }
    }
}
