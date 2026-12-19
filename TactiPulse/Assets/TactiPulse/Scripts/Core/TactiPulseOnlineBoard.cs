using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace TactiPulse.Core
{
    /// <summary>
    /// Optional shared leaderboard (see leaderboard-api). The address is the first line of
    /// Resources/leaderboard-url.txt; while that is empty the game stays fully offline.
    /// Runs wait in PlayerPrefs until the server confirms them, so a lost connection loses nothing.
    /// </summary>
    internal sealed class TactiPulseOnlineBoard : MonoBehaviour
    {
        private const string QueueKey = "TactiPulse.OnlineQueue.v1";
        private const int MaxQueued = 200;
        private const int TimeoutSeconds = 8;
        private const float RetrySeconds = 30f;

        [Serializable]
        private sealed class Upload
        {
            public string id;
            public string nickname;
            public string country;
            public string map;
            public string difficulty;
            public int score;
            public int cores;
            public long playedAt;       // Unix milliseconds.
        }

        [Serializable]
        private sealed class Queue { public List<Upload> entries = new(); }

        private static TactiPulseOnlineBoard shared;
        private Queue queue = new();
        private string address = "";
        private bool busy;
        private bool refreshWanted;
        private float retryAt;

        internal List<LeaderboardEntry> Entries { get; private set; } = new();
        internal bool HasBoard { get; private set; }
        internal int Waiting => queue.entries.Count;

        internal static TactiPulseOnlineBoard Shared
        {
            get
            {
                if (shared != null) return shared;
                var host = new GameObject("TactiPulse Online Leaderboard");
                DontDestroyOnLoad(host);
                shared = host.AddComponent<TactiPulseOnlineBoard>();
                return shared;
            }
        }

        private void Awake()
        {
            var config = Resources.Load<TextAsset>("leaderboard-url");
            address = ReadAddress(config != null ? config.text : "");
            var saved = PlayerPrefs.GetString(QueueKey, "");
            if (string.IsNullOrEmpty(saved)) return;
            try { queue = JsonUtility.FromJson<Queue>(saved) ?? new Queue(); }
            catch (ArgumentException) { queue = new Queue(); }
        }

        /// <summary>First line that is a web address, without a trailing slash.</summary>
        internal static string ReadAddress(string text)
        {
            foreach (var line in text.Split('\n'))
            {
                var value = line.Trim().TrimEnd('/');
                if (value.StartsWith("https://") || value.StartsWith("http://localhost") || value.StartsWith("http://127.0.0.1")) return value;
            }
            return "";
        }

        internal void Submit(LeaderboardEntry entry)
        {
            if (address.Length == 0) return;
            queue.entries.Add(new Upload
            {
                id = entry.Id, nickname = entry.Nickname, country = entry.Country ?? "", map = entry.Map,
                difficulty = entry.Difficulty, score = entry.Score, cores = entry.Cores,
                playedAt = new DateTimeOffset(entry.Timestamp, TimeSpan.Zero).ToUnixTimeMilliseconds()
            });
            if (queue.entries.Count > MaxQueued) queue.entries.RemoveAt(0);
            SaveQueue();
            Refresh();
        }

        /// <summary>Send anything waiting, then fetch the latest top ten.</summary>
        internal void Refresh()
        {
            if (address.Length == 0) return;
            refreshWanted = true;
            retryAt = 0f;
        }

        private void Update()
        {
            if (!refreshWanted || busy || Time.unscaledTime < retryAt) return;
            StartCoroutine(Sync());
        }

        private IEnumerator Sync()
        {
            busy = true;
            refreshWanted = false;
            while (queue.entries.Count > 0)
            {
                var next = queue.entries[0];
                using var request = new UnityWebRequest(address + "/scores", UnityWebRequest.kHttpVerbPOST)
                {
                    uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(next))),
                    downloadHandler = new DownloadHandlerBuffer(),
                    timeout = TimeoutSeconds
                };
                request.SetRequestHeader("Content-Type", "application/json");
                yield return request.SendWebRequest();
                // 400 means the server will never accept this run, so drop it instead of blocking the rest.
                if (request.result != UnityWebRequest.Result.Success && request.responseCode != 400)
                {
                    RetryLater();
                    yield break;
                }
                queue.entries.Remove(next);
                SaveQueue();
            }

            using (var request = UnityWebRequest.Get($"{address}/scores?limit={TactiPulseLeaderboard.MaxEntries}"))
            {
                request.timeout = TimeoutSeconds;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    RetryLater();
                    yield break;
                }
                Entries = ReadBoard(request.downloadHandler.text);
                HasBoard = true;
            }
            busy = false;
        }

        /// <summary>No connection: show the booth's own board and try again shortly.</summary>
        private void RetryLater()
        {
            HasBoard = false;
            busy = false;
            refreshWanted = true;
            retryAt = Time.unscaledTime + RetrySeconds;
        }

        internal static List<LeaderboardEntry> ReadBoard(string json)
        {
            var board = new List<LeaderboardEntry>();
            Queue parsed;
            try { parsed = JsonUtility.FromJson<Queue>(json); }
            catch (ArgumentException) { return board; }
            if (parsed?.entries == null) return board;
            foreach (var item in parsed.entries)
                board.Add(new LeaderboardEntry
                {
                    Id = item.id, Nickname = item.nickname, Country = item.country, Map = item.map,
                    Difficulty = item.difficulty, Score = item.score, Cores = item.cores,
                    Timestamp = DateTimeOffset.FromUnixTimeMilliseconds(item.playedAt).UtcTicks
                });
            return board;
        }

        private void SaveQueue()
        {
            PlayerPrefs.SetString(QueueKey, JsonUtility.ToJson(queue));
            PlayerPrefs.Save();
        }
    }
}
