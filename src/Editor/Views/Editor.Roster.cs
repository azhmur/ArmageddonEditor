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
                    399,
                    82,
                    70,
                    60,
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

                var note = MakeLabel(f, "Select a unit to inspect or replace.", 13, 444, 413, 38, Muted, 9);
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
                    replace.Enabled = false;
                    if (!inspect.Enabled)
                    {
                        note.Text = "Select a unit to inspect or replace.";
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
                        replace.Enabled = true;
                        replace.Text = pendingSwap == null ? "Replace unit…" : "Edit replacement…";
                        note.Text = pendingSwap == null ? "Replacements keep the unit’s XP, history and position."
                            : "Queued replacement   /   " + pendingSwap.Type.Full;
                    }
                };
                view.SelectedIndexChanged += (s, e) => refresh();
                f.Shown += (s, e) => refresh();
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
