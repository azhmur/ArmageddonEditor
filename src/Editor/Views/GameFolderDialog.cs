using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed class GameFolderDialog : Form
    {
        readonly TextBox path;
        readonly Label status;
        readonly string current;
        readonly Func<bool> canSwitch;
        string detected;

        public string Root { get; private set; }
        public UnitCatalog Catalog { get; private set; }

        public GameFolderDialog(string current, Func<bool> canSwitch = null, string error = null)
        {
            this.current = current;
            this.canSwitch = canSwitch;
            Text = "Game folder";
            BackColor = Color.FromArgb(28, 38, 46);
            ForeColor = Color.WhiteSmoke;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(644, 238);
            MinimizeBox = MaximizeBox = false;
            Controls.Add(new Label
            {
                Text = "Warhammer 40,000 Armageddon", Font = new Font(Font, FontStyle.Bold),
                ForeColor = Color.FromArgb(241, 193, 110), Bounds = new Rectangle(18, 14, 600, 24)
            });
            Controls.Add(new Label
            {
                Text = @"Choose the installation folder containing data\unittypes.whdat.",
                Bounds = new Rectangle(18, 44, 600, 24)
            });
            path = new TextBox
            {
                Text = current ?? "", AccessibleName = "Game root folder",
                Bounds = new Rectangle(20, 80, 489, 28),
                BackColor = Color.FromArgb(38, 52, 61), ForeColor = ForeColor, BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(path);
            status = new Label
            {
                Bounds = new Rectangle(18, 119, 606, 56), AutoEllipsis = true, UseMnemonic = false
            };
            Controls.Add(status);
            path.TextChanged += (s, e) => { detected = null; ShowMessage(); };
            ShowMessage(error);
            AddButton("Browse…", 518, 76, 106, Browse);
            AddButton("Detect Steam", 20, 185, 152, Detect);
            AddButton("Find MegaMod", 180, 185, 155, () =>
            {
                var mod = GamePaths.FindMegaMod();
                if (mod == null)
                {
                    ShowMessage("MegaMod was not found under Games. Browse or paste the installation path.");
                    return;
                }
                path.Text = mod;
                detected = null;
                status.Text = "Choose Use folder to load the MegaMod catalog and Community saves.";
            });
            CancelButton = AddButton("Cancel", 353, 185, 112, Close);
            var apply = AddButton("Use folder", 475, 185, 149, Apply);
            apply.BackColor = Color.FromArgb(241, 193, 110);
            apply.ForeColor = BackColor;
            AcceptButton = apply;
        }

        Button AddButton(string text, int x, int y, int width, Action action)
        {
            var button = new Button
            {
                Text = text, Bounds = new Rectangle(x, y, width, 34),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(48, 65, 75)
            };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (s, e) => action();
            Controls.Add(button);
            return button;
        }

        void ShowMessage(string error = null)
        {
            status.ForeColor = error == null ? Color.FromArgb(177, 196, 201) : Color.FromArgb(255, 183, 121);
            status.Text = error ?? "Paste a path or browse to your game. The editor remembers this folder for future launches.";
        }

        void Browse()
        {
            using (var picker = new FolderBrowserDialog
            {
                Description = "Choose the Armageddon installation folder",
                ShowNewFolderButton = false,
                SelectedPath = Directory.Exists(path.Text) ? path.Text : ""
            })
                if (picker.ShowDialog(this) == DialogResult.OK)
                    path.Text = picker.SelectedPath;
        }

        void Detect()
        {
            var steam = GamePaths.FindSteamGame();
            if (steam == null)
            {
                ShowMessage("No Steam installation found. Browse or paste a game folder.");
                return;
            }
            path.Text = steam;
            detected = steam;
            ShowMessage();
            status.Text = "Choose Use folder to return to automatic Steam detection.";
        }

        void Apply()
        {
            try
            {
                string input = Environment.ExpandEnvironmentVariables(path.Text.Trim().Trim('"'));
                if (string.IsNullOrWhiteSpace(input) || !Directory.Exists(input))
                    throw new InvalidDataException("Choose an existing installation folder.");
                string root = new DirectoryInfo(input).FullName;
                if (!File.Exists(Path.Combine(root, "data", "unittypes.whdat")))
                    throw new InvalidDataException(@"Missing data\unittypes.whdat. Choose the game folder one level above data.");

                var catalog = UnitCatalog.Load(root);
                if (!string.Equals(current, root, StringComparison.OrdinalIgnoreCase) &&
                    canSwitch != null && !canSwitch())
                    return;
                GamePaths.Remember(detected == null ? root : null);
                Root = root;
                Catalog = catalog;
                DialogResult = DialogResult.OK;
            }
            catch (Exception e)
            {
                ShowMessage("Could not use this folder. " + e.Message);
            }
        }
    }
}
