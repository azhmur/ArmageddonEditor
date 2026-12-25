using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor
    {
        bool ShowRosterJson(Form owner)
        {
            using (var dialog = new Form
            {
                Text = "Roster JSON", Font = Font, BackColor = Ink, ForeColor = White,
                StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.None,
                ClientSize = new Size(958, 594), MinimumSize = new Size(900, 540), ShowInTaskbar = false
            })
            {
                string original = RosterJson.Export(save, types);
                MakeLabel(dialog, "ROSTER JSON", 16, 13, 180, 30, Gold, 12, true);
                MakeLabel(dialog, "Starts with the saved roster. Edit the unit ID or use a full name in the unit field. The name label is informational.",
                    16, 57, 925, 25, White, 9);
                MakeLabel(dialog, "Rows fill deployed slots first, then reserves. Extra core rows become recruits. Existing slots keep XP and history.",
                    16, 80, 925, 24, Muted, 9);
                var input = Put(dialog, new TextBox
                {
                    Multiline = true, WordWrap = false, ScrollBars = ScrollBars.Both, AcceptsReturn = true,
                    BackColor = Field, ForeColor = White, Font = new Font("Consolas", 10),
                    BorderStyle = BorderStyle.FixedSingle, MaxLength = RosterJson.MaxLength,
                    AccessibleName = "Roster JSON text", Text = original
                }, 16, 112, 926, 181);
                input.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
                var results = Put(dialog, new ListBox
                {
                    BackColor = PanelColor, ForeColor = White, BorderStyle = BorderStyle.None,
                    HorizontalScrollbar = true, IntegralHeight = false, AccessibleName = "Planned roster changes"
                }, 16, 348, 926, 137);
                results.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;
                var message = MakeLabel(dialog, "", 16, 491, 926, 40, Muted, 9, true);
                message.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                var aux = Put(dialog, new CheckBox { Text = "Apply auxiliary rows", Checked = false }, 16, 303, 207, 32);
                RosterPlan plan = null;
                Action<Action> attempt = operation =>
                {
                    try { operation(); }
                    catch (Exception e)
                    {
                        message.ForeColor = Color.Salmon;
                        message.Text = e.Message;
                    }
                };
                MakeButton(dialog, "Load JSON…", 207, 12, 136, 35, () => attempt(() =>
                {
                    using (var picker = new OpenFileDialog { Filter = "Roster JSON|*.json|All files|*.*", RestoreDirectory = true })
                    {
                        if (picker.ShowDialog(dialog) != DialogResult.OK)
                            return;
                        if (new FileInfo(picker.FileName).Length > RosterJson.MaxLength)
                            throw new InvalidDataException("Select a JSON file smaller than 1 MB.");
                        input.Text = File.ReadAllText(picker.FileName, Encoding.UTF8);
                    }
                }));
                MakeButton(dialog, "Paste", 352, 12, 90, 35, () => attempt(() =>
                {
                    var text = Clipboard.GetText();
                    if (string.IsNullOrWhiteSpace(text) || text.Length > RosterJson.MaxLength)
                        throw new InvalidDataException("The clipboard must contain a JSON roster up to 1 MB.");
                    input.Text = text;
                }));
                MakeButton(dialog, "Save JSON…", 452, 12, 135, 35, () => attempt(() =>
                {
                    using (var picker = new SaveFileDialog
                    {
                        FileName = "Roster.json", Filter = "Roster JSON|*.json", DefaultExt = "json",
                        RestoreDirectory = true, OverwritePrompt = true
                    })
                    {
                        if (picker.ShowDialog(dialog) != DialogResult.OK)
                            return;
                        if (!string.Equals(Path.GetExtension(picker.FileName), ".json", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Choose a .json filename.");
                        File.WriteAllText(picker.FileName, input.Text, new UTF8Encoding(false));
                        message.Text = "Roster text saved to " + Path.GetFileName(picker.FileName);
                    }
                }));
                MakeButton(dialog, "Copy", 597, 12, 83, 35, () => attempt(() =>
                {
                    Clipboard.SetText(input.Text);
                    message.Text = "Roster copied to clipboard.";
                }));
                MakeButton(dialog, "Reload saved roster", 690, 12, 177, 35, () => input.Text = original);
                var cancel = MakeButton(dialog, "Cancel", 623, 542, 108, 35, dialog.Close);
                cancel.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
                dialog.CancelButton = cancel;
                var apply = MakeButton(dialog, "Queue changes", 740, 542, 202, 35, () =>
                {
                    if (plan == null || plan.Changes.Count == 0)
                        return;
                    if (added.Count > 0 && MessageBox.Show(dialog,
                        "Replace all pending unit changes, including revivals, with this preview? Turn and prestige settings will stay unchanged.",
                        "Replace pending changes?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                        return;
                    added.Clear();
                    added.AddRange(plan.Changes);
                    UpdateQueue();
                    dialog.DialogResult = DialogResult.OK;
                }, true);
                apply.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
                Action invalidate = () =>
                {
                    plan = null;
                    apply.Enabled = false;
                    results.Items.Clear();
                    message.ForeColor = Muted;
                    message.Text = "Preview to check assignments and cost. Unlisted units stay in place. Omit transport for no carrier.";
                };
                input.TextChanged += (s, e) => invalidate();
                aux.CheckedChanged += (s, e) => invalidate();
                invalidate();
                MakeButton(dialog, "Preview changes", 230, 302, 176, 35, () => attempt(() =>
                {
                    invalidate();
                    plan = RosterJson.Plan(input.Text, save, types, aux.Checked);
                    for (int i = 0; i < plan.Changes.Count; i++)
                    {
                        long price = Mission.ChargePrestige ? plan.Changes[i].PrestigeCost : 0;
                        results.Items.Add(PriceText(price) + "   /   " + plan.Preview[i]);
                    }
                    int swaps = plan.Changes.Count(a => a.Swap != null);
                    long cost = Mission.Cost(plan.Changes);
                    long balance = Mission.Prestige - cost;
                    message.ForeColor = balance < 0 || balance > int.MaxValue ? Color.Salmon : Green;
                    message.Text = $"{swaps} replacements   /   {plan.Changes.Count - swaps} new reserves   /   {plan.Unchanged} unchanged   /   {plan.Skipped} auxiliary rows skipped   /   Roster {PriceText(cost)}   /   Balance {balance} P";
                    if (balance < 0)
                        message.Text += "\r\nIncrease prestige or reduce the queue before saving.";
                    else if (balance > int.MaxValue)
                        message.Text += "\r\nRefund exceeds the prestige limit. Reduce prestige before saving.";
                    apply.Enabled = plan.Changes.Count > 0;
                }), true);
                return dialog.ShowDialog(owner) == DialogResult.OK;
            }
        }
    }
}
