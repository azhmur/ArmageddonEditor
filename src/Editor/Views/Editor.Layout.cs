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
        void BuildHeader()
        {
            var top = Put(this, new Panel { BackColor = Ink }, 20, 10, 1016, 90);
            top.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            MakeLabel(top, "WARHAMMER 40K ARMAGEDDON", 0, 0, 244, 23, Gold, 10, true);
            MakeLabel(top, "SAVE GAME EDITOR", 0, 23, 244, 34, White, 16, true);
            sourceTitle = MakeLabel(top, "CAMPAIGN SAVE", 247, 2, 133, 20, Muted, 9, true);
            prestige = MakeLabel(top, "", 382, 1, 275, 21, Gold, 9, true);
            prestige.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            prestige.TextAlign = ContentAlignment.MiddleRight;
            editMission = MakeButton(top, "Turns + prestige…", 669, 0, 189, 22, ShowMission);
            editMission.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            editMission.Font = UiFont(9, true);
            editMission.ForeColor = Gold;
            var folder = MakeButton(top, "Game folder…", 866, 0, 150, 22, ChangeGameFolder);
            folder.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            folder.BackColor = Ink;
            folder.ForeColor = Green;
            folder.Font = UiFont(9, true);
            hints.SetToolTip(folder, "Choose the installation folder for the unit catalog and portraits.");
            saves = MakeCombo(top, 250, 28, 331);
            saves.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            saves.SelectionChangeCommitted += (s, e) => LoadPath(paths[saves.SelectedIndex]);
            MakeButton(top, "Browse…", 592, 25, 88, 31, Browse).Anchor = AnchorStyles.Top | AnchorStyles.Right;
            MakeButton(top, "Refresh", 688, 25, 81, 31, () => RefreshFiles(source)).Anchor = AnchorStyles.Top | AnchorStyles.Right;
            toggleRoster = MakeButton(top, "Hide list", 777, 25, 81, 31, () => ShowList(hideRoster));
            toggleRoster.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lostUnits = MakeButton(top, "Lost units", 866, 25, 150, 31, ShowLosses);
            lostUnits.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lostUnits.ForeColor = Gold;
            lostUnits.Enabled = false;
            hints.SetToolTip(lostUnits, "Jump to the casualties at the end of the roster.");
            summary = MakeLabel(top, "Open a campaign save to begin.", 0, 60, 740, 27, White, 10, true);
            summary.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            mode = MakeLabel(top, "", 740, 60, 276, 27, Green, 9, true);
            mode.TextAlign = ContentAlignment.MiddleRight;
            mode.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        }

        ComboBox TargetSelector(Panel left, string key, string name, int y, Color color)
        {
            MakeLabel(left, key + " target", 14, y - 1, 65, 25, color, 10, true);
            var box = MakeCombo(left, 80, y, 298);
            box.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            box.AccessibleName = name + " damage target";
            box.Font = UiFont(9);
            box.FormattingEnabled = true;
            box.Format += (s, e) =>
            {
                if (e.ListItem is UnitType t)
                    e.Value = $"{t.Name}   /   DEF {t.Defense}";
            };
            hints.SetToolTip(box, $"Choose the enemy for the {key} damage estimate. This does not edit your save.");
            return box;
        }

        void BuildCatalog(Panel left)
        {
            total = MakeLabel(left, "UNIT CATALOG", 12, 8, 229, 24, Gold, 10, true);
            collapse = MakeButton(left, "Collapse all", 264, 6, 114, 28, () =>
            {
                if (units.Nodes.Cast<TreeNode>().Any(n => n.IsExpanded))
                {
                    units.CollapseAll();
                    PreviewUnit();
                }
                else
                    units.ExpandAll();
                SyncGroups();
            });
            collapse.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            MakeLabel(left, "Search", 14, 41, 65, 26, Muted);
            query = Put(left, new TextBox { BackColor = Field, ForeColor = White, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Search by name, ID or weapon" }, 80, 42, 298, 26);
            query.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            hints.SetToolTip(query, "Search names, IDs, factions, traits or weapons. Ctrl+F to focus.");
            factionFilter = MakeCombo(left, 14, 76, 158);
            ReloadFactions();
            classFilter = MakeCombo(left, 181, 76, 197);
            left.SizeChanged += (s, e) =>
            {
                factionFilter.Width = (left.Width - 37) / 2;
                classFilter.Left = factionFilter.Right + 9;
                classFilter.Width = left.Width - classFilter.Left - 14;
            };
            ReloadClasses();
            lightTarget = TargetSelector(left, "L", "Light", 110, Green);
            heavyTarget = TargetSelector(left, "H", "Heavy", 142, Color.LightSkyBlue);
            ReloadTargets();
            lightTarget.SelectedIndexChanged += (s, e) => ChangeTargets();
            heavyTarget.SelectedIndexChanged += (s, e) => ChangeTargets();
            units = Put(left, new TreeView { BorderStyle = BorderStyle.None, BackColor = Ink, ForeColor = White, FullRowSelect = true, ShowLines = false, ShowPlusMinus = false, ShowRootLines = false, HideSelection = false, ShowNodeToolTips = true, DrawMode = TreeViewDrawMode.OwnerDrawAll, ItemHeight = 29, Indent = 14, AccessibleName = "Units by faction and class" }, 14, 176, 364, 205);
            units.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            units.DrawNode += DrawType;
            units.SizeChanged += (s, e) => units.Invalidate();
            units.AfterCollapse += (s, e) =>
            {
                if (!switching)
                {
                    SyncGroups();
                    if (SelectedType != card.Current)
                        PreviewUnit();
                }
            };
            units.AfterExpand += (s, e) =>
            {
                if (!switching)
                    SyncGroups();
            };
            units.AfterSelect += (s, e) =>
            {
                if (!switching)
                    PreviewUnit();
            };
            units.NodeMouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left || e.Clicks != 1)
                    return;
                units.SelectedNode = e.Node;
                if (e.Node.Tag != null && showingRoster)
                    DisplayCard(SelectedType);
                if (e.Node.Tag == null)
                {
                    e.Node.Toggle();
                    PreviewUnit();
                }
            };
            units.NodeMouseDoubleClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left && e.Node.Tag is UnitType && e.Node == units.SelectedNode && add.Enabled)
                    AddUnit();
            };
            units.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && units.SelectedNode != null)
                {
                    if (units.SelectedNode.Tag == null)
                        units.SelectedNode.Toggle();
                    else
                        ShowCatalogStats();
                    e.SuppressKeyPress = true;
                }
            };
            query.TextChanged += (s, e) => Filter();
            factionFilter.SelectedIndexChanged += (s, e) => Filter();
            classFilter.SelectedIndexChanged += (s, e) => Filter();
        }

        Control[] recruitControls;
        Label veteranSummary;
        Button backToCatalog;

        void SetCardMode(bool veteran)
        {
            showingRoster = veteran;
            foreach (var control in recruitControls)
                control.Visible = !veteran;
            veteranSummary.Visible = backToCatalog.Visible = veteran;
        }

        void BuildSelection(Panel right)
        {
            cardSource = MakeLabel(right, "", 12, 2, 588, 25, Green, 9, true);
            cardSource.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            card = Put(right, new UnitCard(), 0, 27, 612, 300);
            card.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            card.Click += (s, e) => ShowActiveStats();
            var trLabel = MakeLabel(right, "Transport", 12, 332, 122, 20, Muted, 9, true);
            var qtyLabel = MakeLabel(right, "Quantity", 201, 332, 74, 20, Muted, 9, true);
            var xpLabel = MakeLabel(right, "XP each", 281, 332, 76, 20, Muted, 9, true);
            transport = MakeCombo(right, 14, 354, 178);
            quantity = MakeNumber(right, 203, 354, 70, 1, 50);
            xp = MakeNumber(right, 283, 354, 70, 0, 1000);
            xp.AccessibleName = "XP each";
            hints.SetToolTip(xp, "Preview this XP for the catalog and new recruits. Use Roster to edit a veteran. Each 100 XP earns a rank.");
            xp.ValueChanged += (s, e) => { showingRoster = false; RefreshEstimates(); };
            viewStats = MakeButton(right, "Details", 363, 346, 82, 35, ShowActiveStats);
            hints.SetToolTip(viewStats, "Full stats and transport details (F2)");
            add = MakeButton(right, "+ Add to reserves", 455, 346, 143, 35, AddUnit, true);
            foreach (Control c in new Control[]
            {
                qtyLabel,
                xpLabel,
                quantity,
                xp,
                viewStats,
                add
            }

            )
                c.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            trLabel.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            transport.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            recruitControls = new Control[] { trLabel, qtyLabel, xpLabel, transport, quantity, xp, add };
            veteranSummary = MakeLabel(right, "", 12, 333, 342, 50, Muted, 9);
            veteranSummary.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            backToCatalog = MakeButton(right, "Back to catalog", 455, 346, 143, 35, () =>
            {
                if (lists.Panel2Collapsed)
                    ShowList(false);
                DisplayCard(SelectedType);
                units.Focus();
            });
            backToCatalog.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        }

        void BuildPending(Panel bottom)
        {
            pending = MakeLabel(bottom, "PENDING", 12, 7, 213, 26, Gold, 10, true);
            remove = MakeButton(bottom, "Remove", 345, 6, 96, 29, Remove);
            clear = MakeButton(bottom, "Clear", 449, 6, 73, 29, () =>
            {
                ResetChanges();
                UpdateQueue();
            });
            remove.Anchor = clear.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            queue = Put(bottom, new ListBox { BackColor = Ink, ForeColor = White, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 41, IntegralHeight = false, AccessibleName = "Pending changes" }, 14, 41, 508, 82);
            queue.DrawItem += (s, e) =>
            {
                if (e.Index < 0 || e.Index >= queue.Items.Count)
                    return;
                var b = e.Bounds;
                bool selected = (e.State & DrawItemState.Selected) != 0;
                using (var fill = new SolidBrush(selected ? Color.FromArgb(53, 78, 81) : Ink))
                    e.Graphics.FillRectangle(fill, b);
                var flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
                if (queue.Items[e.Index] is MissionSettings settings)
                {
                    TextRenderer.DrawText(e.Graphics, settings.ToString(), Font, new Rectangle(5, b.Y + 1, b.Width - 10, 20), White, flags);
                    var message = settings.ChargePrestige ? "MISSION    /    Double-click to edit" : "MISSION    /    Prestige charges OFF";
                    TextRenderer.DrawText(e.Graphics, message, warning.Font, new Rectangle(5, b.Y + 21, b.Width - 10, 18), Gold, flags);
                    return;
                }
                var a = (Addition)queue.Items[e.Index];
                TextRenderer.DrawText(e.Graphics, a.DisplayName, Font, new Rectangle(5, b.Y + 1, b.Width - 146, 20), White, flags);
                string cost = Mission.ChargePrestige ? PriceText(a.PrestigeCost) : "FREE";
                TextRenderer.DrawText(e.Graphics, a.Xp + " XP   /   " + cost, warning.Font, new Rectangle(b.Width - 141, b.Y + 1, 135, 20), Gold, flags | TextFormatFlags.Right);
                string action = a.Swap?.XpOnly == true ? $"XP   {a.Swap.Source.Xp} → {a.Xp}   /   " :
                    a.Swap != null ? "REPLACE   /   " : a.Revival == null ? "" : "REVIVE   /   ";
                TextRenderer.DrawText(e.Graphics, action + a.Type.FactionName + (a.Transport == null ? "" : "   /   " + a.Transport.Name), warning.Font, new Rectangle(5, b.Y + 21, b.Width - 12, 18), a.Revival == null ? Green : Gold, flags);
            };
            queue.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            queue.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete)
                    Remove();
            };
            queue.DoubleClick += (s, e) => ShowPendingStats();
            hints.SetToolTip(queue, "Double-click to view unit stats or edit mission settings.");
        }

        void BuildSaveActions(Panel actions)
        {
            fit = Put(actions, new CheckBox { Text = "Raise core limit if needed", Checked = false, FlatStyle = FlatStyle.Standard, Font = UiFont(9) }, 15, 8, 235, 24);
            hints.SetToolTip(fit, "Only raises the current mission’s core limit to fit your new total. Future missions may set a different limit.");
            limit = MakeLabel(actions, "", 246, 8, 205, 24, Green, 9, true);
            limit.TextAlign = ContentAlignment.MiddleRight;
            limit.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            fit.CheckedChanged += (s, e) => UpdateSummary();
            warning = MakeLabel(actions, "", 13, 32, 442, 50, Muted, 9);
            warning.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right;
            write = MakeButton(actions, "Save new copy…", 16, 85, 435, 38, Write, true);
            write.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        }
    }
}
