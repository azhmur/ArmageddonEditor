using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Armageddon.Core
{
    public sealed partial class Campaign
    {
        int ReadIntAt(int p)
        {
            Check(p >= 0 && p <= data.Length - 4);
            return BitConverter.ToInt32(data, p);
        }

        int ReadInt()
        {
            int n = ReadIntAt(pos);
            pos += 4;
            return n;
        }

        void Skip(int n)
        {
            Check(n >= 0 && n <= data.Length - pos);
            pos += n;
        }

        string ReadString(int max = 32768)
        {
            int n = ReadInt();
            Check(n >= 0 && n <= max);
            Skip(n);
            return Bytes.GetString(data, pos - n, n);
        }

        int ReadTypeId(bool empty = false)
        {
            string s = ReadString(12);
            if (empty && s.Length == 0)
                return 0;
            int result;
            Check(int.TryParse(s, out result) && result > 0);
            return result;
        }

        IReadOnlyList<Entry> ReadGroup(bool reserve)
        {
            int count = ReadInt();
            Check(count >= 0 && count <= 4096);
            var result = new List<Entry>();
            for (int k = 0; k < count; k++)
            {
                var r = new Entry
                {
                    Start = pos
                };
                r.Name = ReadString(1024);
                var match = Regex.Match(r.Name, @"\(#(\d+)\)$");
                if (match.Success)
                    int.TryParse(match.Groups[1].Value, out r.Number);
                ReadString();
                ReadString();
                r.TypeAt = pos;
                r.CurrentId = ReadTypeId();
                r.Faction = ReadInt();
                Check(ReadInt() == 0, "Unexpected owner in first player roster.");
                r.Id = ReadTypeId();
                r.Transport = ReadTypeId(true);
                r.AfterTransport = pos;
                ReadString();
                r.X = ReadInt();
                r.Y = ReadInt();
                if (reserve)
                    Check(r.X == -1 && r.Y == -1);
                Check(pos < data.Length && data[pos] <= 1);
                r.Auxiliary = data[pos] != 0;
                Skip(3);
                r.StatsAt = pos;
                r.Strength = ReadInt();
                r.Max = ReadInt();
                r.Hp = ReadInt();
                Skip(8);
                r.Morale = ReadInt();
                Skip(8);
                r.XpAt = pos;
                r.Xp = ReadInt();
                Skip(130); // Remaining action state, combat statistics and per-class kills.
                int history = ReadInt();
                Check(history >= 0 && history <= 4096);
                for (int h = 0; h < history; h++)
                    ReadString();
                Skip(47);
                r.End = pos;
                result.Add(r);
            }

            return result.AsReadOnly();
        }

        public Campaign(byte[] file)
        {
            Check(file != null && file.Length >= 4096 && file.Length <= MaximumSaveSize);
            data = (byte[])file.Clone();
            ReadString();
            Check(ReadInt() == 14, "This editor requires a format 14 campaign save.");
            Version = ReadString(32);
            Check(Version == "v1.10" || Version == "v1.11", "Supported campaigns are Classic v1.10 and Community v1.11.");
            string module = ReadString(256);
            int current = FindLiveSnapshot();
            pos = current + 12;
            Scenario = ReadString(1024);
            ReadString();
            ReadString();
            string submodule = ReadString(256);
            Check(submodule.Length == 0 || submodule == module || "w" + submodule == module);
            ReadString();
            ReadString();
            Check(ReadString(512).EndsWith(".whloc", StringComparison.OrdinalIgnoreCase));
            int settings = pos;
            Skip(8);
            TurnAt = pos;
            int currentTurn = ReadInt();
            int totalTurns = ReadInt();
            ActiveSide = ReadInt();
            Check(ActiveSide >= 0 && ActiveSide < 8);
            int playerOffset = FindPlayer(settings, out Player);
            PrestigeAt = playerOffset;
            Mission = new MissionSettings(currentTurn, totalTurns, ReadIntAt(PrestigeAt));
            limitAt = playerOffset + 17;
            Limit = ReadIntAt(limitAt);
            XpLimit = ReadIntAt(playerOffset + 42);
            facing = ReadIntAt(playerOffset + 13);
            Check(Limit >= 0 && Limit <= 4096 && facing >= 1 && facing <= 128 && (facing & (facing - 1)) == 0);
            pos = playerOffset + 55;
            Deployed = ReadGroup(false);
            reserveCountAt = pos;
            Reserve = ReadGroup(true);
            insertAt = pos;
            Lost = ReadGroup(false);
            afterLost = pos;
            Check(ReadInt() >= 0 && ReadIntAt(pos - 4) < 4096 && data.Length - pos > 1024);
            ValidateFooter();
        }

        // The start-of-scenario snapshot has an explicit size. Use that to
        // locate the live snapshot, never search by unit names or edit both.
        int FindLiveSnapshot()
        {
            int current = -1, headerEnd = -1;
            for (int p = pos + 4; p < Math.Min(65536, data.Length - 20); p++)
            {
                if (data[p] != 14 || ReadIntAt(p) != 14 || ReadIntAt(p + 4) != 1)
                    continue;
                int span = ReadIntAt(p - 4);
                if (span < 1024 || span > data.Length - 1024 - p)
                    continue;
                int q = p + span;
                if (ReadIntAt(q) != 14 || ReadIntAt(q + 4) != 1 || ReadIntAt(p + 12) <= 0 || ReadIntAt(p + 12) > 1024 || ReadIntAt(p + 12) != ReadIntAt(q + 12))
                    continue;
                pos = p + 12;
                string original = ReadString(1024);
                pos = q + 12;
                if (ReadString(1024) != original)
                    continue;
                Check(current < 0, "Ambiguous scenario headers.");
                current = q;
                headerEnd = p;
            }

            Check(current > 0, "No matching campaign snapshots were found.");
            Check(Bytes.GetString(data, 0, headerEnd).Contains(".whdat"), "No campaign metadata found.");
            return current;
        }

        // Community Salamanders has a 392-byte rules block.
        int FindPlayer(int settings, out string playerName)
        {
            playerName = null;
            int playerOffset = -1;
            foreach (int delta in new[] { 384, 392, 408 })
            {
                pos = settings + delta;
                try
                {
                    string name = ReadString(512);
                    string label = ReadString(512);
                    ReadString(512);
                    ReadString();
                    if (name.Length == 0 || label.Length == 0 || name.Any(char.IsControl) || ReadIntAt(pos + 51) != 3)
                        continue;
                    if (ReadIntAt(pos + 42) < 1 || ReadIntAt(pos + 42) > 100000 || ReadIntAt(pos + 46) != 5)
                        continue;
                    playerName = name;
                    playerOffset = pos;
                    break;
                }
                catch (InvalidDataException)
                {
                }
            }

            Check(playerOffset >= 0, "Player details do not match a supported campaign.");
            return playerOffset;
        }

        void ValidateFooter()
        {
            bool footer = false;
            for (int len = 0; len <= 512; len++)
            {
                int end = data.Length - len;
                if (ReadIntAt(end - 4) == len && ReadIntAt(end - 40) == 3 && ReadIntAt(end - 36) == 2)
                {
                    footer = true;
                    break;
                }
            }

            Check(footer, "The save is incomplete or has an unrecognized ending.");
        }
    }
}
