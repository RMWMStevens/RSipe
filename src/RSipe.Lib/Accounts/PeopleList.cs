namespace RSipe.Lib.Accounts;

/// <summary>The People page: the members, the invites nobody signed in with yet, and the waiting requests to join, oldest first.</summary>
public sealed record PeopleList(PersonSummary[] Members, InviteSummary[] Invites, JoinRequestSummary[] Requests);
