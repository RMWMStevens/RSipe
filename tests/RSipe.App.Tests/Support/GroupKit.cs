using System.Net.Http.Json;
using RSipe.Lib;
using RSipe.Lib.Groups;

namespace RSipe.App.Tests.Support;

/// <summary>The group calls the tests share: invite a person, accept the invite, or both.</summary>
internal static class GroupKit
{
    /// <summary>Invites a person to the group, as a member of it. The person is invited until they accept.</summary>
    public static Task<HttpResponseMessage> InviteAsync(HttpClient inviter, int group, int userId, CancellationToken token) =>
        inviter.PostAsJsonAsync(GroupPaths.MembersOf(group), new AddMemberRequest(userId), RSipeJsonContext.Default.AddMemberRequest, token);

    /// <summary>Accepts the invite to the group, as the invited person.</summary>
    public static async Task AcceptAsync(HttpClient invitee, int group, CancellationToken token) =>
        Assert.Equal(HttpStatusCode.OK, (await invitee.PostAsync(GroupPaths.Accept(group), content: null, token)).StatusCode);

    /// <summary>Invites a person and has them accept: they are a full member then.</summary>
    public static async Task JoinAsync(HttpClient inviter, HttpClient invitee, int group, int userId, CancellationToken token)
    {
        Assert.Equal(HttpStatusCode.OK, (await InviteAsync(inviter, group, userId, token)).StatusCode);
        await AcceptAsync(invitee, group, token);
    }
}
