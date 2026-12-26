# Dusty's Ganjaria: notes for Claude
The shared rules in `D:\My Documents\rpret\GitHub\CLAUDE.md` also apply; this file wins where they disagree.

Dusty's Ganjaria is a solo, private time-management game set in a legal cannabis dispensary: customers order, you work the stations, and each order gets a score. It is an original game in the order-and-stations genre: it borrows the genre's structure, never a specific game's name, characters, art, interface, look or code. Design: `claude/gdd.md`; look: `claude/style-guide.md`; decisions and reasons: `claude/vision.md`.

## Stack
C# / .NET 10 with Raylib-cs, the same stack as the other games here (add ImGui.NET only if a tool screen needs it).

## Code
What each file holds, and where its tuning lives: `claude/file-map.md`. Update it in the same change when a file is added, split, renamed or deleted, or its job changes.

- All text goes through `Art.Label` / `Art.LabelCentered` / `Art.Measure` so it uses the game font, never `Raylib.DrawText`.
- Screenshot runs: `DustysGanjaria.exe --shot <file.png>` stages the weigh lane mid-order (half the order already in the bag, a nug on the spoon pulled half way down with the meter's last-flick notch, a missed nug on the lane), saves one frame and quits; `--shot-flick <file.png>` a nug in the air on its way to the hoop; `--shot-snip` the scissors over the nug on the spoon showing the cut line; `--shot-throw <file.png>` puts the order in the bag, cuts to the bench, seals it and throws it at the bin, and ends with its ticket back on the rail, stamped weighed; `--shot-pack` and `--shot-pack-jar` show a weighed order half closed on the pack station (sealer heating into the green, lid notch dial one turn in); `--shot-drop` the bag sliding on the pack rail over the open container; `--shot-label` a packed jar on the label station with its label hanging from the hand near the guide marks; `--shot-peel` and `--shot-slap` the label half pulled off its roll, and the moment it sticks; `--shot-intro` the day card with a menu drawn from all five strains; `--shot-counter <file.png>` shows the shop view with a line and a waiting customer; `--shot-order <file.png>` holds the order shot on its last line, a no-shake request; `--shot-handover`, `--shot-check`, `--shot-results` and `--shot-tipjar` show the end of a hand-over, its bag check (frozen half way) and the two day-end screens; `--shot-pause` the pause menu over the shop view; `--shot-id` the order shot on its ID check with an under-21 card (`--shot-handover` and `--shot-results` include an ID fine). Shots start from a fresh progress, so first-time pointers show in them. Add `--tuning` after the file name to show the F1 tuning panel in the shot, `--tofu` to take it as the tofu test (F7) shows it, `--tofu-note` for its note box, and `--body <character>` (a cast name such as `f-granny-teal`; with the kit, `--body base` makes every customer the base person, `--body young` or `--body old` only customers of that look, `--body f` or `--body m` only women or men) to make every customer that cast member. Screenshot runs load every sound but play muted, and never read or write the save or the play log. Use them to check changes (build to a temp folder first; desktop screen captures grab whatever window is on top, which may be the owner's private screen).
- The game font `resources/fonts/LilitaOne-Regular.ttf` is SIL OFL: keep `OFL.txt` next to it.

## Art
Customers and nugs are mid-century sprites (`ArtCustomers.cs`, `ArtSprites.cs`; nug sheets `mc-nugs-large`, `mc-nugs-small`, `mc-shake`). Since 0.23.0 every customer is put together from a kit of Inkscape pieces (`art/inkscape/kit/`, see `art/inkscape/GUIDE.md`). Since 0.27.0 those pieces are drawn by `art/inkscape/make_people.py` (it overwrites `kit/`, so change a piece in the script, or stop running it once a piece is edited by hand); the owner's own pieces are kept in `art/inkscape/kit-drawn/`. After a cut run `py art/inkscape/check_people.py resources/sprites/customer-kit.json` (add `--broken` to test the check itself). Pieces are cut by `dotnet run --project tools/Cutter -- kit` into `resources/sprites/customer-kit.png` + `.json` (re-run it after every change to a piece), assembled, recoloured and moved by `ArtRig.cs`. The AI roster stays as inspiration and as the fallback when there is no kit (since 0.24.4 it is left out of the build with the other unused sheets, see the `Exclude` list in the csproj, so the fallback only works if the roster is copied in by hand); everything else is placeholders (flat shapes and text labels) until sprites arrive. All drawing goes through `Art.cs`, so a placeholder can be swapped for a sprite in one place. The weigh lane's background is rendered in Blender 5.3 by `art/blender/lane.py`, which also writes `resources/sprites/weigh-lane.json`, the one place the lane's camera and sizes live (`Lane.cs` reads it); change the scene there, rerun the script, rebuild. Nug sprites are made with Gemini through the shared image kit (`../claude/kit/imagegen/`): `node tools/gen-sprites.js prompt|gen|review|cut` (usage at the top of the file, prompts in `art/sprites/sheets.json`, default model Pro, $2 cap on `art/sprites/candidates/`). Sheets are gray-mask (R shading, G hair mask) so the game colours them per strain.

## App icon
The icon is the owner's picture `resources/art-reference/icon-reference.jpg` (HD badge and frame included). `art/icon/make_ico.ps1` turns it into `resources/icon.ico` (the .exe and shortcut icon, `ApplicationIcon` in the csproj) and `resources/icon.png` (window icon, passed to Birb Engine's `AppWindow.Open` in `Program.cs`); `-Source <picture>` uses another picture. Not used, kept for reference: `art/icon/draw_icon.py` draws a version in code in Blender 5.3 (`blender -b --python art/icon/draw_icon.py`, renders `art/icon/icon_2048.png`; Blender 5.x only fills strokes with a non-zero `fill_id`).

## Version
`Version` in `Program.cs` (now 0.27.0), follows `claude/versioning.md`.

## Run and build
`Build Ganjaria.bat` publishes a Release copy to `..\Dustys Ganjaria` and puts a "Dusty's Ganjaria" shortcut on the Desktop and in the Start menu. Run it after every meaningful change (close the game first). Speed checks: `DustysGanjaria.exe --bench` (`Bench.cs`: eight screenshot scenes played live, seed 7, 300 frames each after 30 warm-up, muted, never touching the save, settings or play log) writes `bench.txt` next to the exe; keep it unchanged so runs compare, results in `claude/checkup.md`. To run it from a tool without hanging on `pause`, feed it NUL: `Start-Process cmd -ArgumentList '/c','"<path>\Build Ganjaria.bat" < NUL' -NoNewWindow -Wait`.

## The claude/ folder
- Session start: read `claude/file-map.md`, `claude/session-log.md` (open reminders at the top) and `claude/vision.md`.
- `claude/design-doc.html` (kit page from `../claude/kit/mechanics/`; open the local file, never publish it): with every change to what the player can see one mechanic do to another, edit its data block in the same change and bump `version` and `updated` (full rule in that kit's README). Its Design tab holds the game kit's area statuses: a build that moves an area updates its entry in `areas`. Check both tabs at every wrap up.
- At wrap up: add a row to `claude/session-log.md` and to the root `../claude/session-log.md`, tagged dustys-ganjaria.

## Git
Git repo on `main`, remote github.com/dontdoubtdusty/dustys-ganjaria. Commit and push only when the owner asks.

<!-- CORE RULES START -->
## Core rules
A short copy of the owner's shared rules, for a session that has only this repo. Where the full shared rules are loaded, they win over this block; this project's own rules win over both. Don't edit it here (master: `claude/core-rules.md` in the owner's root folder).
- **Start:** read the last rows of `claude/session-log.md`, plus `claude/decisions.md` and `claude/lessons.md` if they exist. Never re-propose something the decisions list as rejected.
- **Asking:** ask only what changes the result, as multiple choice with the recommended option first. If it is obvious or easy to change later, decide and say what you chose.
- **Scope:** change only what was asked. List other problems instead of fixing them; ideas go in `claude/ideas.md`. Never change a test just to make it pass.
- **Focus:** before starting something new while the current phase is unfinished, say so in one line and ask whether it waits. Push back on a bad or oversized plan before building, not after.
- **Proof:** find the cause before fixing. Look at screenshots of visual changes. Say which checks ran, what they gave, and what could not be checked.
- **Git:** commit and push only when asked, unless this project's rules say otherwise. Stage files by name; never `git add -A`, `git add .`, `git commit -a`, amend, `--no-verify` or `git stash`.
- **Style:** no emojis anywhere (icons are inline SVG). Plain language, and one plain comment per method or block. Don't sugarcoat problems.
- **Versions:** `claude/versioning.md`, `claude/changelog-format.md` and `claude/readme-format.md`.
- **Finish:** say in a few lines what changed, why, and which files. On "wrap up": add a row to `claude/session-log.md`, write down decisions and lessons, and list loose ends.
<!-- CORE RULES END -->
