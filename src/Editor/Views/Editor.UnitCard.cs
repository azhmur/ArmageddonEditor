using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor
    {
        // Render the selected catalog entry in one buffered surface so that arrow
        // navigation never mixes the last portrait with the next unit's numbers.
        sealed class UnitCard : Control
        {
            readonly Font small = UiFont(9), heading = UiFont(10, true), big = UiFont(15, true), compact = UiFont(12, true), value = UiFont(12, true), caption = UiFont(9, true);
            internal UnitType Current { get; private set; }

            Image portrait;
            AttackEstimate estimate;
            string lightBonus, heavyBonus;
            internal string AttackHint { get; private set; }
            bool noMatches;
            public UnitCard()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                BackColor = PanelColor;
                ForeColor = White;
                AccessibleRole = AccessibleRole.Grouping;
            }

            public void Display(UnitType t, bool empty, int xp = 0)
            {
                estimate = t?.Attack.AtXp(xp);
                var baseline = t?.Attack.AtXp(0);
                lightBonus = estimate == null ? null : DamageBonus(estimate.Light, baseline.Light);
                heavyBonus = estimate == null ? null : DamageBonus(estimate.Heavy, baseline.Heavy);
                AttackHint = estimate == null ? null : estimate.Description +
                    $"\n\nXP contribution in HP compared with 0 XP" +
                    $"\nL   {DamageHint(baseline.LightText, lightBonus)}" +
                    $"\nH   {DamageHint(baseline.HeavyText, heavyBonus)}";
                if (t != Current)
                {
                    if (portrait != null)
                        portrait.Dispose();
                    portrait = null;
                    Current = t;
                    if (t != null && File.Exists(t.Image))
                        try
                        {
                            using (var source = Image.FromFile(t.Image))
                                portrait = new Bitmap(source);
                        }
                        catch (ArgumentException)
                        {
                        }
                        catch (IOException)
                        {
                        }
                }

                noMatches = empty;
                Cursor = t == null ? Cursors.Default : Cursors.Hand;
                AccessibleName = t == null ? "Unit stats" : t.Full;
                AccessibleDescription = t == null ? "" : string.Format("{0} models, {1} HP each, defense {2}, initiative {3}, movement {4}, spotting {5}, melee {6}, ranged {7}, cost {8}. {9}. {10}", t.Size, t.Hp, t.Defense, t.Initiative, t.Movement, t.Sight, t.Melee, t.Ranged, t.Cost, t.Traits, t.Weapons);
                if (t != null)
                    AccessibleDescription += ". " + AttackHint;
                Invalidate();
            }

            static string DamageBonus(double total, double baseline)
            {
                if (double.IsNaN(total) || double.IsNaN(baseline))
                    return null;
                double delta = total - baseline;
                if (Math.Abs(delta) < 1e-9)
                    return "0.0";
                string amount = Math.Abs(delta) < 0.05 ? "<0.1" :
                    Math.Abs(delta).ToString("0.0", CultureInfo.InvariantCulture);
                return (delta > 0 ? "+" : "−") + amount;
            }

            static string WithDamageBonus(string total, string bonus) =>
                bonus == null || bonus == "0.0" ? total : $"{total} ({bonus})";

            static string DamageHint(string baseline, string bonus) =>
                bonus == null ? "Damage estimate unavailable" : $"{baseline} base, {bonus} from XP";

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    if (portrait != null)
                        portrait.Dispose();
                    foreach (var font in new[]
                    {
                        small,
                        heading,
                        big,
                        compact,
                        value,
                        caption
                    }

                    )
                        font.Dispose();
                }

                base.Dispose(disposing);
            }

            const TextFormatFlags Center = TextFormatFlags.HorizontalCenter;
            const TextFormatFlags RightAlign = TextFormatFlags.Right;
            static void Print(Graphics g, string s, Font font, Color color, int x, int y, int width, int height, TextFormatFlags align = TextFormatFlags.Left)
            {
                TextRenderer.DrawText(g, s ?? "—", font, new Rectangle(x, y, width, height), color, align | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }

            static void Fill(Graphics g, Color color, int x, int y, int width, int height)
            {
                using (var brush = new SolidBrush(color))
                    g.FillRectangle(brush, x, y, width, height);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                var t = Current;
                int w = Width - 28, h = Height;
                if (w < 480 || h < 225)
                    return;
                if (t == null)
                {
                    Print(g, noMatches ? "No matches" : "Select a unit", big, White, 14, h / 2 - 40, w, 34, Center);
                    Print(g, noMatches ? "Try a different search or clear the filters." : "Expand a faction and class to view unit stats.", Font, Muted, 14, h / 2, w, 30, Center);
                    return;
                }

                bool dense = h < 350;
                int margin = dense ? 9 : 15;
                int row = Math.Min(42, Math.Max(22, (h - 145) / 7));
                int table = h - 5 * row - 5;
                int traitH = dense ? 25 : 34;
                int hero = table - traitH - margin;
                int header = Math.Min(74, Math.Max(45, hero / 3));
                int cellHeight = (hero - header) / 2;
                var bonus = estimate.Bonus;
                var numberFont = bonus.Rank > 0 || cellHeight < 43 ? heading : value;
                var labels = new[]
                {
                    "Models",
                    "HP each",
                    "Defense",
                    "Initiative",
                    "vs Light",
                    "Movement",
                    "Spotting",
                    "Melee acc.",
                    "Ranged acc.",
                    "vs Heavy"
                };
                var numbers = new[]
                {
                    t.Size.ToString(),
                    t.Hp.ToString(),
                    Experience.Value(t.Defense, bonus.Defense),
                    Experience.Value(t.Initiative, bonus.Initiative),
                    estimate.LightText,
                    t.Movement,
                    t.Sight,
                    Experience.Value(t.Melee, bonus.Accuracy),
                    Experience.Value(t.Ranged, bonus.Accuracy),
                    estimate.HeavyText
                };
                numbers[4] = WithDamageBonus(numbers[4], lightBonus);
                numbers[9] = WithDamageBonus(numbers[9], heavyBonus);

                const int columns = 5;
                var minimum = new int[columns];
                for (int k = 0; k < numbers.Length; k++)
                {
                    int labelWidth = TextRenderer.MeasureText(g, labels[k], small, Size.Empty, TextFormatFlags.NoPadding).Width + 7;
                    int numberWidth = TextRenderer.MeasureText(g, numbers[k], numberFont, Size.Empty, TextFormatFlags.NoPadding).Width + 8;
                    int column = k % columns;
                    minimum[column] = Math.Max(minimum[column], Math.Max(labelWidth, numberWidth));
                }

                int gridMinimum = minimum.Sum();
                int spaceWithNoArt = w - 14;
                int artWidth = Math.Min(Math.Min(w / 4, hero), Math.Max(0, spaceWithNoArt - gridMinimum));
                int x = 14 + artWidth + 14, space = Width - x - 14;
                Fill(g, Ink, 14, margin, artWidth, hero);
                if (portrait != null && artWidth > 4 && hero > 4)
                {
                    float scale = Math.Min((artWidth - 4f) / portrait.Width, (hero - 4f) / portrait.Height);
                    int pw = (int)(scale * portrait.Width), ph = (int)(scale * portrait.Height);
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(portrait, 14 + (artWidth - pw) / 2, margin + (hero - ph) / 2, pw, ph);
                }

                string kind = t.FactionName + "   /   " + UnitType.Classes[t.Class] + "   /   #" + t.Id;
                if (bonus.Rank > 0)
                    kind = "Rank " + bonus.Rank + "   /   " + kind;
                Print(g, kind, caption, Gold, x, margin, space - 106, header * 2 / 5);
                Print(g, "Cost  " + t.Cost, heading, Green, x + space - 108, margin, 108, header * 2 / 5, RightAlign);
                var title = TextRenderer.MeasureText(t.Name, big).Width <= space ? big :
                    TextRenderer.MeasureText(t.Name, compact).Width <= space ? compact : heading;
                Print(g, t.Name, title, White, x, margin + header * 2 / 5, space, header - header * 2 / 5);
                int gridY = margin + header;
                var edges = new int[columns + 1];
                int extraSpace = space - gridMinimum;
                int used = 0;
                for (int column = 0; column < columns; column++)
                {
                    used += minimum[column];
                    // Keep the measured widths and share the rest between columns.
                    // At extreme scaling, compress proportionally and retain the full hover hint.
                    edges[column + 1] = extraSpace >= 0
                        ? used + extraSpace * (column + 1) / columns
                        : (int)((long)used * space / gridMinimum);
                }
                for (int k = 0; k < numbers.Length; k++)
                {
                    int column = k % columns;
                    int cx = x + edges[column], cy = gridY + (k / columns) * cellHeight;
                    int cw = edges[column + 1] - edges[column];
                    int labelH = cellHeight * 45 / 100;
                    Fill(g, Field, cx, cy, cw - 3, cellHeight - 3);
                    Print(g, labels[k], small, Muted, cx + 4, cy + 1, cw - 7, labelH);
                    bool boosted = numbers[k].Contains("(+") || numbers[k].Contains("(−");
                    Print(g, numbers[k], numberFont, k == 9 ? Color.LightSkyBlue : boosted || k == 4 || k >= 7 ? Green : White,
                        cx + 5, cy + labelH - 1, cw - 8, cellHeight - labelH - 2);
                }

                int traitsY = table - traitH;
                Print(g, "Traits", caption, Gold, 14, traitsY, 48, traitH);
                Print(g, string.IsNullOrEmpty(t.Traits) ? "None" : t.Traits, small, White, 62, traitsY, w - 215, traitH);
                Print(g, t.MovementType + (t.Special ? "   /   Special" : ""), small, Muted, 14 + w - 165, traitsY, 165, traitH, RightAlign);
                bool wide = w >= 690;
                var labelsW = new[]
                {
                    "Weapon",
                    "Range",
                    "Strength",
                    "Piercing",
                    "Shots",
                    "Accuracy",
                    "Per hex",
                    "Ammo",
                    "Traits"
                };
                int extra = Math.Max(0, w - (wide ? 690 : 530));
                int[] widths = wide ? new[]
                {
                    184 + extra * 2 / 3,
                    52,
                    66,
                    62,
                    48,
                    68,
                    58,
                    50,
                    102 + extra - extra * 2 / 3
                }

                : new[]
                {
                    154 + extra * 2 / 3,
                    48,
                    62,
                    58,
                    44,
                    65,
                    0,
                    0,
                    99 + extra - extra * 2 / 3
                };
                int available = t.Armament.Length;
                for (int line = -1; line < Math.Max(1, available); line++)
                {
                    int y = table + row * (line + 1), col = 14;
                    bool head = line < 0;
                    Fill(g, head ? Field : line % 2 == 0 ? Ink : Color.FromArgb(23, 32, 39), 14, y, w, row);
                    if (!head && available == 0)
                    {
                        Print(g, "No weapons", small, Muted, 24, y, w - 20, row);
                        break;
                    }

                    var weapon = head ? null : t.Armament[line];
                    var cells = head ? labelsW : new[]
                    {
                        weapon.Name,
                        weapon.Range,
                        Experience.Value(weapon.Strength, bonus.Attack),
                        weapon.Piercing,
                        weapon.Shots,
                        weapon.Accuracy,
                        weapon.PerHex,
                        weapon.Ammo,
                        string.IsNullOrEmpty(weapon.Traits) ? "—" : weapon.Traits
                    };
                    for (int k = 0; k < widths.Length; k++)
                    {
                        int cw = widths[k];
                        if (cw == 0)
                            continue;
                        bool edge = k == 0 || k == widths.Length - 1;
                        int pad = edge ? 7 : 1;
                        Print(g, cells[k], head ? caption : small, head ? Muted : k == 2 ? Green : White, col + pad, y, cw - 2 * pad, row, edge ? TextFormatFlags.Left : Center);
                        col += cw;
                    }
                }

                Fill(g, Field, 14, h - 1, w, 1);
            }
        }
    }
}
