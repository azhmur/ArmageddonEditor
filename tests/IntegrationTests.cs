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
            var bytes = save.Edit(changes, false);
            var result = new Campaign(bytes);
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
            var copy = new Campaign(save.Edit(mixed, true));
            Assert(copy.Reserve.Count == save.Reserve.Count + mixed.Count - 1);
            Assert(copy.Deployed.Concat(copy.Reserve).ElementAt(roster.Count - 1).Id == changes.Last().Type.Id);
            return roster.Count;
        }

        public static int Run(string[] args)
        {
            if (!Directory.EnumerateFiles(args[1], "*.whsav").Any())
                throw new InvalidDataException("The sample folder contains no saves.");
            var types = UnitCatalog.Load(args[0]);
            var squad = types[622];
            Assert(squad.Defense == "73" && squad.MovementType == "Leg heavy" && squad.Melee == "60%" && squad.Cost == "760");
            Assert(squad.Armament.Length == 3 && squad.Armament[0].Shots == "3" && squad.Armament[2].Range == "Melee");
            Assert(types[170].Armament[0].Strength == "90" && types[170].Armament[0].Piercing == "20%");
            Assert(types[687].Movement == "6" && types[694].Armament.Length == 0);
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
                    replaced += CheckReplacements(save, types, original);
                    var recover = save.Lost.Select(r => Addition.Restore(r, types)).ToList();
                    if (recover.Count > 0)
                    {
                        Assert(recover.All(a => a != null));
                        var restored = save.Edit(recover, false);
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
                        var mixed = new Campaign(save.Edit(new[] { queue[0], sample, queue[1] }, true));
                        Assert(mixed.Lost.Count == recover.Count - 1 && mixed.Reserve.Count == save.Reserve.Count + 3);
                        Assert(mixed.Reserve[save.Reserve.Count + 1].Name == sample.Revival.Name && mixed.Limit >= mixed.Core);
                        var remaining = mixed.Lost.Select(r => Addition.Restore(r, types)).ToList();
                        if (remaining.Count > 0)
                            Assert(new Campaign(mixed.Edit(remaining, true)).Lost.Count == 0);
                        bool blocked = false;
                        try
                        {
                            save.Edit(new[] { sample, sample }, false);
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
                        save.SaveNew(Path.Combine(folder, Path.GetFileName(path)), recover, false);
                        revivals += recover.Count;
                        lossSaves++;
                    }

                    var copy = new Campaign(save.Edit(queue, false));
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
                    var increased = new Campaign(save.Edit(many, true));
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
                            Assert(new Campaign(save.Edit(part, true)).Reserve.Count == save.Reserve.Count + part.Count);
                        }

                        testedAll = true;
                    }

                    string dest = Path.Combine(output, Path.GetFileName(path));
                    save.SaveNew(dest, queue, false);
                    bool refused = false;
                    try
                    {
                        save.SaveNew(dest, queue, true);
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
