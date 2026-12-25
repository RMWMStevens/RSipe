using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Week;

namespace RSipe.App.Week;

/// <summary>
/// The API of the ready-to-eat items and notes on a day, under <c>/api/v1/week</c>. Every call needs a signed-in member,
/// and no route says who the caller is. A plan's entries are open as its meals are: anyone else gets 404. A refused call
/// is logged with the ids only: never an entry's text, and never who called.
/// </summary>
public static class DayEntryEndpoints
{
    private const string LogCategory = "RSipe.App.Week";

    public static IEndpointRouteBuilder MapDayEntryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var entries = endpoints.MapGroup(DayEntryPaths.Entries).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        entries.MapGet("", ListAsync);
        entries.MapPost("", CreateAsync);
        entries.MapPut("{id:int}", UpdateAsync);
        entries.MapDelete("{id:int}", DeleteAsync);
        entries.MapPost("{id:int}/restore", RestoreAsync);
        entries.MapPost("{id:int}/eaten", EatAsync);
        entries.MapDelete("{id:int}/eaten", UneatAsync);
        endpoints.MapGroup(DayEntryPaths.Ready).AddEndpointFilter<RequireMemberFilter>().MapGet("", ReadyAsync);
        return endpoints;
    }

    private static async Task<IResult> ReadyAsync(HttpContext context, DayEntryOrchestrator entries, CancellationToken cancellationToken) =>
        TypedResults.Json(await entries.ReadyAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.ReadyItemArray);

    private static async Task<IResult> ListAsync(DateOnly from, DateOnly to, int? groupId, HttpContext context, DayEntryOrchestrator entries, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        if (to < from || to.DayNumber - from.DayNumber > WeekRules.RangeMax)
            return Invalid(loggers, "range");

        return await entries.ListAsync(Members.Id(context.User), groupId, from, to, cancellationToken) is { } listed
            ? TypedResults.Json(listed, RSipeJsonContext.Default.DayEntryArray)
            : NotFound(loggers, "list entries of group " + groupId);
    }

    private static async Task<IResult> CreateAsync(HttpContext context, DayEntryOrchestrator entries, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.DayEntryRequest, cancellationToken);
        return request is null
            ? BodyRejected(loggers)
            : Respond(await entries.CreateAsync(Members.Id(context.User), request, cancellationToken), "create", loggers);
    }

    private static async Task<IResult> UpdateAsync(int id, HttpContext context, DayEntryOrchestrator entries, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.DayEntryChange, cancellationToken);
        return request is null
            ? BodyRejected(loggers)
            : Respond(await entries.UpdateAsync(id, Members.Id(context.User), request, cancellationToken), "edit entry " + id, loggers);
    }

    private static async Task<IResult> DeleteAsync(int id, HttpContext context, DayEntryOrchestrator entries, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        await entries.DeleteAsync(id, Members.Id(context.User), cancellationToken) == WeekOutcome.Ok
            ? TypedResults.NoContent()
            : NotFound(loggers, "delete entry " + id);

    private static async Task<IResult> RestoreAsync(int id, HttpContext context, DayEntryOrchestrator entries, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(await entries.RestoreAsync(id, Members.Id(context.User), cancellationToken), "put back entry " + id, loggers);

    private static async Task<IResult> EatAsync(int id, HttpContext context, DayEntryOrchestrator entries, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(await entries.EatAsync(id, Members.Id(context.User), cancellationToken), "eat entry " + id, loggers);

    private static async Task<IResult> UneatAsync(int id, HttpContext context, DayEntryOrchestrator entries, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(await entries.UneatAsync(id, Members.Id(context.User), cancellationToken), "undo eating entry " + id, loggers);

    private static IResult Respond(DayEntryResult result, string action, ILoggerFactory loggers)
    {
        switch (result.Outcome)
        {
            case WeekOutcome.Ok:
                return TypedResults.Json(result.Entry, RSipeJsonContext.Default.DayEntry);
            case WeekOutcome.Created:
                return TypedResults.Json(result.Entry, RSipeJsonContext.Default.DayEntry, statusCode: StatusCodes.Status201Created);
            case WeekOutcome.Invalid:
                return Invalid(loggers, result.Problem!);
            case WeekOutcome.Full:
                loggers.CreateLogger(LogCategory).LogWarning("Week entry: call rejected, the plan is full");
                return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "The plan is full.");
            default:
                return NotFound(loggers, action);
        }
    }

    private static IResult Invalid(ILoggerFactory loggers, string problem)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Week entry: call rejected, the {Problem} is not valid", problem);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The " + problem + " is not valid.");
    }

    private static IResult NotFound(ILoggerFactory loggers, string action)
    {
        loggers.CreateLogger(LogCategory).LogInformation("Week entry: {Action} refused, no such entry, item or group, or the caller is not in it", action);
        return TypedResults.NotFound();
    }

    private static IResult BodyRejected(ILoggerFactory loggers)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Week entry: body rejected, it is not an entry in JSON");
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not an entry in JSON.");
    }
}
