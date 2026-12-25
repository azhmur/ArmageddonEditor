using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Armageddon.Core
{
    public sealed partial class Campaign
    {
        static void WriteString(BinaryWriter w, string s)
        {
            var raw = Bytes.GetBytes(s);
            w.Write(raw.Length);
            w.Write(raw);
        }

        internal static void Commission(BinaryWriter w, Addition a, int number, string scenario, int direction)
        {
            var t = a.Type;
            WriteString(w, "__UNIT_TYPE__ (#" + number + ")");
            WriteString(w, "");
            WriteString(w, "");
            WriteString(w, t.Id.ToString());
            w.Write(t.Faction);
            w.Write(0);
            WriteString(w, t.Id.ToString());
            WriteString(w, a.Transport == null ? "" : a.Transport.Id.ToString());
            WriteString(w, "");
            w.Write(-1);
            w.Write(-1);
            w.Write(new byte[3]); // off-map, core
            w.Write(t.Size);
            w.Write(t.Size);
            w.Write(t.Hp);
            w.Write(0);
            w.Write(0);
            w.Write(100);
            w.Write(0);
            w.Write(direction);
            w.Write(a.Xp);
            w.Write(new byte[130]);
            w.Write(2);
            WriteString(w, scenario);
            WriteString(w, "Unit commissioned.");
            w.Write(-1);
            w.Write(-1);
            w.Write(-1);
            w.Write(new byte[27]);
            w.Write(-1);
            w.Write(-1);
        }

        // The loss and reserve lists share the same variable-length record layout.
        // Preserve the identity, equipment, XP, kill counters and history verbatim.
        byte[] RevivedRecord(Addition a)
        {
            Entry r = a.Revival;
            Check(Lost.Contains(r) && r.IsRecoverableLoss &&
                a.Type.Id == r.Id && a.Type.Class != 13 && a.Type.Hp > 0 &&
                a.Xp == r.Xp && r.Transport == (a.Transport?.Id ?? 0),
                "Unsupported casualty record.");
            byte[] record = new byte[r.End - r.Start];
            Buffer.BlockCopy(data, r.Start, record, 0, record.Length);
            int p = r.StatsAt - r.Start;
            Buffer.BlockCopy(BitConverter.GetBytes(r.Max), 0, record, p, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(a.Type.Hp), 0, record, p + 8, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(100), 0, record, p + 20, 4);
            // Clear movement spent and turn flags, as in undeployed reserves.
            Array.Clear(record, p + 56, 6);
            return record;
        }

        public byte[] Edit(IList<Addition> additions, bool fit, MissionSettings settings = null)
        {
            var mission = settings ?? Mission;
            Check(additions.Count > 0 || mission.ChangesValues(Mission), "No pending changes.");
            Check(additions.Count <= 256, "Queue at most 256 roster changes per copy.");
            long balance = mission.Prestige - mission.Cost(additions);
            Check(balance >= 0, "Insufficient prestige for the queued roster changes.");
            Check(balance <= int.MaxValue, "The refund would exceed the maximum prestige balance.");
            var swaps = CollectReplacements(additions);
            additions = additions.Where(a => a.Swap == null).ToList();
            Check(Reserve.Count + additions.Count <= 4096, "Too many units in reserve.");
            int serial = Deployed.Concat(Reserve).Concat(Lost).Select(r => r.Number).DefaultIfEmpty(0).Max();
            Check(serial < 1000000);
            int projected = Core + additions.Count(a => a.AddsCoreSlot);
            int cap = fit && additions.Count > 0 ? Math.Max(Limit, projected) : Limit;
            var revived = new HashSet<Entry>();
            int firstSerial = serial;
            byte[] edited;
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                // Only the live snapshot changes. Keep turn income and the
                // active player's phase intact when changing the balance.
                w.Write(data, 0, TurnAt);
                w.Write(mission.Current);
                w.Write(mission.Total);
                w.Write(data, TurnAt + 8, PrestigeAt - TurnAt - 8);
                w.Write((int)balance);
                w.Write(data, PrestigeAt + 4, limitAt - PrestigeAt - 4);
                w.Write(cap);
                WriteRoster(w, limitAt + 4, reserveCountAt, Deployed, swaps);
                w.Write(Reserve.Count + additions.Count);
                WriteRoster(w, reserveCountAt + 4, insertAt, Reserve, swaps);
                foreach (var a in additions)
                {
                    if (a.Revival != null)
                    {
                        Check(revived.Add(a.Revival), "This casualty is already queued for revival.");
                        w.Write(RevivedRecord(a));
                        continue;
                    }

                    Check(a.Type.Class != 13 && a.Xp >= 0 && a.Xp <= XpLimit && (a.Transport == null || a.Transport.CanCarry(a.Type)));
                    Commission(w, a, ++serial, Scenario, facing);
                }

                w.Write(Lost.Count - revived.Count);
                foreach (var casualty in Lost)
                    if (!revived.Contains(casualty))
                        w.Write(data, casualty.Start, casualty.End - casualty.Start);
                w.Write(data, afterLost, data.Length - afterLost);
                edited = stream.ToArray();
            }

            var read = new Campaign(edited);
            Check(read.Turn == mission.Current && read.Mission.Total == mission.Total &&
                read.Mission.Prestige == balance && read.ActiveSide == ActiveSide);
            Check(SameBytes(read, 0, TurnAt, 0, read.TurnAt));
            Check(SameBytes(read, TurnAt + 8, PrestigeAt, read.TurnAt + 8, read.PrestigeAt));
            Check(SameBytes(read, PrestigeAt + 4, limitAt, read.PrestigeAt + 4, read.limitAt));
            ValidateEdit(read, additions, revived, projected, cap, firstSerial);
            ValidateRoster(read, Deployed, read.Deployed, swaps);
            ValidateRoster(read, Reserve, read.Reserve, swaps);
            return edited;
        }

        void ValidateEdit(Campaign read, IList<Addition> additions, HashSet<Entry> revived, int projected, int cap, int firstSerial)
        {
            byte[] edited = read.data;
            Check(read.Limit == cap && read.Core == projected && read.Reserve.Count == Reserve.Count + additions.Count);
            Check(read.Lost.Count == Lost.Count - revived.Count && read.Deployed.Count == Deployed.Count && read.Scenario == Scenario);
            for (int k = 0; k < additions.Count; k++)
            {
                var r = read.Reserve[Reserve.Count + k];
                var a = additions[k];
                var old = a.Revival;
                int expectedNumber = old?.Number ?? ++firstSerial;
                Check(r.Id == a.Type.Id && r.Faction == (old?.Faction ?? a.Type.Faction));
                Check(r.Morale == 100 && r.Strength == r.Max && r.Max == (old?.Max ?? a.Type.Size));
                Check(r.Hp == a.Type.Hp && r.Xp == a.Xp && r.Transport == (a.Transport?.Id ?? 0));
                Check(r.Auxiliary != a.AddsCoreSlot && r.Number == expectedNumber);
                if (old != null)
                {
                    Check(r.Name == old.Name && r.End - r.Start == old.End - old.Start);
                    Check(RecordTail(edited, r).SequenceEqual(RecordTail(data, old)));
                }
            }

            int remaining = 0;
            foreach (var old in Lost.Where(r => !revived.Contains(r)))
            {
                var kept = read.Lost[remaining++];
                Check(edited.Skip(kept.Start).Take(kept.End - kept.Start).SequenceEqual(data.Skip(old.Start).Take(old.End - old.Start)));
            }

            Check(edited.Skip(read.afterLost).SequenceEqual(data.Skip(afterLost)));
        }

        // Everything after the action flags must survive a revival unchanged.
        static IEnumerable<byte> RecordTail(byte[] buffer, Entry unit)
        {
            int start = unit.StatsAt + 62;
            return new ArraySegment<byte>(buffer, start, unit.End - start);
        }
    }
}
