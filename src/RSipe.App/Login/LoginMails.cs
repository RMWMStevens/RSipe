using RSipe.DAL.Entities;
using RSipe.Lib.Accounts;
using RSipe.Lib.Mail;

namespace RSipe.App.Login;

/// <summary>
/// The mails of the login, in Dutch and English, as plain text: the sign-in code, the invite, and the admin's list of
/// requests to join. The code is in the subject, so a phone's notification shows it.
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

    /// <summary>The requests to join that no notification reached the admin about, with a link to the People page.</summary>
    public static OutgoingMail JoinRequestList(MailLanguage language, string to, IReadOnlyList<JoinRequest> requests, string peopleUrl)
    {
        var list = string.Join("\n\n", requests.Select(request =>
        {
            var lines = new List<string> { $"{request.Name} ({request.Email})" };
            if (request.Knows is { Length: > 0 } knows)
            {
                lines.Add(language == MailLanguage.Nl ? $"Kent {knows}" : $"Knows {knows}");
            }

            if (request.Note.Length > 0)
            {
                lines.Add(request.Note);
            }

            return string.Join("\n", lines);
        }));
        var (subject, intro, outro) = language == MailLanguage.Nl
            ? ("Aanvragen om mee te doen met RSipe", "Deze mensen willen meedoen met RSipe:", "Goedkeuren of afwijzen:")
            : ("Requests to join RSipe", "These people ask to join RSipe:", "Approve or decline:");
        return new(to, subject, $"{intro}\n\n{list}\n\n{outro} {peopleUrl}");
    }
}
