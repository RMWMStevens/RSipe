using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Week;

namespace RSipe.App.Week;

/// <summary>
/// The week plan API under <c>/api/v1/week</c>: the meals and the shopping days of a plan. Every call needs a signed-in member, and no route says who the
/// caller is. A group's plan is open to the members who accepted the group, and an "Only me" plan to its owner alone; anyone
/// else gets 404, as for a group. A refused call is logged with the ids only: never a recipe name, and never who called.
/// </summary>
public static class WeekEndpoints
{
    private const string LogCategory = "RSipe.App.Week";

    public static IEndpointRouteBuilder MapWeekEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var meals = endpoints.MapGroup(WeekPaths.Meals).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        meals.MapGet("", ListAsync);
        meals.MapGet("{id:int}", GetAsync);
        meals.MapPost("", CreateAsync);
        meals.MapPut("{id:int}", UpdateAsync);
        meals.MapDelete("{id:int}", DeleteAsync);
        var shopping = endpoints.MapGroup(WeekPaths.ShoppingDays).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        shopping.MapGet("", ReadShoppingDaysAsync);
        shopping.MapPut("", SetShoppingDaysAsync);
        return endpoints;
    }

    private static async Task<IResult> ReadShoppingDaysAsync(int? groupId, HttpContext context, WeekOrchestrator week, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        await week.ShoppingDaysAsync(Members.Id(context.User), groupId, cancellationToken) is { } days
            ? TypedResults.Json(days, RSipeJsonContext.Default.WeekShoppingDays)
            : NotFound(loggers, "read shopping days of group " + groupId);

    private static async Task<IResult> SetShoppingDaysAsync(HttpContext context, WeekOrchestrator week, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.WeekShoppingDays, cancellationToken);
        if (request is null)
        {
            loggers.CreateLogger(LogCategory).LogWarning("Week plan: body rejected, it is not a set of shopping days in JSON");
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a set of shopping days in JSON.");
        }

        return await week.SetShoppingDaysAsync(Members.Id(context.User), request, cancellationToken) switch
        {
            WeekOutcome.Ok => TypedResults.NoContent(),
            WeekOutcome.Invalid => Invalid(loggers, "set of days"),
            _ => NotFound(loggers, "set shopping days of group " + request.GroupId),
        };
    }

    private static async Task<IResult> ListAsync(DateOnly from, DateOnly to, int? groupId, HttpContext context, WeekOrchestrator week, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        // A `from` in the first DaysMax days of the calendar would take the first-day calculation below day 1.
        if (to < from || to.DayNumber - from.DayNumber > WeekRules.RangeMax || from.DayNumber < WeekRules.DaysMax)
        {
            return Invalid(loggers, "range");
        }

        return await week.ListAsync(Members.Id(context.User), groupId, from, to, cancellationToken) is { } meals
            ? TypedResults.Json(meals, RSipeJsonContext.Default.WeekMealArray)
            : NotFound(loggers, "list meals of group " + groupId);
    }

    private static async Task<IResult> GetAsync(int id, HttpContext context, WeekOrchestrator week, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        await week.GetAsync(id, Members.Id(context.User), cancellationToken) is { } meal
            ? TypedResults.Json(meal, RSipeJsonContext.Default.WeekMeal)
            : NotFound(loggers, "read meal " + id);

    private static async Task<IResult> CreateAsync(HttpContext context, WeekOrchestrator week, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.WeekMealRequest, cancellationToken);
        return request is null
            ? BodyRejected(loggers)
            : Respond(await week.CreateAsync(Members.Id(context.User), request, cancellationToken), "create", loggers);
    }

    private static async Task<IResult> UpdateAsync(int id, HttpContext context, WeekOrchestrator week, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.WeekMealRequest, cancellationToken);
        return request is null
            ? BodyRejected(loggers)
            : Respond(await week.UpdateAsync(id, Members.Id(context.User), request, cancellationToken), "edit meal " + id, loggers);
    }

    private static async Task<IResult> DeleteAsync(int id, HttpContext context, WeekOrchestrator week, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        await week.DeleteAsync(id, Members.Id(context.User), cancellationToken) == WeekOutcome.Ok
            ? TypedResults.NoContent()
            : NotFound(loggers, "delete meal " + id);

    private static IResult Respond(WeekResult result, string action, ILoggerFactory loggers)
    {
        switch (result.Outcome)
        {
            case WeekOutcome.Ok:
                return TypedResults.Json(result.Meal, RSipeJsonContext.Default.WeekMeal);
            case WeekOutcome.Created:
                return TypedResults.Json(result.Meal, RSipeJsonContext.Default.WeekMeal, statusCode: StatusCodes.Status201Created);
            case WeekOutcome.Invalid:
                return Invalid(loggers, result.Problem!);
            case WeekOutcome.Planned:
                // 409 with the meal that is there, as JSON; the full plan's 409 has a problem body, so the client tells them apart.
                return TypedResults.Json(result.Meal, RSipeJsonContext.Default.WeekMeal, statusCode: StatusCodes.Status409Conflict);
            case WeekOutcome.Full:
                loggers.CreateLogger(LogCategory).LogWarning("Week plan: call rejected, the plan is full");
                return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "The plan is full.");
            default:
                return NotFound(loggers, action);
        }
    }

    private static IResult Invalid(ILoggerFactory loggers, string problem)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Week plan: call rejected, the {Problem} is not valid", problem);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The " + problem + " is not valid.");
    }

    private static IResult NotFound(ILoggerFactory loggers, string action)
    {
        loggers.CreateLogger(LogCategory).LogInformation("Week plan: {Action} refused, no such meal or group, or the caller is not in it", action);
        return TypedResults.NotFound();
    }

    private static IResult BodyRejected(ILoggerFactory loggers)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Week plan: body rejected, it is not a meal in JSON");
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a meal in JSON.");
    }
}
