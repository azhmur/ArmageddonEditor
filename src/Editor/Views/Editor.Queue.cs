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
        void AddUnit()
        {
            var t = SelectedType;
            if (t == null || save == null)
                return;
            if (added.Count + quantity.Value > 256)
            {
                Info("You can queue up to 256 changes per copy.");
                return;
            }

            for (int k = 0; k < quantity.Value; k++)
                added.Add(new Addition { Type = t, Xp = (int)xp.Value, Transport = transport.SelectedItem as UnitType });
            UpdateQueue();
        }

        void Remove()
        {
            int i = queue.SelectedIndex;
            if (i < 0)
                return;
            added.RemoveAt(i);
            UpdateQueue();
            if (added.Count > 0)
                queue.SelectedIndex = Math.Min(added.Count - 1, i);
        }

        void UpdateQueue()
        {
            lostUnits.Enabled = save != null;
            lostUnits.Text = save == null ? "Lost units" : "Lost units (" + save.Lost.Count + ")";
            queue.BeginUpdate();
            queue.Items.Clear();
            queue.Items.AddRange(added.ToArray());
            if (added.Count > 0)
                queue.SelectedIndex = added.Count - 1;
            queue.EndUpdate();
            pending.Text = "PENDING    /    " + added.Count;
            clear.Enabled = remove.Enabled = write.Enabled = added.Count > 0;
            UpdateSummary();
        }

        void UpdateSummary()
        {
            if (save == null)
            {
                warning.Text = "Open a .whsav file from the game’s SAVE folder.";
                return;
            }

            int n = save.Core + added.Count(a => a.AddsCoreSlot);
            bool incoming = added.Any(a => a.Swap == null);
            int cap = fit.Checked && incoming ? Math.Max(save.Limit, n) : save.Limit;
            limit.Text = "Core   " + n + " / " + cap + (cap != save.Limit ? "   (was " + save.Limit + ")" : "");
            limit.ForeColor = n > cap ? Gold : Green;
            var notices = new List<string>();
            if (n > cap)
                notices.Add("Over the core limit. Enable the option above to raise it.");
            if (added.Any(a => a.Type.Special || a.Type.Faction != save.MainFaction))
                notices.Add("Special or other-faction units may face mission restrictions.");
            if (incoming && (save.Reserve.Count == 0 || save.ActiveSide != 0))
                notices.Add("Deployment may have to wait until a later turn or mission.");
            if (added.Any(a => a.Swap != null))
                notices.Add("Replacements keep their position, XP and history.");
            if (notices.Count == 0)
                notices.Add("Units enter reserves at full strength. The original save and requisition balance stay unchanged.");
            warning.Text = string.Join(" ", notices);
            warning.ForeColor = notices.Count > 1 || n > cap ? Gold : Muted;
            hints.SetToolTip(warning, warning.Text);
        }
    }
}
