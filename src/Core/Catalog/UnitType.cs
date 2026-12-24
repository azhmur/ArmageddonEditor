using System.Text.RegularExpressions;

namespace Armageddon.Core
{
    public sealed class UnitType
    {
        internal static readonly string[] ClassicFactions =
        {
            "Steel Legion",
            "Orks",
            "Blood Angels",
            "Salamanders",
            "Ultramarines"
        };
        public static readonly string[] Classes =
        {
            "",
            "Infantry",
            "Heavy Infantry",
            "Walker",
            "Heavy Walker",
            "Vehicle",
            "Heavy Vehicle",
            "Tank",
            "Heavy Tank",
            "Artillery",
            "Aircraft",
            "Stationary",
            "Titan",
            "Transport"
        };
        public int Id, Faction, Class, Size, Hp;
        public string Name, Full, Image, Traits, Search, Weapons;
        public string FactionName;
        public int Cost;
        public string MovementType, Movement, Sight, Initiative, Melee, Ranged, Defense;
        public Weapon[] Armament;
        public AttackEstimate Attack;
        internal int[] XpRates = Experience.Stock;
        public override string ToString()
        {
            return Name;
        }

        public bool Special
        {
            get
            {
                return Regex.IsMatch(Traits, "nopurchase|unique|yarrick|heroic", RegexOptions.IgnoreCase) || Class == 11;
            }
        }

        public bool CanCarry(UnitType infantry)
        {
            return Class == 13 && Faction == infantry.Faction && infantry.Class <= 2 && !infantry.Traits.ToLowerInvariant().Contains("notransport") && (!infantry.Traits.ToLowerInvariant().Contains("heavypull") || Traits.ToLowerInvariant().Contains("heavypull"));
        }
    }
}
