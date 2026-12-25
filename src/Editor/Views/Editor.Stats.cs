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
        internal sealed class Profile
        {
            public UnitType Type, Transport;
            public int Xp;
            public string Title, Context;
        }

        static string SavedName(Entry r, string full)
        {
            return r.DisplayName(full);
        }

        Profile RosterProfile(Entry r, int? previewXp = null)
        {
            UnitType t, tr;
            types.TryGetValue(r.Id, out t);
            types.TryGetValue(r.Transport, out tr);
            var change = added.FirstOrDefault(a => a.Swap?.Source == r);
            int experience = previewXp ?? change?.Xp ?? r.Xp;
            if (change != null)
            {
                t = change.Type;
                tr = change.Transport;
            }
            string name = t == null ? "Unknown unit #" + r.Id : t.Full;
            return new Profile
            {
                Type = t,
                Xp = experience,
                Transport = tr,
                Title = SavedName(r, name),
                Context = string.Join("     /     ", new[] { change != null ? "Pending" : save.Lost.Contains(r) ? "Lost" : r.X < 0 ? "Reserve" : "Deployed", r.Auxiliary ? "Auxiliary" : "Core", "Strength " + (change?.Swap.Strength ?? r.Strength) + " of " + (change?.Swap.MaxStrength ?? r.Max), "Morale " + r.Morale, experience + " XP", tr == null ? "No transport" : tr.Name })
            };
        }

        void ShowPendingStats()
        {
            if (queue.SelectedIndex < 0)
                return;
            if (queue.SelectedItem is MissionSettings)
            {
                ShowMission();
                return;
            }
            var profiles = added.Select(a =>
            {
                var swap = a.Swap;
                string state = swap?.XpOnly == true ? $"XP edit     /     {swap.Source.Xp} → {a.Xp}" : swap != null
                    ? "Replacement     /     Strength " + swap.Strength + " of " + swap.MaxStrength + "     /     Morale " + swap.Source.Morale
                    : (a.Revival == null ? "Pending" : "Pending revival") + "     /     Full strength     /     Morale 100";
                return new Profile
                {
                    Type = a.Type,
                    Xp = a.Xp,
                    Transport = a.Transport,
                    Title = swap != null ? a.DisplayName : a.Revival?.DisplayName(a.Type.Full) ?? a.Type.Full,
                    Context = state + "     /     " + a.Xp + " XP     /     " + (a.Transport?.Name ?? "No transport")
                };
            }).ToList();
            queue.SelectedIndex = ShowStats(this, profiles, queue.SelectedIndex);
        }

        void ShowCatalogStats()
        {
            if (SelectedType == null)
                return;
            int start = leaves.IndexOf(units.SelectedNode);
            var profiles = leaves.Select(n => (UnitType)n.Tag).Select(t => new Profile { Type = t, Title = t.Full, Xp = (int)xp.Value, Context = $"Catalog     /     Full strength     /     {xp.Value} XP" }).ToList();
            var selected = profiles[start];
            selected.Transport = transport.SelectedItem as UnitType;
            if (selected.Transport != null)
                selected.Context += "     /     " + selected.Transport.Name;
            int index = ShowStats(this, profiles, start);
            if (index != start)
            {
                units.SelectedNode = leaves[index];
                leaves[index].EnsureVisible();
            }
        }

        // This view only reads a profile. Switching to the carrier never changes the
        // parent unit's equipment, and the saved status always belongs to that unit.
        int ShowStats(Form owner, List<Profile> rows, int index)
        {
            using (var f = new Form
            {
                Text = "Unit stats",
                BackColor = Ink,
                ForeColor = White,
                Font = Font,
                AutoScaleMode = AutoScaleMode.None,
                ClientSize = new Size(948, 578),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                KeyPreview = true
            }

            )
            using (var tips = new ToolTip
            {
                AutoPopDelay = 10000
            }

            )
            {
                var category = MakeLabel(f, "", 18, 10, 690, 24, Gold, 9, true);
                var title = MakeLabel(f, "", 17, 34, 900, 40, White, 15, true);
                var context = MakeLabel(f, "", 19, 77, 906, 25, Green, 10, true);
                var picture = Put(f, new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BackColor = PanelColor }, 21, 114, 186, 162);
                var basePanel = Put(f, new Panel { BackColor = PanelColor }, 217, 114, 710, 162);
                var captions = new[]
                {
                    "Models",
                    "HP per model",
                    "Defense",
                    "Initiative",
                    "Movement",
                    "Spotting",
                    "Melee accuracy",
                    "Ranged accuracy",
                    "Movement type",
                    "Unit cost"
                };
                var numbers = new Label[captions.Length];
                for (int k = 0; k < captions.Length; k++)
                {
                    int x = 11 + 140 * (k % 5), y = 7 + 57 * (k / 5);
                    MakeLabel(basePanel, captions[k], x, y, 138, 19, Muted, 9);
                    numbers[k] = MakeLabel(basePanel, "", x, y + 17, 138, 30, White, 12, true);
                }

                MakeLabel(basePanel, "Traits", 11, 122, 55, 28, Gold, 9, true);
                var traits = MakeLabel(basePanel, "", 69, 122, 624, 28, White, 10);
                MakeLabel(f, "WEAPONS", 18, 285, 220, 25, Gold, 10, true);
                var explanation = MakeLabel(f, "Base values before experience, terrain or combat modifiers", 240, 285, 690, 25, Muted, 9);
                explanation.TextAlign = ContentAlignment.MiddleRight;
                var headers = new[]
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
                var widths = new[]
                {
                    218,
                    73,
                    78,
                    77,
                    60,
                    82,
                    70,
                    55,
                    193
                };
                var cells = new Label[4, headers.Length];
                var notes = new[]
                {
                    "Game weapon name. Hover for the weapon ID.",
                    "Minimum and maximum range in hexes. Zero is melee.",
                    "Weapon strength",
                    "Armour piercing",
                    "Shots per attack",
                    "Base weapon accuracy",
                    "Accuracy modifier per hex",
                    "Ammunition in the weapon data",
                    "Weapon traits"
                };
                for (int line = -1; line < 4; line++)
                {
                    int x = 21;
                    for (int k = 0; k < headers.Length; k++)
                    {
                        bool head = line < 0;
                        var cell = MakeLabel(f, head ? headers[k] : "", x, head ? 316 : 344 + line * 40, widths[k], head ? 28 : 40, head ? Muted : White, 9, head);
                        cell.BackColor = head ? Field : (line % 2 == 0 ? PanelColor : Color.FromArgb(22, 31, 39));
                        if (k == 0 || k == headers.Length - 1)
                            cell.Padding = new Padding(7, 0, 2, 0);
                        else
                            cell.TextAlign = ContentAlignment.MiddleCenter;
                        if (head)
                            tips.SetToolTip(cell, notes[k]);
                        else
                            cells[line, k] = cell;
                        x += widths[k];
                    }
                }

                var position = MakeLabel(f, "", 19, 525, 182, 32, Muted, 10, true);
                bool carrier = false;
                Action refresh = null;
                var toggle = MakeButton(f, "Transport stats", 748, 8, 179, 30, () =>
                {
                    carrier = !carrier;
                    refresh();
                });
                var previous = MakeButton(f, "‹  Previous", 250, 522, 143, 37, () =>
                {
                    index--;
                    carrier = false;
                    refresh();
                });
                var next = MakeButton(f, "Next  ›", 405, 522, 143, 37, () =>
                {
                    index++;
                    carrier = false;
                    refresh();
                });
                var close = MakeButton(f, "Close", 779, 522, 148, 37, () => f.Close(), true);
                f.CancelButton = close;
                f.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.PageUp)
                    {
                        previous.PerformClick();
                        e.SuppressKeyPress = true;
                    }

                    if (e.KeyCode == Keys.PageDown)
                    {
                        next.PerformClick();
                        e.SuppressKeyPress = true;
                    }
                };
                tips.SetToolTip(previous, "Previous unit (Page Up)");
                tips.SetToolTip(next, "Next unit (Page Down)");
                refresh = () =>
                {
                    var row = rows[index];
                    var t = carrier ? row.Transport : row.Type;
                    position.Text = "Unit " + (index + 1) + " of " + rows.Count;
                    previous.Enabled = index > 0;
                    next.Enabled = index + 1 < rows.Count;
                    toggle.Visible = row.Transport != null;
                    toggle.Text = carrier ? "Back to unit" : "Transport stats";
                    title.Text = carrier ? t.Full : row.Title;
                    context.Text = carrier ? "Transport for " + row.Title : row.Context;
                    var estimate = t?.Attack.AtXp(row.Xp);
                    var bonus = estimate?.Bonus;
                    category.Text = t == null ? "UNIT UNAVAILABLE" : $"{t.FactionName}  /  {UnitType.Classes[t.Class]}  /  #{t.Id}" +
                        $"    •    HP vs {estimate.LightTarget?.Name ?? "Light"} {estimate.LightText}   /   {estimate.HeavyTarget?.Name ?? "Heavy"} {estimate.HeavyText}";
                    tips.SetToolTip(category, estimate?.Description ?? "");
                    explanation.Text = bonus == null ? "" : $"Rank {bonus.Rank}   /   {row.Xp} XP    •    Values include XP bonuses in parentheses. Accuracy caps at 100%.";
                    var old = picture.Image;
                    picture.Image = null;
                    if (old != null)
                        old.Dispose();
                    if (t != null && File.Exists(t.Image))
                        try
                        {
                            using (var image = Image.FromFile(t.Image))
                                picture.Image = new Bitmap(image);
                        }
                        catch (ArgumentException)
                        {
                        }
                        catch (IOException)
                        {
                        }

                    var values = t == null ? null : new[]
                    {
                        t.Size.ToString(),
                        t.Hp.ToString(),
                        Experience.Value(t.Defense, bonus.Defense),
                        Experience.Value(t.Initiative, bonus.Initiative),
                        t.Movement,
                        t.Sight,
                        Experience.Value(t.Melee, bonus.Accuracy),
                        Experience.Value(t.Ranged, bonus.Accuracy),
                        t.MovementType,
                        t.Cost.ToString()
                    };
                    for (int k = 0; k < numbers.Length; k++)
                        numbers[k].Text = values == null ? "—" : values[k];
                    traits.Text = t == null ? "Unit type missing from the installed catalog" : string.IsNullOrEmpty(t.Traits) ? "None" : t.Traits;
                    for (int i = 0; i < 4; i++)
                    {
                        var w = t != null && i < t.Armament.Length ? t.Armament[i] : null;
                        var fields = w == null ? null : new[]
                        {
                            w.Name,
                            w.Range,
                            Experience.Value(w.Strength, bonus.Attack),
                            w.Piercing,
                            w.Shots,
                            w.Accuracy,
                            w.PerHex,
                            w.Ammo,
                            string.IsNullOrEmpty(w.Traits) ? "—" : w.Traits
                        };
                        for (int k = 0; k < headers.Length; k++)
                        {
                            var c = cells[i, k];
                            c.Text = fields == null ? (i == 0 && k == 0 && t != null ? "No weapons" : "") : fields[k] ?? "—";
                            tips.SetToolTip(c, k == 0 && w != null ? w.Id : notes[k]);
                        }
                    }
                };
                refresh();
                try
                {
                    f.ShowDialog(owner);
                }
                finally
                {
                    if (picture.Image != null)
                        picture.Image.Dispose();
                }

                return index;
            }
        }
    }
}
