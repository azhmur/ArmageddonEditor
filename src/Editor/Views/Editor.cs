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
        Dictionary<int, UnitType> types;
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
        ComboBox saves, factionFilter, classFilter, heavyTarget, transport;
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
        public Editor(Dictionary<int, UnitType> catalog, string initial)
        {
            types = catalog;
            Icon = Icon.ExtractAssociatedIcon(typeof(Editor).Assembly.Location);
            Text = "Armageddon  |  Campaign Save Editor";
            Font = UiFont(10);
            BackColor = Ink;
            ForeColor = White;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1056, 656);
            MinimumSize = new Size(990, 650);
            DoubleBuffered = true;
            BuildHeader();
            var left = Put(this, new Panel { BackColor = PanelColor }, 20, 101, 392, 395);
            var right = Put(this, new Panel { BackColor = PanelColor }, 424, 101, 612, 395);
            var bottom = Put(this, new Panel { BackColor = PanelColor }, 20, 508, 536, 134);
            var actions = Put(this, new Panel { BackColor = PanelColor }, 568, 508, 468, 134);
            BuildCatalog(left);
            BuildSelection(right);
            BuildPending(bottom);
            BuildSaveActions(actions);
            Action arrange = () =>
            {
                int w = ClientSize.Width, h = ClientSize.Height;
                if (w < 965 || h < 600)
                    return;
                int side = Math.Max(345, Math.Min(545, (w - 52) * 37 / 100));
                int footer = 134 + Math.Min(205, Math.Max(0, (h - 800) / 90) * 41);
                int body = h - 101 - 12 - 14 - footer;
                int controls = Math.Max(468, (w - 52) * 46 / 100);
                left.SetBounds(20, 101, side, body);
                right.SetBounds(side + 32, 101, w - 52 - side, body);
                bottom.SetBounds(20, 113 + body, w - 52 - controls, footer);
                actions.SetBounds(w - 20 - controls, 113 + body, controls, footer);
            };
            ClientSizeChanged += (s, e) => arrange();
            var area = Screen.FromControl(this).WorkingArea;
            ClientSize = new Size(Math.Min(1220, area.Width - 40), Math.Min(766, area.Height - 62));
            arrange();
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.F)
                {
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
                        ShowCatalogStats();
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
