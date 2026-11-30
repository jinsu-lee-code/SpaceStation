using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 반투명 테크 단추 뒤에 까는 불투명 판 (2026-12-01 사용자 "건설 바 · 탭만 진하게"): 홀로 단추 그림은 가운데가 반투명이라
    /// 밝은 3D (기함 실드 테두리 등)가 단추 가운데로 비쳐 UI 위로 올라온 것처럼 보였음.
    /// 판 = 대상의 형제 (바로 앞 순서 = 대상 <b>뒤</b>에 그려짐 — 고른 탭의 밝은 채움색은 판 위에 그대로 보임), 레이아웃 그룹 안이어도 자리를 차지하지 않음,
    /// 대상 자리 · 크기를 따라감 (안쪽으로 inset만큼 들여 깎인 모서리 밖으로 나가지 않게). 대상이 꺼지면 판도 꺼짐. 자리 · 크기가 바뀔 때만 다시 잼.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SolidBacking : MonoBehaviour
    {
        public static readonly Color DefaultColor = new Color(0.02f, 0.06f, 0.1f, 0.95f);

        private RectTransform _target;
        private RectTransform _back;
        private float _inset;
        private Vector3 _shownPos;
        private Vector2 _shownSize;
        private bool _placed;

        /// <summary>그 단추 · 판 뒤에 불투명 판을 붙임 (이미 있으면 그것).</summary>
        public static SolidBacking Attach(RectTransform target, float inset = 4f, Color? color = null)
        {
            if (target == null || target.parent == null)
                return null;
            var b = target.GetComponent<SolidBacking>();
            if (b == null)
                b = target.gameObject.AddComponent<SolidBacking>();
            b.Init(target, inset, color ?? DefaultColor);
            return b;
        }

        /// <summary>뒤판 (시험용).</summary>
        public RectTransform Back => _back;

        private void Init(RectTransform target, float inset, Color color)
        {
            _target = target;
            _inset = inset;
            if (_back == null)
            {
                _back = HoloUi.Decorative(HoloUi.Rect(target.name + "Solid", target.parent));
                _back.anchorMin = _back.anchorMax = _back.pivot = new Vector2(0.5f, 0.5f);
                var image = _back.gameObject.AddComponent<Image>();
                image.sprite = null;
                image.type = Image.Type.Simple;
                image.raycastTarget = false;
            }
            _back.GetComponent<Image>().color = color;
            _placed = false;
            Sync();
        }

        private void OnEnable()
        {
            if (_back != null)
            {
                _back.gameObject.SetActive(true);
                _placed = false;
            }
        }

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

        private void LateUpdate() => Sync();

        private void Sync()
        {
            if (_target == null || _back == null)
                return;
            // 대상 바로 앞 순서 (대상 뒤에 그려짐)
            int index = _target.GetSiblingIndex();
            int back = _back.GetSiblingIndex();
            if (back != index - 1)
                _back.SetSiblingIndex(back < index ? index - 1 : index);
            var pos = _target.position;
            var size = _target.rect.size;
            if (_placed && pos == _shownPos && size == _shownSize)
                return;
            _placed = true;
            _shownPos = pos;
            _shownSize = size;
            var parent = (RectTransform)_back.parent;
            _back.localPosition = parent.InverseTransformPoint(_target.TransformPoint(_target.rect.center));
            var scale = _target.localScale;
            _back.sizeDelta = new Vector2(Mathf.Max(0f, size.x * scale.x - 2f * _inset), Mathf.Max(0f, size.y * scale.y - 2f * _inset));
        }
    }
}
