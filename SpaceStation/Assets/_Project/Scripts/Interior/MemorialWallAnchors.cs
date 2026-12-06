using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 14-7c 추모관 내부 템플릿 (서사판, Blender memorial_interior_builder ANCHORS)의 실행 중 글자 · 빛 자리 — 템플릿 루트 기준.
    /// 이름 판 다섯 (보는 쪽에서 왼쪽부터, 판마다 6명) · 머리 판 제목 · 그 아래 총 수 줄 · 불 그릇 위 꺼지지 않는 빛.
    /// 글자는 <see cref="MemorialRoom"/>이 방이 지어질 때 채운다 (자리만 가진 데이터 컴포넌트).
    /// </summary>
    public sealed class MemorialWallAnchors : MonoBehaviour
    {
        [SerializeField] private Vector3[] _panelCenters = new Vector3[0];
        [SerializeField] private Vector3[] _panelNormals = new Vector3[0];   // 방 쪽 (글자를 읽는 쪽)
        [SerializeField] private Vector2 _panelSize = new Vector2(0.9f, 1.28f);
        [SerializeField] private Vector3 _titlePoint;
        [SerializeField] private Vector3 _footPoint;
        [SerializeField] private Vector3 _titleNormal = Vector3.forward;
        [SerializeField] private Vector2 _titleSize = new Vector2(2.3f, 0.14f);
        [SerializeField] private Vector2 _footSize = new Vector2(2.3f, 0.1f);
        [SerializeField] private Vector3 _flame;

        public int PanelCount => Mathf.Min(_panelCenters.Length, _panelNormals.Length);
        public Vector3 PanelCenter(int i) => _panelCenters[i];
        public Vector3 PanelNormal(int i) => _panelNormals[i];
        public Vector2 PanelSize => _panelSize;
        public Vector3 TitlePoint => _titlePoint;
        public Vector3 FootPoint => _footPoint;
        public Vector3 TitleNormal => _titleNormal;
        public Vector2 TitleSize => _titleSize;
        public Vector2 FootSize => _footSize;
        public Vector3 Flame => _flame;

        public void Configure(Vector3[] panelCenters, Vector3[] panelNormals, Vector2 panelSize, Vector3 titlePoint, Vector3 footPoint,
            Vector3 titleNormal, Vector2 titleSize, Vector2 footSize, Vector3 flame)
        {
            _panelCenters = panelCenters;
            _panelNormals = panelNormals;
            _panelSize = panelSize;
            _titlePoint = titlePoint;
            _footPoint = footPoint;
            _titleNormal = titleNormal;
            _titleSize = titleSize;
            _footSize = footSize;
            _flame = flame;
        }
    }
}
