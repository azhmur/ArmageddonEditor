using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Armageddon.Core
{
    // exp.whdat stores hundredths per full rank. Round after multiplying.
    public sealed class Experience
    {
        public readonly int Rank, Initiative, Accuracy, Attack, Defense;
        public static int RankOf(int xp) => Math.Max(0, Math.Min(10, xp / 100));
        public Experience(int xp, int[] rates)
        {
            Rank = RankOf(xp);
            int Bonus(int index) => (int)Math.Round(rates[index] * (double)Rank / 100, MidpointRounding.AwayFromZero);
            Initiative = Bonus(0);
            Accuracy = Bonus(1);
            Attack = Bonus(2);
            Defense = Bonus(3);
        }

        public static string Value(string original, int bonus)
        {
            if (bonus == 0 || original == null || !int.TryParse(original.TrimEnd('%'), out int n))
                return original;
            bool percent = original.EndsWith("%", StringComparison.Ordinal);
            int effective = percent ? Math.Min(100, n + bonus) : n + bonus;
            string text = effective + (percent ? "%" : "");
            return effective == n ? text : $"{text} (+{effective - n})";
        }

        internal static readonly int[] Stock = { 100, 500, 100, 100 };
        internal static List<int[]> Read(string path)
        {
            var rows = new List<int[]>();
            if (!File.Exists(path))
                return rows;
            foreach (string line in File.ReadLines(path, Encoding.Default))
            {
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#"))
                    continue;
                var fields = line.Split('\t');
                var row = new int[4];
                for (int i = 0; i < row.Length; i++)
                    if (fields.Length <= i + 1 || !int.TryParse(fields[i + 1], out row[i]))
                        throw new InvalidDataException("Invalid experience bonuses in exp.whdat.");
                rows.Add(row);
            }
            return rows;
        }
    }
}
