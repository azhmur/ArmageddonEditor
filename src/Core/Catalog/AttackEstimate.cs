using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Armageddon.Core
{
    // An estimate for comparing types, independent of the mission state.
    // See the "Attack estimates" section in README.md for assumptions.
    public sealed class AttackEstimate
    {
        public const int DefaultLightId = 319, DefaultHeavyId = 388;
        public UnitType LightTarget { get; }
        public UnitType HeavyTarget { get; }
        readonly UnitType attacker;
        AttackEstimate[] ranks;
        public Experience Bonus { get; }
        public double Light { get; }
        public double Heavy { get; }
        public string LightText => Format(Light);
        public string HeavyText => Format(Heavy);
        public string Description => $"Expected HP damage at best range\nL   {Matchup(LightTarget, LightText)}\nH   {Matchup(HeavyTarget, HeavyText)}" +
            $"\nFull strength, rank {Bonus.Rank}, neutral morale, open ground.";

        static string Matchup(UnitType target, string damage) => target == null ? "No target" :
            $"{target.Name} (DEF {target.Defense}) {damage}";

        public static IEnumerable<UnitType> LightTargets(IDictionary<int, UnitType> types) =>
            types.Values.Where(t => t.Faction == 1 && (t.Class == 1 || t.Class == 2))
                .OrderBy(t => int.TryParse(t.Defense, out var d) ? d : int.MaxValue).ThenBy(t => t.Name);

        public static IEnumerable<UnitType> HeavyTargets(IDictionary<int, UnitType> types)
        {
            // Representative Ork armor, one target at each defense level.
            foreach (int id in new[] { 382, 406, DefaultHeavyId, 419, 421, 422, 423 })
                if (types.TryGetValue(id, out var target))
                    yield return target;
        }

        static string Format(double value) => double.IsNaN(value) ? "—" :
            value > 0 && value < 0.05 ? "<0.1" : value.ToString("0.0", CultureInfo.InvariantCulture);

        public AttackEstimate AtXp(int xp)
        {
            int rank = Experience.RankOf(xp);
            if (rank == Bonus.Rank)
                return this;
            if (ranks == null)
                ranks = new AttackEstimate[11];
            return ranks[rank] ?? (ranks[rank] = new AttackEstimate(attacker, LightTarget, HeavyTarget, xp));
        }

        public AttackEstimate(UnitType unit, UnitType light, UnitType heavy, int xp = 0)
        {
            attacker = unit;
            Bonus = new Experience(xp, unit.XpRates);
            LightTarget = light;
            HeavyTarget = heavy;
            Light = light == null ? double.NaN : BestAttack(unit, light);
            Heavy = heavy == null ? double.NaN : BestAttack(unit, heavy);
        }

        static double Chance(double percent) => Math.Max(0, Math.Min(1, percent / 100));

        double BestAttack(UnitType unit, UnitType target)
        {
            if (unit.Armament.Length == 0)
                return 0;
            if (!int.TryParse(target.Defense, out var defense) ||
                !int.TryParse(unit.Ranged.TrimEnd('%'), out var ranged) ||
                !int.TryParse(unit.Melee.TrimEnd('%'), out var melee) ||
                unit.Size > 500 || target.Size > 100 || (long)target.Size * target.Hp > 10000 ||
                unit.Armament.Any(w => w.Strength == null || w.MaxRange > 30))
                return double.NaN;

            bool assault = unit.Traits.Split(',').Any(s => s.Trim().Equals("Assault", StringComparison.OrdinalIgnoreCase));
            int maxRange = Math.Max(1, unit.Armament.Max(w => w.MaxRange));
            int health = target.Size * target.Hp;
            double best = 0;
            for (int range = 1; range <= maxRange; range++)
            {
                // Distribution of remaining health. Each shot can kill at most
                // one model, and surplus damage cannot spill into the next one.
                var state = new double[health + 1];
                state[health] = 1;
                foreach (var w in unit.Armament)
                    if (w.MinRange <= range && range <= w.MaxRange)
                        Volley(state, w, unit.Size, ranged + Bonus.Accuracy, range, target.Hp, defense);
                if (range == 1 && assault)
                    foreach (var w in unit.Armament)
                        if (w.MinRange <= 1)
                            Volley(state, w, unit.Size, melee + Bonus.Accuracy, 0, target.Hp, defense);

                double damage = 0;
                for (int hp = 0; hp < health; hp++)
                    damage += (health - hp) * state[hp];
                best = Math.Max(best, damage);
            }
            return best;
        }

        void Volley(double[] state, Weapon w, int models, int accuracy, int range, int modelHp, int defense)
        {
            double margin = int.Parse(w.Strength) + Bonus.Attack - defense * (1 - Chance(int.Parse(w.Piercing.TrimEnd('%'))));
            double weapon = int.Parse(w.Accuracy.TrimEnd('%')) + range * int.Parse(w.PerHex.TrimEnd('%'));
            double hit = Chance(accuracy) * Chance(weapon) * Chance(50 + margin);
            if (hit <= 0 || !int.TryParse(w.Shots, out int shots) || shots < 1 || shots > 100)
                return;

            double two = Math.Min(0.4, Chance(margin));
            double three = Math.Min(0.3, Chance(margin - 40));
            double four = Math.Min(0.2, Chance(margin - 70));
            double kill = Math.Min(0.1, Chance(margin - 90));
            double one = 1 - two - three - four - kill;
            for (int shot = 0; shot < shots * models; shot++)
            {
                // Ascending order updates each starting state exactly once.
                for (int hp = 1; hp < state.Length; hp++)
                {
                    double mass = state[hp] * hit;
                    if (mass == 0)
                        continue;
                    int floor = (hp - 1) / modelHp * modelHp;
                    state[hp] -= mass;
                    if (modelHp == 1)
                        state[hp - 1] += mass;
                    else
                    {
                        state[hp - 1] += mass * one;
                        state[Math.Max(floor, hp - 2)] += mass * two;
                        state[Math.Max(floor, hp - 3)] += mass * three;
                        state[Math.Max(floor, hp - 4)] += mass * four;
                        state[floor] += mass * kill;
                    }
                }
            }
        }
    }
}
