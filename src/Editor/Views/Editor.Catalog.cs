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
        UnitType SelectedType
        {
            get
            {
                return units.SelectedNode == null ? null : units.SelectedNode.Tag as UnitType;
            }
        }

        void SyncGroups()
        {
            collapse.Enabled = units.Nodes.Count > 0;
            collapse.Text = units.Nodes.Cast<TreeNode>().Any(n => n.IsExpanded) ? "Collapse all" : "Expand all";
        }

        void DrawType(object sender, DrawTreeNodeEventArgs e)
        {
            var tree = (TreeView)sender;
            var node = e.Node;
            var t = node.Tag as UnitType;
            var b = new Rectangle(0, e.Bounds.Y, tree.ClientSize.Width, tree.ItemHeight);
            bool sel = node == tree.SelectedNode;
            var color = t != null ? Ink : node.Level == 0 ? Field : Color.FromArgb(24, 34, 42);
            using (var brush = new SolidBrush(sel ? Color.FromArgb(53, 78, 81) : color))
                e.Graphics.FillRectangle(brush, b);
            if (sel)
                using (var brush = new SolidBrush(Gold))
                    e.Graphics.FillRectangle(brush, 0, b.Y, 3, b.Height);
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            if (t == null)
            {
                int x = 12 + node.Level * 15, y = b.Y + b.Height / 2;
                Color accent = node.Level == 0 ? Gold : Green;
                using (var pen = new Pen(accent, 1.5f))
                    e.Graphics.DrawLines(pen, node.IsExpanded ? new[] { new Point(x, y - 2), new Point(x + 4, y + 2), new Point(x + 8, y - 2) } : new[] { new Point(x + 1, y - 4), new Point(x + 5, y), new Point(x + 1, y + 4) });
                TextRenderer.DrawText(e.Graphics, node.Text, total.Font, new Rectangle(x + 13, b.Y, b.Width - x - 20, b.Height), accent, flags);
            }
            else
            {
                const int nameLeft = 30, costWidth = 54, rightMargin = 4;
                int costLeft = b.Width - rightMargin - costWidth;
                var nameBounds = new Rectangle(nameLeft, b.Y, costLeft - nameLeft - 104, b.Height);
                var costBounds = new Rectangle(costLeft, b.Y, costWidth, b.Height);
                TextRenderer.DrawText(e.Graphics, t.Name, Font, nameBounds, White, flags);
                var estimate = t.Attack.AtXp(tree.Tag is int previewXp ? previewXp : 0);
                TextRenderer.DrawText(e.Graphics, "L " + estimate.LightText, warning.Font,
                    new Rectangle(costLeft - 104, b.Y, 51, b.Height), Green, flags | TextFormatFlags.Right);
                TextRenderer.DrawText(e.Graphics, "H " + estimate.HeavyText, warning.Font,
                    new Rectangle(costLeft - 52, b.Y, 51, b.Height), Color.LightSkyBlue, flags | TextFormatFlags.Right);
                TextRenderer.DrawText(e.Graphics, t.Cost + " P", warning.Font, costBounds,
                    sel ? Gold : Muted, flags | TextFormatFlags.Right);
            }
        }

        void ReloadTargets()
        {
            var current = types.Values.FirstOrDefault()?.Attack;
            PopulateTargets(lightTarget, AttackEstimate.LightTargets(types), current?.LightTarget);
            PopulateTargets(heavyTarget, AttackEstimate.HeavyTargets(types), current?.HeavyTarget);
        }

        static void PopulateTargets(ComboBox box, IEnumerable<UnitType> choices, UnitType selected)
        {
            box.Items.Clear();
            box.Items.AddRange(choices.ToArray());
            box.SelectedItem = selected;
            box.Enabled = box.Items.Count > 0;
        }

        static string UnitHint(UnitType t, int previewXp) =>
            LabelFor(t) + "   /   " + t.Cost + " prestige   /   #" + t.Id + "\n" + t.Attack.AtXp(previewXp).Description;

        void ChangeTargets()
        {
            if (switching)
                return;
            UnitCatalog.SetTargets(types, lightTarget.SelectedItem as UnitType, heavyTarget.SelectedItem as UnitType);
            RefreshEstimates();
        }

        void RefreshEstimates()
        {
            int previewXp = (int)xp.Value;
            units.Tag = previewXp;
            // Keep the current tree expansion, transport, XP and pending edits intact.
            foreach (var leaf in leaves)
                leaf.ToolTipText = UnitHint((UnitType)leaf.Tag, previewXp);
            units.Invalidate();
            if (showingRoster)
                ShowRosterCard();
            else
                DisplayCard(SelectedType);
        }

        static void PopulateCatalog(TreeView tree, List<TreeNode> rows, IEnumerable<UnitType> matches, int preferred)
        {
            tree.Nodes.Clear();
            rows.Clear();
            foreach (var faction in matches.GroupBy(t => t.Faction).OrderBy(g => g.Key == preferred ? 0 : 1).ThenBy(g => g.First().FactionName))
            {
                var root = tree.Nodes.Add(faction.First().FactionName + "   (" + faction.Count() + ")");
                foreach (var group in faction.GroupBy(t => t.Class).OrderBy(g => g.Key))
                {
                    var branch = root.Nodes.Add(UnitType.Classes[group.Key] + "   (" + group.Count() + ")");
                    foreach (var t in group.OrderBy(t => t.Name).ThenBy(t => t.Id))
                    {
                        var leaf = branch.Nodes.Add(t.Name);
                        leaf.Tag = t;
                        leaf.ToolTipText = UnitHint(t, tree.Tag is int previewXp ? previewXp : 0);
                        rows.Add(leaf);
                    }
                }
            }
        }

        void Filter()
        {
            if (switching)
                return;
            var words = query.Text.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var old = SelectedType;
            int preferred = PreferredFaction;
            var matches = types.Values.Where(t =>
                t.Class != 13 &&
                (factionFilter.SelectedIndex == 0 || factionFilter.SelectedIndex - 1 == t.Faction) &&
                (classFilter.SelectedIndex == 0 || classFilter.Text == UnitType.Classes[t.Class]) &&
                words.All(w => t.Search.Contains(w)));
            units.BeginUpdate();
            switching = true;
            try
            {
                PopulateCatalog(units, leaves, matches, preferred);
                if (words.Length > 0 || classFilter.SelectedIndex > 0)
                    units.ExpandAll();
                var selected = leaves.FirstOrDefault(n => n.Tag == old) ?? leaves.FirstOrDefault(n => !((UnitType)n.Tag).Special) ?? leaves.FirstOrDefault();
                if (selected != null)
                {
                    units.SelectedNode = selected;
                    selected.EnsureVisible();
                    var root = selected.Parent.Parent;
                    if (selected.Bounds.Y - root.Bounds.Y < units.ClientSize.Height - units.ItemHeight)
                        units.TopNode = root;
                    else if (selected.Index + 2 <= units.VisibleCount)
                        units.TopNode = selected.Parent;
                }
            }
            finally
            {
                switching = false;
                units.EndUpdate();
            }

            total.Text = "UNIT CATALOG    /    " + leaves.Count;
            SyncGroups();
            PreviewUnit();
        }

        void DisplayCard(UnitType t)
        {
            SetCardMode(false);
            cardSource.Text = $"CATALOG    /    {xp.Value} XP";
            card.Display(t, leaves.Count == 0, (int)xp.Value);
            hints.SetToolTip(cardSource, t?.Full ?? "");
            hints.SetToolTip(card, t?.Attack.AtXp((int)xp.Value).Description ?? "");
            viewStats.Enabled = t != null;
            add.Enabled = t != null && save != null;
            UpdateRosterActions();
        }

        void PreviewUnit()
        {
            var t = SelectedType;
            DisplayCard(t);
            transport.Items.Clear();
            transport.Items.Add("None");
            transport.SelectedIndex = 0;
            if (t != null)
            {
                foreach (var tr in types.Values.Where(v => v.CanCarry(t)).OrderBy(v => v.Id))
                    transport.Items.Add(tr);
            }

            transport.Enabled = transport.Items.Count > 1;
        }
    }
}
