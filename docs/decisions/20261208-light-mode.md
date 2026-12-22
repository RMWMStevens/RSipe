# Light mode

Source: the features "Light mode" and "Import page: short title, photo picker, info icon, language pill", 2026-12-08 to 2026-12-21. Only Roel's decisions are here.

## 1. How does someone pick light mode?

**Decision:** three choices, "Same as device", "Light" and "Dark", with "Same as device" as the default, kept per device (Roel, 2026-12-08): "Dark/Light/Same as device (phone or computer) and the same as device should be the default (dark in my case)." This replaces the plan's "dark by default".

**Alternatives**
- **Dark / light / same as device (chosen):** "Same as device" follows the phone or computer and changes with it. Needs a small menu instead of a one-tap button.
- Dark/light switch (the recommended option): dark until you pick light, the phone's own setting is ignored. Simplest, but a phone set to light never gets light by itself.
- Follow the phone only: no switch. Most phones in light mode would get light by default, against "dark stays the default".

**Why:** Roel's answer. **Undo:** cheap; the choices are one block of code.

**Replaced by** [record 5](#5-what-word-and-look-gets-the-theme-choice) (2026-12-21): "Device", one pill.

## 2. Where does the theme choice go?

**Decision:** in the top bar, at the left, for now (Roel, 2026-12-08): "Go with your suggestion for now, but later I want to move it to a Settings page." The plan got a later item for the Settings page. The button opens a small menu.

**Alternatives**
- **Top bar, left (chosen, for now):** a sun or moon button (44 px). One tap, on every screen, also before login exists.
- On "About this version": calmer, but hard to find. The build would wait for the recipes work.
- On the account page: the page only exists once login is on, so nobody could use light mode until then.

**Why:** it works on every screen right away. **Undo:** cheap; the move to a Settings page is already planned.

**Replaced by** [record 4 of Language](20261207-language.md#4-where-does-the-way-to-the-settings-page-go-now-that-the-theme-button-leaves-the-top-bar) (2026-12-13): the theme choice moves to the Settings page.

## 3. Which pages get light mode?

**Decision:** the app only. The install page and the "service down" page stay dark (Roel, 2026-12-08). The down page's security rules block what it needs to read the choice, and its new palette was already a later follow-up (Roel, 2026-12-07).

**Alternatives**
- **The app only (chosen):** people see the install page once, before they could choose.
- The app and the install page: more work. Its colours move to a shared palette, and four install views are tested in both modes.

**Why:** less work for a page people see once. **Undo:** possible, at the cost of that extra work.

**Replaced by** [record 8 of Install page](20261207-install-page.md#8-what-does-the-landing-page-show-besides-how-to-install-rsipe) (2026-12-22), in part: the install page has a light palette too.
**Replaced by** [record 12 of Hosting](20261206-hosting.md#12-which-look-does-the-down-page-get) (2026-12-22), in part: the down page has a light palette too and follows the device.

## 4. Which light colours does the app use?

**Decision:** the colours as drawn in the mockup (Roel, 2026-12-08): "I can't see it right now but you can continue and I'll do some steering later. So, approve as drawn." Roel may still change them after he has looked.

**Alternatives** (every text pair at least 4.5:1, computed)
- **Approve as drawn (chosen):** light grey background, slightly lighter grey bars and cards, no bright white. The build computes every pair again and runs the accessibility check on every screen in light mode.
- Lighter background: closer to white. Still passes: accent 5.7:1, muted text 6.1:1.
- Darker grey background: softer, less glare. Still passes: accent 4.9:1, muted text 5.4:1.

**Why:** Roel asked for the same blue accent and no bright white (2026-12-07). The normal blue is only 2.4:1 on a light background, so text and buttons use a darker shade of it. **Undo:** cheap; the colours are one block and a test checks every pair.

**Replaced by** [record 1 of App style](20261222-app-style.md#1-which-look-does-the-app-get) (2026-12-22): the look "Calm" and its colours.

## 5. What word and look gets the theme choice?

**Decision:** the same three-part pill as the language choice, Light | Device | Dark, the automatic choice in the middle and named "Device", and the "Now light/dark" note under the pill only while Device is picked (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **The pill with "Device" (chosen):** one look for every three-way choice; "Same as device" wraps the pill on a phone, "Device" fits (measured on the mockup).
- The radio rows with "Same as device": the old look, and the long word wraps.

**Why:** one look for every three-way choice. **Undo:** easy, client.

**Replaces** [record 1](#1-how-does-someone-pick-light-mode) for the word and the look; the three choices and the default stay.
