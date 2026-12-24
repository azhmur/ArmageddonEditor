using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Armageddon.Core
{
    public sealed class UnitCatalog : Dictionary<int, UnitType>
    {
        public bool IsMegaMod { get; private set; }
        public int DuplicateUnits { get; private set; }
        public int SkippedUnits { get; private set; }
        public string[] Factions { get; private set; }

        static string[] ReadFactions(string root)
        {
            var names = UnitType.ClassicFactions.ToList();
            string path = Path.Combine(root, "data", "strings.whdat");
            if (File.Exists(path))
                foreach (var line in File.ReadLines(path, Encoding.Default))
                {
                    var cells = line.Split('\t');
                    const string prefix = "IDS_FACTION";
                    if (cells.Length < 2 || !cells[0].StartsWith(prefix, StringComparison.Ordinal) ||
                        !int.TryParse(cells[0].Substring(prefix.Length), out int number) ||
                        number < 1 || number > 128 || string.IsNullOrWhiteSpace(cells[1]))
                        continue;
                    while (names.Count < number)
                        names.Add("Faction " + names.Count);
                    names[number - 1] = cells[1].Trim();
                }
            // MegaMod uses the same localized name for two different Xenos IDs.
            return names.Select((name, id) => names.Count(n => n == name) > 1 ? name + " (#" + id + ")" : name).ToArray();
        }

        static Dictionary<string, Weapon> ReadWeapons(string path)
        {
            var result = new Dictionary<string, Weapon>(StringComparer.Ordinal);
            if (!File.Exists(path))
                return result;
            foreach (string row in File.ReadLines(path, Encoding.Default))
            {
                string[] f = row.Split('\t');
                if (f.Length < 11 || f[0].StartsWith("#") || string.IsNullOrWhiteSpace(f[0]))
                    continue;
                string id = f[0].Trim();
                // The Community game uses the first Sapper shovel row (6 shots).
                if (result.ContainsKey(id))
                    continue;
                result[id] = new Weapon
                {
                    Id = id,
                    MinRange = int.Parse(f[3]),
                    MaxRange = int.Parse(f[4]),
                    Name = string.IsNullOrWhiteSpace(f[1]) ? id : f[1].Trim(),
                    Range = f[3] == f[4] ? (f[4] == "0" ? "Melee" : f[4]) : f[3] + "–" + f[4],
                    Accuracy = f[5] + "%",
                    PerHex = f[6] + "%",
                    Strength = f[7],
                    Piercing = f[8] + "%",
                    Shots = f[9],
                    Ammo = f[10],
                    Traits = f.Length > 11 ? f[11].Trim().Trim('"') : ""
                };
            }

            return result;
        }

        public static UnitCatalog Load(string root)
        {
            var dict = new UnitCatalog
            {
                IsMegaMod = File.Exists(Path.Combine(root, "MEGAMOD_NOTES.txt")) ||
                    File.Exists(Path.Combine(root, "data", "availkrieg1.whdat")),
                Factions = ReadFactions(root)
            };
            var rates = Experience.Read(Path.Combine(root, "data", "exp.whdat"));
            var weapons = ReadWeapons(Path.Combine(root, "data", "weapons.whdat"));
            string moves = Path.Combine(root, "data", "movement.whdat");
            var movement = new List<string>();
            if (File.Exists(moves))
            {
                foreach (string row in File.ReadLines(moves, Encoding.Default))
                {
                    string[] cells = row.Split('\t');
                    if (cells.Length >= 3 && cells[2].StartsWith("IDS_TT_"))
                        movement.Add(cells[0].Trim());
                }
            }

            foreach (string row in File.ReadAllLines(Path.Combine(root, "data", "unittypes.whdat"), Encoding.Default))
            {
                string[] f = row.Split('\t');
                int id;
                if (!int.TryParse(f[0], out id))
                    continue;
                if (f.Length < 20)
                    throw new InvalidDataException("Incomplete unit data for #" + id);
                if (!int.TryParse(f[5], out int price) || price < 0)
                    throw new InvalidDataException("Invalid prestige cost for unit #" + id);
                int move;
                string travel = int.TryParse(f[9], out move) && move >= 0 && move < movement.Count ? movement[move] : "#" + f[9];
                var armament = f.Skip(16).Take(4).Select(w => w.Trim()).Where(w => w.Length > 0).Select(w => weapons.ContainsKey(w) ? weapons[w] : new Weapon { Id = w, Name = w, Traits = "No data" }).ToArray();
                var t = new UnitType
                {
                    Id = id,
                    Name = f[1],
                    Full = f[2],
                    Faction = int.Parse(f[4]),
                    Class = int.Parse(f[6]),
                    Size = int.Parse(f[7]),
                    Hp = int.Parse(f[8]),
                    Traits = f.Length > 20 ? f[20].Trim() : "",
                    Cost = price,
                    MovementType = travel,
                    Movement = f[10],
                    Sight = f[11],
                    Initiative = f[12],
                    Melee = f[13] + "%",
                    Ranged = f[14] + "%",
                    Defense = f[15],
                    Armament = armament,
                    Weapons = string.Join(", ", armament.Select(w => w.Id))
                };
                if (t.Class < 1 || t.Class > 13 || t.Faction < 0 || t.Faction >= dict.Factions.Length || t.Size < 1 || t.Hp < 1 || t.Id < 1)
                {
                    dict.SkippedUnits++;
                    continue;
                }
                t.FactionName = dict.Factions[t.Faction];
                if (Regex.IsMatch(f[3], @"^[\w -]+$"))
                    t.Image = Path.Combine(root, "UI", "big_unit_images", f[3] + ".png");
                t.Search = (id + " " + t.Name + " " + t.Full + " " + t.FactionName + " " + UnitType.Classes[t.Class] + " " + t.Weapons + " " + t.Traits + " " + string.Join(" ", armament.Select(w => w.Name))).ToLowerInvariant();
                if (t.Class <= rates.Count)
                    t.XpRates = rates[t.Class - 1];
                // Keep the first valid definition for repeated mod IDs.
                if (dict.ContainsKey(id))
                {
                    dict.DuplicateUnits++;
                    continue;
                }
                dict.Add(id, t);
            }

            if (dict.Count == 0)
                throw new InvalidDataException("The game unit list is empty.");
            dict.Factions = dict.Factions.Take(dict.Values.Max(t => t.Faction) + 1).ToArray();
            var light = AttackEstimate.LightTargets(dict).OrderByDescending(t => t.Id == AttackEstimate.DefaultLightId).FirstOrDefault();
            var heavy = AttackEstimate.HeavyTargets(dict).OrderByDescending(t => t.Id == AttackEstimate.DefaultHeavyId).FirstOrDefault();
            SetTargets(dict, light, heavy);
            return dict;
        }

        public static void SetTargets(IDictionary<int, UnitType> types, UnitType light, UnitType heavy)
        {
            foreach (var unit in types.Values)
                unit.Attack = new AttackEstimate(unit, light, heavy);
        }
    }
}
