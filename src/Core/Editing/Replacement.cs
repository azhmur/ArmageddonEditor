using System;
using System.Collections.Generic;

namespace Armageddon.Core
{
    // One calculation drives both the dialog preview and the serialized record.
    public sealed class Replacement
    {
        public Entry Source { get; }
        public UnitType Original { get; }
        public UnitType Target { get; }
        public UnitType Carrier { get; }
        public int CurrentId { get; }
        public int Strength { get; }
        public int Hp { get; }
        public bool XpOnly { get; }

        // Always trade in the saved type, even when revising a queued replacement.
        // Only newly acquired transports are charged. XP edits retain both IDs.
        public long PrestigeCost => (long)Target.Cost - Original.Cost +
            (Carrier != null && Carrier.Id != Source.Transport ? Carrier.Cost : 0);

        internal Replacement(Entry unit, IDictionary<int, UnitType> types)
        {
            if (!Supports(unit, types))
                throw new ArgumentException("Unsupported roster unit.");
            XpOnly = true;
            Source = unit;
            Original = Target = types[unit.Id];
            Carrier = unit.Transport == 0 ? null : types[unit.Transport];
            CurrentId = unit.CurrentId;
            Strength = unit.Strength;
            Hp = unit.Hp;
        }

        public static bool Supports(Entry unit, IDictionary<int, UnitType> types)
        {
            return types.ContainsKey(unit.Id) && types.ContainsKey(unit.CurrentId) &&
                (unit.CurrentId == unit.Id || unit.CurrentId == unit.Transport) &&
                (unit.Transport == 0 || types.ContainsKey(unit.Transport)) &&
                unit.Strength > 0 && unit.Strength <= unit.Max &&
                unit.Hp > 0 && unit.Hp <= types[unit.CurrentId].Hp;
        }

        public static bool CanChoose(Entry unit, UnitType target, IDictionary<int, UnitType> types)
        {
            return target != null && target.Class != 13 && target.Id != unit.Id &&
                (unit.CurrentId == unit.Id ||
                 (types.TryGetValue(unit.Transport, out var carrier) && carrier.CanCarry(target)));
        }

        public Replacement(Entry unit, UnitType target, IDictionary<int, UnitType> types)
            : this(unit, target, types, null)
        {
        }

        internal Replacement(Entry unit, UnitType target, IDictionary<int, UnitType> types, int? transportId)
        {
            bool equipmentOnly = target != null && target.Id == unit.Id &&
                transportId.HasValue && transportId.Value != unit.Transport;
            if (!Supports(unit, types) || (!equipmentOnly && !CanChoose(unit, target, types)) ||
                !types.TryGetValue(target.Id, out var known) || known != target ||
                target.Size <= 0 || target.Hp <= 0)
                throw new ArgumentException("Choose a different unit compatible with this roster entry.");

            Source = unit;
            Original = types[unit.Id];
            Target = target;
            int requested = transportId ?? unit.Transport;
            if (requested != 0 && types.TryGetValue(requested, out var carrier) && carrier.CanCarry(target))
                Carrier = carrier;
            else if (transportId.HasValue && requested != 0)
                throw new ArgumentException("This transport cannot carry the selected unit.");
            bool mounted = unit.CurrentId != unit.Id;
            if (mounted && Carrier?.Id != unit.Transport)
                throw new ArgumentException("Dismount this unit in the game before changing its transport.");
            CurrentId = mounted ? Carrier.Id : target.Id;

            // Strength includes the partially damaged model. Convert the total
            // remaining health to the new scale, rounding up to a live model.
            int oldHp = types[unit.CurrentId].Hp;
            int newHp = mounted ? Carrier.Hp : target.Hp;
            decimal remaining = (unit.Strength - 1m) * oldHp + unit.Hp;
            decimal health = Math.Ceiling(remaining * MaxStrength * newHp / (unit.Max * (decimal)oldHp));
            Strength = (int)Math.Ceiling(health / newHp);
            Hp = (int)(health - (Strength - 1m) * newHp);
        }

        public int MaxStrength => Original.Id == Target.Id ? Source.Max : Target.Size;
    }
}
