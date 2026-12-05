using System.Collections.Generic;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Editor
{
    /// <summary>타이쿤판 전용 방의 식물 자리 (공용 InteriorPlantSpots의 빈 훅 <c>SetEditionRooms</c>를 이 판에서만 채움).</summary>
    public static partial class InteriorPlantSpots
    {
        static partial void SetEditionRooms()
        {
            // 항성 프리즘 뒤 정원 꽃잎 = 바이오스피어 숲 (sp4_builder PLANTS — 꽃나무 일곱, 밑동 = 둘레 0.8 m 가장 낮은 꽃잎 윗면 − 6 cm):
            // 크기 = 빌더 크기 × 꽃나무 2.4 (체크리스트 84), 비탈이라 사과나무 (밑동 낙엽) · 소나무 (아래 가지)는 쓰지 않음 (체크리스트 75 · 76)
            var spots = new List<PlantSpot>();
            foreach (var (x, y, z, s, yaw) in new[]
            {
                (19.193f, 2.163f, 24.717f, 0.85f, 20f),
                (12.618f, 2.41f, 25.891f, 0.8f, 140f),
                (20.279f, 3.139f, 29.006f, 0.9f, 75f),
                (12.917f, 2.833f, 28.241f, 0.8f, 230f),
                (18.982f, 3.085f, 29.39f, 0.75f, 310f),
                (12.022f, 3.335f, 29.863f, 0.75f, 185f),
                (11.805f, 2.024f, 24.177f, 0.7f, 95f),
            })
                spots.Add(new PlantSpot(new Vector3(x, y, z), PlantKind.Blossom, s * 2.4f, yaw));
            Set("IT_EvoStellarPrism", spots);
        }
    }
}
