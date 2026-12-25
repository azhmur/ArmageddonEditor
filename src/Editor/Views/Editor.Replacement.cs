using System.Drawing;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor
    {
        Replacement candidate;

        void UpdateReplacement(Entry unit, bool editable)
        {
            candidate = null;
            replace.Enabled = false;
            replace.Text = "Replace unit";
            rosterNote.ForeColor = Muted;
            var target = SelectedType;
            var change = unit == null ? null : PendingChange(unit);
            if (unit == null)
                rosterNote.Text = save == null ? "Open a campaign to view the roster." : "Select a roster unit to edit XP or replace it.";
            else if (!editable)
                rosterNote.Text = added.Count >= 256 ? "The queue is full." : "This unit can't be edited with this catalog.";
            else if (rosterXp.Value != unit.Xp && rosterXp.Value > save.XpLimit)
                rosterNote.Text = $"XP exceeds the mission limit of {save.XpLimit}.";
            else if (rosterXp.Value != (change?.Xp ?? unit.Xp))
                rosterNote.Text = "Queue XP to keep this change, or reset it before replacing.";
            else if (target == null || target.Id == unit.Id)
                rosterNote.Text = $"Saved XP {unit.Xp}   /   Limit {save.XpLimit}   /   Free XP edits\nChoose a different unit in the catalog to replace this one.";
            else if (change?.Type.Id == target.Id)
                rosterNote.Text = $"Already queued for this unit: {target.Name}. Choose another type to update it.";
            else if (!Replacement.CanChoose(unit, target, types))
                rosterNote.Text = "Dismount in the game or choose a unit compatible with this transport.";
            else
            {
                candidate = new Replacement(unit, target, types);
                string price = !Mission.ChargePrestige ? "Free" : candidate.PrestigeCost < 0 ?
                    PriceText(candidate.PrestigeCost) : "Cost " + PriceText(candidate.PrestigeCost);
                replace.Text = (change?.Swap?.XpOnly == false ? "Update" : "Replace") + "   •   " + price;
                replace.Enabled = true;
                string carrier = candidate.Carrier?.Name ?? (unit.Transport == 0 ? "No transport" : "Removes " + types[unit.Transport].Name);
                string caution = target.Special || target.Faction != unit.Faction || unit.X >= 0 ? "Check terrain and mission rules." : "History and position retained.";
                rosterNote.Text = $"{candidate.Original.Cost} → {target.Cost} P   /   {change?.Xp ?? unit.Xp} XP   /   Strength {candidate.Strength}/{candidate.MaxStrength}   /   HP {candidate.Hp}\n{carrier}   •   {caution}";
                if (showingRoster)
                    rosterNote.Text = $"Replace with {target.Name}\n" + rosterNote.Text;
                if (candidate.Carrier == null && unit.Transport != 0)
                    rosterNote.ForeColor = Gold;
            }
        }

        void QueueReplacement()
        {
            if (candidate == null || candidate.Source != SelectedEntry || candidate.Target != SelectedType)
                return;
            var old = PendingChange(candidate.Source);
            var next = Addition.Replace(candidate, old?.Xp);
            if (old == null)
                added.Add(next);
            else
                added[added.IndexOf(old)] = next;
            showingRoster = true;
            UpdateQueue();
            queue.SelectedItem = next;
        }
    }
}
