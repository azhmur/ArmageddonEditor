using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Armageddon.Core
{
    public sealed class MissionSettings
    {
        public const int MaxTurn = 9999;
        public int Current { get; }
        public int Total { get; }
        public int Remaining => Total - Current + 1;
        public int Prestige { get; }
        public bool ChargePrestige { get; }

        public MissionSettings(int current, int total, int prestige, bool chargePrestige = true)
        {
            if (current < 1 || total < current || total > MaxTurn)
                throw new InvalidDataException("The current turn must be between 1 and the mission's last turn.");
            if (prestige < 0)
                throw new InvalidDataException("Prestige cannot be negative.");
            Current = current;
            Total = total;
            Prestige = prestige;
            ChargePrestige = chargePrestige;
        }

        public bool ChangesValues(MissionSettings original) =>
            Current != original.Current || Total != original.Total || Prestige != original.Prestige;

        public long Cost(IEnumerable<Addition> changes) =>
            ChargePrestige ? changes.Sum(a => a.PrestigeCost) : 0L;

        public override string ToString() => $"Turn {Current} of {Total}   /   {Prestige} P before costs";
    }
}
