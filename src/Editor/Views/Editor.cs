using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor : Form
    {
        static readonly Color Ink = Color.FromArgb(17, 24, 30), PanelColor = Color.FromArgb(28, 38, 46), Field = Color.FromArgb(38, 52, 61), White = Color.FromArgb(242, 243, 236), Muted = Color.FromArgb(177, 196, 201), Gold = Color.FromArgb(241, 193, 110), Green = Color.FromArgb(114, 222, 182);
        UnitCatalog types;
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string GameRoot { get; set; }
        readonly List<Addition> added = new List<Addition>();
        readonly List<string> paths = new List<string>();
        Campaign save;
        MissionSettings pendingMission;
        MissionSettings Mission => pendingMission ?? save?.Mission;
        bool HasPending => pendingMission != null || added.Count != 0;
        Button editMission;
        Label prestige;
        string source;
        bool switching;
        ComboBox saves, factionFilter, classFilter, lightTarget, heavyTarget, transport;
        TextBox query;
        Label summary, mode, total, pending, limit, warning, sourceTitle;
        Button add, write, remove, clear, viewStats, lostUnits, collapse;
        ListBox queue;
        TreeView units;
        readonly List<TreeNode> leaves = new List<TreeNode>();
        UnitCard card;
        NumericUpDown quantity, xp;
        CheckBox fit;
        readonly ToolTip hints = new ToolTip
        {
            AutoPopDelay = 12000
        };
        internal static Rectangle InitialBounds(Rectangle area)
        {
            // Outer dimensions include the title bar and borders. Leave 8 px
            // on each side of a 1900 x 1080 display with a 48 px taskbar.
            int width = Math.Min(1884, area.Width - 16);
            int height = Math.Min(1016, area.Height - 16);
            return new Rectangle(area.Left + (area.Width - width) / 2,
                area.Top + (area.Height - height) / 2, width, height);
        }

        public Editor(UnitCatalog catalog, string initial)
        {
            types = catalog;
            Icon = Icon.ExtractAssociatedIcon(typeof(Editor).Assembly.Location);
            UpdateWindowTitle();
            Font = UiFont(10);
            BackColor = Ink;
            ForeColor = White;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(1056, 656);
            MinimumSize = new Size(990, 650);
            DoubleBuffered = true;
            BuildHeader();
            browser = UnitSplit(this, "Lists and stats", 1508, 884, 336, 568);
            lists = UnitSplit(browser.Panel1, "Roster and catalog", 884, 480, 280, 336);
            lists.Dock = DockStyle.Fill;
            var bottom = Put(this, new Panel { BackColor = PanelColor }, 20, 508, 536, 134);
            var actions = Put(this, new Panel { BackColor = PanelColor }, 568, 508, 468, 134);
            BuildRoster(lists.Panel1);
            BuildCatalog(lists.Panel2);
            BuildSelection(browser.Panel2);
            BuildPending(bottom);
            BuildSaveActions(actions);
            Action arrange = () =>
            {
                int w = ClientSize.Width, h = ClientSize.Height;
                if (w < 965 || h < 600)
                    return;
                int footer = 134 + Math.Min(205, Math.Max(0, (h - 800) / 90) * 41);
                int body = h - 101 - 12 - 14 - footer;
                int controls = Math.Max(468, (w - 52) * 46 / 100);
                ArrangeBrowser(w - 40, body);
                bottom.SetBounds(20, 113 + body, w - 52 - controls, footer);
                actions.SetBounds(w - 20 - controls, 113 + body, controls, footer);
            };
            ClientSizeChanged += (s, e) => arrange();
            Bounds = InitialBounds(Screen.FromPoint(Cursor.Position).WorkingArea);
            arrange();
            browser.SplitterMoved += (s, e) =>
            {
                if (!arranging && !compactLayout && !hideRoster)
                    listShare = (double)browser.SplitterDistance / (browser.Width - browser.SplitterWidth);
            };
            lists.SplitterMoved += (s, e) =>
            {
                if (!arranging && !compactLayout && !hideRoster)
                    rosterShare = (double)lists.SplitterDistance / (lists.Width - lists.SplitterWidth);
            };
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.F)
                {
                    if (lists.Panel2Collapsed)
                        ShowList(false);
                    query.Focus();
                    query.SelectAll();
                    e.SuppressKeyPress = true;
                }

                if (e.KeyCode == Keys.F2)
                {
                    e.SuppressKeyPress = true;
                    if (queue.Focused)
                        ShowPendingStats();
                    else
                        ShowActiveStats();
                }
            };
            FormClosing += (s, e) =>
            {
                if (e.CloseReason == CloseReason.UserClosing && !CanDiscard())
                    e.Cancel = true;
            };
            AllowDrop = true;
            DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effect = DragDropEffects.Copy;
            };
            DragDrop += (s, e) =>
            {
                var pathsDropped = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (pathsDropped != null && pathsDropped.Length == 1)
                    LoadPath(pathsDropped[0]);
            };
            Filter();
            UpdateQueue();
            RefreshFiles(initial);
        }

        bool CanDiscard()
        {
            return !HasPending || MessageBox.Show(this, "Discard all pending changes?", "Unsaved changes", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }
    }
}
