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
        void ShowRoster()
        {
            if (save == null)
            {
                Info("Open a save first.");
                return;
            }

            using (var f = new Form
            {
                Text = save.Scenario + "   /   Current roster",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(940, 492),
                MinimumSize = new Size(780, 360),
                Font = Font,
                BackColor = PanelColor,
                ForeColor = White
            }

            )
            {
                var view = new ListView
                {
                    View = View.Details,
                    FullRowSelect = true,
                    BackColor = Ink,
                    ForeColor = White,
                    MultiSelect = false,
                    HideSelection = false,
                    BorderStyle = BorderStyle.None
                };
                Put(f, view, 0, 0, 940, 433);
                view.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;
                foreach (var h in new[]
                {
                    "Status",
                    "Unit",
                    "Strength",
                    "Morale",
                    "XP",
                    "Transport"
                }

                )
                    view.Columns.Add(h);
                int[] widths =
                {
                    115,
                    349,
                    82,
                    70,
                    110,
                    184
                };
                for (int i = 0; i < widths.Length; i++)
                    view.Columns[i].Width = widths[i];
                var roster = save.Reserve.Concat(save.Deployed).ToList();
                foreach (var r in roster)
                {
                    UnitType t, tr;
                    var item = new ListViewItem(new[] { (r.X < 0 ? "Reserve" : "Field") + (r.Auxiliary ? " · Aux" : ""), SavedName(r, types.TryGetValue(r.Id, out t) ? t.Full : "#" + r.Id), r.Strength + " / " + r.Max, r.Morale.ToString(), r.Xp.ToString(), types.TryGetValue(r.Transport, out tr) ? tr.Name : "" });
                    item.ForeColor = r.X < 0 ? Green : White;
                    view.Items.Add(item);
                }

                var note = MakeLabel(f, "Select a unit to inspect or edit.", 13, 444, 313, 38, Muted, 9);
                var editXp = MakeButton(f, "Edit XP…", 338, 445, 102, 35, () =>
                {
                    if (view.SelectedIndices.Count == 1)
                        EditExperience(f, roster[view.SelectedIndices[0]]);
                });
                editXp.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                var json = MakeButton(f, "Roster JSON…", 450, 445, 142, 35, () =>
                {
                    if (ShowRosterJson(f))
                        f.DialogResult = DialogResult.OK;
                });
                json.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                note.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                Action open = () =>
                {
                    if (view.SelectedIndices.Count != 1)
                        return;
                    int index = ShowStats(f, roster.Select(RosterProfile).ToList(), view.SelectedIndices[0]);
                    view.Items[index].Selected = true;
                    view.Items[index].Focused = true;
                    view.EnsureVisible(index);
                };
                var inspect = MakeButton(f, "View stats", 602, 445, 142, 35, open);
                inspect.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                inspect.Enabled = false;
                var replace = MakeButton(f, "Replace unit…", 754, 445, 170, 35, () =>
                {
                    if (view.SelectedIndices.Count != 1)
                        return;
                    var unit = roster[view.SelectedIndices[0]];
                    if (ChooseReplacement(f, unit))
                        f.DialogResult = DialogResult.OK;
                }, true);
                replace.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                Action refresh = () =>
                {
                    inspect.Enabled = view.SelectedIndices.Count == 1;
                    editXp.Enabled = false;
                    replace.Enabled = false;
                    if (!inspect.Enabled)
                    {
                        note.Text = "Select a unit to inspect or edit.";
                        return;
                    }
                    var unit = roster[view.SelectedIndices[0]];
                    var pendingSwap = added.FirstOrDefault(a => a.Swap?.Source == unit);
                    if (pendingSwap == null && added.Count >= 256)
                        note.Text = "The queue is full. Remove a pending change first.";
                    else if (!Replacement.Supports(unit, types))
                        note.Text = "This unit has an unsupported type or health record.";
                    else
                    {
                        editXp.Enabled = replace.Enabled = true;
                        replace.Text = pendingSwap?.Swap.XpOnly != false ? "Replace unit…" : "Edit replacement…";
                        note.Text = pendingSwap?.Swap.XpOnly != false ? "XP edits are free. History and position are preserved."
                            : "Queued replacement   /   " + pendingSwap.Type.Full;
                    }
                };
                Action showXp = () =>
                {
                    for (int i = 0; i < roster.Count; i++)
                    {
                        var unit = roster[i];
                        var pending = added.FirstOrDefault(a => a.Swap?.Source == unit);
                        view.Items[i].SubItems[4].Text = pending == null || pending.Xp == unit.Xp
                            ? unit.Xp.ToString() : $"{unit.Xp} → {pending.Xp}";
                    }
                    refresh();
                };
                editXp.Click += (s, e) => showXp();
                view.SelectedIndexChanged += (s, e) => refresh();
                f.Shown += (s, e) => showXp();
                view.ItemActivate += (s, e) => open();
                if (view.Items.Count > 0)
                {
                    view.Items[0].Selected = true;
                    view.Items[0].Focused = true;
                }

                f.ShowDialog(this);
            }
        }
    }
}
