using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                string root = GamePaths.FindGame();
                Dictionary<int, UnitType> catalog = null;
                string error = null;
                if (root != null)
                {
                    try { catalog = UnitCatalog.Load(root); }
                    catch (Exception ex) { error = "Could not load the last game folder. " + ex.Message; }
                }
                if (catalog == null)
                {
                    using (var dialog = new GameFolderDialog(root, null, error))
                    {
                        if (dialog.ShowDialog() != DialogResult.OK)
                            return 0;
                        root = dialog.Root;
                        catalog = dialog.Catalog;
                    }
                }
                Application.Run(new Editor(catalog, args.FirstOrDefault()) { GameRoot = root });
                return 0;
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, "Armageddon Campaign Editor", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
