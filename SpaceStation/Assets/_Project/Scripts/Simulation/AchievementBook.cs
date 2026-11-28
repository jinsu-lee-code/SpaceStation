using System;
using System.Collections.Generic;
using System.IO;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 12-13 도전 과제 기록 (판을 넘어 누적 — 저장 파일과 따로, 사용자 결정 2026-11-29): 달성 날짜 · 진행형 최고치 · 종류 세기 (서로 다른 체험 등).
    /// 파일 = persistentDataPath/achievements.json (JSON). 한 번 달성하면 영구. 보상 없음.
    /// </summary>
    public sealed class AchievementBook
    {
        [Serializable]
        private sealed class Record
        {
            public string Id;
            public long UnlockedTicks;
            public int Best;
            public List<string> Keys = new List<string>();
        }

        [Serializable]
        private sealed class FileData
        {
            public int Version = 1;
            public List<Record> Records = new List<Record>();
        }

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "achievements.json");

        private readonly AchievementConfig _config;
        private readonly string _path;
        private readonly Dictionary<string, Record> _records = new Dictionary<string, Record>();

        /// <summary>새로 달성함 (알림 · 소리는 듣는 쪽).</summary>
        public event Action<AchievementDef> Unlocked;

        public AchievementConfig Config => _config;

        public AchievementBook(AchievementConfig config, string path)
        {
            _config = config;
            _path = path;
            Load();
        }

        public bool IsUnlocked(string id) => _records.TryGetValue(id, out var r) && r.UnlockedTicks > 0;

        public DateTime? UnlockedAt(string id) => _records.TryGetValue(id, out var r) && r.UnlockedTicks > 0 ? new DateTime(r.UnlockedTicks, DateTimeKind.Local) : (DateTime?)null;

        public int Best(string id) => _records.TryGetValue(id, out var r) ? r.Best : 0;

        public int UnlockedCount
        {
            get
            {
                int n = 0;
                foreach (var r in _records.Values)
                    if (r.UnlockedTicks > 0)
                        n++;
                return n;
            }
        }

        /// <summary>달성 (목록에 없는 Id면 무시). 새로 달성했으면 true.</summary>
        public bool Unlock(string id)
        {
            var def = _config != null ? _config.Find(id) : null;
            if (def == null || IsUnlocked(id))
                return false;
            Get(id).UnlockedTicks = DateTime.Now.Ticks;
            Save();
            Unlocked?.Invoke(def);
            return true;
        }

        /// <summary>진행형: 최고치를 올리고 목표에 닿으면 달성.</summary>
        public void Progress(string id, int value)
        {
            var def = _config != null ? _config.Find(id) : null;
            if (def == null)
                return;
            var r = Get(id);
            bool changed = false;
            if (value > r.Best)
            {
                r.Best = value;
                changed = true;
            }
            if (def.Target > 0 && r.Best >= def.Target && r.UnlockedTicks <= 0)
            {
                Unlock(id);
                return;
            }
            if (changed && !IsUnlocked(id))
                Save();
        }

        /// <summary>종류 세기 (서로 다른 것만, 판을 넘어 누적) → 진행형.</summary>
        public void AddKey(string id, string key)
        {
            if (string.IsNullOrEmpty(key) || _config == null || _config.Find(id) == null)
                return;
            var r = Get(id);
            if (r.Keys.Contains(key))
                return;
            r.Keys.Add(key);
            Progress(id, r.Keys.Count);
            Save();
        }

        /// <summary>누적 횟수 +1 (판을 넘어) → 진행형.</summary>
        public void Count(string id) => Progress(id, Best(id) + 1);

        private Record Get(string id)
        {
            if (!_records.TryGetValue(id, out var r))
            {
                r = new Record { Id = id };
                _records[id] = r;
            }
            return r;
        }

        private void Load()
        {
            _records.Clear();
            try
            {
                if (string.IsNullOrEmpty(_path) || !File.Exists(_path))
                    return;
                var data = JsonUtility.FromJson<FileData>(File.ReadAllText(_path));
                if (data?.Records == null)
                    return;
                foreach (var r in data.Records)
                    if (r != null && !string.IsNullOrEmpty(r.Id))
                        _records[r.Id] = r;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AchievementBook] 기록을 읽지 못함: {e.Message}");
            }
        }

        private void Save()
        {
            if (string.IsNullOrEmpty(_path))
                return;
            try
            {
                var data = new FileData();
                data.Records.AddRange(_records.Values);
                File.WriteAllText(_path, JsonUtility.ToJson(data));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AchievementBook] 기록을 쓰지 못함: {e.Message}");
            }
        }
    }
}
