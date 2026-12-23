# landing-pictures

Takes the 18 pictures of the page at `/` (9 per language) from the real app, in the installed Google Chrome: in the dark theme, and the start screen once more in light. It fills an empty database with made-up recipes and members, and writes WebP files into `src/RSipe.App/wwwroot/img/landing/`. The pictures are committed; CI does not run this.

Take them again when the app looks different, in Git Bash from the repo folder:

```bash
node tools/landing-pictures/take-pictures.mjs
```

One command does the whole run: it installs the packages when they are missing (`npm ci`), makes a new database in a temp folder, starts the app on a free port, takes the pictures, then stops the app by its PID with its whole process tree and deletes the folder, also after an error. It takes no address: it writes only to the app it starts itself, never to a server that others use. It needs the .NET SDK and runs `dotnet tool restore` and `dotnet ef database update` itself.

- **It stops** when a photo is missing from a picture. It uses the app's class names, so a change of the layout can need a change here.
- **Look at each picture** after a run, and check the `alt` texts in `index.html` and `index.nl.html` against them. `LandingPictureTests` checks the sizes.

## Photos

The four photos in `photos/` are from Wikimedia Commons (licences read on 2026-12-22). None needs a credit.

| File | Title on Commons | Licence |
|---|---|---|
| `basil-rice.jpg` | Ka-phrao mu (basil fried minced pork) with rice & egg, Bangkok, 2017-11-07 (2) | CC0 |
| `noodle-soup.jpg` | 3 mushroom curry noodle soup with phở - Pho 2025-11-12 | CC0 |
| `tofu-bowl.jpg` | Tofu & Mushroom Curry Don (V) - Sunoso 2023-11-28 | CC0 |
| `fried-rice.jpg` | Thai style peanut fried rice | Public domain |
