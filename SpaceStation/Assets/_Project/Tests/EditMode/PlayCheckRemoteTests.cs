using NUnit.Framework;
using SpaceStation.PlayCheck;
using UnityEngine.InputSystem;

namespace SpaceStation.Tests
{
    /// <summary>검증용 빌드 "뒤에서 조작"의 키 이름 (도우미 gameinput.ps1 · 예전 gamekeys.ps1과 같은 이름).</summary>
    public class PlayCheckRemoteTests
    {
        [TestCase("esc", Key.Escape)]
        [TestCase("Escape", Key.Escape)]
        [TestCase("enter", Key.Enter)]
        [TestCase("space", Key.Space)]
        [TestCase("tab", Key.Tab)]
        [TestCase("shift", Key.LeftShift)]
        [TestCase("ctrl", Key.LeftCtrl)]
        [TestCase("v", Key.V)]
        [TestCase("Z", Key.Z)]
        [TestCase("0", Key.Digit0)]
        [TestCase("1", Key.Digit1)]
        [TestCase("9", Key.Digit9)]
        [TestCase("f1", Key.F1)]
        [TestCase("F12", Key.F12)]
        [TestCase("`", Key.Backquote)]
        [TestCase("up", Key.UpArrow)]
        [TestCase("delete", Key.Delete)]
        [TestCase("PageDown", Key.PageDown)]
        public void TryParseKey_KnownNames(string name, Key expected)
        {
            Assert.IsTrue(PlayCheckRemote.TryParseKey(name, out var key));
            Assert.AreEqual(expected, key);
        }

        [TestCase("")]
        [TestCase("f99")]
        [TestCase("없는키")]
        [TestCase("None")]
        public void TryParseKey_Unknown(string name)
        {
            Assert.IsFalse(PlayCheckRemote.TryParseKey(name, out _));
        }
    }
}
