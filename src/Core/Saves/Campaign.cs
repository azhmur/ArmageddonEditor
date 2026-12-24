using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Armageddon.Core
{
    public sealed partial class Campaign
    {
        // v1.10, format 14. All integers are little-endian. Strings count bytes.
        const int MaximumSaveSize = 32 * 1024 * 1024;
        static readonly Encoding Bytes = Encoding.GetEncoding(28591);
        readonly byte[] data;
        int pos;
        readonly int reserveCountAt, insertAt, afterLost, limitAt, facing;
        public readonly string Scenario, Player;
        internal readonly int TurnAt, PrestigeAt;
        public readonly MissionSettings Mission;
        public int Turn => Mission.Current;
        public readonly int Limit, XpLimit, ActiveSide;
        public readonly IReadOnlyList<Entry> Deployed, Reserve, Lost;
        public int Core
        {
            get
            {
                return Deployed.Concat(Reserve).Count(r => !r.Auxiliary);
            }
        }

        public int MainFaction
        {
            get
            {
                return Deployed.Concat(Reserve).Where(x => !x.Auxiliary).GroupBy(x => x.Faction).OrderByDescending(x => x.Count()).Select(x => x.Key).FirstOrDefault();
            }
        }

        static void Check(bool ok, string message = "The save layout is unsupported or incomplete.")
        {
            if (!ok)
                throw new InvalidDataException(message);
        }
    }
}
