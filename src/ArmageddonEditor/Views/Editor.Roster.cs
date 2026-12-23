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
                MinimumSize = new Size(680, 360),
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

                MakeLabel(f, "Double-click a unit or press Enter to inspect it.", 13, 446, 440, 28, Muted).Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
                Action open = () =>
                {
                    if (view.SelectedIndices.Count != 1)
                        return;
                    int index = ShowStats(f, roster.Select(RosterProfile).ToList(), view.SelectedIndices[0]);
                    view.Items[index].Selected = true;
                    view.Items[index].Focused = true;
                    view.EnsureVisible(index);
                };
                var inspect = MakeButton(f, "View stats", 774, 445, 150, 35, open, true);
                inspect.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                inspect.Enabled = false;
                view.SelectedIndexChanged += (s, e) => inspect.Enabled = view.SelectedIndices.Count == 1;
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
