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

        ComboBox MakeCombo(Control p, int x, int y, int w)
        {
            var c = Put(p, new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = White, IntegralHeight = false, DropDownHeight = 320, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 20 }, x, y, w, 28);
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

        static string LabelFor(UnitType t)
        {
            return t.Full + "   ·   " + UnitType.Factions[t.Faction] + "   ·   " + UnitType.Classes[t.Class];
        }
    }
}
