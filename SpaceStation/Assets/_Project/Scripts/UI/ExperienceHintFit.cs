using TMPro;
using UnityEngine;

namespace SpaceStation.UI
{
    /// <summary>
    /// 체험 · 미니게임 안내 상자 맞춤 (사용자 2026-11-29: HUD 테크 틀 + 글자 고정): 글자 크기는 늘 같고 (자동 크기 X — 내용이 바뀔 때 글자가 커졌다 작아졌다 하던 것),
    /// 상자 너비는 모두 같고 (1000) · 높이만 줄 수에 맞춰 위로 늘어남 (아래 끝 고정). 같은 캔버스의 가장 넓은 글을 안내 글로 봄.
    /// </summary>
    public sealed class ExperienceHintFit : MonoBehaviour
    {
        public const float FontSize = 24f;
        public const float Width = 1000f;
        private const float PadX = 48f, PadY = 32f, MinHeight = 72f, Bottom = 52f;

        private RectTransform _back;
        private TMP_Text _text;
        private string _shown;
        private float _width;

        public void Init(RectTransform back)
        {
            _back = back;
            _width = Width; // 체험마다 620 ~ 1180으로 제각각이던 너비를 하나로 (통일)
            Anchor(_back, Bottom);
        }

        private void LateUpdate()
        {
            if (_back == null)
                return;
            if (_text == null)
            {
                _text = FindText();
                if (_text == null)
                    return;
                _text.enableAutoSizing = false;
                _text.fontSize = FontSize;
                _text.textWrappingMode = TextWrappingModes.Normal;
                Anchor(_text.rectTransform, Bottom + PadY * 0.5f);
                _shown = null;
            }
            string now = _text.text;
            if (now == _shown)
                return;
            _shown = now;
            var size = _text.GetPreferredValues(now ?? string.Empty, _width - PadX, 0f);
            float h = Mathf.Max(MinHeight, size.y + PadY);
            _back.sizeDelta = new Vector2(_width, h);
            _text.rectTransform.sizeDelta = new Vector2(_width - PadX, h - PadY);
        }

        /// <summary>안내 글 = 같은 캔버스 바로 아래의 글 가운데 가장 넓은 것.</summary>
        private TMP_Text FindText()
        {
            TMP_Text best = null;
            var parent = _back.parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var t = parent.GetChild(i).GetComponent<TMP_Text>();
                if (t != null && (best == null || t.rectTransform.sizeDelta.x > best.rectTransform.sizeDelta.x))
                    best = t;
            }
            return best;
        }

        private static void Anchor(RectTransform rt, float y)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, y);
        }
    }
}
