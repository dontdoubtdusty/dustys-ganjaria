# Checkup results

Procedure: root `claude/checkup.md` (in a clone without the root folder: compare against this file, fix only zero-risk
items, list the rest).

## Baseline (2026-12-03, 0.24.4, first checkup)
| Measure | Value | How |
|---|---|---|
| Release output | 6.9 MB after the follow-up (was 21 MB: `customer-roster.png` 13.2 MB (fallback cast, not loaded while the kit is there), raylib 1.9 MB, ImGui (cimgui, rlImGui, ImGui.NET) 2.9 MB from Raykit (the game does not use ImGui), `doorbell.wav` 0.5 MB, game dll + exe 0.8 MB; about 1.2 MB of sheets nothing loads); roster and unused sheets now left out by the csproj | `dotnet publish -c Release -r win-x64 --self-contained false`, files by size |
| Game code | 8,149 lines in 39 root `.cs` files (before `Bench.cs`); biggest `WeighStation.cs` 1,054, `Shop.cs` 844, `Art.cs` 685, `PackStation.cs` 647 | `wc -l *.cs` |
| Tools code | 1,596 lines (`tools/Cutter` 1,487, `gen-sprites.js` 109) | `wc -l` |
| Repo folders | `art/` 82 MB, `resources/` 17 MB (sprites 15 MB), `.git` 60 MB | `du -sh` |
| Compiler warnings | 0 | `dotnet build -c Release --no-incremental` |
| Unused code (Roslyn IDE0051/0052/0060) | 3 before this checkup, 0 after | scratch copy with those rules as warnings |
| Start-up errors | 0 errors; 1 Raylib warning in every run: `FONT: [0x007c] Glyph height is bigger than requested font size: 65 > 64` | all 19 `--shot...` modes, output read |
| Start-up to first frame | 582 to 1,042 ms over 4 runs (first run after a build slowest) | `--bench` |
| Frame work (update + draw) | avg 0.54 ms, p99 0.88 ms, worst 4.09 ms (worst over 4 runs: 13.1 ms, one frame) | `--bench`, PC, 2,400 frames |
| Frame interval (60 fps cap) | avg 16.67 ms, p99 16.76 ms, worst 19.3 ms (worst over 4 runs: 34.1 ms) | `--bench` |
| Slowest scene | `--shot-counter` avg 0.67 ms, p99 1.18 ms | `--bench` per scene |
| Memory | working set 122 MB, managed heap 6.0 MB; 2 gen0 GCs in 2,400 frames, no gen1/gen2 | `--bench` |

Measured on the PC only (the game is a desktop game; there is no other target).

## Open list (ranked)
1. Speed: nothing worth changing. The game uses about 4% of a 60 fps frame on the PC, the worst measured frame (13 ms,
   once in four runs) is still inside the frame, and garbage collection is negligible.

## Log
| Date | Version | Parts | Fixed | Worst finding |
|---|---|---|---|---|
| 2026-12-03 | 0.24.3 to 0.24.4 | bloat, health, speed | Unused `LabelStation.rng` field, unused `rank` parameter of `LabelStation.Start` and `floorY` of `Art.DrawShelf` removed (pack and label shots checked, unchanged). Added `--bench` (`Bench.cs`, documented in `CLAUDE.md`). | A corrupt save silently resets progress and is overwritten |
| 2026-12-03 | 0.24.4 | follow-up (owner approved items 1, 2, 3, 6) | Save through Raykit `JsonStore` (temp file then rename, unreadable save kept as `.bad`; tested on a copy of the real save, a broken file and a round trip). Roster and unused sheets left out of the build (21 MB to 6.9 MB installed; stale copies removed from the install folder). Order shot and hand-over share `DrawCounterShot` (shots unchanged). | ImGui ships unused (2.9 MB) |
| 2026-12-05 | 0.24.5 | follow-up (owner: "Don't ship ImGui if we're not using it and fix the font error") | ImGui.NET, rlImGui and cimgui left out of the install through `../raykit/NoImGui.props` (Raykit 0.4.1; Raykit itself is unchanged for the six apps that use ImGui; deps.json clean, the game runs). The font is baked without `|` (94 glyphs, no warning; label shot unchanged). | None open |

Note (2026-12-05, 0.25.0): the weigh station was rebuilt as the flick lane, so the speed run's `--shot` scene changed and `--shot-pour` became `--shot-flick`. Weigh-scene numbers from before 0.25.0 do not compare with later runs; the other six scenes still do.
