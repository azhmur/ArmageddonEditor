using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Armageddon.Core;

namespace Armageddon.Tests
{
    internal static class SyntheticTests
    {
        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        static void ExpectInvalid(Action action)
        {
            try
            {
                action();
            }
            catch (InvalidDataException)
            {
                return;
            }

            throw new InvalidOperationException("An invalid save or edit was accepted.");
        }

        static void CheckAttackEstimates()
        {
            var weapon = new Weapon
            {
                MinRange = 1, MaxRange = 1, Accuracy = "100%", PerHex = "0%",
                Strength = "50", Piercing = "0%", Shots = "2"
            };
            var attacker = new UnitType
            {
                Size = 1, Ranged = "100%", Melee = "100%", Traits = "", Armament = new[] { weapon }
            };
            var small = new UnitType { Size = 1, Hp = 2, Defense = "0" };
            var large = new UnitType { Size = 500, Hp = 2, Defense = "0" };
            var estimate = new AttackEstimate(attacker, small, large);
            // The first shot does 1 or 2 HP equally often. If it kills, the second
            // faces a fresh model. Otherwise it can remove only the remaining HP.
            Require(Math.Abs(estimate.Light - 2.75) < 0.00001, "Damage must continue after a kill without spilling within a shot.");
            Require(estimate.Light == estimate.Heavy, "Target model count must not affect the estimate.");
            var oneHp = new UnitType { Size = 1, Hp = 1, Defense = "0" };
            Require(new AttackEstimate(attacker, oneHp, oneHp).Light == 2, "One-HP targets must count every damaging shot.");
        }

        public static void Run()
        {
            CheckAttackEstimates();
            foreach (int rulesSize in new[]
            {
                384,
                408
            }

            )
            {
                var bytes = EmptyCampaign(rulesSize);
                var save = new Campaign(bytes);
                Require(save.Player == "Player" && save.Turn == 1 && save.Core == 0, "Header mismatch");
                var type = new UnitType
                {
                    Id = 10,
                    Cost = 100,
                    Class = 1,
                    Traits = "",
                    Size = 15,
                    Hp = 2
                };
                var recruit = new Addition
                {
                    Type = type,
                    Xp = 100
                };
                var pair = new[]
                {
                    recruit,
                    recruit
                };
                var expanded = new Campaign(save.Edit(pair, true));
                Require(expanded.Mission.Prestige == 800 && save.Mission.Prestige == 1000, "Recruitment cost");
                Require(save.Mission.Total == 15 && save.Mission.Remaining == 15, "Turn count");
                var noUnits = Array.Empty<Addition>();
                var lastTurn = new Campaign(save.Edit(noUnits, false, new MissionSettings(12, 12, 0)));
                Require(lastTurn.Mission.Remaining == 1 && lastTurn.Mission.Prestige == 0, "Final turn or zero balance");
                ExpectInvalid(() => lastTurn.Edit(pair, true));
                ExpectInvalid(() => new MissionSettings(3, 2, 100));
                ExpectInvalid(() => new MissionSettings(0, 10, 100));
                ExpectInvalid(() => new MissionSettings(1, 10, -1));
                var funded = new Campaign(lastTurn.Edit(pair, true, new MissionSettings(3, 20, 200)));
                Require(funded.Mission.Remaining == 18 && funded.Mission.Prestige == 0, "Mixed turn and prestige edits");
                var free = new Campaign(save.Edit(pair, false, new MissionSettings(1, 15, 1000, false)));
                Require(free.Mission.Prestige == 1000 && free.Mission.ChargePrestige, "Free mode must not persist");
                Require(expanded.Core == 2 && expanded.Limit == 2, "Core limit was not raised");
                Require(expanded.Reserve.Select(r => r.Number).SequenceEqual(new[] { 1, 2 }), "Invalid serial numbers");
                Require(new Campaign(save.Edit(pair, false)).Limit == 1, "Unexpected limit change");
                Require(save.Core == 0 && save.Limit == 1, "Editing changed the input");
                ExpectInvalid(() => save.Edit(new Addition[0], true));
                ExpectInvalid(() => save.Edit(new[] { new Addition { Type = type, Xp = 1001 } }, false));
                ExpectInvalid(() => new Campaign(bytes.Take(bytes.Length - 40).ToArray()));
                CheckRevival(save.Edit(new[] { recruit }, false), type);
                CheckReplacement(save.Edit(pair, false), type);
                CheckRosterJson(save, type);
            }
        }

        static void CheckRosterJson(Campaign empty, UnitType type)
        {
            type.Full = "Test squad";
            type.Name = "Squad";
            var carrier = new UnitType { Id = 51, Name = "Truck", Full = "Test truck", Class = 13, Cost = 40, Traits = "" };
            var alternate = new UnitType { Id = 52, Name = "Scout", Full = "Test scout", Class = 1, Cost = 50, Traits = "", Size = 3, Hp = 1 };
            var types = new[] { type, carrier, alternate }.ToDictionary(t => t.Id);
            var plan = RosterJson.Plan("[{\"unit\":\"Test squad\",\"transport\":51,\"xp\":200}]", empty, types, false);
            Require(plan.Changes.Single().PrestigeCost == 140, "Carrier cost missing");
            var save = new Campaign(empty.Edit(plan.Changes, false));
            Require(save.Reserve[0].Xp == 200 && save.Mission.Prestige == 860, "Recruit or prestige mismatch");
            var json = RosterJson.Export(save, types);
            Require(RosterJson.Plan(json, save, types, false).Changes.Count == 0, "JSON round trip");
            var changes = RosterJson.Plan("[{\"unit\":52,\"transport\":51},{\"unit\":10}]", save, types, false).Changes;
            Require(changes[0].PrestigeCost == -50 && changes[1].PrestigeCost == 100, "Retained transport or trade-in price");
            var result = new Campaign(save.Edit(changes, false));
            Require(result.Reserve[0].Xp == 200 && result.Reserve[0].Transport == 51 &&
                result.Reserve.Count == 2 && result.Mission.Prestige == 810, "Mixed import");
            var disarm = RosterJson.Plan("[{\"unit\":10}]", save, types, false);
            var foot = new Campaign(save.Edit(disarm.Changes, false));
            Require(foot.Reserve[0].Transport == 0 && foot.Mission.Prestige == 860, "Transport removal");
            var equip = RosterJson.Plan(json, foot, types, false);
            Require(equip.Changes.Single().PrestigeCost == 40, "Equipment-only change charged for unit");
            ExpectInvalid(() => RosterJson.Plan("[{\"unit\":9000}]", save, types, false));
            ExpectInvalid(() => RosterJson.Plan("[{\"unit\":51}]", save, types, false));
            ExpectInvalid(() => RosterJson.Plan("[{\"unit\":10,\"transport\":52}]", save, types, false));
            ExpectInvalid(() => RosterJson.Plan("[{\"unit\":10,\"xp\":9999}]", empty, types, false));
            ExpectInvalid(() => RosterJson.Plan("[{\"unit\":10,\"aux\":true}]", empty, types, true));
            Require(RosterJson.Plan("[{\"unit\":10,\"aux\":true}]", empty, types, false).Skipped == 1, "Auxiliary safeguards");
        }

        static void CheckReplacement(byte[] bytes, UnitType type)
        {
            var target = new UnitType { Id = 1234, Class = 3, Size = 6, Hp = 5, Faction = 1, Cost = 200 };
            var types = new Dictionary<int, UnitType> { { type.Id, type }, { target.Id, target } };
            var original = new Campaign(bytes).Reserve[0];
            // 7 intact models and one with 1 HP means 15 out of 30 HP.
            Buffer.BlockCopy(BitConverter.GetBytes(8), 0, bytes, original.StatsAt, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(1), 0, bytes, original.StatsAt + 8, 4);
            var save = new Campaign(bytes);
            var unit = save.Reserve[0];
            var change = Addition.Replace(new Replacement(unit, target, types));
            var edited = save.Edit(new[] { change }, true);
            var result = new Campaign(edited);
            var next = result.Reserve[0];
            Require(result.Mission.Prestige == save.Mission.Prestige - 100, "Replacement cost");
            var refund = Addition.Replace(new Replacement(next, type, types));
            Require(refund.PrestigeCost == -100, "Missing refund");
            Require(new Campaign(result.Edit(new[] { refund }, false)).Mission.Prestige == save.Mission.Prestige, "Upgrade round trip");
            var free = new MissionSettings(1, 15, 0, false);
            Require(new Campaign(result.Edit(new[] { refund }, false, free)).Mission.Prestige == 0, "Free edit gave a refund");
            var netZero = new[] { new Addition { Type = type }, refund };
            Require(new Campaign(result.Edit(netZero, true, new MissionSettings(1, 15, 0))).Mission.Prestige == 0, "Refund did not fund recruit");
            ExpectInvalid(() => result.Edit(new[] { refund }, false, new MissionSettings(1, 15, int.MaxValue)));
            ExpectInvalid(() => save.Edit(new[] { change }, false, new MissionSettings(1, 15, 99)));
            Require(next.Strength == 3 && next.Max == 6 && next.Hp == 5, "Incorrect damage conversion");
            Require(next.Id == target.Id && next.CurrentId == target.Id && next.Faction == target.Faction, "Incorrect type");
            Require(next.Xp == 100 && next.Name == unit.Name && next.Number == unit.Number, "Veteran identity lost");
            Require(result.Core == 2 && result.Limit == 1 && result.Reserve[1].Id == type.Id, "Roster changed");
            Require(bytes.Skip(unit.StatsAt + 12).SequenceEqual(edited.Skip(next.StatsAt + 12)), "History changed");
            var xpChange = Addition.EditXp(unit, types, 0);
            Require(xpChange.PrestigeCost == 0 && !xpChange.AddsCoreSlot, "XP edit was charged");
            var reset = new Campaign(save.Edit(new[] { xpChange }, true));
            Require(reset.Reserve[0].Xp == 0 && reset.Limit == save.Limit && reset.Mission.Prestige == save.Mission.Prestige, "XP reset failed");
            var trained = new Campaign(save.Edit(new[] { Addition.Replace(change.Swap, save.XpLimit) }, false));
            Require(trained.Reserve[0].Id == target.Id && trained.Reserve[0].Xp == save.XpLimit &&
                trained.Mission.Prestige == result.Mission.Prestige, "Combined XP and replacement failed");
            ExpectInvalid(() => save.Edit(new[] { Addition.EditXp(unit, types, -1) }, false));
            ExpectInvalid(() => save.Edit(new[] { Addition.EditXp(unit, types, save.XpLimit + 1) }, false));
            ExpectInvalid(() => save.Edit(new[] { xpChange, change }, false));
            ExpectInvalid(() => save.Edit(new[] { change, change }, false));
            ExpectInvalid(() => result.Edit(new[] { change }, false));
        }

        static void CheckRevival(byte[] bytes, UnitType type)
        {
            // Shift the only reserve record past the loss count to model a casualty.
            var unit = new Campaign(bytes).Reserve.Single();
            Buffer.BlockCopy(bytes, unit.Start, bytes, unit.Start + 4, unit.End - unit.Start);
            Array.Clear(bytes, unit.Start - 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(1), 0, bytes, unit.Start, 4);
            Array.Clear(bytes, unit.StatsAt + 4, 4);
            Array.Clear(bytes, unit.StatsAt + 12, 4);
            var save = new Campaign(bytes);
            var recovery = Addition.Restore(save.Lost.Single(), new Dictionary<int, UnitType> { { type.Id, type } });
            Require(recovery != null, "Loss is missing");
            ExpectInvalid(() => save.Edit(new[] { recovery, recovery }, false));
            var recovered = new Campaign(save.Edit(new[] { recovery }, false));
            var restored = recovered.Reserve.Single();
            Require(recovered.Mission.Prestige == save.Mission.Prestige - type.Cost, "Revival cost");
            Require(recovered.Lost.Count == 0 && restored.Xp == unit.Xp && restored.Name == unit.Name, "Identity changed");
            Require(restored.Strength == type.Size && restored.Hp == type.Hp && restored.Morale == 100, "Revival failed");
            ExpectInvalid(() => recovered.Edit(new[] { recovery }, false));
        }

        // Only the fields needed by the editor are populated. This is not a playable save.
        static byte[] EmptyCampaign(int rulesSize)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                Action<string> field = value =>
                {
                    var bytes = Encoding.ASCII.GetBytes(value);
                    writer.Write(bytes.Length);
                    writer.Write(bytes);
                };
                Action snapshot = () =>
                {
                    writer.Write(14);
                    writer.Write(1);
                    writer.Write(0);
                    field("Test Mission");
                };
                field("");
                writer.Write(14);
                field("v1.10");
                field("");
                field("test.whdat");
                writer.Write(2048);
                long start = stream.Position;
                snapshot();
                stream.Position = start + 2048;
                snapshot();
                field("Title");
                field("Description");
                field("");
                field("map.png");
                field("loop");
                field("test.whloc");
                long settings = stream.Position;
                stream.Position = settings + 8;
                writer.Write(1);
                writer.Write(15);
                stream.Position = settings + rulesSize;
                field("Player");
                field("Label");
                field("");
                field("Objective");
                long player = stream.Position;
                writer.Write(1000);
                stream.Position = player + 13;
                writer.Write(64);
                writer.Write(1);
                stream.Position = player + 42;
                writer.Write(1000);
                writer.Write(5);
                writer.Write((byte)0);
                writer.Write(3);
                writer.Write(new byte[16]); // Empty unit lists and next count.
                stream.Position += 2048;
                writer.Write(3);
                writer.Write(2);
                writer.Write(new byte[32]);
                return stream.ToArray();
            }
        }
    }
}
