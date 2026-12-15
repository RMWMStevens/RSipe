using System.Globalization;

namespace RSipe.Lib.Groups;

/// <summary>
/// Who is eating: the pick the member made on the start screen, which every food rule check follows. No pick means
/// the default group. It goes to the API as the <c>eating</c> query value: <c>me</c>, <c>g{group id}</c> or
/// <c>u{user id},{user id}</c>. The member is always part of it, so a pick never names them.
/// </summary>
public sealed record EatingPick
{
    public const string QueryName = "eating";

    /// <summary>The most people one pick holds.</summary>
    public const int PeopleMax = 50;

    private EatingPick(int? groupId, int[] people)
    {
        GroupId = groupId;
        People = people;
    }

    /// <summary>Only the member's own rules.</summary>
    public static EatingPick OnlyMe { get; } = new(null, []);

    /// <summary>The group picked, or <see langword="null"/>.</summary>
    public int? GroupId { get; }

    /// <summary>The people picked, without the member, by id; empty for a group and for only me.</summary>
    public IReadOnlyList<int> People { get; }

    public bool IsOnlyMe => GroupId is null && People.Count == 0;

    public static EatingPick Group(int id) => new(id, []);

    /// <summary>A pick of people, or only me for none.</summary>
    public static EatingPick Of(IEnumerable<int> people)
    {
        int[] ids = [.. people.Distinct().Order()];
        return ids.Length == 0 ? OnlyMe : new(null, ids);
    }

    /// <summary>The <c>eating</c> value of the pick.</summary>
    public string Value =>
        GroupId is { } group ? "g" + group.ToString(CultureInfo.InvariantCulture)
        : People.Count > 0 ? "u" + string.Join(',', People.Select(id => id.ToString(CultureInfo.InvariantCulture)))
        : "me";

    /// <summary>
    /// Reads an <c>eating</c> value. Null or empty is no pick (<paramref name="pick"/> null) and true. A text of another
    /// shape is false.
    /// </summary>
    public static bool TryParse(string? text, out EatingPick? pick)
    {
        pick = null;
        if (string.IsNullOrEmpty(text))
            return true;

        if (text == "me")
        {
            pick = OnlyMe;
        }
        else if (text[0] == 'g' && TryId(text[1..], out var group))
        {
            pick = Group(group);
        }
        else if (text[0] == 'u')
        {
            var parts = text[1..].Split(',');
            if (parts.Length > PeopleMax)
                return false;

            var people = new List<int>(parts.Length);
            foreach (var part in parts)
            {
                if (!TryId(part, out var id))
                    return false;

                people.Add(id);
            }

            pick = Of(people);
        }

        return pick is not null;
    }

    /// <summary>
    /// The pick with what left the member's groups taken out: a group they are not in any more, a person who is not an
    /// accepted member of one of them. Returns <see langword="null"/> when nothing is left: then the default group counts again.
    /// </summary>
    /// <param name="groups">The groups the member accepted, with their members.</param>
    public EatingPick? Fit(IReadOnlyList<GroupSummary> groups)
    {
        if (IsOnlyMe)
            return this;

        if (GroupId is { } group)
            return groups.Any(listed => listed.Id == group) ? this : null;

        var accepted = groups.SelectMany(listed => listed.Members).Where(member => member.Accepted).Select(member => member.Id).ToHashSet();
        var left = People.Where(accepted.Contains).ToList();
        return left.Count == 0 ? null : Of(left);
    }

    /// <summary>Adds the pick to a query string: <c>""</c> or <c>"?a=1"</c>.</summary>
    public static string AddTo(string queryString, EatingPick? pick) =>
        pick is null ? queryString : queryString + (queryString.Length == 0 ? "?" : "&") + QueryName + "=" + pick.Value;

    public bool Equals(EatingPick? other) => other is not null && Value == other.Value;

    public override int GetHashCode() => Value.GetHashCode(StringComparison.Ordinal);

    private static bool TryId(string text, out int id) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
}
