# Login mail

The mails the login sends, and how the sender tries again. The sign-in itself is in [Login](login.md).

## Mail

`IMailSender` is in `RSipe.Lib`. `RSipe.Providers.Email` sends with MailKit (Microsoft advises it over `SmtpClient` for new code): one connection per mail, TLS from the first byte (`SslOnConnect`, port 465 by default), and the certificate checked against the host name, as .NET does. The lookup, the connects and the TLS handshake with the greeting of one try share a 12 s budget, below; after the connect MailKit applies the 12 s to each read and write on its own. The sender looks the server's addresses up itself and connects to them one by one. Every mail goes out from `noreply | RSipe <Mail:From>`. `LoginMails` holds the three plain-text mails in Dutch and English:

- **The code**, in the app's language at the time of the request: "482913 is your RSipe code" / "482913 is je RSipe-code". The code is in the subject, so a phone's notification shows it; it is then also readable on a locked screen, for 10 minutes and once.
- **The invite**, in the language the admin picked, from the admin's name: it links to the site the admin used (on the server `https://rsipe.com`, because Apache keeps the host and sends `X-Forwarded-Proto`) and says to install the app first, then sign in. On an iPhone the installed app has its own cookies, apart from Safari.
- **The list of join requests**, to the admin, for [requests no device got a notification for](join-requests.md#telling-the-admin): name, address, whom they know and message of each, and a link to the People page.

```mermaid
flowchart TD
    A[Look up the addresses, connect to each, TLS, log in] -->|worked| S[Send]
    A -->|timeout, network error or failed handshake, first try| W[Wait 1 s] --> A
    A -->|timeout, network error or failed handshake, second try| F[MailSendException]
    A -->|wrong certificate, or server refuses| F
    S -->|worked| D[Close the connection]
    S -->|any failure| F
```

- **A silent address does not use up a try.** MailKit's own connect gives the lookup's first address the whole 12 s and tries the next only when one fails, so one silent address would cost a whole try. `SmtpMailSender` looks the addresses up itself, gives each 2 s to connect, and takes turns between the IPv6 and IPv4 addresses in the order of the lookup, so the other family is tried after one silent address. Why an address stays silent is not known; the log lines name the address that did. The lookup, all the connects and the TLS handshake with the greeting of one try share the 12 s, so a try still ends after 12 s when every address is silent or the handshake stays silent. On the connected socket the sender sets the receive and send timeouts to the rest of the try's time before handing it to MailKit, which sets its own timeouts only after the TLS handshake, and it passes the try's token to MailKit, which ends a silent handshake or greeting when the try's time ends. The certificate is checked against the host name (`Mail:Host`), not against the IP the socket connected to.
- **One retry.** When the connect or the login fails with a timeout or a network error, `SmtpMailSender` waits 1 s and tries once more on a new connection. So a mail whose connect step cannot finish, at the lookup, a connect or the TLS handshake with the greeting, fails after about 25 s (two times 12 s, and 1 s). That stays under Apache's `ProxyTimeout` of 30 s (`deploy/rsipe-com-ssl.conf`), which matters for an invite: it is mailed inside the admin's request, and Apache would cut a longer one before the app answers 503. A try that connects slowly and then times out at the login can take longer. MailKit reports a timeout during the TLS handshake as an `SslHandshakeException` with a `TimeoutException` or a `TaskCanceledException` inside, so the sender looks through the inner exceptions. A refusal by the server (`SmtpCommandException`), a broken SMTP conversation or a refused login is not tried again.
- **A failed TLS handshake is tried again too, unless the certificate is wrong.** The second try puts the address the first one failed on last, so another address of the mail server is used where there is one. The sender sets MailKit's certificate callback to see what .NET found; the rule is MailKit's own, any error refuses the certificate. Wrong, and so not tried again: another host name, no certificate, an untrusted root, expired or revoked. Not wrong: the check could not be finished, because the revocation list or a certificate in between did not arrive (`RevocationStatusUnknown`, `OfflineRevocation`, `PartialChain`). MailKit asks for the revocation check, and Linux .NET downloads what it needs inside the handshake, 15 s per download, which the try's token cannot stop. So a handshake that failed after more than the try's 12 s gets no second try, which could end after Apache's 30 s.
- **No retry from the send on.** After the send started, the mail may have gone already, so a second try could deliver it twice. A failure while closing the connection after a good send is only logged.
- **Every failure it knows is a `MailSendException`** that names the step (`connect`, `login` or `send`) and the attempt, such as "The mail could not be sent: the connection timed out (step connect, attempt 2 of 2)." It holds no text of the server and no member's address: the server's own reply often names the address, and would put it in the log. Any other exception, such as the caller's own cancellation, goes on unchanged.
- **The budget counts one mail,** not one for each try: a retry happens before the mail is handed over (no `MAIL FROM` or `DATA` has gone), so it sends no mail. Whether Migadu counts a failed login or connect against its 20 a day is not checked.
- A failed mail is logged and does not stop the background runner. For an invite the admin gets 503 and can send it again. For a code the page shows the alert ([Login](login.md#sign-in)). The logging ([Login](login.md#logging)) records the step and the time of each try, the IP it connected to and the certificate errors, one warning line per address that failed or stayed silent (its IP, the milliseconds, and the socket error when it failed), and for each mail that went the milliseconds of the lookup, the connect (with the IP that worked), the TLS handshake with the greeting, the login and the send. The mail server's IP addresses are public and belong to no person; a member's address never appears.

## Files

- `src/RSipe.Providers.Email/`
- `src/RSipe.Lib/Mail/`
- `src/RSipe.App/Login/LoginMails.cs`, `tests/RSipe.App.Tests/LoginPartsTests.cs` (the mail texts)
- `tests/RSipe.App.Tests/SmtpMailSenderTests.cs` (trying the addresses in turn and the budgets, the retry, no retry after a refusal, a wrong certificate or from the send on, the messages, and the real MailKit client against local servers: one that never answers, with and without a silent address before it, one that refuses the handshake and one with a self-signed certificate). Every wait of the sender runs on a fake clock the tests move by hand, so a busy PC cannot fail them; real time only limits a test against hanging
