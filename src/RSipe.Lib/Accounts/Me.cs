namespace RSipe.Lib.Accounts;

/// <summary>
/// Who is signed in. <see cref="Invitations"/> is how many groups the member is invited to and has not answered, for the
/// header's badge and the start screen's line: it comes with this answer, so the start asks nothing more
/// (docs/features/group-invitation-notices.md). <see cref="JoinRequests"/> is how many requests to join wait, for the
/// admin; 0 for others (docs/features/join-requests.md).
/// </summary>
public sealed record Me(int Id, string Name, string? Email, UserRole Role, int Invitations = 0, int JoinRequests = 0);
