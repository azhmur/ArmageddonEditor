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
        public const int DefaultLightId = 308, DefaultHeavyId = 388;
        public UnitType LightTarget { get; }
        public UnitType HeavyTarget { get; }
        readonly UnitType attacker;
        AttackEstimate[] ranks;
        public Experience Bonus { get; }
        public double Light { get; }
        public double Heavy { get; }
        public string LightText => Format(Light);
        public string HeavyText => Format(Heavy);
        public string Description => $"Expected HP damage at best range (uncapped)\nL   {Matchup(LightTarget, LightText)}\nH   {Matchup(HeavyTarget, HeavyText)}" +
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
                unit.Size > 500 || target.Hp < 1 || target.Hp > 10000 ||
                unit.Armament.Any(w => w.Strength == null || w.MaxRange > 30))
                return double.NaN;

            bool assault = unit.Traits.Split(',').Any(s => s.Trim().Equals("Assault", StringComparison.OrdinalIgnoreCase));
            int maxRange = Math.Max(1, unit.Armament.Max(w => w.MaxRange));
            int modelHp = target.Hp;
            double best = 0;
            for (int range = 1; range <= maxRange; range++)
            {
                // Track only the current model. A fresh one takes its place after each kill.
                var state = new double[modelHp + 1];
                state[modelHp] = 1;
                double damage = 0;
                foreach (var w in unit.Armament)
                    if (w.MinRange <= range && range <= w.MaxRange)
                        damage += Volley(state, w, unit.Size, ranged + Bonus.Accuracy, range, modelHp, defense);
                if (range == 1 && assault)
                    foreach (var w in unit.Armament)
                        if (w.MinRange <= 1)
                            damage += Volley(state, w, unit.Size, melee + Bonus.Accuracy, 0, modelHp, defense);
                best = Math.Max(best, damage);
            }
            return best;
        }

        double Volley(double[] state, Weapon w, int models, int accuracy, int range, int modelHp, int defense)
        {
            double margin = int.Parse(w.Strength) + Bonus.Attack - defense * (1 - Chance(int.Parse(w.Piercing.TrimEnd('%'))));
            double weapon = int.Parse(w.Accuracy.TrimEnd('%')) + range * int.Parse(w.PerHex.TrimEnd('%'));
            double hit = Chance(accuracy) * Chance(weapon) * Chance(50 + margin);
            if (hit <= 0 || !int.TryParse(w.Shots, out int shots) || shots < 1 || shots > 100)
                return 0;
            int totalShots = shots * models;
            if (modelHp == 1)
                return totalShots * hit;

            double two = Math.Min(0.4, Chance(margin));
            double three = Math.Min(0.3, Chance(margin - 40));
            double four = Math.Min(0.2, Chance(margin - 70));
            double kill = Math.Min(0.1, Chance(margin - 90));
            double one = 1 - two - three - four - kill;
            double damage = 0;
            for (int shot = 0; shot < totalShots; shot++)
            {
                // Process smaller HP states first and restart killed models after the shot.
                for (int hp = 1; hp <= modelHp; hp++)
                {
                    double mass = state[hp] * hit;
                    if (mass == 0)
                        continue;
                    int afterTwo = Math.Max(0, hp - 2);
                    int afterThree = Math.Max(0, hp - 3);
                    int afterFour = Math.Max(0, hp - 4);
                    state[hp] -= mass;
                    state[hp - 1] += mass * one;
                    state[afterTwo] += mass * two;
                    state[afterThree] += mass * three;
                    state[afterFour] += mass * four;
                    state[0] += mass * kill;
                    damage += mass * (one + two * (hp - afterTwo) + three * (hp - afterThree) +
                        four * (hp - afterFour) + kill * hp);
                }
                state[modelHp] += state[0];
                state[0] = 0;
            }
            return damage;
        }
    }
}
