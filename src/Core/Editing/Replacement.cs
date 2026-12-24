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
        {
            if (!Supports(unit, types) || !CanChoose(unit, target, types) ||
                !types.TryGetValue(target.Id, out var known) || known != target ||
                target.Size <= 0 || target.Hp <= 0)
                throw new ArgumentException("Choose a different unit compatible with this roster entry.");

            Source = unit;
            Original = types[unit.Id];
            Target = target;
            if (unit.Transport != 0 && types[unit.Transport].CanCarry(target))
                Carrier = types[unit.Transport];
            bool mounted = unit.CurrentId != unit.Id;
            CurrentId = mounted ? Carrier.Id : target.Id;

            // Strength includes the partially damaged model. Convert the total
            // remaining health to the new scale, rounding up to a live model.
            int oldHp = types[unit.CurrentId].Hp;
            int newHp = mounted ? Carrier.Hp : target.Hp;
            decimal remaining = (unit.Strength - 1m) * oldHp + unit.Hp;
            decimal health = Math.Ceiling(remaining * target.Size * newHp / (unit.Max * (decimal)oldHp));
            Strength = (int)Math.Ceiling(health / newHp);
            Hp = (int)(health - (Strength - 1m) * newHp);
        }
    }
}
