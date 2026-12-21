# Settings

The Settings page holds the choices a device keeps: the **language** (Same as device, Nederlands or English), the **theme** (Same as device, Light or Dark), the [freezer reminder](freezer-reminders.md) (off, or on with a time) and the [group invitation notices](group-invitation-notices.md) (off or on). It is at `/app/settings`, and the only way in is the "Settings" card on the [account page](accounts.md#the-app), after Food rules. All are per device, not per member: they live in the browser's `localStorage`, and the reminder and the invitation notices also on the server. The page belongs to the account pages, so signed-out people see the sign-in form there, as on Food rules.

```mermaid
block-beta
    columns 1
    block:top:1
        columns 3
        space title["RSipe"] account["Account button"]
    end
    block:row:1
        columns 3
        back["‹ Back"] h1["Settings"] space
    end
    block:lang:1
        columns 1
        legendL["Language"]
        note["The app restarts when you change the language."]
        same["(o) Same as device, Now English"]
        nl["( ) Nederlands"]
        en["( ) English"]
    end
    block:theme:1
        columns 1
        legendT["Theme"]
        tsame["(o) Same as device, Now dark"]
        light["( ) Light"]
        dark["( ) Dark"]
    end
    block:remind:1
        columns 1
        legendR["Freezer reminders"]
        on["[ ] Remind me on this device"]
    end
    block:invites:1
        columns 1
        legendI["Group invitations"]
        notify["[ ] Notify me on this device"]
    end
```

## The page

- **Layout:** the back button ("Back", to Account) and the title "Settings" in one row (as Food rules and People, see [Navigation](navigation.md#the-back-button)), then four fieldsets, each with a legend: "Language" and "Theme" with radio buttons, "Freezer reminders" with a tick box and, when ticked, the time, and "Group invitations" with a tick box. A row is at least 48 px high and uses the `.choice-option` rules of `css/menus-and-settings.css`, the same rows the [sort menu](pins-and-views.md) uses. The checked row has the `--selected` background and bold text. While a tick box's or the time pick's call runs, the control keeps the focus and looks dimmed (`aria-disabled`, not `disabled`); a second press or pick does nothing until the call ends ([record 32](../decisions/20261210-navigation.md#32-how-do-the-settings-tick-boxes-and-the-time-pick-behave-while-their-call-runs), [Focus rings and long press](focus-and-long-press.md#a-control-that-is-off-during-its-call)). Palette variables only, so the contrast is the one in [Theme](theme.md#the-palettes).
- **After the first render:** the page reads the language and the theme after Blazor's first render, behind `Task.Yield()`, so a start on `/app/settings` runs no JS call before the first screen ([Fast start](../fast-start.md), rules 2 and 5). The fieldsets show after that read.
- **The top bar** has no theme or language control: it holds the logo and "RSipe" at the left of the bar's contents and the buttons at the right of them.
- **Short words:** "Settings" ("Instellingen"), "Language" ("Taal"), "Theme" ("Thema"), the back button "Back".

## Language

```mermaid
sequenceDiagram
    participant Page as SettingsPage.razor
    participant JS as js/app.js
    participant Store as localStorage
    participant App as Blazor app

    Page->>JS: rsipe.languageChoice.choose("nl"), through [JSImport]
    JS->>Store: Write rsipe.language (Same as device removes it)
    alt the browser would not keep it
        JS-->>Page: false
        Page->>Page: Show "Can't save this on this device." and stay
    else kept
        JS-->>Page: true
        Page->>Page: The new language differs from the one shown?
        Page->>App: Navigation.NavigateTo(Uri, forceLoad: true)
        Note over App: The reload runs js/app.js in the head: html lang, "Preparing…" and the .NET culture follow the choice from the first paint
    end
```

1. **Three choices.** Same as device (the default) keeps the rule of [Languages](languages.md): the first Dutch or English language of the browser, else English. It says what it gives now: "Now English" ("Nu Nederlands" in a Dutch app, "Now Nederlands" in an English one: the language name is always written in its own language). Nederlands and English are always written in their own language, so someone who can't read the app's language finds theirs. Each name is marked with its own `lang` (a screen reader reads "Nederlands" in a Dutch voice, WCAG 3.1.2), also the name in the "Now …" line.
2. **Kept per device.** The choice is `nl` or `en` under `rsipe.language` in `localStorage`; Same as device removes the key. `js/app.js` reads it in the head, before the first paint, so `<html lang>`, the caption under the start animation and the .NET culture (`AppCulture.cs`) follow it from the start. An unknown stored value counts as nothing stored.
3. **A pick restarts the app.** Blazor WebAssembly reads the culture once, at start, so a pick reloads the app on the Settings page, with no question first ([Microsoft's sample](https://learn.microsoft.com/aspnet/core/blazor/globalization-localization#dynamically-set-the-client-side-culture-by-user-preference) does the same with `forceLoad: true`). Every text, format, unit and ingredient name then shows in the new language. A recipe that is open in the editor and not saved is lost ([record 7 of Language](../decisions/20261207-language.md#7-what-happens-when-a-language-change-restarts-the-app-while-a-recipe-is-not-saved-yet)); a line above the choices says the app restarts.
4. **No restart when nothing changes.** A pick that gives the language already shown, such as Same as device on an English device after English, is stored and does not reload. The page compares the new language with the culture the app runs in.
5. **Without `localStorage`** (blocked, or private mode) the language follows the browser. A pick shows "Can't save this on this device." ("Kan dit niet bewaren op dit apparaat.") and does not restart, because the restart would read nothing and undo the pick. The fieldset is drawn again (`@key`), so the checked button goes back to the stored choice, and the focus moves to it.
6. **The sign-in code mail** follows the app's language (`SignInForm.razor` sends the current UI culture), so after a sign-out a code asked for on the device arrives in the chosen language. The invite mail uses the language the admin picks on People.
7. **Not covered:** `/` (the install page) and `/r/{code}` (a shared recipe) are built on the server from `Accept-Language`, so they can't read the device's choice and keep following the browser. The fallback page stays in both languages.

## Theme

The three choices and how the theme is applied are in [Theme](theme.md#choosing-the-theme). On this page a pick applies at once, without a reload, and is stored under `rsipe.theme`; Same as device removes the key and follows the device while the app is open. It says "Now light" or "Now dark", read when the page opens. Without `localStorage`, a pick lasts until the app closes.

## Freezer reminders

`ReminderSettings.razor` draws this fieldset after the two others are on screen, with `js/push.js`. What it does is in [Freezer reminders](freezer-reminders.md).

## Group invitations

`InviteSettings.razor` draws the box under it: "Notify me on this device", off by default, per device and apart from the reminder. It needs the browser's permission, like the reminder. What it does is in [Group invitation notices](group-invitation-notices.md#settings-and-the-subscription).

## Checks

- `tests/js/app-language.test.mjs`: the language per stored value and browser list, the invalid value, a blocked `localStorage`, and `rsipe.languageChoice` (`choice`, `device`, `choose`). `tests/js/app-theme.test.mjs`: the theme. `node --test tests/js/*.test.mjs`, in the `build` job.
- The page itself runs in the browser, so it has no unit test: it was checked with a script in Edge on a published build (the feature's note).

## Files

- `src/RSipe.Client/Pages/SettingsPage.razor`, `src/RSipe.Client/Pages/AccountPage.razor`, `src/RSipe.Client/Components/ReminderSettings.razor`, `src/RSipe.Client/Components/InviteSettings.razor`, `src/RSipe.Client/Components/NameInSentence.razor` (the device's language name in "Now Nederlands")
- `src/RSipe.Client/Services/BrowserLanguage.cs`, `src/RSipe.Client/Services/BrowserTheme.cs`
- `src/RSipe.Client/wwwroot/js/app.js`, `src/RSipe.Client/wwwroot/css/menus-and-settings.css`
- `src/RSipe.Client/Layout/MainLayout.razor`
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx`
- `tests/js/app-language.test.mjs`, `tests/js/app-theme.test.mjs`
