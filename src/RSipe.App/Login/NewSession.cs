namespace RSipe.App.Login;

/// <summary>A session just started: its row id, and the token that goes into the cookie.</summary>
public sealed record NewSession(int Id, string Token);
