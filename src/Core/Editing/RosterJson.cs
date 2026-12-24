using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Armageddon.Core
{
    public sealed class RosterPlan
    {
        public readonly List<Addition> Changes = new List<Addition>();
        public readonly List<string> Preview = new List<string>();
        public int Unchanged, Skipped;
    }

    public static class RosterJson
    {
        public const int MaxLength = 1024 * 1024;
        static JavaScriptSerializer Serializer() =>
            new JavaScriptSerializer { MaxJsonLength = MaxLength, RecursionLimit = 6 };

        static IEnumerable<Entry> Slots(Campaign save, bool auxiliary) =>
            save.Deployed.Concat(save.Reserve).Where(e => e.Auxiliary == auxiliary);

        public static string Export(Campaign save, IDictionary<int, UnitType> types)
        {
            var json = Serializer();
            var rows = Slots(save, false).Concat(Slots(save, true)).Select(r =>
            {
                var row = new Dictionary<string, object> { { "unit", r.Id } };
                if (types.TryGetValue(r.Id, out var type))
                    row.Add("name", type.Full);
                if (r.Transport != 0)
                    row.Add("transport", r.Transport);
                if (r.Xp != 0)
                    row.Add("xp", r.Xp);
                if (r.Auxiliary)
                    row.Add("aux", true);
                return json.Serialize(row);
            });
            return "[\r\n  " + string.Join(",\r\n  ", rows) + "\r\n]";
        }

        static UnitType Resolve(object key, IDictionary<int, UnitType> types, bool carrier)
        {
            UnitType found = null;
            if (key is int id)
                types.TryGetValue(id, out found);
            else if (key is string name && name.Trim().Length > 0)
            {
                var matches = types.Values.Where(t => (t.Class == 13) == carrier &&
                    (string.Equals(t.Full, name.Trim(), StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(t.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))).ToList();
                if (matches.Count > 1)
                    throw new InvalidDataException("Ambiguous name. Use a numeric unit ID.");
                found = matches.SingleOrDefault();
            }
            if (found == null || (found.Class == 13) != carrier)
                throw new InvalidDataException(carrier ? "Unknown transport." : "Unknown unit. Use its ID or full name.");
            return found;
        }

        // Slot numbers in campaign files are not unique. Use independent queues
        // so a shorter core list never overwrites a scripted auxiliary unit.
        public static RosterPlan Plan(string text, Campaign save, IDictionary<int, UnitType> types, bool includeAux)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > MaxLength)
                throw new InvalidDataException("Enter a JSON roster up to 1 MB.");
            var rows = Serializer().DeserializeObject(text) as object[];
            if (rows == null || rows.Length == 0 || rows.Length > 8192)
                throw new InvalidDataException("Expected a nonempty JSON array of units.");
            var core = new Queue<Entry>(Slots(save, false));
            var aux = new Queue<Entry>(Slots(save, true));
            var plan = new RosterPlan();
            for (int i = 0; i < rows.Length; i++)
            {
                try
                {
                    var row = rows[i] as Dictionary<string, object>;
                    if (row == null || !row.TryGetValue("unit", out object key))
                        throw new InvalidDataException("A row needs a unit ID or name.");
                    foreach (var field in row.Keys)
                        if (field != "unit" && field != "transport" && field != "aux" && field != "xp" && field != "name")
                            throw new InvalidDataException("Unexpected field " + field + ".");
                    if (row.TryGetValue("aux", out object flag) && !(flag is bool))
                        throw new InvalidDataException("Use true or false for aux.");
                    bool isAux = flag is bool value && value;
                    if (isAux && !includeAux)
                    {
                        plan.Skipped++;
                        continue;
                    }
                    var target = Resolve(key, types, false);
                    UnitType carrier = null;
                    if (row.TryGetValue("transport", out object tr) && !Equals(tr, 0))
                        carrier = Resolve(tr, types, true);
                    if (row.TryGetValue("xp", out object xp) && (!(xp is int) || (int)xp < 0))
                        throw new InvalidDataException("XP must be a nonnegative integer.");

                    var slots = isAux ? aux : core;
                    var old = slots.Count == 0 ? null : slots.Dequeue();
                    if (old != null && old.Id == target.Id && old.Transport == (carrier?.Id ?? 0))
                    {
                        plan.Unchanged++;
                        continue;
                    }
                    string equipment = carrier == null ? "" : " + " + carrier.Name;
                    if (old == null)
                    {
                        if (isAux)
                            throw new InvalidDataException("No matching auxiliary slot. Uncheck auxiliaries to skip these rows.");
                        if (carrier != null && !carrier.CanCarry(target))
                            throw new InvalidDataException("Incompatible transport.");
                        int experience = (int?)xp ?? 0;
                        if (experience > save.XpLimit)
                            throw new InvalidDataException($"New units cannot exceed {save.XpLimit} XP.");
                        plan.Changes.Add(new Addition { Type = target, Transport = carrier, Xp = experience });
                        plan.Preview.Add($"NEW RESERVE   {target.Full}{equipment}   /   {experience} XP");
                    }
                    else
                    {
                        var swap = new Replacement(old, target, types, carrier?.Id ?? 0);
                        plan.Changes.Add(Addition.Replace(swap));
                        string location = old.X < 0 ? "RESERVE" : $"FIELD ({old.X}, {old.Y})";
                        if (isAux)
                            location += " AUX";
                        string previous = old.DisplayName(swap.Original.Name);
                        if (old.Transport != 0)
                            previous += " + " + types[old.Transport].Name;
                        plan.Preview.Add($"{location}   {previous} → {target.Full}{equipment}   /   {old.Xp} XP kept");
                    }
                    if (plan.Changes.Count > 256)
                        throw new InvalidDataException("Import at most 256 changed rows per copy.");
                }
                catch (Exception e) when (e is InvalidDataException || e is ArgumentException)
                {
                    throw new InvalidDataException($"Row {i + 1}: {e.Message}", e);
                }
            }
            plan.Unchanged += core.Count + aux.Count;
            return plan;
        }
    }
}
