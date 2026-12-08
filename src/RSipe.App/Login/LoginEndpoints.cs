using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using RSipe.App.Security;
using RSipe.DAL;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Mail;

namespace RSipe.App.Login;

/// <summary>
/// The login API: asking for a code and signing in with it (open to anyone), the signed-in member's
/// account, and the admin's People page. Mapped only while <c>Login:Enabled</c> is on; otherwise
/// every path here answers 404.
/// </summary>
public static class LoginEndpoints
{
    public const int CodeRequestsPerHour = 10;
    public const int SignInTriesPerHour = 30;

    private const string LogCategory = "RSipe.App.Login";
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    public static IEndpointRouteBuilder MapLoginEndpoints(this WebApplication app)
    {
        if (!LoginSetup.IsEnabled(app.Configuration))
            return app;

        var open = app.MapGroup("").AddEndpointFilter<JsonOnlyFilter>();
        open.MapPost(AccountPaths.Code, RequestCodeAsync);
        open.MapPost(AccountPaths.Verify, VerifyAsync);

        var member = app.MapGroup("").AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        member.MapPost(AccountPaths.SignOut, SignOutAsync);
        member.MapPost(AccountPaths.SignOutEverywhere, SignOutEverywhereAsync);
        member.MapGet(AccountPaths.Me, MeAsync);
        member.MapDelete(AccountPaths.Me, LeaveAsync);

        var admin = app.MapGroup(AccountPaths.People)
            .AddEndpointFilter<RequireMemberFilter>()
            .AddEndpointFilter<RequireAdminFilter>()
            .AddEndpointFilter<JsonOnlyFilter>();
        admin.MapGet("", PeopleAsync);
        admin.MapPost("invites", InviteAsync);
        admin.MapPost("invites/{id:int}/send", SendAgainAsync);
        admin.MapDelete("invites/{id:int}", WithdrawAsync);
        admin.MapDelete("members/{id:int}", RemoveMemberAsync);

        return app;
    }

    // The same answer for every address: 202 without a body. Over a limit: 429 with Retry-After.
    private static async Task<IResult> RequestCodeAsync(
        HttpContext context, SignInOrchestrator signIn, MailBudget budget, RequestLimits limits,
        BackgroundWork background, RSipeDbContext database, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var logger = loggers.CreateLogger(LogCategory);
        var request = await ReadBodyAsync(context.Request, RSipeJsonContext.Default.CodeRequest, cancellationToken);
        if (request is null || !EmailAddress.IsValid(request.Email?.Trim()))
            return Invalid(logger, "code request");

        if (limits.TryCount($"code:{ClientAddress(context)}", CodeRequestsPerHour, Hour) is { } clientWait)
            return TooMany(context, logger, clientWait, "the client address asked for 10 codes in the last hour");
        // Before the address is looked at, so this answer does not depend on who the address is.
        if (await budget.WaitAsync(database, cancellationToken) is { } budgetWait)
            return TooMany(context, logger, budgetWait, $"the day's {MailBudget.PerDay} mails are used up");

        var email = EmailAddress.Normalize(request.Email!);
        var code = await signIn.AddCodeAsync(email, cancellationToken);
        if (code.RetryAfter is { } addressWait)
            return TooMany(context, logger, addressWait, "the address asked for a code less than a minute ago, or 5 times today");

        var language = request.Language;
        background.Enqueue((services, stoppingToken) => services.GetRequiredService<SignInOrchestrator>().MailCodeAsync(
            code.CodeId, email, code.Code, language,
            services.GetRequiredService<MailBudget>(), services.GetRequiredService<IMailSender>(), stoppingToken));
        logger.LogInformation("Sign-in code {CodeId} asked", code.CodeId);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<IResult> VerifyAsync(
        HttpContext context, SignInOrchestrator signIn, RequestLimits limits, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var logger = loggers.CreateLogger(LogCategory);
        var request = await ReadBodyAsync(context.Request, RSipeJsonContext.Default.VerifyRequest, cancellationToken);
        if (request is null || !EmailAddress.IsValid(request.Email?.Trim()) || !IsCode(request.Code))
            return Invalid(logger, "sign-in");

        if (limits.TryCount($"verify:{ClientAddress(context)}", SignInTriesPerHour, Hour) is { } wait)
            return TooMany(context, logger, wait, "the client address tried 30 sign-ins in the last hour");

        var outcome = await signIn.VerifyAsync(EmailAddress.Normalize(request.Email!), request.Code, request.Language, context.Response, cancellationToken);
        return outcome.Me is { } me
            ? TypedResults.Json(me, RSipeJsonContext.Default.Me)
            : TypedResults.Json(outcome.Failure!, RSipeJsonContext.Default.SignInFailure, statusCode: StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> SignOutAsync(HttpContext context, Sessions sessions, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        if (int.TryParse(context.User.FindFirstValue(Sessions.SessionIdClaim), NumberStyles.None, CultureInfo.InvariantCulture, out var sessionId))
            await sessions.EndAsync(sessionId, cancellationToken);

        Sessions.ClearCookie(context.Response);
        loggers.CreateLogger(LogCategory).LogInformation("User {UserId} signed out", Members.Id(context.User));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> SignOutEverywhereAsync(HttpContext context, Sessions sessions, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var userId = Members.Id(context.User);
        var ended = await sessions.EndAllAsync(userId, cancellationToken);
        Sessions.ClearCookie(context.Response);
        loggers.CreateLogger(LogCategory).LogInformation("User {UserId} signed out on all devices: {Sessions} sessions ended", userId, ended);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> MeAsync(HttpContext context, AccountOrchestrator accounts, CancellationToken cancellationToken) =>
        await accounts.MeAsync(Members.Id(context.User), cancellationToken) is { } me
            ? TypedResults.Json(me, RSipeJsonContext.Default.Me)
            : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);

    private static async Task<IResult> LeaveAsync(HttpContext context, AccountOrchestrator accounts, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var userId = Members.Id(context.User);
        await accounts.RemoveAsync(userId, cancellationToken);
        Sessions.ClearCookie(context.Response);
        loggers.CreateLogger(LogCategory).LogInformation("User {UserId} deleted their account", userId);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> PeopleAsync(AccountOrchestrator accounts, CancellationToken cancellationToken) =>
        TypedResults.Json(await accounts.PeopleAsync(cancellationToken), RSipeJsonContext.Default.PeopleList);

    private static async Task<IResult> InviteAsync(
        HttpContext context, AccountOrchestrator accounts, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var logger = loggers.CreateLogger(LogCategory);
        var request = await ReadBodyAsync(context.Request, RSipeJsonContext.Default.InviteRequest, cancellationToken);
        if (request is null || !SignInRules.IsValidName(request.Name?.Trim()) || !EmailAddress.IsValid(request.Email?.Trim()) || !Enum.IsDefined(request.Language))
            return Invalid(logger, "invite");

        var result = await accounts.InviteAsync(Members.Id(context.User), request, SiteUrl(context.Request), cancellationToken);
        return Respond(context, logger, result, StatusCodes.Status201Created);
    }

    private static async Task<IResult> SendAgainAsync(
        int id, HttpContext context, AccountOrchestrator accounts, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var result = await accounts.SendAgainAsync(id, Members.Id(context.User), SiteUrl(context.Request), cancellationToken);
        return Respond(context, loggers.CreateLogger(LogCategory), result, StatusCodes.Status200OK);
    }

    private static async Task<IResult> WithdrawAsync(int id, HttpContext context, AccountOrchestrator accounts, CancellationToken cancellationToken) =>
        await accounts.WithdrawAsync(id, Members.Id(context.User), cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<IResult> RemoveMemberAsync(
        int id, HttpContext context, AccountOrchestrator accounts, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var adminId = Members.Id(context.User);
        if (id == adminId)
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Use \"Delete my account\" to leave.");
        if (!await accounts.RemoveAsync(id, cancellationToken))
            return TypedResults.NotFound();

        loggers.CreateLogger(LogCategory).LogInformation("User {UserId} removed by admin {AdminId}", id, adminId);
        return TypedResults.NoContent();
    }

    private static IResult Respond(HttpContext context, ILogger logger, InviteResult result, int okStatus) => result.Outcome switch
    {
        InviteOutcome.Sent => TypedResults.Json(result.Invite!, RSipeJsonContext.Default.InviteSummary, statusCode: okStatus),
        InviteOutcome.AlreadyMember => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "This address is a member already."),
        InviteOutcome.AlreadyInvited => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "This address has an open invite: send it again instead."),
        InviteOutcome.NotFound => TypedResults.NotFound(),
        InviteOutcome.MailsUsedUp => TooMany(context, logger, result.RetryAfter!.Value, $"the day's {MailBudget.PerDay} mails are used up"),
        _ => TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The mail could not be sent. The invite is saved: send it again later."),
    };

    private static IResult TooMany(HttpContext context, ILogger logger, TimeSpan wait, string reason)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds));
        context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        logger.LogWarning("{Route} refused for {Seconds} s: {Reason}", route, seconds, reason);
        return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
    }

    private static IResult Invalid(ILogger logger, string what)
    {
        logger.LogInformation("Body rejected: not a valid {What} in JSON", what);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: $"The body is not a valid {what} in JSON.");
    }

    private static bool IsCode(string? code) => code is { Length: SignInRules.CodeLength } && code.All(char.IsAsciiDigit);

    // After UseForwardedHeaders: the address Apache passes on. Behind Cloudflare that is
    // Cloudflare's address until Apache takes the visitor's from CF-Connecting-IP.
    private static string ClientAddress(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    // Apache keeps the Host and sends X-Forwarded-Proto, so on the server this is https://rsipe.com.
    private static string SiteUrl(HttpRequest request) => $"{request.Scheme}://{request.Host}";

    // Returns null for a body that is not JSON of the type.
    private static async Task<T?> ReadBodyAsync<T>(HttpRequest request, JsonTypeInfo<T> type, CancellationToken cancellationToken) where T : class
    {
        if (!request.HasJsonContentType())
            return null;

        try
        {
            return await JsonSerializer.DeserializeAsync(request.Body, type, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
