using System;
using System.Collections.Generic;
using UnityEngine;

namespace TactiPulse.Core
{
    [Serializable]
    internal sealed class LeaderboardEntry
    {
        public string Id;           // UUID, lets the shared leaderboard ignore repeated uploads.
        public string Nickname;
        public int Score;
        public int Cores;
        public string Country;      // ISO 3166-1 alpha-2, empty when not given.
        public string Difficulty;
        public string Map;          // Map name, empty for runs recorded before maps existed.
        public long Timestamp;      // Earlier run wins ties.
    }

    /// <summary>
    /// Offline booth leaderboard stored in PlayerPrefs (IndexedDB on Web builds).
    /// Order: score desc, cores desc, earlier timestamp first.
    /// </summary>
    internal static class TactiPulseLeaderboard
    {
        internal const int MaxEntries = 10;
        private const string Key = "TactiPulse.Leaderboard.v1";

        [Serializable]
        private sealed class Store { public List<LeaderboardEntry> Entries = new(); }

        internal static List<LeaderboardEntry> Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new List<LeaderboardEntry>();
            try { return JsonUtility.FromJson<Store>(json)?.Entries ?? new List<LeaderboardEntry>(); }
            catch (ArgumentException) { return new List<LeaderboardEntry>(); }
        }

        internal static int Compare(LeaderboardEntry a, LeaderboardEntry b)
        {
            if (a.Score != b.Score) return b.Score.CompareTo(a.Score);
            if (a.Cores != b.Cores) return b.Cores.CompareTo(a.Cores);
            return a.Timestamp.CompareTo(b.Timestamp);
        }

        /// <summary>
        /// Where a run stands on a board that may not include it yet, such as the online top ten
        /// while it refreshes. Ties go to the run that was there first.
        /// </summary>
        internal static int Standing(List<LeaderboardEntry> entries, string runId, int score, out int pointsToNextRank)
        {
            var index = entries.FindIndex(entry => entry.Id == runId);
            if (index < 0) index = entries.FindAll(entry => entry.Score >= score).Count;
            pointsToNextRank = index == 0 ? 0 : Mathf.Max(1, entries[index - 1].Score - score + 1);
            return index + 1;
        }

        /// <summary>
        /// Insert a run. Returns its 1-based rank in the full ordering (may exceed MaxEntries) and the
        /// points needed to pass the run ranked directly above it (0 when first).
        /// </summary>
        internal static int Submit(List<LeaderboardEntry> entries, LeaderboardEntry entry, out int pointsToNextRank)
        {
            entries.Add(entry);
            entries.Sort(Compare);
            var rank = entries.IndexOf(entry) + 1;
            pointsToNextRank = rank <= 1 ? 0 : Mathf.Max(1, entries[rank - 2].Score - entry.Score + 1);
            if (entries.Count > MaxEntries) entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);
            return rank;
        }

        internal static void Save(List<LeaderboardEntry> entries)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(new Store { Entries = entries }));
            PlayerPrefs.Save();
        }

        internal static void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
