using RSipe.Lib.Accounts;

namespace RSipe.App.Login;

/// <summary>
/// The settings under <c>Login</c>. <see cref="Enabled"/> is off unless set: only
/// <c>appsettings.Development.json</c>, <c>appsettings.Production.json</c> and the tests set it. On the server
/// <see cref="AdminEmail"/> and <see cref="AdminName"/> come from <c>/etc/rsipe-com/app.env</c>,
/// never from the repo.
/// </summary>
public sealed class LoginOptions
{
    public const string Section = "Login";

    public bool Enabled { get; set; }

    /// <summary>This address may sign in without an invite, and its account is the admin.</summary>
    public string? AdminEmail { get; set; }

    /// <summary>The admin's name when the admin signs in for the first time.</summary>
    public string? AdminName { get; set; }

    /// <summary>Returns <see langword="true"/> when <paramref name="normalizedEmail"/> is the admin setting's address.</summary>
    public bool IsAdmin(string normalizedEmail) =>
        !string.IsNullOrWhiteSpace(AdminEmail) && EmailAddress.Normalize(AdminEmail) == normalizedEmail;
}
