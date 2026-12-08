namespace RSipe.Lib.Accounts;

/// <summary>The People page: the members, and the invites nobody signed in with yet.</summary>
public sealed record PeopleList(PersonSummary[] Members, InviteSummary[] Invites);
