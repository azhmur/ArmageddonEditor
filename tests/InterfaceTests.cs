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
                ButtonNamed(window, "Remove").PerformClick();
                if (queue.Items.Count != 0)
                    throw new InvalidOperationException("Failed to remove a pending unit.");

                CheckDialog(window, "Game folder…");
                CheckDialog(window, "Details");
                CheckDialog(window, "Roster", roster =>
                {
                    var first = save.Reserve.Concat(save.Deployed).FirstOrDefault();
                    if (first != null && Replacement.Supports(first, catalog))
                        CheckDialog(roster, "Replace unit…");
                });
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
                dialog.Close();
            }));
            ButtonNamed(owner, caption).PerformClick();
            if (!rendered)
                throw new InvalidOperationException("Could not open " + caption);
        }
    }
}
