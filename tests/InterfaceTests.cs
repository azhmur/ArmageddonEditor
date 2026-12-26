using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon.Tests
{
    internal static class InterfaceTests
    {
        static IEnumerable<Control> Children(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (var nested in Children(child))
                    yield return nested;
            }
        }

        static Button ButtonNamed(Form owner, string caption)
        {
            return Children(owner).OfType<Button>().Single(b => b.Text == caption);
        }

        static void CheckUnitBrowser(Form form)
        {
            var outer = Children(form).OfType<SplitContainer>().Single(c => c.AccessibleName == "Lists and stats");
            var lists = Children(outer.Panel1).OfType<SplitContainer>().Single();
            var tree = Children(lists.Panel2).OfType<TreeView>().Single();
            var card = Children(outer.Panel2).Single(c => c.AccessibleRole == AccessibleRole.Grouping);
            var selected = tree.SelectedNode;
            var size = form.Size;
            var desktop = new Rectangle(0, 0, 1900, 1080 - 48);
            var bounds = Editor.InitialBounds(desktop);
            if (!desktop.Contains(bounds) || bounds.Bottom > desktop.Bottom - 8 ||
                Editor.InitialBounds(new Rectangle(-1900, 48, 1900, 1032)).Location != new Point(-1892, 56))
                throw new InvalidOperationException("Startup bounds overlap the taskbar or the wrong monitor.");
            form.Size = bounds.Size;
            var saveButton = ButtonNamed(form, "Save new copy…");
            if (lists.Panel1Collapsed || lists.Panel2Collapsed || card.Width < 718 ||
                tree.ClientSize.Width - 192 < 386 ||
                !form.ClientRectangle.Contains(form.RectangleToClient(saveButton.RectangleToScreen(saveButton.ClientRectangle))))
                throw new InvalidOperationException("Default panes or save controls do not fit at 1900 x 1080.");
            form.ClientSize = new Size(1560, 800);
            outer.SplitterDistance = 880;
            lists.SplitterDistance = 320;
            int width = tree.Width, cardWidth = card.Width;
            lists.SplitterDistance = 390;
            if (tree.Width != width - 70 || card.Width != cardWidth)
                throw new InvalidOperationException("Roster splitter did not resize the catalog.");
            outer.SplitterDistance = 930;
            if (card.Width != cardWidth - 50)
                throw new InvalidOperationException("Stats splitter did not resize the card.");
            form.Size = form.MinimumSize;
            if (!lists.Panel1Collapsed || tree.Width < 300 || card.Width < 568 || card.Height < 225)
                throw new InvalidOperationException("Unit panes clipped at minimum size.");
            ButtonNamed(form, "Roster").PerformClick();
            if (!lists.Panel2Collapsed || lists.Panel1Collapsed)
                throw new InvalidOperationException("Cannot access roster in narrow mode.");
            ButtonNamed(form, "Catalog").PerformClick();
            form.ClientSize = new Size(1560, 800);
            if (lists.Panel1Collapsed || lists.Panel2Collapsed || Math.Abs(outer.SplitterDistance - 930) > 1)
                throw new InvalidOperationException("Unable to restore the three panes.");
            form.Size = size;
            if (selected != tree.SelectedNode || card.AccessibleName != ((UnitType)selected.Tag).Full)
                throw new InvalidOperationException("Resizing changed the selected unit.");
        }

        public static void Run(string root, string sample)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var catalog = UnitCatalog.Load(root);
            var save = Campaign.Open(sample);
            using (var window = new Editor(catalog, Path.GetFullPath(sample))
            {
                GameRoot = root, ShowInTaskbar = false, Opacity = 0
            })
            {
                window.Show();
                var tree = Children(window).OfType<TreeView>().Single();
                var card = Children(window).Single(c => c.AccessibleRole == AccessibleRole.Grouping);
                var rows = tree.Nodes.Cast<TreeNode>()
                    .SelectMany(f => f.Nodes.Cast<TreeNode>())
                    .SelectMany(c => c.Nodes.Cast<TreeNode>()).ToList();
                if (rows.Count == 0 || rows.Count != catalog.Values.Count(t => t.Class != 13))
                    throw new InvalidOperationException("Incomplete catalog.");

                foreach (var row in rows)
                {
                    tree.SelectedNode = row;
                    var type = (UnitType)row.Tag;
                    if (card.AccessibleName != type.Full || !row.ToolTipText.Contains(type.Cost + " prestige"))
                        throw new InvalidOperationException("Unexpected preview or price for " + type.Name);
                }

                var queue = Children(window).OfType<ListBox>().Single(c => c.AccessibleName == "Pending changes");
                ButtonNamed(window, "+ Add to reserves").PerformClick();
                if (queue.Items.Count != 1)
                    throw new InvalidOperationException("Failed to queue a unit.");
                var heavy = Children(window).OfType<ComboBox>().Single(c => c.AccessibleName == "Heavy damage target");
                var selected = tree.SelectedNode;
                var pending = queue.Items[0];
                CheckUnitBrowser(window);
                var mordian = rows.Single(n => n.Tag == catalog[43]);
                if (heavy.SelectedItem != catalog[388] || !heavy.GetItemText(heavy.SelectedItem).Contains("DEF " + catalog[388].Defense) ||
                    !mordian.ToolTipText.Contains(catalog[43].Attack.Description))
                    throw new InvalidOperationException("Incorrect default armor target.");
                heavy.SelectedItem = catalog[423];
                if (tree.SelectedNode != selected || queue.Items[0] != pending ||
                    !card.AccessibleDescription.Contains("Gargant") || !mordian.ToolTipText.Contains(catalog[43].Attack.Description))
                    throw new InvalidOperationException("Heavy target did not update cleanly.");
                CheckDialog(window, "Details", form =>
                {
                    if (!Children(form).OfType<Label>().Any(l => l.Text.Contains("Gargant ")))
                        throw new InvalidOperationException("Selected target missing from stats.");
                });
                heavy.SelectedItem = catalog[388];
                var light = Children(window).OfType<ComboBox>().Single(c => c.AccessibleName == "Light damage target");
                if (light.SelectedItem != catalog[308])
                    throw new InvalidOperationException("Wrong default light target.");
                light.SelectedItem = catalog[309];
                if (!card.AccessibleDescription.Contains(catalog[309].Name) || !mordian.ToolTipText.Contains("Skullhamma") ||
                    tree.SelectedNode != selected || queue.Items[0] != pending)
                    throw new InvalidOperationException("Light target update affected the queue or heavy target.");
                light.SelectedItem = catalog[308];
                var recruitXp = Children(window).OfType<NumericUpDown>().Single(c => c.AccessibleName == "XP each");
                tree.SelectedNode = mordian;
                if (!card.AccessibleDescription.Contains("H   " + catalog[43].Attack.HeavyText + " base, 0.0 from XP"))
                    throw new InvalidOperationException("The card did not show zero XP contribution.");
                recruitXp.Value = 200;
                if (!mordian.ToolTipText.Contains(catalog[43].Attack.AtXp(200).Description) ||
                    !card.AccessibleDescription.Contains("L   " + catalog[43].Attack.LightText + " base, +") ||
                    !card.AccessibleDescription.Contains("H   " + catalog[43].Attack.HeavyText + " base, +"))
                    throw new InvalidOperationException("XP preview did not update.");
                recruitXp.Value = 0;
                ButtonNamed(window, "Remove").PerformClick();
                if (queue.Items.Count != 0)
                    throw new InvalidOperationException("Failed to remove a pending unit.");

                var write = ButtonNamed(window, "Save new copy…");
                CheckDialog(window, "Turns + prestige…", dialog =>
                {
                    var values = Children(dialog).OfType<NumericUpDown>().ToDictionary(c => c.AccessibleName);
                    var current = values["Current turn"];
                    var total = values["Final turn"];
                    var remaining = values["Remaining turns"];
                    var charge = Children(dialog).OfType<CheckBox>().Single();
                    if (!charge.Checked || current.Value != save.Turn || total.Value != save.Mission.Total ||
                        remaining.Value != save.Mission.Remaining || values["Prestige before costs"].Value != save.Mission.Prestige)
                        throw new InvalidOperationException("Incorrect saved mission values.");
                    current.Value = 3;
                    total.Value = 2;
                    if (ButtonNamed(dialog, "Apply").Enabled)
                        throw new InvalidOperationException("Invalid turn accepted.");
                    remaining.Value = 15;
                    if (total.Value != 17)
                        throw new InvalidOperationException("Remaining turns failed to update the mission limit.");
                    values["Prestige before costs"].Value = 0;
                    ButtonNamed(dialog, "Apply").PerformClick();
                });
                if (queue.Items.Count != 1 || !write.Enabled)
                    throw new InvalidOperationException("Could not save standalone mission edits.");
                ButtonNamed(window, "+ Add to reserves").PerformClick();
                if (write.Enabled)
                    throw new InvalidOperationException("An unaffordable queue could be saved.");
                ButtonNamed(window, "Remove").PerformClick();
                if (!write.Enabled)
                    throw new InvalidOperationException("Removing a unit did not restore the balance.");
                ButtonNamed(window, "Clear").PerformClick();
                if (write.Enabled || queue.Items.Count != 0)
                    throw new InvalidOperationException("Clear did not remove all changes.");

                if (catalog.IsMegaMod)
                {
                    tree.SelectedNode = rows.Single(n => n.Tag == catalog[622]);
                    CheckDialog(window, "Details", details =>
                    {
                        if (!Children(details).OfType<Label>().Any(l => l.Text == "Power Claymore"))
                            throw new InvalidOperationException("Missing fourth weapon.");
                    });
                    if (!window.Text.Contains("MegaMod") || !card.AccessibleDescription.Contains("Power Claymore"))
                        throw new InvalidOperationException("Incorrect installation or preview.");
                }
                CheckDialog(window, "Game folder…");
                CheckDialog(window, "Details");
                CheckDialog(window, "Roster JSON…", dialog =>
                {
                    var text = Children(dialog).OfType<TextBox>().Single();
                    if (!text.Text.Contains("\"unit\""))
                        throw new InvalidOperationException("Roster export missing.");
                    ButtonNamed(dialog, "Preview changes").PerformClick();
                    if (ButtonNamed(dialog, "Queue changes").Enabled)
                        throw new InvalidOperationException("Unchanged roster queued.");
                    text.Text = "[{\"unit\":-1}]";
                    ButtonNamed(dialog, "Preview changes").PerformClick();
                    if (ButtonNamed(dialog, "Queue changes").Enabled)
                        throw new InvalidOperationException("Invalid roster accepted.");
                });
                var roster = Children(window).OfType<ListBox>().Single(c => c.AccessibleName == "Campaign roster");
                if (!roster.Visible)
                    ButtonNamed(window, "Roster").PerformClick();
                var expectedRoster = save.Reserve.Concat(save.Deployed).Concat(save.Lost);
                if (!roster.Items.Cast<Entry>().Select(r => r.Number).SequenceEqual(expectedRoster.Select(r => r.Number)))
                    throw new InvalidOperationException("Roster must end with casualties.");
                var first = save.Reserve.Concat(save.Deployed).FirstOrDefault();
                if (first != null && Replacement.Supports(first, catalog))
                {
                    roster.SelectedIndex = 0;
                    var value = Children(window).OfType<NumericUpDown>().Single(c => c.AccessibleName == "Unit XP");
                    if (card.AccessibleName != catalog[first.Id].Full || value.Value != first.Xp)
                        throw new InvalidOperationException("Roster card or veteran XP missing.");
                    value.Value = first.Xp == 200 ? 300 : 200;
                    ButtonNamed(window, "Queue XP").PerformClick();
                    if (queue.Items.Count != 1 || !write.Enabled || ((Addition)queue.Items[0]).PrestigeCost != 0)
                        throw new InvalidOperationException("XP queue failed.");
                    var choices = rows.Where(n => Replacement.CanChoose(first, (UnitType)n.Tag, catalog))
                        .OrderBy(n => ((UnitType)n.Tag).Cost).ToList();
                    foreach (var row in new[] { choices.First(), choices.Last() })
                    {
                        tree.SelectedNode = row;
                        var target = (UnitType)row.Tag;
                        long delta = (long)target.Cost - catalog[first.Id].Cost;
                        string expected = delta < 0 ? $"Refund {-delta} P" : $"Cost {delta} P";
                        if (card.AccessibleName != target.Full)
                            throw new InvalidOperationException("Card did not follow catalog selection.");
                        Children(window).OfType<Button>().Single(b => b.Text.EndsWith(expected)).PerformClick();
                        var swap = queue.Items.Cast<Addition>().Single();
                        if (swap.Type != target || swap.PrestigeCost != delta || swap.Xp != value.Value)
                            throw new InvalidOperationException("Inline replacement price or XP incorrect.");
                    }
                    // Reuse the same catalog selection for another roster slot.
                    var firstSwap = (Addition)queue.Items[0];
                    var second = roster.Items.Cast<Entry>().Take(save.Reserve.Count + save.Deployed.Count)
                        .Skip(1).FirstOrDefault(r => Replacement.Supports(r, catalog) &&
                            Replacement.CanChoose(r, firstSwap.Type, catalog));
                    if (second != null)
                    {
                        roster.SelectedItem = second;
                        var button = Children(window).OfType<Button>().Single(b => b.Text.StartsWith("Replace"));
                        if (!button.Enabled || tree.SelectedNode.Tag != firstSwap.Type || card.AccessibleName != catalog[second.Id].Full)
                            throw new InvalidOperationException("Selecting another roster unit lost the replacement target.");
                        button.PerformClick();
                        if (queue.Items.Count != 2 || queue.Items[0] != firstSwap || button.Enabled)
                            throw new InvalidOperationException("Repeated replacement changed the first slot.");
                        var secondSwap = (Addition)queue.Items[1];
                        if (secondSwap.Swap.Source != second || secondSwap.Type != firstSwap.Type ||
                            secondSwap.Xp != second.Xp || secondSwap.PrestigeCost != (long)firstSwap.Type.Cost - catalog[second.Id].Cost)
                            throw new InvalidOperationException("Repeated replacement used stale roster details.");
                    }
                    ButtonNamed(window, "Clear").PerformClick();
                }
                if (save.Lost.Count > 0)
                {
                    ButtonNamed(window, $"Lost units ({save.Lost.Count})").PerformClick();
                    if (roster.SelectedIndex != save.Reserve.Count + save.Deployed.Count)
                        throw new InvalidOperationException("Lost unit jump failed.");
                    if (Addition.Restore(save.Lost[0], catalog) != null)
                    {
                        Children(window).OfType<Button>().Single(b => b.Text.StartsWith("Revive   •")).PerformClick();
                        if (queue.Items.Cast<Addition>().Single().Revival.Number != save.Lost[0].Number)
                            throw new InvalidOperationException("Inline revival failed.");
                        ButtonNamed(window, "Undo revival").PerformClick();
                        if (queue.Items.Count != 0)
                            throw new InvalidOperationException("Undo revival failed.");
                    }
                }
                ButtonNamed(window, "Clear").PerformClick();
            }
        }

        static void CheckDialog(Form owner, string caption, Action<Form> inspect = null)
        {
            bool rendered = false;
            owner.BeginInvoke((Action)(() =>
            {
                var dialog = Application.OpenForms.Cast<Form>().Last();
                if (dialog == owner)
                    throw new InvalidOperationException("Expected a dialog for " + caption);
                dialog.Opacity = 0;
                using (var preview = new Bitmap(dialog.Width, dialog.Height))
                    dialog.DrawToBitmap(preview, new Rectangle(Point.Empty, preview.Size));
                inspect?.Invoke(dialog);
                rendered = true;
                if (!dialog.IsDisposed && dialog.DialogResult == DialogResult.None)
                    dialog.Close();
            }));
            ButtonNamed(owner, caption).PerformClick();
            if (!rendered)
                throw new InvalidOperationException("Could not open " + caption);
        }
    }
}
