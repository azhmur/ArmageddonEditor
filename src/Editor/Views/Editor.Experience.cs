using System;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor
    {
        void LoadRosterXp()
        {
            var unit = SelectedEntry;
            rosterXp.Maximum = Math.Max(save.XpLimit, unit.Xp);
            rosterXp.Value = PendingChange(unit)?.Xp ?? unit.Xp;
        }

        void UpdateExperience(Entry unit, bool editable)
        {
            rosterXp.Enabled = editable;
            resetXp.Enabled = editable && rosterXp.Value != unit.Xp;
            var change = unit == null ? null : PendingChange(unit);
            applyXp.Enabled = editable && rosterXp.Value != (change?.Xp ?? unit.Xp) &&
                (rosterXp.Value <= save.XpLimit || rosterXp.Value == unit.Xp);
            applyXp.Text = change?.Swap?.XpOnly == true && rosterXp.Value == unit.Xp ? "Undo XP" : "Queue XP";
        }

        void QueueExperience()
        {
            var unit = SelectedEntry;
            var change = PendingChange(unit);
            int value = (int)rosterXp.Value;
            if (change == null)
                added.Add(Addition.EditXp(unit, types, value));
            else if (value == unit.Xp && change.Swap.XpOnly)
                added.Remove(change);
            else
                change.Xp = value;
            showingRoster = true;
            UpdateQueue();
            if (change != null && added.Contains(change))
                queue.SelectedItem = change;
        }
    }
}
