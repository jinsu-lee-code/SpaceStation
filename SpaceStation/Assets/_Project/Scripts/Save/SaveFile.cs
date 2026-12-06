using System;
using SpaceStation.Simulation;
using UnityEngine;

namespace SpaceStation.Save
{
    /// <summary>세이브 파일 한 개 (JSON). 형식이 바뀌면 <see cref="SaveService.CurrentVersion"/>을 올린다.</summary>
    [Serializable]
    public sealed class SaveFile
    {
        public int Version = SaveService.CurrentVersion;
        public SaveMeta Meta = new SaveMeta();
        public CameraState Camera = new CameraState();
        public StationState Station = new StationState();
    }

    /// <summary>목록에 보여줄 요약.</summary>
    [Serializable]
    public sealed class SaveMeta
    {
        /// <summary>DateTime.Ticks (현지 시각).</summary>
        public long SavedAtTicks;
        /// <summary>난이도 에셋 이름 (DIFF_Normal 등). 비면 게임 씬 기본값.</summary>
        public string Difficulty;
        public string DifficultyName;
        public string GradeName;
        public int Population;
        public int Modules;
        public float PlaySeconds;
        /// <summary>승리 등급(대형)보다 높은 등급에 도달 → 세이브 목록에 '★ (TopGradeName) 달성' 표시 (12-1: 도달한 가장 높은 등급).</summary>
        public bool ReachedTopGrade;
        public string TopGradeName;
        /// <summary>13-7d 게임 모드 Id (<see cref="SpaceStation.Data.GameModeData.Id"/> — 캠페인 · 엔드리스). 비면 모드를 나누기 전 저장 · 씬 단독 실행.</summary>
        public string Mode;
        /// <summary>13-7d 진행 표시 (<see cref="StationSimulation.ProgressLabel"/> — 캠페인 = "3장 · 무리 합류"). 비면 등급 이름을 씀.</summary>
        public string Progress;
        /// <summary>12-12 자유 건설 판 (예전 저장 = false).</summary>
        public bool Sandbox;
        /// <summary>12-12 자유 건설 위기 세기 (<see cref="SpaceStation.Data.SandboxCrisis"/> 숫자).</summary>
        public int SandboxCrisis;

        public DateTime SavedAt => new DateTime(SavedAtTicks, DateTimeKind.Local);
        /// <summary>이어하기 · 저장 목록 · 로딩 화면 머리말: 진행 표시가 있으면 그것, 없으면 등급 이름.</summary>
        public string Headline => !string.IsNullOrEmpty(Progress) ? Progress : GradeName;
    }

    [Serializable]
    public sealed class CameraState
    {
        public bool Valid;
        public Vector3 Focus;
        public float Yaw;
        public float Pitch;
        public float Distance;
    }
}
