using System;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 11-17 내부에서 바라보고 상호작용 키(F)를 길게 눌러 쓰는 물건 (현장 수리 지점 · 보급품 · 밸브 등).
    /// 같은 오브젝트나 부모에 Collider가 있어야 시선 광선에 잡힌다. 누르는 처리 · 안내 · 진행 막대는 <see cref="InteriorMode"/>가 한다.
    /// </summary>
    public sealed class InteriorInteractable : MonoBehaviour
    {
        /// <summary>안내 글 (키 표시 뒤). 예: "현장 수리 1/3".</summary>
        public Func<string> Prompt;
        /// <summary>지금 쓸 수 없는 이유 (null이면 쓸 수 있음). 예: "금속 부족".</summary>
        public Func<string> Blocked;
        /// <summary>끝까지 누르고 있어야 하는 시간(초).</summary>
        public float HoldSeconds = 1.5f;
        /// <summary>12-5 한 번 누르면 바로 (해치처럼 — 행정 관제소 층 버튼). 끄면 길게 누르기.</summary>
        public bool Tap;
        /// <summary>누르는 동안 매 프레임 (진행 0~1) — 용접 불꽃 등.</summary>
        public Action<float> Holding;
        /// <summary>다 눌렀을 때. null이면 안내 글만 보여 주는 물건 (누를 수 없음 — 예: 물 주기를 부탁한 주민).</summary>
        public Action Completed;

        /// <summary>12-13 도전 과제 공통 고리: 아무 내부 상호작용이 끝남 (보고 F · 길게 누르기). 들은 쪽이 이름으로 체험 종류를 셈.</summary>
        public static event Action<InteriorInteractable> AnyCompleted;

        /// <summary>내부 모드가 <see cref="Completed"/>를 부른 뒤 알림.</summary>
        public static void NotifyCompleted(InteriorInteractable item)
        {
            if (item != null)
                AnyCompleted?.Invoke(item);
        }
        /// <summary>CONNECT A8 비상 공구함이 빨리 해 주는 일 (사고 · 현장 수리 — <see cref="InteriorEmergencyKit"/>).</summary>
        public bool Work;
    }
}
