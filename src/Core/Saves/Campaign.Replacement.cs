using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Armageddon.Core
{
    public sealed partial class Campaign
    {
        Dictionary<Entry, Addition> CollectReplacements(IEnumerable<Addition> changes)
        {
            var result = new Dictionary<Entry, Addition>();
            foreach (var change in changes.Where(a => a.Swap != null))
            {
                var swap = change.Swap;
                Check(Deployed.Contains(swap.Source) || Reserve.Contains(swap.Source),
                    "A replacement must belong to this save's active roster.");
                Check(!result.ContainsKey(swap.Source), "This unit is already queued for replacement.");
                Check(change.Revival == null && change.Type == swap.Target && change.Transport == swap.Carrier);
                Check(change.Xp == swap.Source.Xp ? !swap.XpOnly : change.Xp >= 0 && change.Xp <= XpLimit,
                    "Enter a different XP value within the mission limit.");
                result.Add(swap.Source, change);
            }
            return result;
        }

        // Some DLC scenarios retain their original chapter ID even when MegaMod
        // groups multiple chapters under a single catalog faction.
        int ReplacementFaction(Replacement swap) =>
            Version == "v1.11" && swap.Original.Faction == swap.Target.Faction
                ? swap.Source.Faction : swap.Target.Faction;

        // IDs are length-prefixed strings. Copy unmodified ranges using offsets
        // in the original file, even when a replacement changes the record size.
        void WriteRoster(BinaryWriter writer, int start, int end, IReadOnlyList<Entry> roster,
            Dictionary<Entry, Addition> swaps)
        {
            int cursor = start;
            foreach (var unit in roster)
            {
                if (!swaps.TryGetValue(unit, out var change))
                    continue;
                var swap = change.Swap;
                if (!swap.XpOnly)
                {
                    writer.Write(data, cursor, unit.TypeAt - cursor);
                    WriteString(writer, swap.CurrentId.ToString());
                    writer.Write(ReplacementFaction(swap));
                    writer.Write(0); // First player, checked by ReadGroup.
                    WriteString(writer, swap.Target.Id.ToString());
                    WriteString(writer, swap.Carrier?.Id.ToString() ?? "");
                    writer.Write(data, unit.AfterTransport, unit.StatsAt - unit.AfterTransport);
                    writer.Write(swap.Strength);
                    writer.Write(swap.MaxStrength);
                    writer.Write(swap.Hp);
                    cursor = unit.StatsAt + 12;
                }
                writer.Write(data, cursor, unit.XpAt - cursor);
                writer.Write(change.Xp);
                cursor = unit.XpAt + sizeof(int);
            }
            writer.Write(data, cursor, end - cursor);
        }

        void ValidateRoster(Campaign result, IReadOnlyList<Entry> before, IReadOnlyList<Entry> after,
            Dictionary<Entry, Addition> swaps)
        {
            for (int i = 0; i < before.Count; i++)
            {
                var old = before[i];
                var next = after[i];
                if (!swaps.TryGetValue(old, out var change))
                {
                    Check(SameBytes(result, old.Start, old.End, next.Start, next.End));
                    continue;
                }

                var swap = change.Swap;
                Check(next.Xp == change.Xp);
                Check(SameBytes(result, old.XpAt + 4, old.End, next.XpAt + 4, next.End),
                    "The edit changed combat statistics or history.");
                if (swap.XpOnly)
                {
                    Check(SameBytes(result, old.Start, old.XpAt, next.Start, next.XpAt));
                    continue;
                }
                Check(next.Id == swap.Target.Id && next.CurrentId == swap.CurrentId &&
                    next.Faction == ReplacementFaction(swap) && next.Transport == (swap.Carrier?.Id ?? 0));
                Check(next.Strength == swap.Strength && next.Max == swap.MaxStrength && next.Hp == swap.Hp);
                Check(next.Name == old.Name && next.Number == old.Number);
                Check(SameBytes(result, old.Start, old.TypeAt, next.Start, next.TypeAt));
                Check(SameBytes(result, old.AfterTransport, old.StatsAt, next.AfterTransport, next.StatsAt));
                Check(SameBytes(result, old.StatsAt + 12, old.XpAt, next.StatsAt + 12, next.XpAt));
            }
        }

        bool SameBytes(Campaign result, int start, int end, int newStart, int newEnd)
        {
            return new ArraySegment<byte>(data, start, end - start)
                .SequenceEqual(new ArraySegment<byte>(result.data, newStart, newEnd - newStart));
        }
    }
}
