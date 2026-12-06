using System.Collections.Generic;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>타이쿤판 전용 방의 주민 표 (공용 ResidentSpotBaker의 빈 훅 <c>RegisterEditionRooms</c>를 이 판에서만 채움).</summary>
    public static partial class ResidentSpotBaker
    {
        static partial void RegisterEditionRooms()
        {
            LeisureRooms.Add("EvoStellarPrism");
            VisitStatus["EvoStellarPrism"] = "연꽃 정원 구경 중";
            FixedSpots["EvoStellarPrism"] = EvoStellarPrismSpots;
        }

        /// <summary>
        /// 항성 프리즘 "빛 꽃잎 연꽃" (sp4_builder SPOTS — 걸어서 닿음 · 문 · 길 · 장치 · 동물 비킴, 수정 · 경치를 봄): 잔디 띠 여덟 · 정원 일곱 · 빛 장치 마루 넷 ·
        /// 씨방 속 둥근 방 둘 · 해 전망대 둘 · 선착장 옆 물가 하나 = 24 (외형 칸 수보다 적지만 방 넓이 대비 붐빔 기준 안 — 100 m²당 9 아래).
        /// </summary>
        private static List<ResidentSpot> EvoStellarPrismSpots()
        {
            var list = new List<ResidentSpot>();
            foreach (var (at, yaw) in new[]
            {
                (new Vector3(5.68f, -1.3f, -0.661f), 31.8f),
                (new Vector3(27.07f, -1.3f, -0.661f), 326.4f),
                (new Vector3(32.786f, -1.3f, 5.397f), 302.3f),
                (new Vector3(32.445f, -1.3f, 26.695f), 237.0f),
                (new Vector3(26.82f, -1.3f, 32.911f), 212.6f),
                (new Vector3(5.18f, -1.3f, 32.661f), 147.0f),
                (new Vector3(-0.661f, -1.3f, 26.82f), 123.0f),
                (new Vector3(-0.411f, -1.3f, 5.613f), 57.7f),
                (new Vector3(14.234f, 2.507f, 6.772f), 10.8f),
                (new Vector3(18.537f, 2.987f, 3.863f), 348.2f),
                (new Vector3(1.187f, 3.634f, 18.942f), 101.2f),
                (new Vector3(14.306f, 2.336f, 24.802f), 169.1f),
                (new Vector3(17.539f, 2.962f, 28.302f), 187.1f),
                (new Vector3(22.611f, 2.065f, 14.1f), 286.0f),
                (new Vector3(30.92f, 3.416f, 18.306f), 261.2f),
                (new Vector3(17.35f, 3.372f, 0.118f), 180.0f),
                (new Vector3(31.882f, 3.372f, 17.35f), 90.0f),
                (new Vector3(14.65f, 3.372f, 31.882f), 0.0f),
                (new Vector3(0.118f, 3.372f, 14.65f), 270.0f),
                (new Vector3(13.95f, 1.95f, 16.9f), 113.7f),
                (new Vector3(18.05f, 1.95f, 16.9f), 246.3f),
                (new Vector3(18.107f, 43.08f, 17.768f), 50.0f),
                (new Vector3(13.416f, 43.08f, 15.059f), 250.0f),
                (new Vector3(10.113f, -1.3f, -1.39f), 18.7f),
            })
                list.Add(new ResidentSpot(at, yaw, ResidentPose.Stand));
            return list;
        }
    }
}
