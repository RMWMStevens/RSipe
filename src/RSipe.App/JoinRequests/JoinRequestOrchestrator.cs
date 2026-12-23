using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Login;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Accounts;

namespace RSipe.App.JoinRequests;

/// <summary>Stores a request to join, and the admin's answer to it: approve or decline.</summary>
public sealed class JoinRequestOrchestrator(
    RSipeDbContext database,
    AccountOrchestrator accounts,
    BackgroundWork work,
    TimeProvider clock,
    ILogger<JoinRequestOrchestrator> logger)
{
    /// <summary>
    /// Stores the request and queues the notification about it. An address that has a waiting request keeps that one, so
    /// a stranger can't overwrite someone's message. A request whose check question matches no member is dropped:
    /// nothing is stored and nothing is sent, and the answer is the same as for a stored one.
    /// </summary>
    public async Task SubmitAsync(JoinRequestFields fields, CancellationToken cancellationToken)
    {
        // The check question against spam: the typed name must match a member who has not left. Open invites don't count.
        var members = await database.Users
            .Where(user => user.LeftAt == null)
            .Select(user => user.DisplayName)
            .ToListAsync(cancellationToken);
        if (!members.Any(name => KnowsName.Matches(name, fields.Knows)))
        {
            logger.LogInformation("Join request dropped: the name given matches no member");
            return;
        }

        // Checked first, so a repeat logs no database error. The unique index settles two at the same time.
        if (await database.JoinRequests.AnyAsync(row => row.Email == fields.Email, cancellationToken))
            return;

        var request = new JoinRequest
        {
            Name = fields.Name,
            Email = fields.Email,
            Knows = fields.Knows,
            Note = fields.Note,
            Language = fields.Language,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        database.JoinRequests.Add(request);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DatabaseExtensions.IsConstraintError(exception))
        {
            return;
        }

        var id = request.Id;
        logger.LogInformation("Join request {JoinRequestId} added", id);
        work.Enqueue((services, stopping) => services.GetRequiredService<JoinRequestNoticeOrchestrator>().PushAsync(id, stopping));
    }

    /// <summary>
    /// Invites the address of the request with its name and language, and deletes the request. An open invite for the
    /// address is mailed again. Over the day's mails nothing changes. A member's address is refused, and its request stays.
    /// </summary>
    public async Task<InviteResult> ApproveAsync(int requestId, int adminId, string siteUrl, CancellationToken cancellationToken)
    {
        var request = await database.JoinRequests.FirstOrDefaultAsync(row => row.Id == requestId, cancellationToken);
        if (request is null)
            return InviteResult.Of(InviteOutcome.NotFound);

        var openInvite = await database.Invites
            .Where(invite => invite.Email == request.Email && invite.UserId == null)
            .Select(invite => (int?)invite.Id)
            .FirstOrDefaultAsync(cancellationToken);
        InviteResult result;
        if (openInvite is { } inviteId)
        {
            result = await accounts.SendAgainAsync(inviteId, adminId, siteUrl, cancellationToken);
            if (result.Outcome != InviteOutcome.MailsUsedUp)
            {
                await database.JoinRequests.Where(row => row.Id == requestId).ExecuteDeleteAsync(cancellationToken);
            }
        }
        else
        {
            // Deletes the request in the save that adds the invite.
            result = await accounts.InviteAsync(adminId, new InviteRequest(request.Name, request.Email, request.Language), siteUrl, cancellationToken);
        }

        logger.LogInformation("Join request {JoinRequestId} approved by user {UserId}: {Outcome}", requestId, adminId, result.Outcome);
        return result;
    }

    /// <summary>Deletes the request, without a mail. Returns <see langword="false"/> when there is none.</summary>
    public async Task<bool> DeclineAsync(int requestId, int adminId, CancellationToken cancellationToken)
    {
        var declined = await database.JoinRequests.Where(row => row.Id == requestId).ExecuteDeleteAsync(cancellationToken);
        if (declined > 0)
        {
            logger.LogInformation("Join request {JoinRequestId} declined by user {UserId}", requestId, adminId);
        }

        return declined > 0;
    }
}
