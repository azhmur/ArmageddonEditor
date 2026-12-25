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
        static Font UiFont(float size, bool bold = false)
        {
            return new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
        }

        T Put<T>(Control host, T c, int x, int y, int w, int h)
            where T : Control
        {
            c.SetBounds(x, y, w, h);
            host.Controls.Add(c);
            return c;
        }

        Label MakeLabel(Control p, string s, int x, int y, int w, int h, Color c, float size = 10, bool bold = false)
        {
            return Put(p, new Label { Text = s, ForeColor = c, Font = UiFont(size, bold), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false }, x, y, w, h);
        }

        Button MakeButton(Control p, string text, int x, int y, int w, int h, Action click, bool primary = false)
        {
            var b = Put(p, new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = primary ? Gold : Field, ForeColor = primary ? Ink : White, Cursor = Cursors.Hand, Font = UiFont(10, true) }, x, y, w, h);
            b.FlatAppearance.BorderSize = 0;
            b.Click += (s, e) => click();
            return b;
        }

        SplitContainer UnitSplit(Control host, string name, int width, int left, int minLeft, int minRight)
        {
            var split = new SplitContainer
            {
                AccessibleName = name, BackColor = Ink,
                Size = new Size(width, 395), SplitterWidth = 12, SplitterDistance = left,
                Panel1MinSize = minLeft, Panel2MinSize = minRight
            };
            split.Panel1.BackColor = split.Panel2.BackColor = PanelColor;
            split.Paint += (s, e) =>
            {
                var grip = split.SplitterRectangle;
                int cx = grip.Left + grip.Width / 2, cy = grip.Height / 2;
                using (var brush = new SolidBrush(split.Focused ? Gold : Muted))
                    for (int i = -2; i <= 2; i++)
                        e.Graphics.FillEllipse(brush, cx - 2, cy + i * 8 - 2, 4, 4);
            };
            hints.SetToolTip(split, "Drag to resize the panes.");
            host.Controls.Add(split);
            return split;
        }

        SplitContainer browser, lists;
        Button toggleRoster;
        bool compactLayout, hideRoster, arranging;
        // Give the catalog room for the longest MegaMod name and keep the
        // stats card wide enough for the ammo and per-hex columns.
        double listShare = 0.603, rosterShare = 0.416;

        void ShowList(bool showRoster)
        {
            hideRoster = !showRoster;
            ArrangeBrowser(browser.Width, browser.Height);
        }

        static void SetShare(SplitContainer split, double share)
        {
            int space = split.Width - split.SplitterWidth;
            split.SplitterDistance = Math.Min(space - split.Panel2MinSize,
                Math.Max(split.Panel1MinSize, (int)(space * share)));
        }

        void ArrangeBrowser(int width, int height)
        {
            // Preserve the user's proportions when a smaller window temporarily
            // constrains a pane or switches to one list at a time.
            arranging = true;
            try
            {
                int both = lists.Panel1MinSize + lists.SplitterWidth + lists.Panel2MinSize;
                bool compact = width < both + browser.SplitterWidth + browser.Panel2MinSize;
                if (compact != compactLayout)
                    hideRoster = compact;
                compactLayout = compact;
                bool single = hideRoster || compact;
                if (single)
                {
                    browser.Panel1MinSize = lists.Panel2MinSize;
                    lists.Panel1Collapsed = hideRoster;
                    lists.Panel2Collapsed = !hideRoster;
                }
                browser.SetBounds(20, 101, width, height);
                if (!single)
                    browser.Panel1MinSize = both;
                SetShare(browser, single ? 0.43 : listShare);
                if (!single)
                {
                    lists.Panel1Collapsed = lists.Panel2Collapsed = false;
                    SetShare(lists, rosterShare);
                }
                toggleRoster.Text = hideRoster ? "Roster" : compact ? "Catalog" : "Hide list";
            }
            finally { arranging = false; }
        }

        ComboBox MakeCombo(Control p, int x, int y, int w)
        {
            var c = Put(p, new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = White, IntegralHeight = false, DropDownHeight = 320, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 20 }, x, y, w, 28);
            c.DropDown += (s, e) =>
            {
                int longest = c.Items.Cast<object>().Select(item =>
                    TextRenderer.MeasureText(c.GetItemText(item), c.Font).Width).DefaultIfEmpty().Max();
                c.DropDownWidth = Math.Min(Screen.FromControl(c).WorkingArea.Width,
                    Math.Max(c.Width, longest + SystemInformation.VerticalScrollBarWidth + 12));
            };
            c.DrawItem += (s, e) =>
            {
                if (e.Index < 0 || e.Index >= c.Items.Count)
                    return;
                bool highlight = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
                using (var brush = new SolidBrush(highlight ? Color.FromArgb(53, 78, 81) : Field))
                    e.Graphics.FillRectangle(brush, e.Bounds);
                var b = e.Bounds;
                b.X += 3;
                b.Width -= 4;
                TextRenderer.DrawText(e.Graphics, c.GetItemText(c.Items[e.Index]), c.Font, b, highlight ? Gold : White, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            };
            return c;
        }

        NumericUpDown MakeNumber(Control p, int x, int y, int w, int min, int max)
        {
            return Put(p, new NumericUpDown { Minimum = min, Maximum = max, Value = min, BackColor = Field, ForeColor = White, BorderStyle = BorderStyle.FixedSingle }, x, y, w, 28);
        }

        static string PriceText(long cost) => cost < 0 ? $"Refund {-cost} P" : $"{cost} P";

        static string LabelFor(UnitType t)
        {
            return t.Full + "   ·   " + t.FactionName + "   ·   " + UnitType.Classes[t.Class];
        }
    }
}
