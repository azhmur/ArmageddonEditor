using System;
using System.Drawing;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor
    {
        void EditExperience(Form owner, Entry unit)
        {
            int index = added.FindIndex(a => a.Swap?.Source == unit);
            var change = index < 0 ? null : added[index];
            var type = change?.Type ?? types[unit.Id];
            int initial = change?.Xp ?? unit.Xp;
            using (var dialog = new Form
            {
                Text = "Edit unit XP", Font = Font, BackColor = Ink, ForeColor = White,
                ClientSize = new Size(780, 558), AutoScaleMode = AutoScaleMode.None,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false
            })
            {
                MakeLabel(dialog, unit.DisplayName(type.Full), 16, 10, 744, 29, Gold, 12, true);
                MakeLabel(dialog, $"Saved XP   {unit.Xp}    /    Mission limit   {save.XpLimit}    /    No prestige cost", 16, 42, 742, 25, Muted);
                MakeLabel(dialog, "XP", 16, 77, 35, 26, White, 10, true);
                var input = MakeNumber(dialog, 53, 78, 107, 0, Math.Max(initial, Math.Max(save.XpLimit, unit.Xp)));
                input.AccessibleName = "Unit XP";
                input.Value = initial;
                var info = MakeLabel(dialog, "", 177, 75, 588, 31, Green, 9, true);
                var preview = Put(dialog, new UnitCard(), 16, 118, 748, 370);
                preview.Cursor = Cursors.Default;
                MakeButton(dialog, "Restore saved XP", 16, 505, 165, 36, () => input.Value = unit.Xp);
                dialog.CancelButton = MakeButton(dialog, "Cancel", 473, 505, 116, 36, dialog.Close);
                var apply = MakeButton(dialog, "Queue XP", 600, 505, 164, 36, () =>
                {
                    int value = (int)input.Value;
                    if (change == null)
                        added.Add(Addition.EditXp(unit, types, value));
                    else if (value == unit.Xp && change.Swap.XpOnly)
                        added.RemoveAt(index);
                    else
                        change.Xp = value;
                    UpdateQueue();
                    if (index >= 0 && index < added.Count)
                        queue.SelectedIndex = index;
                    dialog.DialogResult = DialogResult.OK;
                }, true);
                Action refresh = () =>
                {
                    int value = (int)input.Value;
                    bool valid = value <= save.XpLimit || value == unit.Xp;
                    apply.Enabled = valid && value != initial;
                    apply.Text = value == unit.Xp && value != initial ? "Undo XP edit" : "Queue XP";
                    var b = type.Attack.AtXp(value).Bonus;
                    info.ForeColor = valid ? Green : Color.Salmon;
                    info.Text = !valid ? "XP exceeds the mission limit." :
                        $"Rank {b.Rank}    •    Accuracy +{b.Accuracy} points    /    Attack +{b.Attack}    /    Defense +{b.Defense}    /    Initiative +{b.Initiative}";
                    preview.Display(type, false, value);
                    preview.Cursor = Cursors.Default;
                    hints.SetToolTip(preview, type.Attack.AtXp(value).Description);
                };
                input.ValueChanged += (s, e) => refresh();
                refresh();
                dialog.AcceptButton = apply;
                try { dialog.ShowDialog(owner); }
                finally { hints.SetToolTip(preview, null); }
            }
        }
    }
}
