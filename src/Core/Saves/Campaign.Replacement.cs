using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Armageddon.Core
{
    public sealed partial class Campaign
    {
        Dictionary<Entry, Replacement> CollectReplacements(IEnumerable<Addition> changes)
        {
            var result = new Dictionary<Entry, Replacement>();
            foreach (var change in changes.Where(a => a.Swap != null))
            {
                var swap = change.Swap;
                Check(Deployed.Contains(swap.Source) || Reserve.Contains(swap.Source),
                    "A replacement must belong to this save's active roster.");
                Check(!result.ContainsKey(swap.Source), "This unit is already queued for replacement.");
                Check(change.Revival == null && change.Type == swap.Target &&
                    change.Xp == swap.Source.Xp && change.Transport == swap.Carrier);
                result.Add(swap.Source, swap);
            }
            return result;
        }

        // IDs are length-prefixed strings. Copy unmodified ranges using offsets
        // in the original file, even when a replacement changes the record size.
        void WriteRoster(BinaryWriter writer, int start, int end, IReadOnlyList<Entry> roster,
            Dictionary<Entry, Replacement> swaps)
        {
            int cursor = start;
            foreach (var unit in roster)
            {
                if (!swaps.TryGetValue(unit, out var swap))
                    continue;

                writer.Write(data, cursor, unit.TypeAt - cursor);
                WriteString(writer, swap.CurrentId.ToString());
                writer.Write(swap.Target.Faction);
                writer.Write(0); // First player, checked by ReadGroup.
                WriteString(writer, swap.Target.Id.ToString());
                WriteString(writer, swap.Carrier?.Id.ToString() ?? "");
                writer.Write(data, unit.AfterTransport, unit.StatsAt - unit.AfterTransport);
                writer.Write(swap.Strength);
                writer.Write(swap.Target.Size);
                writer.Write(swap.Hp);
                cursor = unit.StatsAt + 12;
            }
            writer.Write(data, cursor, end - cursor);
        }

        void ValidateRoster(Campaign result, IReadOnlyList<Entry> before, IReadOnlyList<Entry> after,
            Dictionary<Entry, Replacement> swaps)
        {
            for (int i = 0; i < before.Count; i++)
            {
                var old = before[i];
                var next = after[i];
                if (!swaps.TryGetValue(old, out var swap))
                {
                    Check(SameBytes(result, old.Start, old.End, next.Start, next.End));
                    continue;
                }

                Check(next.Id == swap.Target.Id && next.CurrentId == swap.CurrentId &&
                    next.Faction == swap.Target.Faction && next.Transport == (swap.Carrier?.Id ?? 0));
                Check(next.Strength == swap.Strength && next.Max == swap.Target.Size && next.Hp == swap.Hp);
                Check(next.Xp == old.Xp && next.Name == old.Name && next.Number == old.Number);
                Check(SameBytes(result, old.Start, old.TypeAt, next.Start, next.TypeAt));
                Check(SameBytes(result, old.AfterTransport, old.StatsAt, next.AfterTransport, next.StatsAt));
                // All state after health, including morale, XP, kills and the
                // variable-length history, must match byte for byte.
                Check(SameBytes(result, old.StatsAt + 12, old.End, next.StatsAt + 12, next.End),
                    "The replacement changed unit state or history.");
            }
        }

        bool SameBytes(Campaign result, int start, int end, int newStart, int newEnd)
        {
            return new ArraySegment<byte>(data, start, end - start)
                .SequenceEqual(new ArraySegment<byte>(result.data, newStart, newEnd - newStart));
        }
    }
}
