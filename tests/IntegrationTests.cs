using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Armageddon.Core;

namespace Armageddon.Tests
{
    static class IntegrationTests
    {
        static void Assert(bool ok)
        {
            if (!ok)
                throw new Exception("Assertion failed.");
        }

        static MissionSettings WithFunds(Campaign save) =>
            new MissionSettings(save.Turn, save.Mission.Total, 10000000);

        static void CheckMissionAndRoster(Campaign save, byte[] original, Dictionary<int, UnitType> types)
        {
            int nextTurn = save.Turn == 1 ? 2 : 1;
            var mission = new MissionSettings(nextTurn, save.Mission.Total + 3, save.Mission.Prestige + 300);
            var bytes = save.Edit(Array.Empty<Addition>(), false, mission);
            var result = new Campaign(bytes);
            Assert(result.Mission.Remaining == mission.Remaining && result.Mission.Prestige == mission.Prestige);
            Assert(result.ActiveSide == save.ActiveSide && bytes.Length == original.Length);
            for (int i = 0; i < bytes.Length; i++)
            {
                if (i >= save.TurnAt && i < save.TurnAt + 8 || i >= save.PrestigeAt && i < save.PrestigeAt + 4)
                    continue;
                Assert(bytes[i] == original[i]);
            }
            Assert(result.Edit(Array.Empty<Addition>(), false, save.Mission).SequenceEqual(original));
            var exported = RosterJson.Export(save, types);
            Assert(RosterJson.Plan(exported, save, types, true).Changes.Count == 0);
            Assert(RosterJson.Plan(exported, save, types, false).Changes.Count == 0);
            var first = save.Deployed.Concat(save.Reserve).FirstOrDefault(r => !r.Auxiliary);
            if (first == null || first.CurrentId != first.Id)
                return;
            var id = first.Id == 170 ? 6 : 170;
            var plan = RosterJson.Plan("[{\"unit\":" + id + "}]", save, types, false);
            Assert(plan.Changes.Single().Swap.Source == first);
            var edited = new Campaign(save.Edit(plan.Changes, false, WithFunds(save)));
            var changed = edited.Deployed.Concat(edited.Reserve).First(r => !r.Auxiliary);
            Assert(changed.Id == id && changed.Xp == first.Xp && changed.X == first.X && changed.Y == first.Y);
            Assert(edited.Mission.Prestige == 10000000 + types[first.Id].Cost - types[id].Cost);
        }

        static int CheckReplacements(Campaign save, Dictionary<int, UnitType> types, byte[] original)
        {
            var roster = save.Deployed.Concat(save.Reserve).ToList();
            if (roster.Count == 0)
                return 0;
            var changes = new List<Addition>();
            foreach (var old in roster)
            {
                var target = types.Values.Where(t => Replacement.CanChoose(old, t, types))
                    .OrderByDescending(t => old.Transport != 0 && types[old.Transport].CanCarry(t))
                    .ThenByDescending(t => t.Id.ToString().Length != old.Id.ToString().Length)
                    .First();
                changes.Add(Addition.Replace(new Replacement(old, target, types)));
            }
            var bytes = save.Edit(changes, false, WithFunds(save));
            var result = new Campaign(bytes);
            Assert(result.Mission.Prestige == 10000000 + roster.Sum(r => types[r.Id].Cost) - changes.Sum(c => c.Type.Cost));
            var current = result.Deployed.Concat(result.Reserve).ToList();
            Assert(result.Core == save.Core && result.Limit == save.Limit && current.Count == roster.Count);
            for (int i = 0; i < roster.Count; i++)
            {
                var old = roster[i];
                var next = current[i];
                Assert(next.Id == changes[i].Type.Id && next.Id != old.Id);
                Assert(next.Name == old.Name && next.Xp == old.Xp && next.Morale == old.Morale);
                Assert(next.X == old.X && next.Y == old.Y && next.Auxiliary == old.Auxiliary);
                Assert(next.Strength > 0 && next.Strength <= next.Max && next.Max == types[next.Id].Size);
                Assert(next.Hp > 0 && next.Hp <= types[next.CurrentId].Hp);
                Assert(old.CurrentId == old.Id ? next.CurrentId == next.Id : next.CurrentId == old.Transport);
                Assert(original.Skip(old.StatsAt + 12).Take(old.End - old.StatsAt - 12)
                    .SequenceEqual(bytes.Skip(next.StatsAt + 12).Take(next.End - next.StatsAt - 12)));
            }

            var mixed = new List<Addition> { new Addition { Type = types[170] }, changes.Last() };
            if (save.Lost.Count > 0)
                mixed.Add(Addition.Restore(save.Lost[0], types));
            var copy = new Campaign(save.Edit(mixed, true, WithFunds(save)));
            Assert(copy.Reserve.Count == save.Reserve.Count + mixed.Count - 1);
            Assert(copy.Deployed.Concat(copy.Reserve).ElementAt(roster.Count - 1).Id == changes.Last().Type.Id);
            return roster.Count;
        }

        static void CheckMegaMod(UnitCatalog types)
        {
            Assert(types.Count > 1000 && types.DuplicateUnits > 0 && types.SkippedUnits > 0);
            Assert(types[600].FactionName == "Adeptus Astartes" && types[5250].FactionName == "Chaos");
            Assert(types[1806].FactionName != types[5154].FactionName);
            Assert(types[6].Armament[0] == types[6].Armament[1]);
            Assert(types[622].Armament.Length == 4 && types[622].Armament[3].Id == "Power Claymore");
            var shovel = types[243].Armament[3];
            Assert(shovel.Id == "Sapper shovel" && shovel.Shots == "6" && shovel.Piercing == "5%" && shovel.Accuracy == "90%");
            Assert(types[5250].Hp == 19);
            Assert(types[622].Attack.AtXp(200).Bonus.Attack == 4);
            Assert(types[388].Hp == 135 && types[423].Hp == 345);
            foreach (var target in AttackEstimate.HeavyTargets(types))
            {
                var estimate = new AttackEstimate(types[170], types[319], target);
                Assert(estimate.Heavy > 0 && estimate.Heavy <= target.Size * target.Hp + 0.0001);
            }
            var four = types[622];
            var three = new UnitType
            {
                Armament = four.Armament.Take(3).ToArray(), Size = four.Size, Traits = four.Traits,
                Ranged = four.Ranged, Melee = four.Melee
            };
            Assert(four.Attack.Heavy > new AttackEstimate(three, types[319], types[388]).Heavy);
            Console.WriteLine("MegaMod catalog verified. Four weapons on {0} distinct types.",
                types.Values.Count(t => t.Armament.Length == 4));
        }

        static void CheckClassic(UnitCatalog types)
        {
            Assert(types[694].Attack.Heavy == 0 && types[694].Attack.Light == 0);
            Assert(Math.Abs(types[6].Attack.Light - 16.47) < 0.001 && types[6].Attack.Heavy == 0);
            Assert(types[170].Attack.Heavy > 0 && types[622].Attack.Light > types[6].Attack.Light);
            // Mordian Anti-Tank fields 20 standard lascannons at 50% accuracy.
            // At one hex, nine hits are expected. After 20% piercing, damage
            // chance is 43% against the Skullhamma and 11% against a Gargant.
            Assert(types[43].Attack.HeavyTarget == types[388]);
            Assert(Math.Abs(types[43].Attack.Heavy - 3.87) < 0.00001);
            Assert(Math.Abs(types[101].Attack.Heavy - 3.21425) < 0.001);
            var light = types[43].Attack.Light;
            foreach (var target in AttackEstimate.HeavyTargets(types))
            {
                UnitCatalog.SetTargets(types, types[319], target);
                Assert(types[43].Attack.Light == light);
                Assert(types.Values.All(t => t.Attack.Light >= 0 && t.Attack.Light <= 50.0001 &&
                    t.Attack.HeavyTarget == target && t.Attack.Heavy >= 0 &&
                    t.Attack.Heavy <= target.Size * target.Hp + 0.0001));
                if (target.Id == 423)
                    Assert(Math.Abs(types[43].Attack.Heavy - 0.99) < 0.00001);
            }
            foreach (var target in AttackEstimate.LightTargets(types))
            {
                UnitCatalog.SetTargets(types, target, types[388]);
                Assert(types.Values.All(t => t.Attack.LightTarget == target &&
                    t.Attack.Light >= 0 && t.Attack.Light <= target.Size * target.Hp + 0.0001));
                Assert(Math.Abs(types[43].Attack.Heavy - 3.87) < 0.00001);
            }
            UnitCatalog.SetTargets(types, types[319], types[388]);
            var trained = types[43].Attack.AtXp(200);
            Assert(trained.Bonus.Rank == 2 && trained.Bonus.Attack == 2 && trained.Bonus.Defense == 2 &&
                trained.Bonus.Accuracy == 10 && trained.Bonus.Initiative == 2);
            Assert(types[43].Attack.AtXp(99) == types[43].Attack && types[43].Attack.AtXp(299) == trained);
            Assert(Math.Abs(trained.Heavy - 4.86) < 0.00001);
            Console.WriteLine("Reaver vs light {0}, heavy {1}.", types[170].Attack.LightText, types[170].Attack.HeavyText);
            var squad = types[622];
            Assert(squad.Defense == "73" && squad.MovementType == "Leg heavy" && squad.Melee == "60%" && squad.Cost == 760);
            Assert(squad.Armament.Length == 3 && squad.Armament[0].Shots == "3" && squad.Armament[2].Range == "Melee");
            Assert(types[170].Armament[0].Strength == "90" && types[170].Armament[0].Piercing == "20%");
            Assert(types[687].Movement == "6" && types[694].Armament.Length == 0);
        }

        public static int Run(string[] args)
        {
            if (!Directory.EnumerateFiles(args[1], "*.whsav").Any())
                throw new InvalidDataException("The sample folder contains no saves.");
            var types = UnitCatalog.Load(args[0]);
            if (types.IsMegaMod)
                CheckMegaMod(types);
            else
                CheckClassic(types);
            Assert(types.Values.All(t => t.Armament.Length <= 4 && !t.MovementType.StartsWith("#") && t.Armament.All(w => w.Strength != null && w.Accuracy != null)));
            int n = 0, fail = 0, exact = 0, revivals = 0, lossSaves = 0;
            var queue = new List<Addition>
            {
                new Addition
                {
                    Type = types[170],
                    Xp = 500
                },
                new Addition
                {
                    Type = types[622],
                    Transport = types[687],
                    Xp = 300
                }
            };
            string output = Path.Combine(args[2], Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(output);
            bool testedAll = false;
            int replaced = 0;
            foreach (string path in Directory.GetFiles(args[1], "*.whsav"))
                try
                {
                    byte[] original = File.ReadAllBytes(path);
                    var save = new Campaign(original);
                    Assert(save.Version == (types.IsMegaMod ? "v1.11" : "v1.10"));
                    if (types.IsMegaMod && save.Deployed.Any(e => e.Id == 602))
                    {
                        var veteran = save.Deployed.First(e => e.Id == 602);
                        var change = Addition.Replace(new Replacement(veteran, types[605], types));
                        var changed = new Campaign(save.Edit(new[] { change }, false, WithFunds(save)));
                        Assert(changed.Deployed.First(e => e.Number == veteran.Number && e.X == veteran.X && e.Y == veteran.Y).Faction == veteran.Faction);
                    }
                    CheckMissionAndRoster(save, original, types);
                    var veterans = save.Deployed.Concat(save.Reserve).ToList();
                    if (veterans.Count != 0)
                    {
                        var edits = veterans.Select(v => Addition.EditXp(v, types, v.Xp == 0 ? save.XpLimit : 0)).ToArray();
                        var expected = (byte[])original.Clone();
                        foreach (var edit in edits)
                            Buffer.BlockCopy(BitConverter.GetBytes(edit.Xp), 0, expected, edit.Swap.Source.XpAt, 4);
                        Assert(save.Edit(edits, false).SequenceEqual(expected));
                    }
                    var funds = WithFunds(save);
                    replaced += CheckReplacements(save, types, original);
                    var recover = save.Lost.Select(r => Addition.Restore(r, types)).ToList();
                    if (recover.Count > 0)
                    {
                        Assert(recover.All(a => a != null));
                        var restored = save.Edit(recover, false, funds);
                        var revived = new Campaign(restored);
                        Assert(restored.Length == original.Length && revived.Lost.Count == 0 && revived.Limit == save.Limit);
                        Assert(revived.Core == save.Core + save.Lost.Count(r => !r.Auxiliary));
                        for (int i = 0; i < recover.Count; i++)
                        {
                            var old = save.Lost[i];
                            var next = revived.Reserve[save.Reserve.Count + i];
                            Assert(next.Strength == old.Max && next.Hp == types[old.Id].Hp && next.Morale == 100);
                            Assert(next.Xp == old.Xp && next.Name == old.Name && next.Transport == old.Transport && next.Id == old.Id);
                            for (int off = 0; off < old.End - old.Start; off++)
                            {
                                int field = old.Start + off - old.StatsAt;
                                if ((field >= 0 && field < 4) || (field >= 8 && field < 12) || (field >= 20 && field < 24) || (field >= 56 && field < 62))
                                    continue;
                                Assert(original[old.Start + off] == restored[next.Start + off]);
                            }
                        }

                        var sample = recover[recover.Count / 2];
                        var mixed = new Campaign(save.Edit(new[] { queue[0], sample, queue[1] }, true, funds));
                        Assert(mixed.Lost.Count == recover.Count - 1 && mixed.Reserve.Count == save.Reserve.Count + 3);
                        Assert(mixed.Reserve[save.Reserve.Count + 1].Name == sample.Revival.Name && mixed.Limit >= mixed.Core);
                        var remaining = mixed.Lost.Select(r => Addition.Restore(r, types)).ToList();
                        if (remaining.Count > 0)
                            Assert(new Campaign(mixed.Edit(remaining, true)).Lost.Count == 0);
                        bool blocked = false;
                        try
                        {
                            save.Edit(new[] { sample, sample }, false, funds);
                        }
                        catch (InvalidDataException)
                        {
                            blocked = true;
                        }

                        Assert(blocked);
                        blocked = false;
                        try
                        {
                            revived.Edit(new[] { sample }, false);
                        }
                        catch (InvalidDataException)
                        {
                            blocked = true;
                        }

                        Assert(blocked);
                        string folder = Directory.CreateDirectory(Path.Combine(output, "revived")).FullName;
                        save.SaveNew(Path.Combine(folder, Path.GetFileName(path)), recover, false, funds);
                        revivals += recover.Count;
                        lossSaves++;
                    }

                    var copy = new Campaign(save.Edit(queue, false, funds));
                    Assert(copy.Mission.Prestige == funds.Prestige - types[170].Cost - types[622].Cost - types[687].Cost);
                    Assert(copy.Core == save.Core + 2 && copy.Limit == save.Limit);
                    Assert(copy.Reserve.Last().Morale == 100 && copy.Reserve.Last().Name.Contains("__UNIT_TYPE__"));
                    foreach (var r in save.Reserve.Where(x => x.Transport == 0 && x.Xp == 0 && x.Number > 0))
                    {
                        using (var m = new MemoryStream())
                        using (var w = new BinaryWriter(m))
                        {
                            var t = types[r.Id];
                            var offset = r.Start + 4 + ("__UNIT_TYPE__ (#" + r.Number + ")").Length + 8 + 2 * (4 + r.Id.ToString().Length) + 8 + 8 + 11;
                            var size = BitConverter.ToInt32(original, offset + 170);
                            string name = System.Text.Encoding.GetEncoding(28591).GetString(original, offset + 174, size);
                            Campaign.Commission(w, new Addition { Type = t }, r.Number, name, BitConverter.ToInt32(original, offset + 28));
                            if (original.Skip(r.Start).Take(r.End - r.Start).SequenceEqual(m.ToArray()))
                                exact++;
                        }
                    }

                    var many = types.Values.Where(t => t.Class != 13).Take(100).Select(t => new Addition { Type = t }).ToList();
                    var increased = new Campaign(save.Edit(many, true, funds));
                    Assert(increased.Limit == save.Core + 100);
                    if (!testedAll)
                    {
                        var all = types.Values.Where(t => t.Class != 13).Select(t => new Addition { Type = t, Xp = save.XpLimit }).ToList();
                        foreach (var tr in types.Values.Where(t => t.Class == 13))
                        {
                            var infantry = types.Values.First(t => tr.CanCarry(t));
                            all.Add(new Addition { Type = infantry, Transport = tr });
                        }

                        for (int index = 0; index < all.Count; index += 100)
                        {
                            var part = all.Skip(index).Take(100).ToList();
                            Assert(new Campaign(save.Edit(part, true, funds)).Reserve.Count == save.Reserve.Count + part.Count);
                        }

                        testedAll = true;
                    }

                    string dest = Path.Combine(output, Path.GetFileName(path));
                    save.SaveNew(dest, queue, false, funds);
                    Assert(Campaign.Open(dest).Version == save.Version);
                    bool refused = false;
                    try
                    {
                        save.SaveNew(dest, queue, true, funds);
                    }
                    catch (IOException)
                    {
                        refused = true;
                    }

                    Assert(refused);
                    Assert(File.ReadAllBytes(path).SequenceEqual(original));
                    foreach (int cut in new[]
                    {
                        1000,
                        original.Length - 20
                    }

                    )
                    {
                        bool rejected = false;
                        try
                        {
                            new Campaign(original.Take(cut).ToArray());
                        }
                        catch (InvalidDataException)
                        {
                            rejected = true;
                        }

                        Assert(rejected);
                    }

                    n++;
                }
                catch (Exception e)
                {
                    Console.WriteLine(Path.GetFileName(path) + " " + e);
                    fail++;
                }

            Console.WriteLine("Catalog {0}. Passed {1}, failed {2}. Exact natural unit record matches {3}.", types.Count, n, fail, exact);
            Console.WriteLine("Revived {0} casualty records across {1} saves.", revivals, lossSaves);
            Console.WriteLine("Verified {0} roster replacements with unchanged XP and history.", replaced);
            return fail > 0 ? 1 : 0;
        }
    }
}
