# Settings

The Settings page holds the choices a device keeps, in four groups, and for the admin a fifth, **Admin**. **Look:** the theme (Device, Light or Dark), the look (Calm or Ink and yellow), the accent colour, the text size, the navigation (Bottom bar or Top bar) and the switch "Ask before quitting". **Language:** Device, Nederlands or English. **Recipes:** the switch "Show recipe history" for the [recipe history](recipe-history.md) (`rsipe.history`, off by default; a sign-out keeps it). **Notifications on this device:** the [freezer reminder](freezer-reminders.md) (off, or on with a time), and the [group invitation notices](group-invitation-notices.md) (off or on). **Admin:** the [join request notices](join-requests.md#telling-the-admin) (off or on). "Device" is the automatic choice: it follows what the device gives. It is at `/app/settings`, and the only way in is the "Settings" row on the [account page](accounts.md#the-app), after Food rules. All are per device, not per member: they live in the browser's `localStorage`, and the reminder and the notices also on the server. The page belongs to the account pages, so signed-out people see the sign-in form there, as on Food rules. On a wide window Look is the left column and the other groups the right one ([Wide layout](wide-layout.md#the-other-pages)).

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
    block:look:1
        columns 1
        lookH["Look"]
        theme["Theme: [ Light ] [ Device ] [ Dark ]"]
        lookP["Look: [ Calm ] [ Ink and yellow ]"]
        accent["Accent colour: (Blue) (Green) (Plum) (Graphite)"]
        size["Text size: [ Normal ] [ Large ] [ Larger ]"]
        nav["Navigation: [ Bottom bar ] [ Top bar ]"]
        navNote["A wide window always has the top bar."]
        quit["Ask before quitting (switch)"]
    end
    block:lang:1
        columns 1
        langH["Language"]
        pillL["[ Dutch flag ] [ Device icon ] [ UK flag ]"]
        note["The app restarts when you change the language."]
    end
    block:rec:1
        columns 1
        recH["Recipes"]
        hist["Show recipe history (switch)"]
    end
    block:notes:1
        columns 1
        notesH["Notifications on this device"]
        remind["Freezer reminders (switch)"]
        invites["Group invitations (switch)"]
    end
    block:admin:1
        columns 1
        adminH["Admin (admin only)"]
        requests["Join requests (switch)"]
    end
```

The wireframe shows the top bar. With the bottom bar, the arrow and the title are at the top, and the tabs are at the bottom ([Main navigation](main-navigation.md)).

## The page

- **Layout:** the back button ("Back", to Account) and the title "Settings" in one row (as Food rules and People, see [Navigation](navigation.md#the-back-button)), then the groups, each a heading and a card of rows (`.set-card`, `.set-row`). Theme, look, text size and navigation are pills (`.lang-switch`, real radio buttons). The accent colour is a row of swatches: real radio buttons, each a round sample with its colour's name, and a tick on the picked one. The reminder and the notices are rows with a switch (a checkbox with `role="switch"`), and the reminder shows its time pick while on. While offline, "This needs a connection." takes the place of the notification rows. A pill part, a swatch and a switch row are at least 44 px high; a text pill's picked part is filled and bold, so the pick is not shown by colour alone. The theme pill has the automatic choice in the middle, as on the [Import page](import.md#what-the-user-sees) and page 1 of the editor. App language also keeps Device in the middle, with flags for Nederlands and English, a device SVG, visually hidden accessible names and a tick on the checked part. `.lang-switch.app-language` never wraps; the other pills keep their text and wrapping. While Device is picked, a note under the pill says what the device gives now ("Now English", "Now dark"). While a switch's or the time pick's call runs, the control keeps the focus and looks dimmed (`aria-disabled`, not `disabled`); a second press or pick does nothing until the call ends ([record 9 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#9-how-do-the-settings-tick-boxes-and-the-time-pick-behave-while-their-call-runs), [Focus rings and long press](focus-and-long-press.md#a-control-that-is-off-during-its-call)). Palette variables only, so the contrast is the one in [Looks and palettes](palettes.md).
- **After the first render:** the page reads the choices after Blazor's first render, behind `Task.Yield()`, so a start on `/app/settings` runs no JS call before the first screen ([Fast start](../fast-start.md), rules 2 and 5). The groups show after that read.
- **The top bar** has no theme or language control: it holds the logo and "RSipe" at the left of the bar's contents and the buttons at the right of them.
- **Short words:** "Settings" ("Instellingen"), "Language" ("Taal"), "Theme" ("Thema"), "Look" ("Uiterlijk" for the group, "Stijl" for the pill), the back button "Back".

## Language

```mermaid
sequenceDiagram
    participant Page as SettingsPage.razor
    participant JS as js/app.js
    participant Store as localStorage
    participant App as Blazor app

    Page->>JS: rsipe.languageChoice.choose("nl"), through [JSImport]
    JS->>Store: Write rsipe.language (Device removes it)
    alt the browser would not keep it
        JS-->>Page: false
        Page->>Page: Show "Can't save this on this device." and stay
    else kept
        JS-->>Page: true
        Page->>Page: The new language differs from the one shown?
        Page->>App: Navigation.Refresh(forceReload: true)
        Note over App: The reload runs js/app.js in the head: html lang, "Preparing…" and the .NET culture follow the choice from the first paint
    end
```

1. **Three choices.** Device (the default) keeps the rule of [Languages](languages.md): the first Dutch or English language of the browser, else English. While Device is picked, the note under the pill says what it gives now: "Now English" ("Nu Nederlands" in a Dutch app, "Now Nederlands" in an English one: the language name is always written in its own language). Nederlands and English are always written in their own language, so someone who can't read the app's language finds theirs. Each name is marked with its own `lang` (a screen reader reads "Nederlands" in a Dutch voice, WCAG 3.1.2), also the name in the "Now …" line. The two language parts keep their flags; Device has a decorative device icon. All three names are visually hidden, but stay the radios' accessible names with their `lang` attributes; a tick marks the checked part.
2. **Kept per device.** The choice is `nl` or `en` under `rsipe.language` in `localStorage`; Device removes the key. `js/app.js` reads it in the head, before the first paint, so `<html lang>`, the caption under the start animation and the .NET culture (`AppCulture.cs`) follow it from the start. An unknown stored value counts as nothing stored.
3. **A pick restarts the app.** Blazor WebAssembly reads the culture once, at start, so a pick reloads the app on the Settings page, with no question first ([Microsoft's sample](https://learn.microsoft.com/aspnet/core/blazor/globalization-localization#dynamically-set-the-client-side-culture-by-user-preference) does the same with `forceLoad: true`). Every text, format, unit and ingredient name then shows in the new language. A recipe that is open in the editor and not saved is lost ([record 7 of Language](../decisions/20261207-language.md#7-what-happens-when-a-language-change-restarts-the-app-while-a-recipe-is-not-saved-yet)); a line under the pill says the app restarts.
4. **No restart when nothing changes.** A pick that gives the language already shown, such as Device on an English device after English, is stored and does not reload. The page compares the new language with the culture the app runs in.
5. **Without `localStorage`** (blocked, or private mode) the language follows the browser. A pick shows "Can't save this on this device." ("Kan dit niet opslaan op dit apparaat.") and does not restart, because the restart would read nothing and undo the pick. The fieldset is drawn again (`@key`), so the checked part goes back to the stored choice, and the focus moves to it.
6. **The sign-in code mail** follows the app's language (`SignInForm.razor` sends the current UI culture), so after a sign-out a code asked for on the device arrives in the chosen language. The invite mail uses the language the admin picks on People.
7. **Not covered:** `/` (the install page) and `/r/{code}` (a shared recipe) are built on the server from `Accept-Language`, so they can't read the device's choice and keep following the browser. The fallback page stays in both languages.

## Theme, look, accent and text size

How they are applied is in [Theme](theme.md#choosing-the-theme), and what each gives in [Looks, palettes and sizes](palettes.md). On this page a pick applies at once, without a reload, and is stored under `rsipe.theme`, `rsipe.look`, `rsipe.accent` or `rsipe.textSize`; Device removes the theme's key and follows the device while the app is open. While Device is picked, the note under the theme says "Now light" or "Now dark", read when the page opens. The accent row offers the colours of the picked look, so another look draws it again. Without `localStorage`, a pick lasts until the app closes.

## Navigation

"Bottom bar" (the default) or "Top bar": where the main places are on a phone ([Main navigation](main-navigation.md)). A pick applies at once and is stored under `rsipe.navigation`. A line under the pill says that a wide window always has the top bar. The pill shows the stored pick there too.

## Ask before quitting

A switch under Navigation, on until turned off, stored under `rsipe.quit`: whether Back on the start screen of the installed app asks first, on Android. What it does is in [Back and quitting](back-and-quitting.md#quitting-the-installed-app). The row shows in a browser tab too.

## Freezer reminders

`ReminderSettings.razor` draws this row after the others are on screen, with `js/push.js`. What it does is in [Freezer reminders](freezer-reminders.md).

## Group invitations

`InviteSettings.razor` draws the row under it, "Group invitations", off by default, per device and apart from the reminder. It needs the browser's permission, like the reminder. What it does is in [Group invitation notices](group-invitation-notices.md#settings-and-the-subscription).

## Join requests

For the admin, the same component draws the row "Join requests" in the Admin group, off by default and per device. What it does is in [Join requests](join-requests.md#telling-the-admin).

A warning under any of these switches is an alert (`role="alert"`) only after a press. One that a row finds by itself, as the page opens, is not read out.

## Checks

- `tests/js/app-language.test.mjs`: the language per stored value and browser list, the invalid value, a blocked `localStorage`, and `rsipe.languageChoice` (`choice`, `device`, `choose`). `tests/js/app-theme.test.mjs`: the theme, look, accent and text size. `tests/js/app-navigation.test.mjs`: the navigation. `node --test tests/js/*.test.mjs`, in the `build` job.
- `SettingsPageMarkupTests` reads the page's markup: the pills with Device in the middle, app language's icons and hidden names, the note only while Device is picked, and the focus path after a refused pick. How the controls behave in a browser (arrow keys, the restart) is checked on a running app.

## Files

- `src/RSipe.Client/Pages/SettingsPage.razor`, `src/RSipe.Client/Pages/AccountPage.razor`, `src/RSipe.Client/Components/ReminderSettings.razor`, `src/RSipe.Client/Components/InviteSettings.razor`, `src/RSipe.Client/Components/NameInSentence.razor` (the device's language name in "Now Nederlands"), `src/RSipe.Client/Components/LanguageFlag.razor` (the flags in the language pill)
- `src/RSipe.Client/Services/BrowserLanguage.cs`, `src/RSipe.Client/Services/BrowserTheme.cs`, `src/RSipe.Client/Services/QuitChoice.cs`
- `src/RSipe.Client/wwwroot/js/app.js`, `src/RSipe.Client/wwwroot/css/menus-and-settings.css` (the settings groups and rows), `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (the `.lang-switch` pill and the switch)
- `src/RSipe.Client/Layout/MainLayout.razor`
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx`
- `src/RSipe.Client/wwwroot/css/navigation.css`
- `tests/js/app-language.test.mjs`, `tests/js/app-theme.test.mjs`, `tests/js/app-navigation.test.mjs`, `tests/RSipe.App.Tests/SettingsPageMarkupTests.cs`
