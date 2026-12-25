using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor
    {
        void ShowMission()
        {
            if (save == null)
                return;
            var original = save.Mission;
            using (var dialog = new Form
            {
                Text = "Turns and prestige", Font = Font, BackColor = Ink, ForeColor = White,
                ClientSize = new Size(570, 440), AutoScaleMode = AutoScaleMode.None,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false
            })
            {
                MakeLabel(dialog, "MISSION TURNS", 20, 12, 180, 26, Gold, 11, true);
                MakeLabel(dialog, $"Saved turn   {original.Current} of {original.Total}", 338, 12, 210, 26, Muted);
                MakeLabel(dialog, "Current turn", 20, 49, 160, 22, White);
                MakeLabel(dialog, "Final turn", 203, 49, 160, 22, White);
                MakeLabel(dialog, "Remaining", 386, 49, 164, 22, White);
                var current = MakeNumber(dialog, 20, 75, 164, 1, MissionSettings.MaxTurn);
                var total = MakeNumber(dialog, 203, 75, 164, 1, MissionSettings.MaxTurn);
                var remaining = MakeNumber(dialog, 386, 75, 164, 1, MissionSettings.MaxTurn);
                current.AccessibleName = "Current turn";
                total.AccessibleName = "Final turn";
                remaining.AccessibleName = "Remaining turns";
                current.Value = Mission.Current;
                total.Value = Mission.Total;
                remaining.Value = Mission.Remaining;
                var turnNote = MakeLabel(dialog, "", 20, 106, 534, 48, Muted, 9);
                MakeLabel(dialog, "PRESTIGE", 20, 163, 150, 26, Gold, 11, true);
                MakeLabel(dialog, $"Saved balance   {original.Prestige} P", 338, 163, 215, 26, Muted);
                MakeLabel(dialog, "Before costs", 20, 199, 165, 22, White);
                var funds = MakeNumber(dialog, 20, 225, 164, 0, int.MaxValue);
                funds.AccessibleName = "Prestige before costs";
                funds.Value = Mission.Prestige;
                var charge = Put(dialog, new CheckBox
                {
                    Text = "Charge prestige for roster changes",
                    Checked = Mission.ChargePrestige, FlatStyle = FlatStyle.Standard
                }, 203, 222, 351, 28);
                var balance = MakeLabel(dialog, "", 20, 265, 530, 30, Green, 11, true);
                MakeLabel(dialog, "Replacements cost the difference in unit prices. Cheaper units refund prestige. Recruits, revivals and new or restored transports cost full price.",
                    20, 300, 530, 58, Muted, 9);
                MakeButton(dialog, "Reset", 20, 383, 100, 36, () =>
                {
                    current.Value = original.Current;
                    total.Value = original.Total;
                    funds.Value = original.Prestige;
                    charge.Checked = true;
                });
                dialog.CancelButton = MakeButton(dialog, "Cancel", 303, 383, 102, 36, dialog.Close);
                var apply = MakeButton(dialog, "Apply", 417, 383, 133, 36, () =>
                {
                    var change = new MissionSettings((int)current.Value, (int)total.Value,
                        (int)funds.Value, charge.Checked);
                    pendingMission = change.ChangesValues(original) || !change.ChargePrestige ? change : null;
                    UpdateQueue();
                    if (pendingMission != null)
                        queue.SelectedIndex = added.Count;
                    dialog.DialogResult = DialogResult.OK;
                }, true);
                bool updating = false;
                Action<bool> refresh = fromRemaining =>
                {
                    if (updating)
                        return;
                    updating = true;
                    remaining.Maximum = MissionSettings.MaxTurn + 1 - current.Value;
                    if (fromRemaining)
                        total.Value = current.Value + remaining.Value - 1;
                    bool valid = total.Value >= current.Value;
                    remaining.Value = valid ? total.Value - current.Value + 1 : 1;
                    apply.Enabled = valid;
                    turnNote.ForeColor = valid && current.Value == original.Current ? Muted : Gold;
                    turnNote.Text = !valid ? "The final turn cannot be earlier than the current turn." :
                        "Remaining includes the current turn. Changing it adjusts the final turn. " +
                        (current.Value != original.Current ? "Moving the turn counter can repeat or skip scripted events." :
                         "Scripted objectives may still end the mission early.");
                    long cost = charge.Checked ? added.Sum(a => a.PrestigeCost) : 0;
                    long left = (long)funds.Value - cost;
                    balance.ForeColor = left < 0 || left > int.MaxValue ? Color.Salmon : charge.Checked ? Green : Gold;
                    balance.Text = !charge.Checked ? $"Charges OFF     /     Save balance   {left} P" :
                        left < 0 ? $"Roster   {cost} P     /     Short by {-left} P" :
                        left > int.MaxValue ? "Refund exceeds the prestige limit. Reduce the starting balance." :
                        $"Roster   {PriceText(cost)}     /     Save balance   {left} P";
                    updating = false;
                };
                current.ValueChanged += (s, e) => refresh(false);
                total.ValueChanged += (s, e) => refresh(false);
                remaining.ValueChanged += (s, e) => refresh(true);
                funds.ValueChanged += (s, e) => refresh(false);
                charge.CheckedChanged += (s, e) =>
                {
                    if (!charge.Checked && MessageBox.Show(dialog,
                        "Disable prestige charges and refunds for this save? All pending and future roster changes will be free until you clear the queue or load another save.",
                        "Disable prestige costs?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                        charge.Checked = true;
                    refresh(false);
                };
                refresh(false);
                dialog.AcceptButton = apply;
                dialog.ShowDialog(this);
            }
        }
    }
}
