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
        void Info(string message)
        {
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Browse()
        {
            using (var d = new OpenFileDialog
            {
                Filter = "Armageddon save (*.whsav)|*.whsav",
                InitialDirectory = GamePaths.Saves,
                CheckFileExists = true,
                RestoreDirectory = true
            }

            )
                if (d.ShowDialog(this) == DialogResult.OK)
                    LoadPath(d.FileName);
        }

        void RefreshFiles(string path)
        {
            if (Directory.Exists(GamePaths.Saves))
            {
                paths.Clear();
                paths.AddRange(new DirectoryInfo(GamePaths.Saves).GetFiles("*.whsav").OrderByDescending(f => f.LastWriteTimeUtc).Select(f => f.FullName));
            }

            if (source != null && !paths.Contains(source))
                paths.Add(source);
            saves.Items.Clear();
            foreach (string f in paths)
                saves.Items.Add(Path.GetFileNameWithoutExtension(f));
            if (path == null)
                path = paths.FirstOrDefault();
            if (path != null)
                LoadPath(path);
        }

        void LoadPath(string path)
        {
            saves.SelectedIndex = paths.IndexOf(source);
            if (!CanDiscard())
                return;
            try
            {
                var next = Campaign.Open(path);
                if (!paths.Contains(path))
                {
                    paths.Insert(0, path);
                    saves.Items.Insert(0, Path.GetFileNameWithoutExtension(path));
                }

                save = next;
                source = path;
                saves.SelectedIndex = paths.IndexOf(path);
                hints.SetToolTip(saves, path);
                summary.Text = save.Scenario + "    /    Turn " + save.Turn + "    /    " + save.Player + "    /    " + save.Core + " core, " + save.Reserve.Count + " in reserve";
                mode.Text = save.ActiveSide != 0 ? "OPPONENT TURN" : save.Reserve.Count > 0 ? "RESERVES PRESENT" : "NO UNDEPLOYED UNITS";
                mode.ForeColor = save.Reserve.Count > 0 && save.ActiveSide == 0 ? Green : Gold;
                switching = true;
                query.Clear();
                factionFilter.SelectedIndex = 0;
                classFilter.SelectedIndex = 0;
                quantity.Value = 1;
                xp.Value = 0;
                xp.Maximum = save.XpLimit;
                fit.Checked = false;
                units.SelectedNode = null;
                switching = false;
                added.Clear();
                UpdateQueue();
                Filter();
            }
            catch (Exception e)
            {
                switching = false;
                Info("Could not open " + Path.GetFileName(path) + ".\n\n" + e.Message);
            }
        }

        void Write()
        {
            if (save == null || added.Count == 0)
                return;
            int revivals = added.Count(a => a.Revival != null);
            string parent = Path.GetDirectoryName(source), stem = Path.GetFileNameWithoutExtension(source) + (revivals == added.Count ? " - Revived" : " - Reinforced");
            string name = stem + ".whsav";
            for (int n = 2; File.Exists(Path.Combine(parent, name)); n++)
                name = stem + " " + n + ".whsav";
            using (var d = new SaveFileDialog
            {
                Title = "Create a new campaign save",
                Filter = "Armageddon save (*.whsav)|*.whsav",
                InitialDirectory = parent,
                FileName = name,
                DefaultExt = "whsav",
                AddExtension = true,
                OverwritePrompt = false,
                RestoreDirectory = true
            }

            )
            {
                if (d.ShowDialog(this) != DialogResult.OK)
                    return;
                if (File.Exists(d.FileName))
                {
                    Info("That file already exists. Choose a new name to keep existing saves intact.");
                    return;
                }

                try
                {
                    int count = added.Count;
                    save.SaveNew(d.FileName, added, fit.Checked);
                    added.Clear();
                    RefreshFiles(d.FileName);
                    Info("Created " + Path.GetFileName(d.FileName) + ".\n\nRevived units   " + revivals + "\nNew units   " + (count - revivals) + "\n\nUse Load Game to open that copy. The editor has switched to the new file.");
                }
                catch (Exception ex)
                {
                    Info("Could not save the new copy.\n\n" + ex.Message);
                }
            }
        }
    }
}
