using System;

namespace Armageddon.Core
{
    public sealed class Entry
    {
        internal int Start, End, StatsAt, XpAt;
        internal int TypeAt, AfterTransport;
        public int Id, Transport, Number, Xp, Strength, Max, Hp, Faction, X, Y;
        public int Morale, CurrentId;
        public string Name;
        public bool Auxiliary;

        internal bool IsRecoverableLoss =>
            Strength == 0 && Hp == 0 && Max > 0 && X == -1 && Y == -1 && CurrentId == Id;

        public string DisplayName(string type)
        {
            return string.IsNullOrWhiteSpace(Name) ? type : Name.Replace("__UNIT_TYPE__", type);
        }
    }
}
