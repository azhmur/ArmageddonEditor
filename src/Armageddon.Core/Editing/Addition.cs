using System.Collections.Generic;

namespace Armageddon.Core
{
    public sealed class Addition
    {
        public UnitType Type, Transport;
        public int Xp;
        public Entry Revival;
        public bool IsCore
        {
            get
            {
                return Revival == null || !Revival.Auxiliary;
            }
        }

        public string DisplayName
        {
            get
            {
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
