using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor
    {
        bool ChooseReplacement(Form owner, Entry sourceUnit)
        {
            int existing = added.FindIndex(a => a.Swap?.Source == sourceUnit);
            int veteranXp = existing >= 0 ? added[existing].Xp : sourceUnit.Xp;
            var original = types[sourceUnit.Id];
            bool mounted = sourceUnit.CurrentId != sourceUnit.Id;
            var choices = types.Values.Where(t => Replacement.CanChoose(sourceUnit, t, types)).ToList();
            using (var dialog = new Form
            {
                Text = "Replace unit",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(976, 558),
                AutoScaleMode = AutoScaleMode.None,
                Font = Font,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                BackColor = Ink,
                ForeColor = White,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false
            })
            {
                MakeLabel(dialog, "CURRENT UNIT", 16, 10, 145, 26, Gold, 10, true);
                MakeLabel(dialog, sourceUnit.DisplayName(original.Full), 159, 8, 793, 30, White, 12, true);
                string location = sourceUnit.X < 0 ? "Reserve" : "Deployed";
                string equipment = sourceUnit.Transport == 0 ? "No transport" : types[sourceUnit.Transport].Name;
                MakeLabel(dialog, $"{location}    /    {veteranXp} XP    /    Strength {sourceUnit.Strength} of {sourceUnit.Max}    /    Morale {sourceUnit.Morale}    /    {equipment}",
                    159, 38, 796, 24, Muted);

                MakeLabel(dialog, "Search", 16, 77, 65, 26, Muted);
                var search = Put(dialog, new TextBox
                {
                    BackColor = Field, ForeColor = White, BorderStyle = BorderStyle.FixedSingle,
                    AccessibleName = "Search replacements by name, ID or weapon"
                }, 81, 78, 271, 26);
                var tree = Put(dialog, new TreeView
                {
                    BorderStyle = BorderStyle.None, BackColor = Ink, ForeColor = White,
                    FullRowSelect = true, ShowLines = false, ShowPlusMinus = false, ShowRootLines = false,
                    HideSelection = false, ShowNodeToolTips = true, DrawMode = TreeViewDrawMode.OwnerDrawAll,
                    ItemHeight = 27, Indent = 14, AccessibleName = "Replacement units"
                }, 16, 115, 336, 322);
                tree.Tag = veteranXp;
                tree.DrawNode += DrawType;
                tree.NodeMouseClick += (s, e) =>
                {
                    if (e.Node.Tag != null || e.Button != MouseButtons.Left || e.Clicks != 1)
                        return;
                    tree.SelectedNode = e.Node;
                    e.Node.Toggle();
                };
                var preview = Put(dialog, new UnitCard(), 364, 76, 596, 361);
                var status = MakeLabel(dialog, "", 16, 445, 944, 25, Green, 10, true);
                var note = MakeLabel(dialog, "", 16, 472, 944, 24, Muted, 9);
                MakeLabel(dialog, "XP, history, morale and position stay with this unit.", 16, 507, 535, 36, Muted);
                var cancel = MakeButton(dialog, "Cancel", 612, 507, 120, 36, () => dialog.Close());
                dialog.CancelButton = cancel;
                Replacement selected = null;
                var confirm = MakeButton(dialog, existing < 0 ? "Queue replacement" : "Update replacement",
                    744, 507, 216, 36, () =>
                    {
                        if (selected == null)
                            return;
                        var change = Addition.Replace(selected, veteranXp);
                        if (existing < 0)
                            added.Add(change);
                        else
                            added[existing] = change;
                        UpdateQueue();
                        if (existing >= 0)
                            queue.SelectedIndex = existing;
                        dialog.DialogResult = DialogResult.OK;
                    }, true);

                var rows = new List<TreeNode>();
                Action refresh = () =>
                {
                    var target = tree.SelectedNode?.Tag as UnitType;
                    preview.Display(target, rows.Count == 0, veteranXp);
                    confirm.Text = (existing < 0 ? "Queue" : "Update") + " replacement" +
                        (target == null ? "" : Mission.ChargePrestige ? $" • {target.Cost} P" : " • Free");
                    selected = target == null ? null : new Replacement(sourceUnit, target, types);
                    confirm.Enabled = selected != null;
                    note.ForeColor = Muted;
                    note.Text = mounted ? "Mounted unit. Only compatible replacements are listed. Dismount in-game for more choices." : "";
                    if (selected == null)
                    {
                        status.Text = rows.Count == 0 ? "No matching replacements." : "Select a replacement unit.";
                        return;
                    }
                    string carrier = selected.Carrier?.Name ?? "No transport";
                    status.Text = $"New strength   {selected.Strength} / {target.Size}      •      HP   {selected.Hp}      •      {veteranXp} XP      •      {carrier}";
                    if (selected.Carrier == null && sourceUnit.Transport != 0)
                    {
                        note.Text = equipment + " is incompatible and will be removed.";
                        note.ForeColor = Gold;
                    }
                    if (target.Special || target.Faction != sourceUnit.Faction || sourceUnit.X >= 0)
                    {
                        note.Text = (note.Text + "  Check terrain and mission restrictions before deploying this unit.").Trim();
                        note.ForeColor = Gold;
                    }
                };
                Action filter = () =>
                {
                    var words = search.Text.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    var results = choices.Where(t => words.All(word => t.Search.Contains(word)));
                    var preferred = tree.SelectedNode?.Tag as UnitType ??
                        (existing >= 0 ? added[existing].Type : SelectedType);
                    tree.BeginUpdate();
                    try
                    {
                        PopulateCatalog(tree, rows, results, original.Faction);
                        if (words.Length > 0)
                            tree.ExpandAll();
                        var row = rows.FirstOrDefault(n => n.Tag == preferred) ??
                            rows.FirstOrDefault(n => ((UnitType)n.Tag).Faction == original.Faction &&
                                ((UnitType)n.Tag).Class == original.Class) ?? rows.FirstOrDefault();
                        if (row != null)
                        {
                            tree.SelectedNode = row;
                            row.EnsureVisible();
                            tree.TopNode = row.Index < 7 ? row.Parent : row;
                        }
                    }
                    finally { tree.EndUpdate(); }
                    refresh();
                };
                search.TextChanged += (s, e) => filter();
                tree.AfterSelect += (s, e) => refresh();
                preview.Click += (s, e) =>
                {
                    if (selected != null)
                        ShowStats(dialog, new List<Profile> { new Profile
                        {
                            Type = selected.Target, Title = selected.Target.Full, Transport = selected.Carrier, Xp = veteranXp,
                            Context = "Replacement     /     " + status.Text
                        } }, 0);
                };
                dialog.Shown += (s, e) => { filter(); search.Focus(); };
                return dialog.ShowDialog(owner) == DialogResult.OK;
            }
        }
    }
}
