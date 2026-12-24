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
        void ShowLosses()
        {
            if (save == null)
                return;
            if (save.Lost.Count == 0)
            {
                Info("This save contains no lost units for " + save.Player + ".\n\nThe editor can restore only casualties that the campaign still records.");
                return;
            }

            var queued = new HashSet<Entry>(added.Where(a => a.Revival != null).Select(a => a.Revival));
            var options = save.Lost.Select(r => queued.Contains(r) ? null : Addition.Restore(r, types)).ToArray();
            var profiles = save.Lost.Select(RosterProfile).ToList();
            using (var f = new Form
            {
                Text = "Lost units   /   " + save.Scenario,
                StartPosition = FormStartPosition.CenterParent,
                AutoScaleMode = AutoScaleMode.None,
                Font = Font,
                BackColor = PanelColor,
                ForeColor = White,
                ClientSize = new Size(954, 510),
                MinimumSize = new Size(880, 470),
                ShowInTaskbar = false
            }

            )
            {
                MakeLabel(f, "LOST UNITS    /    " + save.Lost.Count, 14, 10, 400, 26, Gold, 11, true);
                MakeLabel(f, "Check the units to return to reserves. They regain full strength and morale, keeping XP, equipment and history.", 14, 40, 913, 23, White);
                var list = Put(f, new ListView { View = View.Details, CheckBoxes = true, FullRowSelect = true, HideSelection = false, MultiSelect = false, BackColor = Ink, ForeColor = White, BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable, AccessibleName = "Lost units available for revival" }, 16, 76, 922, 306);
                list.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;
                var headers = new[]
                {
                    "Unit",
                    "XP",
                    "Max strength",
                    "Transport",
                    "Status",
                    "Cost"
                };
                int[] widths =
                {
                    353,
                    66,
                    110,
                    178,
                    116,
                    76
                };
                for (int i = 0; i < headers.Length; i++)
                    list.Columns.Add(headers[i], widths[i]);
                for (int i = 0; i < save.Lost.Count; i++)
                {
                    var r = save.Lost[i];
                    var p = profiles[i];
                    string status = queued.Contains(r) ? "Queued" : options[i] == null ? "Unsupported" : r.Auxiliary ? "Auxiliary" : "Core";
                    string carrier = p.Transport == null ? (r.Transport == 0 ? "—" : "#" + r.Transport) : p.Transport.Name;
                    string cost = options[i] == null ? "—" : Mission.ChargePrestige ? options[i].PrestigeCost + " P" : "Free";
                    var row = new ListViewItem(new[] { p.Title, r.Xp.ToString(), r.Max.ToString(), carrier, status, cost });
                    row.ForeColor = options[i] != null ? White : queued.Contains(r) ? Green : Muted;
                    list.Items.Add(row);
                }

                var note = MakeLabel(f, "", 14, 391, 923, 44, Muted, 10);
                note.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                var all = MakeButton(f, "Select all", 16, 454, 108, 37, () =>
                {
                    for (int i = 0; i < options.Length; i++)
                        if (options[i] != null)
                            list.Items[i].Checked = true;
                });
                var none = MakeButton(f, "Deselect all", 132, 454, 119, 37, () =>
                {
                    foreach (ListViewItem item in list.Items)
                        item.Checked = false;
                });
                var statsButton = MakeButton(f, "View stats", 259, 454, 121, 37, () =>
                {
                    if (list.SelectedIndices.Count != 1)
                        return;
                    int i = ShowStats(f, profiles, list.SelectedIndices[0]);
                    list.Items[i].Selected = true;
                    list.Items[i].Focused = true;
                    list.EnsureVisible(i);
                    list.Focus();
                });
                var cancel = MakeButton(f, "Cancel", 612, 454, 108, 37, () => f.Close());
                var revive = MakeButton(f, "Revive selected", 728, 454, 210, 37, () =>
                {
                    var chosen = list.CheckedIndices.Cast<int>().Select(i => options[i]).Where(a => a != null).ToList();
                    if (chosen.Count == 0 || added.Count + chosen.Count > 256)
                        return;
                    added.AddRange(chosen);
                    UpdateQueue();
                    f.DialogResult = DialogResult.OK;
                }, true);
                foreach (var c in new[]
                {
                    all,
                    none,
                    statsButton
                }

                )
                    c.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
                foreach (var c in new[]
                {
                    cancel,
                    revive
                }

                )
                    c.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                f.CancelButton = cancel;
                Action refresh = () =>
                {
                    int count = list.CheckedIndices.Count;
                    int core = save.Core + added.Count(a => a.AddsCoreSlot) + list.CheckedIndices.Cast<int>().Count(i => !save.Lost[i].Auxiliary);
                    revive.Enabled = count > 0 && count + added.Count <= 256;
                    revive.Text = count == 0 ? "Revive selected" : "Revive selected (" + count + ")";
                    none.Enabled = count > 0;
                    all.Enabled = count < options.Count(a => a != null);
                    note.ForeColor = Muted;
                    if (count + added.Count > 256)
                    {
                        note.Text = "Select at most " + (256 - added.Count) + " more units for this copy.";
                        note.ForeColor = Gold;
                    }
                    else if (!options.Any(a => a != null))
                    {
                        note.Text = queued.Count == save.Lost.Count ? "All losses are already queued. Use Remove or Clear on the main screen to undo." : "No further units can be restored. Unsupported records are left unchanged.";
                    }
                    else if (count == 0)
                    {
                        note.Text = "Use the checkboxes or press Space. Revivals stay pending until you choose Save new copy.";
                    }
                    else
                    {
                        long cost = Mission.Cost(list.CheckedIndices.Cast<int>().Select(i => options[i]));
                        long left = Mission.Prestige - Mission.Cost(added) - cost;
                        note.Text = $"Projected core   {core} / {save.Limit}     •     Revivals   {cost} P     •     Balance   {left} P";
                        if (core > save.Limit || left < 0)
                            note.ForeColor = Gold;
                    }
                };
                list.ItemCheck += (s, e) =>
                {
                    if (options[e.Index] == null)
                        e.NewValue = CheckState.Unchecked;
                };
                list.ItemChecked += (s, e) => refresh();
                list.SelectedIndexChanged += (s, e) => statsButton.Enabled = list.SelectedIndices.Count == 1;
                statsButton.Enabled = false;
                list.Items[0].Selected = true;
                list.Items[0].Focused = true;
                refresh();
                f.ShowDialog(this);
            }
        }
    }
}
