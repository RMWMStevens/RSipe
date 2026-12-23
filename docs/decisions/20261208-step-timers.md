# Step timers

Source: the feature "Step timers", on 2026-12-08, and "Accessibility fixes" (record 3), on 2026-12-22. Only Roel's decisions are here.

## 1. What does a step timer do on a locked phone?

**Decision:** the screen stays on while a timer that ends within the hour runs and the app is open. If the phone locks or the app is hidden, the timer keeps its end time and rings at once when the app is back, with "Done, 3 min ago". No server, no prompt (Roel, 2026-12-08).

**Alternatives**
- **Screen on, ring on return (chosen):** no server and no prompt. It does not ring on a locked phone.
- Same, plus a notification try: asks for permission at the first timer. Works only in the 1 to 5 minutes before Chrome freezes the app.
- Server push now: rings on a locked phone (Android; iPhone only from the installed app). Needs push keys, a subscription per device, a scheduler on the server and a login: effort M instead of S, usable only once login is on.

**Why:** a web app can't sound an alarm on a locked phone by itself: Chrome freezes a background app after 1 to 5 minutes, an iPhone within seconds. **Undo:** push can be added later.

## 2. How long does a finished timer sound?

**Decision:** a short chime every few seconds until Stop is tapped, but quiet after 1 minute. It then stays shown as Done (Roel, 2026-12-08).

**Alternatives**
- **Until Stop, max 1 minute (chosen):** like a kitchen timer, without ringing on in an empty kitchen. It vibrates with each chime on Android while the app is open; an iPhone can't vibrate from a web app.
- Once: one chime of about 2 seconds, then Done. Quiet, but easy to miss across the kitchen.
- Until Stop, no limit: like an alarm clock. Keeps ringing when the cook left the room.

**Why:** kitchen-timer behaviour without the empty-kitchen problem. **Undo:** cheap: one number.

## 3. Is the time left part of a timer link's name?

**Decision:** no, the link is named after the recipe and the step, and the time stands beside it (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Take it out (chosen, recommended):** small, and the bar looks the same.
- Leave it: no work, but NVDA, a Windows screen reader, may read the time every second.

**Why:** NVDA's code speaks a name that changes under the focus. **Undo:** easy, client only.
