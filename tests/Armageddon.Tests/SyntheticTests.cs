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

        public static void Run()
        {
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
                    Class = 1,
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
                Require(expanded.Core == 2 && expanded.Limit == 2, "Core limit was not raised");
                Require(expanded.Reserve.Select(r => r.Number).SequenceEqual(new[] { 1, 2 }), "Invalid serial numbers");
                Require(new Campaign(save.Edit(pair, false)).Limit == 1, "Unexpected limit change");
                Require(save.Core == 0 && save.Limit == 1, "Editing changed the input");
                ExpectInvalid(() => save.Edit(new Addition[0], true));
                ExpectInvalid(() => save.Edit(new[] { new Addition { Type = type, Xp = 1001 } }, false));
                ExpectInvalid(() => new Campaign(bytes.Take(bytes.Length - 40).ToArray()));
                CheckRevival(save.Edit(new[] { recruit }, false), type);
            }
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
                stream.Position = settings + rulesSize;
                field("Player");
                field("Label");
                field("");
                field("Objective");
                long player = stream.Position;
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
