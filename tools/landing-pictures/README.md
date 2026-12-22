# landing-pictures

Takes the 18 pictures of the page at `/` (9 per language) from the real app, in the installed Google Chrome: in the dark theme, and the start screen once more in light. It fills an empty database with made-up recipes and members, and writes WebP files into `src/RSipe.App/wwwroot/img/landing/`. The pictures are committed; CI does not run this.

Take them again when the app looks different. Start the app on a **new** database (a second run on the same one fails), in Git Bash from the repo folder:

```bash
scratch="$(cygpath -m "$(mktemp -d)")"
export ConnectionStrings__RSipe="Data Source=$scratch/rsipe.db" Photos__Folder="$scratch/photos" ASPNETCORE_ENVIRONMENT=Development
dotnet tool restore
dotnet ef database update --project src/RSipe.DAL --startup-project src/RSipe.App
dotnet run --project src/RSipe.App -c Release --no-launch-profile --urls http://127.0.0.1:5199
```

Then, in a second window:

```bash
cd tools/landing-pictures
npm ci
node take-pictures.mjs http://127.0.0.1:5199
```

- **A CSS file** as a second argument is laid over the app before each picture. The pictures in the repo were taken with the stylesheet of the look "Calm" from the style mockup (project notes, `20261222-app-style-refresh/refresh.css`), because the app did not have that look yet. Once the app has it, leave the argument out.
- **Only a local app:** the script writes members and recipes, so it refuses any other address.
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
