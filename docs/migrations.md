# Migrations

How RSipe changes its database schema without losing data. Every migration follows the rules below. Before the deploy runs a migration on rsipe.com, it copies the database, so a migration that fails or does damage can be undone by putting the copy back.

## Rules

1. **Add, don't rename or drop.** The deploy migrates before it switches to the new release, and when the new release is not healthy, it switches back to the release before, on the new schema. So a migration must also work with the release before it: add a table, or a column that may be empty or has a default. Don't rename or drop a table or column, and don't change a column's type. Removing one takes two releases: first a release that no longer uses it, then a later one whose migration drops it.
2. **An undo is a new migration.** The deploy can't migrate down. A revert of the PR doesn't undo a migration either: its tables and its row in `__EFMigrationsHistory` stay, and EF Core ignores an applied migration it doesn't know. Adding the same tables again later then fails with "table already exists". To undo a migration, add a new one that undoes it, or [put a copy back](#put-a-copy-back).
3. **Parallel branches clash in the model snapshot.** Migration files have unique names with a time stamp, so only `RSipeDbContextModelSnapshot.cs` can clash. Never merge that file by hand. On the branch that merges second: remove its migration with `dotnet ef migrations remove --project src/RSipe.DAL --startup-project src/RSipe.App` (add `--force` when your local database has it applied: that takes it out of the database too), merge `main`, then add the migration again. A snapshot that doesn't match the model makes the bundle fail with `PendingModelChangesWarning`, so CI's bundle run on `main` stops it before the deploy. A migration with an older time stamp that merges later still runs.
4. **The app never migrates.** Only the migration bundle does, during the deploy. Until it has run, [health](features/health.md) gives 503.
5. **A later seed leaves the admin's work alone.** The [admin](features/admin-ingredients.md) edits and removes catalogue ingredients. A migration that seeds ingredients again finds a row by its normalized Dutch or English name, skips a row with `EditedByAdminAt`, and skips a name that `RemovedIngredients` holds, so it never brings back a typo or overwrites a label. A seed of a column the admin cannot edit (such as days fresh) fills an edited row too.

## Add and apply a migration locally

From the repo root:

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/RSipe.DAL --startup-project src/RSipe.App
dotnet ef database update --project src/RSipe.DAL --startup-project src/RSipe.App
```

The last command applies every new migration to `src/RSipe.App/rsipe.dev.db`, the Development database, which git ignores. Add a line for the new migration under [Migrations so far](#migrations-so-far).

## A copy before each migration

```mermaid
flowchart TD
    Checked["Release unpacked and checked"] --> Exists{"rsipe.db exists?"}
    Exists -->|no| NoCopy["No copy: bundle, then switch"]
    Exists -->|yes| Copy["rsipe-com-db-copy: VACUUM INTO a temporary file, PRAGMA quick_check, rename"]
    Copy -->|fails| Stop["Deploy stops; the live release and the database stay as they were"]
    Copy -->|ok| Bundle["Migration bundle in rsipe-com-migrate.service"]
    Bundle -->|fails| KeptFailed["Copy kept; deploy stops"]
    Bundle -->|ok| Changed{"Migration history changed?"}
    Changed -->|no| Removed["Copy removed"]
    Changed -->|"yes, or unreadable"| Kept["Copy kept"]
    Removed --> Prune["Keep the newest 5 copies, none older than 30 days"]
    Kept --> Prune
    Prune --> Switch["Switch to the new release"]
```

- **The copy step** is `deploy/rsipe-com-db-copy.sh`, installed as `/usr/local/bin/rsipe-com-db-copy` next to the deploy script, which finds it there. It uses the `sqlite3` program: `VACUUM INTO` writes a temporary file next to the copy, `PRAGMA quick_check` on that file must give `ok`, and only then is it renamed. So a copy is never half written, and the temporary file is removed in every case. `VACUUM INTO` reads one consistent state of the database while the app keeps working. The step runs outside the app's sandbox, so it reads the database with `trusted_schema=OFF` and checks the copy in `sqlite3`'s `-safe` mode: a function in the database's schema can't run.
- **Where:** `~/app/backups/`, mode 700, each copy mode 600. The app and the bundle can write only to `~/app/data`, so they can't change or delete a copy.
- **Name:** `{time}-{release id}.db`, for example `20261208112233-20261208101500-bb0936f.db`. The time is UTC, `yyyyMMddHHmmss`. The release is the one that ran on the copy's schema, or `none` before the first release.
- **Which copies stay:** the deploy keeps the copy when the bundle failed, or when the migration history changed or can't be read (the deploy says which). When no migration ran, it removes the copy. So the copies follow migrations, and a day with many deploys doesn't push out the copy of a migration.
- **How many:** after the bundle, a deploy with a database keeps the newest 5 copies and removes copies older than 30 days, by the time in their names. Other files in the folder stay. The 30 days also bound how long deleted data stays in a copy; a copy that turns 30 days old goes at the next deploy.
- **When it can't copy:** without `sqlite3`, without the copy step, or when the copy or its check fails, the deploy stops before the bundle. Its message says how to fix it, and the live release and the database stay as they were. Without a database file, on a first deploy, there is nothing to copy and the deploy goes on.
- The copies are on the same server as the database: they undo a migration, not the loss of the server. The [nightly backups](features/backups.md) on the home server cover that, with the same copy step.

## Put a copy back

**After a failed migration:** the deploy stopped with "the migration failed" or a time-out, and named the copy it kept. The release before still runs, on a database that the migration may have left half done: a migration that rebuilds a SQLite table is not atomic. Put back the copy the deploy named. After several failed deploys in a row, take the copy of the first one: the later copies hold the half-done state.

**After a migration that did damage:** the migration went live, then turned out wrong. First revert its PR and let that deploy finish, so the live release doesn't have the migration and no later deploy runs it again. Then put back the copy that the migration's deploy kept: its name holds the release before it. Everything written after the copy is lost. When people have written data since, a new migration that repairs the damage is often better. After the copy is back, the migration's history row is gone too, so the fixed migration may differ from the wrong one.

Merge nothing while you put a copy back: a deploy would restart the app and run a bundle halfway through.

The recipe photos are files in `~/app/data/photos`, not in the database, so a copy puts back only the rows that name them. A copy from the last 30 days finds its photos there, because the server deletes a replaced or removed photo only 30 days after it stopped being used ([Photos](features/photos-server.md#storage-and-the-sweep)). When the photo folder is gone, [put the photos back](features/backups.md#put-the-photos-back-on-the-server) too. The migration `AddRecipePhotos` only adds the table `RecipePhotos`.

Each block runs as root on the server and checks the host name first: `{server}` stands for that name, which the repository does not hold. They run `sqlite3` as `rsipe`, so every file keeps its owner.

### 1. See the copies (read only)

```bash
if [ "$(hostname)" = "{server}" ]; then
  h=$(getent passwd rsipe | cut -d: -f6); echo "live release: $(basename "$(readlink -e "$h/app/current")")"
  for f in "$h/app/data/rsipe.db" "$h"/app/backups/*.db; do [ -f "$f" ] && echo "$(basename "$f"), $(stat -c %s "$f") bytes: $(sudo -u rsipe sqlite3 -safe -batch "$f" "SELECT group_concat(MigrationId, ' ') FROM (SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId);")"; done
else echo "STOP: not the server"; fi; echo "--- end"
```

**Expected:** the live release, then a line per file with its migrations. The copy to put back is the newest one without the migration that failed or did damage.

### 2. Put the copy back

Put the copy's name after `c=`. The block stops the app, moves `rsipe.db` and its `-wal` and `-shm` files into a new folder `~/app/backups/replaced-{time}`, puts the copy in place, starts the app and checks its health. It also switches the copy to WAL mode: `VACUUM INTO` writes a copy in rollback journal mode, and EF Core sets WAL mode only when it creates a database.

```bash
if [ "$(hostname)" = "{server}" ]; then
  c=COPY-NAME.db
  h=$(getent passwd rsipe | cut -d: -f6); d="$h/app/data"; b="$h/app/backups"; r="$b/replaced-$(date -u +%Y%m%d%H%M%S)"
  if [ -n "$h" ] && [ -f "$b/$c" ] && [ "$(sudo -u rsipe sqlite3 -safe -batch "$b/$c" 'PRAGMA quick_check;')" = "ok" ]; then
    if systemctl stop rsipe-com && install -d -o rsipe -g rsipe -m 700 "$r" && mv "$d"/rsipe.db* "$r"/ &&
      install -o rsipe -g rsipe -m 600 "$b/$c" "$d/rsipe.db" &&
      [ "$(sudo -u rsipe sqlite3 -safe -batch "$d/rsipe.db" 'PRAGMA journal_mode=wal;')" = "wal" ] && systemctl start rsipe-com; then
      sleep 5; curl -fsS --unix-socket /run/rsipe-com/app.sock http://127.0.0.1/api/v1/health; echo; echo "replaced files: $r"; ls -l "$r" "$d"
    else echo "FAILED: see the error above; the app may be stopped. Files already moved are in $r"; ls -l "$r" "$d"; fi
  else echo "STOP: no copy $b/$c, or it fails its check"; fi
else echo "STOP: not the server"; fi; echo "--- end"
```

**Expected:** `{"status":"ok",…}`, the folder with the replaced files, and `rsipe.db` in `~/app/data` owned by `rsipe`. A 503 or no answer: run the undo block, then find out why. A 503 can mean that the live release has a migration the copy lacks. Once the site works on the copy, remove the `replaced-` folder with `rm -r`.

### Undo: put the replaced files back

Put the folder that block 2 printed after `r=`. It moves the database that block 2 put in place into `restored/` in that folder, and the replaced files back.

```bash
if [ "$(hostname)" = "{server}" ]; then
  r=REPLACED-FOLDER
  h=$(getent passwd rsipe | cut -d: -f6); d="$h/app/data"
  if [ -n "$h" ] && [ -f "$r/rsipe.db" ] && [ "${r#"$h/app/backups/replaced-"}" != "$r" ]; then
    if systemctl stop rsipe-com && install -d -o rsipe -g rsipe -m 700 "$r/restored" &&
      { [ ! -e "$d/rsipe.db" ] || mv "$d"/rsipe.db* "$r/restored"/; } && mv "$r"/rsipe.db* "$d"/ && systemctl start rsipe-com; then
      sleep 5; curl -fsS --unix-socket /run/rsipe-com/app.sock http://127.0.0.1/api/v1/health; echo; ls -l "$d"
    else echo "FAILED: see the error above; the app may be stopped"; ls -l "$r" "$r/restored" "$d"; fi
  else echo "STOP: $r is not a replaced- folder with a rsipe.db"; fi
else echo "STOP: not the server"; fi; echo "--- end"
```

**Expected:** `{"status":"ok",…}` and the replaced files back in `~/app/data`, owned by `rsipe`.

### A copy by hand

Before a risky step by hand, or for a drill. It uses the deploy's copy step and name, so later deploys count it with their own copies.

```bash
if [ "$(hostname)" = "{server}" ]; then
  h=$(getent passwd rsipe | cut -d: -f6); c="$(date -u +%Y%m%d%H%M%S)-$(basename "$(readlink -e "$h/app/current")").db"
  sudo -u rsipe mkdir -p -m 700 "$h/app/backups" && sudo -u rsipe /usr/local/bin/rsipe-com-db-copy "$h/app/data/rsipe.db" "$h/app/backups/$c" && echo "copy: $c"
else echo "STOP: not the server"; fi; echo "--- end"
```

**Expected:** `copy: {name}`.

## Migrations so far

The first migration, `Initial`, is empty. The second, `AddRecipes`, adds `Users`, `Ingredients`, `Recipes`, `RecipeIngredients` and `Steps`, and inserts the ingredient seed list; see [Recipe data](features/recipe-data.md#data). The third, `AddLogin`, adds the account columns of `Users` and the tables `Invites`, `SignInCodes`, `Sessions` and `SentMails`; see [Accounts](features/accounts.md#data). `AddShareLinks` adds the table `ShareLinks`; see [Share links](features/share-links.md#data). `AddVariations` adds the tables `Variations`, `VariationChanges` and `VariationSteps`; see [Variations](features/variations.md). `AddGramsPerCup` adds the nullable column `Ingredients.GramsPerCup` and fills it from a seed file; see [Recipe import: reading text](features/import-text.md#grams-per-cup). `AddContributedVariations` adds the tables `ContributedVariations`, `ContributedVariationChanges` and `ContributedVariationSteps`; see [Contributed variations](features/contributed-variations.md#data). `AddFoodRules` adds the table `FoodRules` and the column `Users.Diet`; see [Food rules](features/food-rules-details.md#data). `AddRecipePhotos` adds the table `RecipePhotos`; see [Photos](features/photos-server.md#storage-and-the-sweep). `AddIngredientShortNames` adds the nullable column `Ingredients.ShortNames` and fills it from a seed file; see [Ingredient coverage](features/ingredient-coverage.md#short-words). `AddRecipeViewsAndPins` adds the tables `RecipeViews` and `RecipePins`; see [Pins and views](features/pins-and-views.md). `AddGroups` adds `Groups` and `GroupMembers`; see [Groups](features/groups.md#data). `AddRecipeLanguage` adds the column `Language` to `Recipes` and `ContributedVariations`; see [Recipe data](features/recipe-data.md#recipe-language). `AddGroupFoodRules` adds `Users.DefaultGroupId`, `Groups.Diet` and the table `GroupFoodRules`; see [Group food rules](features/group-food-rules.md). `AddRecipeTranslations` adds the translation columns and the table `TextTranslations`; see [Translations](features/translations-details.md#data). `AddGroupConsent` adds `Users.ShareFoodRules` and `GroupMembers.AcceptedAt`; see [Groups](features/groups.md#data). `AddRecipeContentStamp` adds `Recipes.ContentStamp`; see [Offline recipes](features/offline-recipes.md#the-sync). `AddRecipeOlderViews` adds `Recipes.OlderViews`; see [Pins and views](features/pins-and-views.md#how-long-views-are-kept). `AddIngredientSwaps` adds the table `IngredientSwaps`; see [Swaps](features/swaps.md#data-and-api). `AddWeekMeals` adds `PlannedMeals` and `PlannedMealFrozen`; see [Week plan](features/week-plan.md#data). `AddProductBarcodes` adds `Recipes.SourceBarcode`, `RecipePhotos.FromOpenFoodFacts` and the table `ProductTimes`; see [Barcode scan](features/barcode-scan.md#the-server). `AddPackSizes` adds `Ingredients.PackAmount` and `PackUnit`; see [Shopping list amounts](features/shopping-list-amounts.md#packs). `AddShoppingDays` adds `ShoppingDays` to `Users` and `Groups`; see [Week plan](features/week-plan.md#shopping-days-and-trips). `AddPushReminders` adds `PushKeys` and `PushSubscriptions`; see [Freezer reminders](features/freezer-reminders.md#data-and-privacy). `AddRecipeAdds` adds the table `RecipeAdds`; see [Added recipes](features/added-recipes.md). `AddPlantPackSizes` fills the pack sizes of 13 plant ingredients from a seed file; see [Swaps](features/swaps.md#data-and-api). `AddIngredientAdmin` adds `Ingredients.EditedByAdminAt` and the tables `RemovedIngredients` and `IngredientReplacements`; see [Admin ingredients](features/admin-ingredients.md#data). `AddNutrition` adds the table `NevoFoods` and the columns `Ingredients.NevoCode` and `GramsPerPiece`, and loads the seed files; see [Nutrition](features/nutrition.md#data). `FixNevoLinks` corrects links to NEVO foods and grams per piece from two seed files; see [Nutrition](features/nutrition.md#where-the-values-come-from). `AddInviteNotices` adds `PushSubscriptions.Invites`; see [Group invitation notices](features/group-invitation-notices.md#data). `AddNevoAdditions` adds 49 common foods to the catalogue from a seed file; see [Nutrition](features/nutrition.md#where-the-values-come-from). `AddDaysFresh` fills `Ingredients.DaysFresh` from a seed file and changes no schema; see [Recipe data](features/recipe-data.md#seed-list). `AddImportJobs` adds the table `ImportJobs`; see [Import jobs](features/import-jobs.md#data). `AddRecipeCreateKey` adds the nullable column `Recipes.CreateKey` and a unique index per author; see [Recipe API](features/recipe-api.md#a-create-or-save-that-is-sent-again). `AddDutchIngredients` adds 265 ingredients, weights, search words and label corrections from seed files and changes no schema; see [Recipe data](features/recipe-data.md#seed-list). `AddRecipeSeasons` adds the column `Recipes.Seasons` (0 for none); see [Seasons](features/seasons.md#data-and-api). `AddRecipeOrigins` adds the table `RecipeOrigins`; see [Copy a recipe](features/copy-a-recipe.md#data). `UseUsdaValues` writes the cup weights of USDA FoodData Central and the days fresh of USDA FoodKeeper, sets the values they lack to empty and changes no schema; see [Grams per cup](features/import-text.md#grams-per-cup) and [Recipe data](features/recipe-data.md#seed-list). `AddRecipeNotes` adds the table `RecipeNotes`; see [Personal notes](features/personal-notes.md#data-and-calls). `RemoveCustardWord` clears the search word "custard" of custard powder, and changes no schema; see [Ingredients in steps](features/ingredient-coverage.md#short-words). `AddJoinRequests` adds the table `JoinRequests` and the column `PushSubscriptions.JoinRequests`; see [Join requests](features/join-requests.md#data). `AddTranslationCorrections` adds the nullable columns `TextTranslations.MachineText`, `CorrectedById` and `CorrectedAt`; see [Translation corrections](features/translation-corrections.md). `AddRecipeHistory` adds the table `RecipeRevisions` and the nullable column `Recipes.ContentChangedAt`; see [Recipe history](features/recipe-history.md#data). `AddJoinRequestKnows` adds the nullable column `JoinRequests.Knows`; see [Join requests](features/join-requests.md#data). `AddRecipeRatings` adds the table `RecipeRatings` and the columns `Recipes.RatingCount` and `RatingSum` (0 for none); see [Ratings](features/ratings.md#data-and-calls). `AddStoreChains` adds `Users.StoreChains`, the member's supermarket chains for the offers page; see [Offers](features/offers.md#data). `AddCookedMeals` adds the table `CookedMeals` and the column `Users.RememberWhatIAte` (on for every member, also the ones the release before adds); see [Cooked meals](features/cooked-meals.md#data-and-calls). `AddAtHomeItems` adds the table `AtHomeItems`; see [At home](features/at-home.md#data). `AddDayEntries` adds the table `DayEntries`; see [Ready items and notes](features/day-entries.md#data). `AddCookedMealSavedCents` adds `CookedMeals.SavedCents` (0 for the rows already there and for the ones the release before adds); see [Statistics](features/statistics.md#the-amount-saved). `AddRecipeStyleAndSpice` adds the columns `Recipes.Style` and `Recipes.Spice` (0 for none); see [Recipe data](features/recipe-data.md#data). `AddSpiceLimit` adds the nullable column `SpiceMax` to `Users` and `Groups`; see [Highest spice level](features/highest-spice-level.md#data).

## Files

- [`deploy/rsipe-com-db-copy.sh`](../deploy/rsipe-com-db-copy.sh), [`deploy/rsipe-com-deploy.sh`](../deploy/rsipe-com-deploy.sh), [`deploy/rsipe-com-migrate.service`](../deploy/rsipe-com-migrate.service)
- [`deploy/tests/test-deploy-release.sh`](../deploy/tests/test-deploy-release.sh), [`deploy/tests/test-deploy-copy.sh`](../deploy/tests/test-deploy-copy.sh), [`deploy/tests/lib-deploy.sh`](../deploy/tests/lib-deploy.sh)
- [`src/RSipe.DAL/Migrations/`](../src/RSipe.DAL/Migrations), [`.config/dotnet-tools.json`](../.config/dotnet-tools.json)
