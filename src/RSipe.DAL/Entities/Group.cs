using RSipe.Lib.Groups;

namespace RSipe.DAL.Entities;

/// <summary>
/// A named set of members who cook together. It only narrows the lists (see docs/features/groups.md): every
/// member still sees every published recipe. The database deletes a group's <see cref="GroupMember"/> rows with it.
/// The code deletes a group when its last member goes: no group stays without people.
/// </summary>
public sealed class Group
{
    public const int NameMax = GroupRules.NameMax;

    public int Id { get; set; }

    /// <summary>1 to <see cref="NameMax"/> characters, trimmed. Not unique.</summary>
    public string Name { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}
