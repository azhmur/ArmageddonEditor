using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Armageddon.Core;

namespace Armageddon
{
    internal sealed partial class Editor
    {
        ListBox roster;
        Label rosterTitle, rosterNote, cardSource, rosterXpLabel;
        Button rosterJson, replace, revive, reviveAll, applyXp, resetXp;
        NumericUpDown rosterXp;
        bool showingRoster, loadingRoster;
        Entry SelectedEntry => roster.SelectedItem as Entry;
        bool IsLost(Entry unit) => unit != null && save.Lost.Contains(unit);
        Addition PendingChange(Entry unit) => added.FirstOrDefault(a => a.Swap?.Source == unit || a.Revival == unit);

        void BuildRoster(Panel panel)
        {
            const AnchorStyles across = AnchorStyles.Left | AnchorStyles.Right;
            const AnchorStyles bottom = AnchorStyles.Bottom | across;
            rosterTitle = MakeLabel(panel, "ROSTER", 12, 8, 318, 24, Gold, 10, true);
            rosterTitle.Anchor = across | AnchorStyles.Top;
            rosterJson = MakeButton(panel, "Roster JSON…", 344, 6, 122, 28, () => ShowRosterJson(this));
            rosterJson.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            roster = Put(panel, new ListBox
            {
                AccessibleName = "Campaign roster", BackColor = Ink, ForeColor = White,
                DrawMode = DrawMode.OwnerDrawFixed, BorderStyle = BorderStyle.None,
                ItemHeight = 47, IntegralHeight = false
            }, 14, 42, 452, 213);
            roster.Anchor = bottom | AnchorStyles.Top;
            roster.DrawItem += DrawRosterItem;
            roster.SelectedIndexChanged += (s, e) =>
            {
                if (!loadingRoster)
                    SelectVeteran();
            };
            roster.MouseClick += (s, e) =>
            {
                if (roster.IndexFromPoint(e.Location) >= 0)
                    ShowRosterCard();
            };
            roster.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    ShowRosterCard();
                    e.SuppressKeyPress = true;
                }
            };

            rosterXpLabel = MakeLabel(panel, "XP", 12, 266, 30, 30, Gold, 9, true);
            rosterXpLabel.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            rosterXp = MakeNumber(panel, 42, 268, 64, 0, 1000);
            rosterXp.AccessibleName = "Unit XP";
            rosterXp.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            rosterXp.ValueChanged += (s, e) =>
            {
                if (!loadingRoster && SelectedEntry != null)
                    ShowRosterCard();
            };
            applyXp = MakeButton(panel, "Queue XP", 112, 266, 88, 30, QueueExperience);
            applyXp.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            resetXp = MakeButton(panel, "Reset", 206, 266, 60, 30, () => rosterXp.Value = SelectedEntry.Xp);
            resetXp.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            hints.SetToolTip(resetXp, "Restore the XP from the save. Queue the value to undo an XP change.");
            hints.SetToolTip(rosterXp, "Preview roster XP on the card. XP changes are free.");
            rosterNote = MakeLabel(panel, "", 12, 298, 456, 46, Muted, 9);
            rosterNote.Anchor = bottom;
            replace = MakeButton(panel, "Replace unit", 14, 346, 452, 35, QueueReplacement, true);
            replace.Anchor = bottom;
            reviveAll = MakeButton(panel, "Revive all eligible", 14, 266, 452, 30, ReviveRemaining);
            reviveAll.Anchor = bottom;
            revive = MakeButton(panel, "Revive unit", 14, 346, 452, 35, ToggleRevival, true);
            revive.Anchor = bottom;
        }

        void RefreshRoster()
        {
            loadingRoster = true;
            roster.BeginUpdate();
            try
            {
                if (roster.Tag != save)
                {
                    showingRoster = false;
                    roster.Items.Clear();
                    roster.Tag = save;
                    if (save != null)
                        roster.Items.AddRange(save.Reserve.Concat(save.Deployed).Concat(save.Lost).Cast<object>().ToArray());
                }
                rosterTitle.Text = "ROSTER   /   " + roster.Items.Count;
                rosterJson.Enabled = save != null;
                if (SelectedEntry != null)
                    LoadRosterXp();
            }
            finally
            {
                roster.EndUpdate();
                loadingRoster = false;
            }
            roster.Invalidate();
            if (showingRoster)
                ShowRosterCard();
            else
                UpdateRosterActions();
        }

        void DrawRosterItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= roster.Items.Count)
                return;
            var unit = (Entry)roster.Items[e.Index];
            var change = PendingChange(unit);
            bool dead = IsLost(unit), selected = (e.State & DrawItemState.Selected) != 0;
            var b = e.Bounds;
            using (var brush = new SolidBrush(selected ? Color.FromArgb(53, 78, 81) : e.Index % 2 == 0 ? Ink : Color.FromArgb(23, 32, 39)))
                e.Graphics.FillRectangle(brush, b);
            var accent = dead ? Color.Salmon : unit.X < 0 ? Green : Muted;
            if (selected || dead)
                using (var brush = new SolidBrush(selected ? Gold : accent))
                    e.Graphics.FillRectangle(brush, 0, b.Y, 3, b.Height);
            types.TryGetValue(unit.Id, out var type);
            string title = unit.DisplayName(change?.Type.Full ?? type?.Full ?? "#" + unit.Id);
            string state = dead ? "LOST" : unit.X < 0 ? "Reserve" : "Field";
            if (unit.Auxiliary)
                state += " · Aux";
            if (change != null)
                state = dead ? "Reviving" : change.Swap.XpOnly ? "XP edit" : "Replacing";
            string stats = dead ? $"Max {unit.Max}" : $"{change?.Swap?.Strength ?? unit.Strength}/{change?.Swap?.MaxStrength ?? unit.Max}   •   Morale {unit.Morale}";
            var flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
            TextRenderer.DrawText(e.Graphics, title, Font, new Rectangle(7, b.Y + 2, b.Width - 14, 21), White, flags);
            TextRenderer.DrawText(e.Graphics, state + "    " + stats, warning.Font,
                new Rectangle(7, b.Y + 23, b.Width - 83, 20), change == null ? accent : Gold, flags);
            TextRenderer.DrawText(e.Graphics, (change?.Xp ?? unit.Xp) + " XP", warning.Font,
                new Rectangle(b.Width - 75, b.Y + 23, 68, 20), Gold, flags | TextFormatFlags.Right);
        }

        void SelectVeteran()
        {
            if (SelectedEntry == null)
                return;
            loadingRoster = true;
            try { LoadRosterXp(); }
            finally { loadingRoster = false; }
            ShowRosterCard();
        }

        void ShowRosterCard()
        {
            var unit = SelectedEntry;
            if (unit == null)
                return;
            SetCardMode(true);
            int value = (int)rosterXp.Value;
            var p = RosterProfile(unit, value);
            card.Display(p.Type, false, value);
            var bonus = p.Type?.Attack.AtXp(value).Bonus;
            veteranSummary.Text = p.Context + (bonus == null ? "" :
                $"\nRank {bonus.Rank}   •   Accuracy +{bonus.Accuracy}   •   Attack +{bonus.Attack}   •   Defense +{bonus.Defense}   •   Initiative +{bonus.Initiative}");
            hints.SetToolTip(veteranSummary, p.Context);
            cardSource.Text = (IsLost(unit) ? "LOST" : "ROSTER") + $"    /    {p.Title}    /    {value} XP" +
                (p.Transport == null ? "" : "    /    " + p.Transport.Name);
            hints.SetToolTip(cardSource, p.Context);
            hints.SetToolTip(card, p.Type?.Attack.AtXp(value).Description ?? p.Context);
            viewStats.Enabled = true;
            add.Enabled = false;
            UpdateRosterActions();
        }

        void ShowActiveStats()
        {
            if (!showingRoster || SelectedEntry == null)
            {
                ShowCatalogStats();
                return;
            }
            var profiles = roster.Items.Cast<Entry>()
                .Select(r => RosterProfile(r, r == SelectedEntry ? (int?)rosterXp.Value : null)).ToList();
            int index = ShowStats(this, profiles, roster.SelectedIndex);
            roster.SelectedIndex = index;
        }

        void UpdateRosterActions()
        {
            var unit = SelectedEntry;
            bool dead = IsLost(unit);
            revive.Visible = reviveAll.Visible = dead;
            rosterXpLabel.Visible = rosterXp.Visible = resetXp.Visible = applyXp.Visible = replace.Visible = !dead;
            if (dead)
            {
                UpdateRevival(unit);
                return;
            }
            bool editable = unit != null && Replacement.Supports(unit, types) &&
                (added.Count < 256 || PendingChange(unit) != null);
            UpdateExperience(unit, editable);
            UpdateReplacement(unit, editable);
            hints.SetToolTip(rosterNote, rosterNote.Text);
        }
    }
}
