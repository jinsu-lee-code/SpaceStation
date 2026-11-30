using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 글 뒤 어두운 판 (2026-11-30 사용자: "조작 안내가 잘 안 보인다는 평") — 정거장 · 우주 배경 위에서도 글이 읽히게 글 크기에 맞춘 반투명 판을 글 바로 뒤에 깔음.
    /// 판은 글의 형제 (바로 앞 순서 = 글 뒤에 그려짐), 레이아웃 그룹 안이어도 자리를 차지하지 않음 (<see cref="LayoutElement.ignoreLayout"/>).
    /// 글이 비거나 꺼지면 판도 숨김. 글이 바뀔 때만 크기를 다시 잼.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TextBacking : MonoBehaviour
    {
        public static readonly Color DefaultColor = new Color(0.01f, 0.04f, 0.07f, 0.84f);
        private static readonly Vector2 DefaultPad = new Vector2(14f, 6f);

        private TMP_Text _label;
        private RectTransform _back;
        private Image _image;
        private Vector2 _pad = DefaultPad;
        private string _shown;
        private Vector3 _shownPos;
        private Vector2 _shownRect;
        private float _shownScale = -1f;

        /// <summary>그 글에 판을 붙임 (이미 있으면 그것). pad = 글 둘레 여백 (가로 · 세로), sprite = 판 틀 (null = 네모 — 테크 단추 틀을 주면 둥근 모서리).</summary>
        public static TextBacking Attach(TMP_Text label, Color? color = null, Vector2? pad = null, Sprite sprite = null)
        {
            if (label == null)
                return null;
            var b = label.GetComponent<TextBacking>();
            if (b == null)
                b = label.gameObject.AddComponent<TextBacking>();
            b.Init(label, color ?? DefaultColor, pad ?? DefaultPad, sprite);
            return b;
        }

        private void Init(TMP_Text label, Color color, Vector2 pad, Sprite sprite)
        {
            _label = label;
            _pad = pad;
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
            if (sprite == null)
                sprite = HoloUi.SharedButton; // 둥근 모서리 (테크 단추와 같은 틀)
            if (sprite != null)
            {
                _image.sprite = sprite;
                _image.type = Image.Type.Sliced;
            }
            _image.color = color;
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
            Vector2 size = new Vector2(bounds.size.x, bounds.size.y);
            var ls = labelRect.localScale;
            _back.sizeDelta = new Vector2(size.x * ls.x + 2f * _pad.x, size.y * ls.y + 2f * _pad.y);
        }
    }
}
