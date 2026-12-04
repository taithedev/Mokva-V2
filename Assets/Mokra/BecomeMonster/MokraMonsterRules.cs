using System;
using System.Collections.Generic;

namespace Mokra {
    // Pure rules shared by the offline preview and Photon host.
    public static class MokraMonsterRules {
        public static int Weight(int misses) => 1 + Math.Max(0, Math.Min(20, misses));
        public static float Chance(int misses, IEnumerable<int> allMisses) {
            int total = 0;
            foreach (int value in allMisses) total += Weight(value);
            return total == 0 ? 0 : 100f * Weight(misses) / total;
        }
        public static int PickWeighted(IReadOnlyList<int> misses, double roll) {
            int total = 0;
            for (int i = 0; i < misses.Count; i++) total += Weight(misses[i]);
            double cursor = Math.Max(0, Math.Min(.999999999, roll)) * total;
            for (int i = 0; i < misses.Count; i++) if ((cursor -= Weight(misses[i])) < 0) return i;
            return -1;
        }
        public static string PickMap(IReadOnlyList<string> ids, IReadOnlyDictionary<string, int> votes, double roll) {
            int best = -1;
            var tied = new List<string>();
            foreach (string id in ids) {
                int count = votes.TryGetValue(id, out int value) ? value : 0;
                if (count > best) { best = count; tied.Clear(); }
                if (count == best) tied.Add(id);
            }
            return tied.Count == 0 ? "" : tied[Math.Min(tied.Count - 1, (int)(Math.Max(0, roll) * tied.Count))];
        }
        public static string TimeLeft(double seconds) {
            int value = (int)Math.Ceiling(Math.Max(0, seconds));
            return (value / 60).ToString("00") + ":" + (value % 60).ToString("00");
        }
    }
}
