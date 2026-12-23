using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                string root = GamePaths.FindGame();
                if (root == null)
                    using (var dlg = new OpenFileDialog
                    {
                        Title = "Locate the game’s data folder and select unittypes.whdat",
                        Filter = "Game unit catalog|unittypes.whdat"
                    }

                    )
                    {
                        if (dlg.ShowDialog() != DialogResult.OK)
                            return;
                        root = Directory.GetParent(Path.GetDirectoryName(dlg.FileName)).FullName;
                    }

                Application.Run(new Editor(UnitCatalog.Load(root), args.FirstOrDefault()));
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, "Armageddon Campaign Editor", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
