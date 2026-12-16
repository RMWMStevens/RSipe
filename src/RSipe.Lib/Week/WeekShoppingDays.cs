namespace RSipe.Lib.Week;

/// <summary>
/// The shopping days of one plan, as the API reads and takes them: of a group (<see cref="GroupId"/>) or, when that is
/// empty, of the caller's own "Only me" plan.
/// </summary>
public sealed record WeekShoppingDays(int? GroupId, ShoppingDays Days);
