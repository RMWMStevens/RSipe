namespace RSipe.Lib.Accounts;

/// <summary>
/// What the form on the landing page sends: the name, email address and optional message of someone who asks to join,
/// the page's language ("nl" or "en"), and <see cref="Website"/>, a field no person sees or fills.
/// </summary>
public sealed record JoinRequestRequest(string? Name, string? Email, string? Note, string? Language, string? Website = null);

/// <summary>
/// Why a request was refused (400): the field (<c>name</c>, <c>email</c>, <c>note</c> or <c>language</c>), and for a
/// link, email address or phone number in it also which kind (<c>link</c>, <c>email</c> or <c>phone</c>) and the part to
/// take out.
/// </summary>
public sealed record JoinRefusal(string Field, string? Kind = null, string? Bit = null);

/// <summary>
/// A waiting request on the People page. <see cref="Member"/>: the address can sign in already. <see cref="Invited"/>: it
/// has an open invite.
/// </summary>
public sealed record JoinRequestSummary(int Id, string Name, string Email, string Note, DateTime CreatedAt, bool Member, bool Invited);
