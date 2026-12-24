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

                var queue = Children(window).OfType<ListBox>().Single();
                ButtonNamed(window, "+ Add to reserves").PerformClick();
                if (queue.Items.Count != 1)
                    throw new InvalidOperationException("Failed to queue a unit.");
                var heavy = Children(window).OfType<ComboBox>().Single(c => c.AccessibleName == "Heavy damage target");
                var selected = tree.SelectedNode;
                var pending = queue.Items[0];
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
                if (light.SelectedItem != catalog[319])
                    throw new InvalidOperationException("Wrong default light target.");
                light.SelectedItem = catalog[309];
                if (!card.AccessibleDescription.Contains(catalog[309].Name) || !mordian.ToolTipText.Contains("Skullhamma") ||
                    tree.SelectedNode != selected || queue.Items[0] != pending)
                    throw new InvalidOperationException("Light target update affected the queue or heavy target.");
                light.SelectedItem = catalog[319];
                var recruitXp = Children(window).OfType<NumericUpDown>().Single(c => c.AccessibleName == "XP each");
                recruitXp.Value = 200;
                if (!mordian.ToolTipText.Contains(catalog[43].Attack.AtXp(200).Description))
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
                CheckDialog(window, "Roster", roster =>
                {
                    CheckDialog(roster, "Roster JSON…", dialog =>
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
                    var first = save.Reserve.Concat(save.Deployed).FirstOrDefault();
                    if (first != null && Replacement.Supports(first, catalog))
                    {
                        CheckDialog(roster, "Edit XP…", dialog =>
                        {
                            var value = Children(dialog).OfType<NumericUpDown>().Single();
                            if (value.Value != first.Xp)
                                throw new InvalidOperationException("XP was not loaded.");
                            value.Value = first.Xp == 200 ? 300 : 200;
                            ButtonNamed(dialog, "Queue XP").PerformClick();
                        });
                        if (queue.Items.Count != 1 || !write.Enabled || ((Addition)queue.Items[0]).PrestigeCost != 0)
                            throw new InvalidOperationException("XP queue failed.");
                        CheckDialog(roster, "Replace unit…");
                    }
                });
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
