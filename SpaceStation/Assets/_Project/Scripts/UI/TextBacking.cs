using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 글 뒤 판 (2026-11-30 사용자: "조작 안내가 잘 안 보인다" · "내부에 들어가면 모듈 색 때문에 또 안 보일 것") — 정거장 · 우주 · 밝은 내부 어디서나 같은 대비가 되게 글 크기에 맞춘 판을 글 바로 뒤에 깔음.
    /// 판은 글의 형제 (바로 앞 순서 = 글 뒤에 그려짐), 레이아웃 그룹 안이어도 자리를 차지하지 않음 (<see cref="LayoutElement.ignoreLayout"/>).
    /// <b>키 칸 모드</b> (조작 안내 줄, 사용자 고른 C안): 판 = 진한 불투명 + 밝은 테두리, 글 속 <see cref="ControlHints.Key"/> 자리마다 밝게 채운 키 칸을 판 위 · 글 뒤에 그림
    /// (글자 도구의 강조 표시는 글 위에 덮여 꽉 채우면 글자가 가려져서 그림 칸으로 그림). 같은 줄의 키 칸은 높이가 같음 (줄 위아래 끝).
    /// 글이 비거나 꺼지면 판도 숨김. 글 · 자리 · 칸 크기가 바뀔 때만 다시 잼.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TextBacking : MonoBehaviour
    {
        public static readonly Color DefaultColor = new Color(0.01f, 0.04f, 0.07f, 0.84f);
        /// <summary>키 칸 모드 판 (거의 불투명) · 테두리 · 키 칸 색.</summary>
        public static readonly Color KeyPlateColor = new Color(0.02f, 0.06f, 0.1f, 0.94f);
        public static readonly Color KeyPlateLine = new Color(0.47f, 0.82f, 1f, 0.9f);
        public static readonly Color KeyCapColor = new Color(0.63f, 0.88f, 1f, 1f);
        /// <summary>키 칸이 글자 둘레로 더 나가는 폭 (가로 · 세로).</summary>
        public static readonly Vector2 KeyCapPad = new Vector2(7f, 2f);
        private static readonly Vector2 DefaultPad = new Vector2(14f, 6f);

        private TMP_Text _label;
        private RectTransform _back;
        private Image _image;
        private Vector2 _pad = DefaultPad;
        private bool _keycaps;
        private Sprite _sprite;
        private readonly List<Image> _caps = new List<Image>();
        private string _shown;
        private Vector3 _shownPos;
        private Vector2 _shownRect;
        private float _shownScale = -1f;

        /// <summary>
        /// 그 글에 판을 붙임 (이미 있으면 그것). pad = 글 둘레 여백 (가로 · 세로), sprite = 판 틀 (null = 공용 테크 단추 틀),
        /// keycaps = 키 칸 모드 (진한 판 + 밝은 테두리 + <see cref="ControlHints.Key"/> 자리에 밝은 키 칸).
        /// </summary>
        public static TextBacking Attach(TMP_Text label, Color? color = null, Vector2? pad = null, Sprite sprite = null, bool keycaps = false)
        {
            if (label == null)
                return null;
            var b = label.GetComponent<TextBacking>();
            if (b == null)
                b = label.gameObject.AddComponent<TextBacking>();
            b.Init(label, color ?? (keycaps ? KeyPlateColor : DefaultColor), pad ?? DefaultPad, sprite, keycaps);
            return b;
        }

        private void Init(TMP_Text label, Color color, Vector2 pad, Sprite sprite, bool keycaps)
        {
            _label = label;
            _pad = pad;
            _keycaps = keycaps;
            if (_back == null)
            {
                var go = new GameObject(label.name + "Back", typeof(RectTransform));
                _back = (RectTransform)go.transform;
                _back.SetParent(label.transform.parent, false);
                _back.anchorMin = _back.anchorMax = _back.pivot = new Vector2(0.5f, 0.5f);
                go.AddComponent<LayoutElement>().ignoreLayout = true;
                _image = go.AddComponent<Image>();
                _image.raycastTarget = false;
            }
            if (keycaps)
                sprite = null; // 키 칸 모드 = 꽉 찬 단색 (단추 틀은 가운데가 반투명이라 밝은 방에서 뒤가 비쳤음 — 2026-11-30 바이오스피어)
            else if (sprite == null)
                sprite = HoloUi.SharedButton; // 둥근 모서리 (테크 단추와 같은 틀)
            _sprite = sprite;
            _image.sprite = sprite;
            _image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            _image.color = color;
            if (keycaps && _back.GetComponent<Outline>() == null)
            {
                var line = _back.gameObject.AddComponent<Outline>(); // 밝은 테두리 (어떤 배경이든 판 가장자리가 보이게)
                line.effectColor = KeyPlateLine;
                line.effectDistance = new Vector2(1.5f, -1.5f);
            }
            _shown = null;
            Sync();
        }

        private void LateUpdate() => Sync();

        private void OnDisable()
        {
            if (_back != null)
                _back.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_back != null)
                Destroy(_back.gameObject);
        }

        private void Sync()
        {
            if (_label == null || _back == null)
                return;
            bool on = _label.isActiveAndEnabled && !string.IsNullOrEmpty(_label.text) && _label.alpha > 0.01f;
            if (_back.gameObject.activeSelf != on)
                _back.gameObject.SetActive(on);
            if (!on)
                return;
            // 글 바로 뒤 순서
            int index = _label.transform.GetSiblingIndex();
            if (_back.GetSiblingIndex() != index - 1)
                _back.SetSiblingIndex(Mathf.Max(0, index - (_back.GetSiblingIndex() < index ? 1 : 0)));
            var pos = _label.transform.position;
            float scale = _label.transform.lossyScale.x;
            var rectSize = _label.rectTransform.rect.size; // 레이아웃이 칸 높이만 바꿔도 (아래 정렬 글이 움직임) 다시 잼
            if (_shown == _label.text && pos == _shownPos && rectSize == _shownRect && Mathf.Approximately(scale, _shownScale))
                return;
            _shown = _label.text;
            _shownPos = pos;
            _shownRect = rectSize;
            _shownScale = scale;
            _label.ForceMeshUpdate();
            var bounds = _label.textBounds; // 글 좌표 (글 RectTransform 기준)
            if (bounds.size.x <= 0.01f)
            {
                _back.gameObject.SetActive(false);
                return;
            }
            var labelRect = _label.rectTransform;
            var parent = (RectTransform)_back.parent;
            Vector3 world = labelRect.TransformPoint(bounds.center);
            _back.localPosition = parent.InverseTransformPoint(world);
            var ls = labelRect.localScale;
            float padX = _pad.x + (_keycaps ? KeyCapPad.x : 0f);
            _back.sizeDelta = new Vector2(bounds.size.x * ls.x + 2f * padX, bounds.size.y * ls.y + 2f * _pad.y);
            if (_keycaps)
                PlaceCaps();
        }

        /// <summary>키 칸: 글 속 링크 "key"마다 그 글자들의 가로 끝 + 그 줄의 위아래 끝 (같은 줄 = 같은 높이) 둘레에 밝은 칸.</summary>
        private void PlaceCaps()
        {
            var info = _label.textInfo;
            var labelRect = _label.rectTransform;
            int used = 0;
            for (int i = 0; i < info.linkCount; i++)
            {
                var link = info.linkInfo[i];
                if (link.GetLinkID() != ControlHints.KeyLinkId)
                    continue;
                float xMin = float.MaxValue, xMax = float.MinValue;
                int line = -1;
                int end = Mathf.Min(info.characterCount, link.linkTextfirstCharacterIndex + link.linkTextLength);
                for (int c = link.linkTextfirstCharacterIndex; c < end; c++)
                {
                    var ch = info.characterInfo[c];
                    if (!ch.isVisible)
                        continue;
                    xMin = Mathf.Min(xMin, ch.bottomLeft.x);
                    xMax = Mathf.Max(xMax, ch.topRight.x);
                    if (line < 0)
                        line = ch.lineNumber;
                }
                if (line < 0 || xMax < xMin)
                    continue;
                var li = info.lineInfo[line];
                float yMin = li.descender, yMax = li.ascender;
                var cap = Cap(used++);
                var a = _back.InverseTransformPoint(labelRect.TransformPoint(new Vector3(xMin - KeyCapPad.x, yMin - KeyCapPad.y, 0f)));
                var b = _back.InverseTransformPoint(labelRect.TransformPoint(new Vector3(xMax + KeyCapPad.x, yMax + KeyCapPad.y, 0f)));
                var rt = cap.rectTransform;
                rt.localPosition = (a + b) * 0.5f;
                rt.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
            }
            for (int i = 0; i < _caps.Count; i++)
                if (_caps[i].gameObject.activeSelf != (i < used))
                    _caps[i].gameObject.SetActive(i < used);
        }

        private Image Cap(int index)
        {
            while (_caps.Count <= index)
            {
                var go = new GameObject("KeyCap", typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                rt.SetParent(_back, false); // 판 위 · 글 뒤 (판은 글 바로 앞 형제)
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                var img = go.AddComponent<Image>();
                img.raycastTarget = false;
                img.color = KeyCapColor;
                if (_sprite != null)
                {
                    img.sprite = _sprite;
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 2f; // 작은 칸에서 틀 모서리가 뭉개지지 않게
                }
                _caps.Add(img);
            }
            var cap = _caps[index];
            if (!cap.gameObject.activeSelf)
                cap.gameObject.SetActive(true);
            return cap;
        }
    }
}
