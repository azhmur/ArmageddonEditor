using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Armageddon.Core
{
    public static class UnitCatalog
    {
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

        public static Dictionary<int, UnitType> Load(string root)
        {
            var dict = new Dictionary<int, UnitType>();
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
                if (t.Class < 1 || t.Class > 13 || t.Faction < 0 || t.Faction >= UnitType.Factions.Length || t.Size < 1 || t.Hp < 1 || t.Id < 1)
                    continue;
                if (Regex.IsMatch(f[3], @"^[\w -]+$"))
                    t.Image = Path.Combine(root, "UI", "big_unit_images", f[3] + ".png");
                t.Search = (id + " " + t.Name + " " + t.Full + " " + UnitType.Factions[t.Faction] + " " + UnitType.Classes[t.Class] + " " + t.Weapons + " " + t.Traits + " " + string.Join(" ", armament.Select(w => w.Name))).ToLowerInvariant();
                if (t.Class <= rates.Count)
                    t.XpRates = rates[t.Class - 1];
                dict.Add(id, t);
            }

            if (dict.Count == 0)
                throw new InvalidDataException("The game unit list is empty.");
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
