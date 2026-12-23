# Login mail

The mails the login sends, and how the sender tries again. The sign-in itself is in [Login](login.md).

## Mail

`IMailSender` is in `RSipe.Lib`. `RSipe.Providers.Email` sends with MailKit (Microsoft advises it over `SmtpClient` for new code): one connection per mail, TLS from the first byte (`SslOnConnect`, port 465 by default), a 12 s timeout for each step (MailKit applies it to the connect, and to each read and write), and the certificate checked as .NET does. Every mail goes out from `noreply | RSipe <Mail:From>`. `LoginMails` holds the three plain-text mails in Dutch and English:

- **The code**, in the app's language at the time of the request: "482913 is your RSipe code" / "482913 is je RSipe-code". The code is in the subject, so a phone's notification shows it; it is then also readable on a locked screen, for 10 minutes and once.
- **The invite**, in the language the admin picked, from the admin's name: it links to the site the admin used (on the server `https://rsipe.com`, because Apache keeps the host and sends `X-Forwarded-Proto`) and says to install the app first, then sign in. On an iPhone the installed app has its own cookies, apart from Safari.
- **The list of join requests**, to the admin, for [requests no device got a notification for](join-requests.md#telling-the-admin): name, address, whom they know and message of each, and a link to the People page.

```mermaid
flowchart TD
    A[Connect and log in] -->|worked| S[Send]
    A -->|timeout or network error, first try| W[Wait 1 s] --> A
    A -->|timeout or network error, second try| F[MailSendException]
    A -->|server refuses, TLS or login refused| F
    S -->|worked| D[Close the connection]
    S -->|any failure| F
```

- **One retry.** When the connect or the login fails with a timeout or a network error, `SmtpMailSender` waits 1 s and tries once more on a new connection. So a mail that can't connect fails after about 25 s (two times 12 s, and 1 s). That stays under Apache's `ProxyTimeout` of 30 s (`deploy/rsipe-com-ssl.conf`), which matters for an invite: it is mailed inside the admin's request, and Apache would cut a longer one before the app answers 503. A try that connects slowly and then times out at the login can take longer. MailKit reports a timeout during the TLS handshake as an `SslHandshakeException` with a `TimeoutException` inside, so the sender looks through the inner exceptions. A refusal by the server (`SmtpCommandException`), a failed protocol, an untrusted certificate or a refused login is not tried again.
- **No retry from the send on.** After the send started, the mail may have gone already, so a second try could deliver it twice. A failure while closing the connection after a good send is only logged.
- **Every failure it knows is a `MailSendException`** that names the step (`connect`, `login` or `send`) and the attempt, such as "The mail could not be sent: the connection timed out (step connect, attempt 2 of 2)." It holds no text of the server and no address: the server's own reply often names the address, and would put it in the log. Any other exception, such as the caller's own cancellation, goes on unchanged.
- **The budget counts one mail,** not one for each try: a retry happens before the mail is handed over (no `MAIL FROM` or `DATA` has gone), so it sends no mail. Whether Migadu counts a failed login or connect against its 20 a day is not checked.
- A failed mail is logged and does not stop the background runner. For an invite the admin gets 503 and can send it again. For a code the page shows the alert ([Login](login.md#sign-in)). The cause of the timeouts on rsipe.com is not known; the logging ([Login](login.md#logging)) records the step and the time of each try.

## Files

- `src/RSipe.Providers.Email/`
- `src/RSipe.Lib/Mail/`
- `src/RSipe.App/Login/LoginMails.cs`, `tests/RSipe.App.Tests/LoginPartsTests.cs` (the mail texts)
- `tests/RSipe.App.Tests/SmtpMailSenderTests.cs` (the retry, no retry after a refusal or from the send on, the messages, and the real MailKit client against a local server that never answers)
