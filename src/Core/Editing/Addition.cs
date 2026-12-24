using System.Collections.Generic;

namespace Armageddon.Core
{
    public sealed class Addition
    {
        public UnitType Type, Transport;
        public int Xp;
        public Entry Revival;
        public Replacement Swap { get; private set; }
        public bool AddsCoreSlot => Swap == null && (Revival == null || !Revival.Auxiliary);

        // A retained transport is already owned. Recruits and revivals
        // acquire both the unit and its equipment.
        public long PrestigeCost => Swap?.XpOnly == true ? 0 : (long)Type.Cost +
            (Transport != null && Swap?.Source.Transport != Transport.Id ? Transport.Cost : 0);

        public static Addition EditXp(Entry unit, IDictionary<int, UnitType> types, int xp) =>
            Replace(new Replacement(unit, types), xp);

        public static Addition Replace(Replacement swap, int? xp = null)
        {
            return new Addition
            {
                Swap = swap,
                Type = swap.Target,
                Transport = swap.Carrier,
                Xp = xp ?? swap.Source.Xp
            };
        }

        public string DisplayName
        {
            get
            {
                if (Swap?.XpOnly == true)
                    return Swap.Source.DisplayName(Type.Name);
                if (Swap != null)
                    return Swap.Source.DisplayName(Swap.Original.Name) + " → " + Type.Name;
                return Revival == null ? Type.Name : Revival.DisplayName(Type.Name);
            }
        }

        public static Addition Restore(Entry r, Dictionary<int, UnitType> types)
        {
            UnitType t, carrier = null;
            if (!r.IsRecoverableLoss || !types.TryGetValue(r.Id, out t) || t.Class == 13 ||
                (r.Transport != 0 && !types.TryGetValue(r.Transport, out carrier)))
                return null;
            return new Addition
            {
                Type = t,
                Transport = carrier,
                Xp = r.Xp,
                Revival = r
            };
        }

        public override string ToString()
        {
            return (Revival == null ? Type.Full : "Revive " + DisplayName) + (Transport == null ? "" : " + " + Transport.Name) + "   /   " + Xp + " XP";
        }
    }
}
