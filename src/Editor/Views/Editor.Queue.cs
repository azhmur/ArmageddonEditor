using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor
    {
        void AddUnit()
        {
            var t = SelectedType;
            if (t == null || save == null)
                return;
            if (added.Count + quantity.Value > 256)
            {
                Info("You can queue up to 256 changes per copy.");
                return;
            }

            for (int k = 0; k < quantity.Value; k++)
                added.Add(new Addition { Type = t, Xp = (int)xp.Value, Transport = transport.SelectedItem as UnitType });
            UpdateQueue();
        }

        void ResetChanges()
        {
            pendingMission = null;
            added.Clear();
        }

        void Remove()
        {
            int i = queue.SelectedIndex;
            if (i < 0)
                return;
            if (queue.SelectedItem is MissionSettings)
                pendingMission = null;
            else
                added.RemoveAt(i);
            UpdateQueue();
            if (queue.Items.Count > 0)
                queue.SelectedIndex = Math.Min(queue.Items.Count - 1, i);
        }

        void UpdateQueue()
        {
            lostUnits.Enabled = save != null && save.Lost.Count > 0;
            editMission.Enabled = save != null;
            lostUnits.Text = save == null ? "Lost units" : "Lost units (" + save.Lost.Count + ")";
            queue.BeginUpdate();
            queue.Items.Clear();
            queue.Items.AddRange(added.ToArray());
            if (pendingMission != null)
                queue.Items.Add(pendingMission);
            if (HasPending)
                queue.SelectedIndex = Math.Max(0, added.Count - 1);
            queue.EndUpdate();
            pending.Text = "PENDING    /    " + queue.Items.Count;
            clear.Enabled = remove.Enabled = HasPending;
            RefreshRoster();
            UpdateSummary();
        }

        void UpdateSummary()
        {
            if (save == null)
            {
                write.Enabled = false;
                warning.Text = "Open a .whsav file from the game’s SAVE folder.";
                return;
            }

            var mission = Mission;
            long cost = mission.Cost(added);
            long balance = mission.Prestige - cost;
            bool validBalance = balance >= 0 && balance <= int.MaxValue;
            write.Enabled = validBalance && (added.Count > 0 || mission.ChangesValues(save.Mission));
            prestige.Text = !mission.ChargePrestige ? $"Prestige   {balance}   /   FREE" :
                cost < 0 ? $"Prestige   {mission.Prestige} + {-cost} = {balance}" :
                cost == 0 ? $"Prestige   {balance}" : $"Prestige   {mission.Prestige} − {cost} = {balance}";
            prestige.ForeColor = !validBalance ? Color.Salmon : mission.ChargePrestige ? Gold : Color.Orange;
            hints.SetToolTip(prestige, prestige.Text);
            summary.Text = $"{save.Scenario}    /    Turn {mission.Current} of {mission.Total}    /    {save.Player}    /    {save.Core} core, {save.Reserve.Count} in reserve";
            hints.SetToolTip(summary, $"{mission.Remaining} turns left including the current turn.");
            int n = save.Core + added.Count(a => a.AddsCoreSlot);
            bool incoming = added.Any(a => a.Swap == null);
            int cap = fit.Checked && incoming ? Math.Max(save.Limit, n) : save.Limit;
            limit.Text = "Core   " + n + " / " + cap + (cap != save.Limit ? "   (was " + save.Limit + ")" : "");
            limit.ForeColor = n > cap ? Gold : Green;
            var notices = new List<string>();
            if (balance < 0)
                notices.Add($"Short by {-balance} prestige. Remove units or adjust prestige in Turns + prestige.");
            else if (balance > int.MaxValue)
                notices.Add("Refund exceeds the prestige limit. Reduce prestige in Turns + prestige.");
            else if (!mission.ChargePrestige)
                notices.Add("Prestige charges are OFF for this save.");
            if (incoming && n > cap)
                notices.Add("Over the core limit. Enable the option above to raise it.");
            int preferred = PreferredFaction;
            if (added.Any(a => a.Swap?.XpOnly != true && (a.Type.Special || a.Type.Faction != preferred)))
                notices.Add("Special or other-faction units may face mission restrictions.");
            if (incoming && (save.Reserve.Count == 0 || save.ActiveSide != 0))
                notices.Add("Deployment may have to wait until a later turn or mission.");
            if (added.Any(a => a.Swap != null && a.Xp != a.Swap.Source.Xp))
                notices.Add("XP edits are free and preserve unit history.");
            else if (added.Any(a => a.Swap != null))
                notices.Add("Replacements keep their position, XP and history.");
            if (notices.Count == 0)
                notices.Add(added.Count > 0 ? $"Roster cost   {cost} P. Balance after saving   {balance} P." :
                    "Roster changes cost prestige. Edit turns and prestige using the button above.");
            warning.Text = string.Join(" ", notices);
            warning.ForeColor = !validBalance ? Color.Salmon : notices.Count > 1 || !mission.ChargePrestige || n > cap ? Gold : Muted;
            hints.SetToolTip(warning, warning.Text);
        }
    }
}
