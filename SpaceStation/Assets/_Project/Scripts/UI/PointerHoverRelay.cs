using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SpaceStation.UI
{
    /// <summary>
    /// 코드로 만든 UI 칸에 마우스가 올라가고 나가는 것을 알림 (연구 화면 ⑧ 주민 명단 불만 원인 툴팁에서 처음 씀).
    /// 같은 오브젝트에 레이캐스트를 받는 그래픽 (투명 Image 등)이 있어야 함. 꺼지면 나간 것으로 알림.
    /// </summary>
    public sealed class PointerHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public event Action Entered;
        public event Action Exited;

        private bool _inside;

        public bool Inside => _inside;

        public void OnPointerEnter(PointerEventData eventData)
        {
            _inside = true;
            Entered?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData) => Leave();

        private void OnDisable() => Leave();

        private void Leave()
        {
            if (!_inside)
                return;
            _inside = false;
            Exited?.Invoke();
        }
    }
}
