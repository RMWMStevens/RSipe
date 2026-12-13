using RSipe.Lib.Accounts;
using RSipe.Lib.Mail;

namespace RSipe.App.Login;

/// <summary>
/// The two mails of the login, in Dutch and English, as plain text. The code is in the subject, so
/// a phone's notification shows it.
/// </summary>
public static class LoginMails
{
    /// <summary>The mail with a sign-in code, in the app's language at the time of the request.</summary>
    public static OutgoingMail Code(MailLanguage language, string to, string name, string code) => language switch
    {
        MailLanguage.Nl => new(to, $"{code} is je RSipe-code",
            $"""
            Hoi {name},

            Je code om in te loggen bij RSipe is {code}.

            De code werkt één keer, {SignInRules.CodeLifetimeMinutes} minuten lang. Heb je geen code gevraagd? Negeer deze mail dan: zonder de code kan niemand inloggen.
            """),
        _ => new(to, $"{code} is your RSipe code",
            $"""
            Hi {name},

            Your code to sign in to RSipe is {code}.

            It works once, for {SignInRules.CodeLifetimeMinutes} minutes. Didn't ask for a code? Then ignore this mail: nobody can sign in without it.
            """),
    };

    /// <summary>
    /// The invite, in the language the admin picked. It says to install the app first: on an iPhone
    /// the installed app keeps its own sign-in, apart from Safari.
    /// </summary>
    public static OutgoingMail Invite(MailLanguage language, string to, string name, string inviter, string siteUrl) => language switch
    {
        MailLanguage.Nl => new(to, $"{inviter} nodigt je uit voor RSipe",
            $"""
            Hoi {name},

            {inviter} nodigt je uit voor RSipe, een recepten-app voor familie en vrienden.

            1. Open {siteUrl} op je telefoon en installeer de app.
            2. Log in met dit e-mailadres: {to}. RSipe mailt je dan een code. Een wachtwoord heb je niet nodig.
            """),
        _ => new(to, $"{inviter} invites you to RSipe",
            $"""
            Hi {name},

            {inviter} invites you to RSipe, a recipe app for family and friends.

            1. Open {siteUrl} on your phone and install the app.
            2. Sign in with this email address: {to}. RSipe then mails you a code. You don't need a password.
            """),
    };
}
