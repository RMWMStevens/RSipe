using Microsoft.AspNetCore.Http.HttpResults;
using RSipe.App.Food;
using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Groups;

namespace RSipe.App.Groups;

/// <summary>
/// The groups API under <c>/api/v1/groups</c> and the member names list at <c>/api/v1/members</c>. Every call needs a
/// signed-in member, and no route says who the caller is. A group is read and changed only by the members who accepted
/// it; anyone else, an invited person included, gets 404. An invited person only reads their invitations and accepts
/// or declines one. A refused call is logged with the group id only: never a name, and never who called.
/// </summary>
public static class GroupEndpoints
{
    private const string LogCategory = "RSipe.App.Groups";

    public static IEndpointRouteBuilder MapGroupEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var groups = endpoints.MapGroup(GroupPaths.Groups).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        groups.MapGet("", ListAsync);
        groups.MapPost("", CreateAsync);
        groups.MapGet("{id:int}", GetAsync);
        groups.MapPut("{id:int}", RenameAsync);
        groups.MapDelete("{id:int}", DeleteAsync);
        groups.MapPost("{id:int}/members", AddMemberAsync);
        groups.MapDelete("{id:int}/members/{userId:int}", RemoveMemberAsync);
        groups.MapDelete("{id:int}/members/me", LeaveAsync);
        groups.MapPost("{id:int}/members/me/accept", AcceptAsync);
        groups.MapGet("invitations", InvitationsAsync);
        groups.MapGet("{id:int}/people-food-rules", GetPeopleFoodRulesAsync);
        groups.MapGet("{id:int}/food-rules", GetFoodRulesAsync);
        groups.MapPut("{id:int}/food-rules", SaveFoodRulesAsync);
        groups.MapGet("default", GetDefaultAsync);
        groups.MapPut("default", SetDefaultAsync);

        endpoints.MapGroup(GroupPaths.Members).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>()
            .MapGet("", MemberNamesAsync);

        return endpoints;
    }

    private static async Task<IResult> ListAsync(HttpContext context, GroupOrchestrator groups, CancellationToken cancellationToken) =>
        TypedResults.Json(await groups.ListAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.GroupSummaryArray);

    private static async Task<IResult> InvitationsAsync(HttpContext context, GroupOrchestrator groups, CancellationToken cancellationToken) =>
        TypedResults.Json(await groups.InvitationsAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.GroupInvitationArray);

    private static async Task<IResult> AcceptAsync(int id, HttpContext context, GroupOrchestrator groups, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(context, await groups.AcceptAsync(id, Members.Id(context.User), cancellationToken), id, "accept", loggers);

    private static async Task<IResult> GetPeopleFoodRulesAsync(int id, HttpContext context, FoodRulesOrchestrator food, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        await food.GetGroupPartAsync(Members.Id(context.User), id, cancellationToken) is { } part
            ? TypedResults.Json(part, RSipeJsonContext.Default.GroupFoodRulePart)
            : NotFound(id, "read people food rules", loggers);

    private static async Task<IResult> MemberNamesAsync(GroupOrchestrator groups, CancellationToken cancellationToken) =>
        TypedResults.Json(await groups.MemberNamesAsync(cancellationToken), RSipeJsonContext.Default.GroupMemberNameArray);

    private static async Task<IResult> GetAsync(int id, HttpContext context, GroupOrchestrator groups, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(context, await groups.GetAsync(id, Members.Id(context.User), cancellationToken), id, "read", loggers);

    private static async Task<IResult> CreateAsync(HttpContext context, GroupOrchestrator groups, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.GroupRequest, cancellationToken);
        return request is null
            ? BodyRejected(loggers, null, "a group")
            : Respond(context, await groups.CreateAsync(Members.Id(context.User), request, cancellationToken), null, "create", loggers);
    }

    private static async Task<IResult> RenameAsync(int id, HttpContext context, GroupOrchestrator groups, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.GroupRequest, cancellationToken);
        return request is null
            ? BodyRejected(loggers, id, "a group")
            : Respond(context, await groups.RenameAsync(id, Members.Id(context.User), request, cancellationToken), id, "rename", loggers);
    }

    private static async Task<IResult> AddMemberAsync(int id, HttpContext context, GroupOrchestrator groups, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.AddMemberRequest, cancellationToken);
        return request is null
            ? BodyRejected(loggers, id, "a member to add")
            : Respond(context, await groups.AddMemberAsync(id, Members.Id(context.User), request.UserId, cancellationToken), id, "add member", loggers);
    }

    private static async Task<IResult> RemoveMemberAsync(int id, int userId, HttpContext context, GroupOrchestrator groups, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        NoContent(await groups.RemoveMemberAsync(id, Members.Id(context.User), userId, cancellationToken), id, "remove member", loggers);

    private static async Task<IResult> LeaveAsync(int id, HttpContext context, GroupOrchestrator groups, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var me = Members.Id(context.User);
        return NoContent(await groups.RemoveMemberAsync(id, me, me, cancellationToken), id, "leave", loggers);
    }

    private static async Task<IResult> DeleteAsync(int id, HttpContext context, GroupOrchestrator groups, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        NoContent(await groups.DeleteAsync(id, Members.Id(context.User), cancellationToken), id, "delete", loggers);

    private static async Task<IResult> GetFoodRulesAsync(int id, HttpContext context, GroupFoodRulesOrchestrator rules, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        RespondRules(await rules.GetAsync(id, Members.Id(context.User), cancellationToken), id, "read food rules", loggers);

    private static async Task<IResult> SaveFoodRulesAsync(int id, HttpContext context, GroupFoodRulesOrchestrator rules, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.GroupFoodRulesSave, cancellationToken);
        return save is null
            ? BodyRejected(loggers, id, "food rules")
            : RespondRules(await rules.SaveAsync(id, Members.Id(context.User), save, cancellationToken), id, "save food rules", loggers);
    }

    private static async Task<IResult> GetDefaultAsync(HttpContext context, GroupOrchestrator groups, CancellationToken cancellationToken) =>
        TypedResults.Json(await groups.GetDefaultAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.DefaultGroup);

    private static async Task<IResult> SetDefaultAsync(HttpContext context, GroupOrchestrator groups, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.DefaultGroup, cancellationToken);
        if (request is null)
            return BodyRejected(loggers, null, "a default group");

        var me = Members.Id(context.User);
        return await groups.SetDefaultAsync(me, request.GroupId, cancellationToken) == GroupOutcome.Ok
            ? TypedResults.Json(await groups.GetDefaultAsync(me, cancellationToken), RSipeJsonContext.Default.DefaultGroup)
            : NotFound(request.GroupId, "set default", loggers);
    }

    private static IResult RespondRules(GroupFoodRulesResult result, int id, string action, ILoggerFactory loggers)
    {
        switch (result.Outcome)
        {
            case GroupOutcome.Ok:
                return TypedResults.Json(result.Rules, RSipeJsonContext.Default.FoodRules);
            case GroupOutcome.Invalid:
                // Only the name of the broken rule is logged, never a value.
                loggers.CreateLogger(LogCategory).LogWarning("Group {GroupId}: {Action} rejected, {Rule}", id, action, result.Problem);
                return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The food rules are not valid: " + result.Problem + ".");
            default:
                return NotFound(id, action, loggers);
        }
    }

    private static IResult Respond(HttpContext context, GroupResult result, int? id, string action, ILoggerFactory loggers)
    {
        switch (result.Outcome)
        {
            case GroupOutcome.TooMany:
                loggers.CreateLogger(LogCategory).LogWarning("Group {GroupId}: {Action} refused, the member is over the daily limit", id, action);
                RequestInfo.SetRetryAfter(context, result.Wait);
                return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
            case GroupOutcome.Ok:
                return TypedResults.Json(result.Group, RSipeJsonContext.Default.GroupSummary);
            case GroupOutcome.Created:
                return TypedResults.Json(result.Group, RSipeJsonContext.Default.GroupSummary, statusCode: StatusCodes.Status201Created);
            case GroupOutcome.Invalid when result.Rule is { } broken:
                // The field and the rule, never the name.
                loggers.CreateLogger(LogCategory).LogWarning("Group {GroupId}: {Action} rejected, it breaks rules: {Rules}", id, action, $"{broken.Field} {broken.Rule}");
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { [broken.Field] = [broken.Rule.ToString()] });
            case GroupOutcome.Invalid:
                loggers.CreateLogger(LogCategory).LogWarning("Group {GroupId}: {Action} rejected, the {Problem} is not valid", id, action, result.Problem);
                return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The " + result.Problem + " is not valid.");
            default:
                return NotFound(id, action, loggers);
        }
    }

    private static IResult NoContent(GroupOutcome outcome, int id, string action, ILoggerFactory loggers) =>
        outcome == GroupOutcome.Ok ? TypedResults.NoContent() : NotFound(id, action, loggers);

    private static IResult NotFound(int? id, string action, ILoggerFactory loggers)
    {
        loggers.CreateLogger(LogCategory).LogInformation("Group {GroupId}: {Action} refused, no such group or the caller is not in it", id, action);
        return TypedResults.NotFound();
    }

    private static ProblemHttpResult BodyRejected(ILoggerFactory loggers, int? id, string what)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Group {GroupId}: body rejected, it is not {What} in JSON", id, what);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: $"The body is not {what} in JSON.");
    }
}
