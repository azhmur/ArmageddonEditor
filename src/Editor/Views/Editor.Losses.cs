using System.Linq;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor
    {
        void ShowLosses()
        {
            if (save == null || save.Lost.Count == 0)
                return;
            ShowList(true);
            roster.SelectedItem = save.Lost[0];
            roster.TopIndex = roster.SelectedIndex;
            roster.Focus();
            ShowRosterCard();
        }

        void UpdateRevival(Entry unit)
        {
            var queued = PendingChange(unit);
            var restored = Addition.Restore(unit, types);
            revive.Text = queued != null ? "Undo revival" : restored == null ? "Cannot revive" :
                "Revive   •   " + (Mission.ChargePrestige ? PriceText(restored.PrestigeCost) : "Free");
            revive.Enabled = queued != null || (restored != null && added.Count < 256);
            var eligible = save.Lost.Count(r => PendingChange(r) == null && Addition.Restore(r, types) != null);
            reviveAll.Enabled = eligible > 0 && eligible + added.Count <= 256;
            reviveAll.Text = $"Revive all eligible ({eligible})";
            rosterNote.ForeColor = Muted;
            rosterNote.Text = queued != null ? "Revival queued. This unit will return to reserves." :
                restored == null ? "The save lacks a supported casualty record for this unit." :
                added.Count >= 256 ? "The queue is full." : "Returns to reserves at full strength and morale with XP, transport and history intact.";
            hints.SetToolTip(rosterNote, rosterNote.Text);
        }

        void ToggleRevival()
        {
            var unit = SelectedEntry;
            var queued = PendingChange(unit);
            if (queued != null)
                added.Remove(queued);
            else
                added.Add(Addition.Restore(unit, types));
            UpdateQueue();
        }

        void ReviveRemaining()
        {
            var changes = save.Lost.Where(r => PendingChange(r) == null)
                .Select(r => Addition.Restore(r, types)).Where(a => a != null).ToList();
            if (added.Count + changes.Count <= 256)
                added.AddRange(changes);
            UpdateQueue();
        }
    }
}
