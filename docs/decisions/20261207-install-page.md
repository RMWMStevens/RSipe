# Install page

Source: the features "Install page", on 2026-12-07, "App without browser toolbars", on 2026-12-15, "Landing page with screenshots and reasons to use it" and "Maintenance pass 2026-12-22 evening", on 2026-12-22, and "Landing page wording, join check, import order", on 2026-12-23. Only Roel's decisions are here.

## 1. When does the install page go live?

**Decision:** as soon as it is built (Roel, 2026-12-07; alternatives from the design question). The page says RSipe is still being built and is invite-only.

**Alternatives**
- **As soon as it is built (chosen).**
- **Later, just before v1:** design it now, build it when login and recipes are close; "coming soon" stays until then.

**Why:** family and the iPhone tester can then install the early app and try the steps. **Undo:** not applicable: the page went live when built.

## 2. Should the page also download the app in the background?

**Decision:** yes (Roel, 2026-12-07: "Pre-download is part of this piece"; alternatives from the design question). Not on iPhone and iPad, and not when the phone has Data Saver on. Who chose those two exceptions is not recorded: they are in the design's scope.

**Alternatives**
- **Yes, in this piece (chosen).**
- **Later, on its own:** only the install page now; the pre-download gets its own note.

**Why:** the app downloads itself on its first start (2762 KiB on the main version at the time); the page can do it earlier. **Undo:** cheap: one block of the page's script.

## 3. Which colours does the install page use?

**Decision:** a blue accent on a neutral dark background, in place of the orange `#e8895c` on the blue-tinted `#16181d` (Roel, 2026-12-07, from a note line; alternatives from the note). Mockup palette: background `#161616`, panel `#232323`, text `#ececec`, muted text `#a3a3a3`, accent `#5b9dff` (6.7:1, computed with the WCAG formula).

**Alternatives**
- **Blue on neutral dark (chosen).**
- **The first mockup's orange:** `#e8895c` on the blue-tinted `#16181d`.

**Why:** the orange "reminds me too much of your color scheme" (Roel). **Undo:** easy: the colour values, with a contrast check.

**Replaced by** [record 8](#8-what-does-the-landing-page-show-besides-how-to-install-rsipe) (2026-12-22), in part: the page now follows the device, light or dark.

## 4. Does the whole product get the new palette?

**Decision:** yes: the app in requirement R10 of the install page, and the down page as a follow-up of the wiring chat (Roel, 2026-12-07, from a note line; alternatives from the design question).

**Alternatives**
- **The whole product (chosen).**
- **Only the install page:** the app and the down page keep the orange for now; decide later.

**Why:** one look everywhere (the option's own words). **Undo:** moderate: the colours of the app, the install page and the share page, with contrast checks.

## 5. Does iPad get its own install steps?

**Decision:** yes. The steps follow Apple's iPad guide: Share, then View More / Toon meer (iPadOS 27) or More (iPadOS 26), then Add to Home Screen (Roel, 2026-12-07, from a note line; alternatives from the design question).

**Alternatives**
- **iPad gets its own steps (chosen).**
- **Treat iPad like a PC:** iPad shows "Open RSipe" and runs in a Safari tab, like a computer.

**Why:** a tablet in the kitchen suits cooking mode, and it costs a few lines of text. **Undo:** cheap, a few lines of text.

## 6. Are the iPhone and iPad install steps tested on a device before they ship?

**Decision:** no: keep the steps, skip the test (Roel, 2026-12-07: "Keep the steps, skip the test", from a note line; alternatives from the design question). The steps come from Apple's own pages, and R4 covers a saved `/`. R3 is checked in emulation only; the device check waits until after the deploy.

**Alternatives**
- **Keep the steps, skip the test (chosen).**
- **Leave iPhone and iPad out:** they get the PC view ("Open RSipe" in Safari) with no steps, added once someone can test.

**Why:** nobody can test on an iPhone now. **Undo:** the device check can still be done after the deploy.

## 7. Does the app offer to install itself?

**Decision:** yes: a banner in the app, on an Android phone, in a browser tab (Roel, 2026-12-15, from the autopilot question). Close hides it on that device.

**Alternatives**
- **A banner in the app (chosen):** Chrome gets an Install button, other browsers the menu step.
- The install page only.

**Why:** a member who opens `/app/` from a link or a bookmark never sees the install page, and an installed app has no browser bars. **Undo:** easy: remove the banner from `MainLayout.razor`.

## 8. What does the landing page show besides how to install RSipe?

**Decision:** pictures of RSipe and some of its features, and a list of reasons to use it (Roel, 2026-12-22, from a note line). He left the design to Claude, which took the app's look "Calm", light or dark as the device asks.

**Alternatives**
- No other options were weighed: Roel's wish.

**Why:** "update the RSipe landing page (not the app) with screenshots of mockups of what it looks like and certain features. List why someone might want to use it" (Roel). **Undo:** easy: the two pages, one stylesheet and the pictures.

**Replaces** [record 3](#3-which-colours-does-the-install-page-use), [record 11 of Hosting](20261206-hosting.md#11-what-do-the-landing-page-and-the-down-page-look-like-and-in-which-language) and [record 3 of Light and dark theme](20261208-light-mode.md#3-which-pages-get-light-mode), in part.

## 9. Which theme do the landing page's pictures show?

**Decision:** mainly the dark theme, with one comparison of dark next to light (Roel, 2026-12-22, from a note line). Claude chose the start screen for the comparison, below the feature cards.

**Alternatives**
- **Mainly dark, one comparison (chosen):** a visitor sees both themes, for one extra picture per language.
- **All light:** one set, which reads well on a light and a dark page, but does not show the dark theme.
- **All dark:** no extra picture, but a visitor does not see that a light theme exists.

**Why:** Roel's wish: "show mainly dark mode screenshots on the landing page, with one showcase of dark next to light". **Undo:** easy: the theme in `tools/landing-pictures/`, one block in each page and the pictures.

## 10. When are the landing page's pictures taken again?

**Decision:** now, in the maintenance pass's pull request (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Retake now (chosen, recommended):** 18 pictures from the current app, new descriptions and docs, and the mockup code leaves the picture script.
- Design it first: a tracker row, and the old pictures stay for now.
- Leave it as the open step of the landing page's note: no work now, old pictures longer.

**Why:** the style pull requests the retake waited for are merged, and the pictures showed the old look. **Undo:** easy.

## 11. How are the features written out on the landing page?

**Decision:** as a list with everything in view, next to the tiles and pictures (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **A list with everything in view (chosen):** a visitor reads it all without tapping.
- Rows that open: shorter on a phone, but most people won't open all.

**Why:** "not only as the plain tiles that do nothing" (his note of 2026-12-23). **Undo:** easy.

## 12. How does the landing page talk?

**Decision:** casual, as if Roel wrote it himself, without text links; the mockup's words (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Casual, without text links (chosen):** the words of the design's copy sheet, in English and Dutch.
- The same plus a line in the first person about why he made RSipe.

**Why:** it read "a bit formal and business-like" (his note of 2026-12-23). **Undo:** easy.

## 13. Who retakes the landing page's pictures, and when?

**Decision:** one script, run in a maintenance pass when the app's look changed (Roel, 2026-12-23, his own words).

**Alternatives**
- No other options were weighed: Roel's wish.

**Why:** not given. **Undo:** easy. Builds on [record 10](#10-when-are-the-landing-pages-pictures-taken-again).
