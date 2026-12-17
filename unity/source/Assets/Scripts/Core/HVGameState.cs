using System.Collections.Generic;
using UnityEngine;

namespace HOLLOWVEIL
{
    public static class HVGameState
    {
        private static readonly HashSet<string> Flags = new HashSet<string>();
        private static readonly HashSet<string> Clues = new HashSet<string>();

        public static int Night { get; private set; } = 1;
        public static bool PlayerHidden { get; set; }
        public static bool EndingReached { get; set; }
        public static string EndingId { get; private set; } = "";

        public static void ResetRun()
        {
            Flags.Clear();
            Clues.Clear();
            Night = 1;
            PlayerHidden = false;
            EndingReached = false;
            EndingId = "";
        }

        public static void SetNight(int night) { Night = Mathf.Clamp(night, 1, 5); }
        public static void Set(string flag) { if (!string.IsNullOrEmpty(flag)) Flags.Add(flag); }
        public static bool Has(string flag) { return !string.IsNullOrEmpty(flag) && Flags.Contains(flag); }
        public static void Clear(string flag) { if (!string.IsNullOrEmpty(flag)) Flags.Remove(flag); }

        public static void AddClue(string clueId)
        {
            if (string.IsNullOrEmpty(clueId)) return;
            Clues.Add(clueId);
            Set("clue:" + clueId);
        }

        public static int ClueCount { get { return Clues.Count; } }
        public static bool HasAllThreeClues() { return Clues.Count >= 3; }

        public static void ReachEnding(string endingId)
        {
            EndingReached = true;
            EndingId = endingId;
            Set("ending:" + endingId);
        }
    }
}
