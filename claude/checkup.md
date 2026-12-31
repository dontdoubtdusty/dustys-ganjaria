# Checkup results

Procedure: root `claude/checkup.md` (in a clone without the root folder: compare against this file, fix only zero-risk
items, list the rest).

## Baseline (2026-12-30, 0.27.1, second full checkup, with Birb Engine 0.35.0; previous 2026-12-03, 0.24.4)
| Measure | Now | Before | How |
|---|---|---|---|
| Installed copy | 6.1 MB, 24 files (raylib 1.9 MB, `customer-kit.png` 0.9, BirbEngine 0.8, `weigh-lane.png` 0.6, `doorbell.wav` 0.5, game dll and exe 0.9) | 6.9 MB | size of `..\Dustys Ganjaria` |
| Game code | 9,032 lines in 38 root `.cs` files; biggest `Shop.cs` 851, `WeighStation.cs` 753, `Art.cs` 723, `WeighLane.cs` 704 | 8,149 in 39; `WeighStation.cs` 1,054 | `wc -l *.cs` |
| Repo folders | `art/` 82 MB, `resources/` 18 MB, `.git` 66 MB | 82, 17, 60 MB | `du -sh` |
| Compiler warnings | 0 | 0 | `dotnet build -c Release --no-incremental` |
| Unused code (IDE0005/0051/0052/0060, a planted one was caught) | 1, removed (`WeighStation.PuffSpeed`) | 0 | scratch copy |
| Copied blocks of 8 lines or more | 0 | not measured | script |
| Start-up errors | 0 errors, 0 warnings | 0 errors, 1 warning | all 19 `--shot` modes |
| Start-up to first frame | 642 to 646 ms | 582 to 1,042 ms | `--bench`, 2 runs |
| Frame work (update + draw) | avg 0.58 ms, p99 1.17 to 1.40, worst 3.9 and 10.8 (once, on the results screen) | avg 0.54, p99 0.88, worst 13.1 over 4 runs | `--bench`, 2,400 frames |
| Frame interval (60 fps cap) | avg 16.67 to 16.69 ms, p99 16.85 to 17.07, worst 18.1 and 30.3 | avg 16.67, p99 16.76, worst 34.1 | `--bench` |
| Slowest scene | weigh (`--shot`) avg 0.66 to 0.77 ms, `--shot-counter` 0.68 | `--shot-counter` 0.67 | `--bench` |
| Memory | working set 130 MB, managed heap 5.5 MB; 2 gen0 GCs, no gen1/gen2 | 122 MB, 6.0 MB; 2 gen0 | `--bench` |

Measured on the PC only. The weigh scene changed in 0.25.0, so its numbers do not compare with 0.24.4. A third bench run was thrown
away: its window was minimized, which pauses Raylib. Leave the bench window alone while it runs.

## Open list (ranked)
1. Speed: nothing worth changing. The game uses about 4% of a 60 fps frame on the PC, the worst measured frame (13 ms,
   once in four runs) is still inside the frame, and garbage collection is negligible.
2. `PlayLog.cs` ignores any error when it writes the play log, so a locked file loses rows without a word. Only matters while tuning from it.

## Log
| Date | Version | Parts | Fixed | Worst finding |
|---|---|---|---|---|
| 2026-12-03 | 0.24.3 to 0.24.4 | bloat, health, speed | Unused `LabelStation.rng` field, unused `rank` parameter of `LabelStation.Start` and `floorY` of `Art.DrawShelf` removed (pack and label shots checked, unchanged). Added `--bench` (`Bench.cs`, documented in `CLAUDE.md`). | A corrupt save silently resets progress and is overwritten |
| 2026-12-03 | 0.24.4 | follow-up (owner approved items 1, 2, 3, 6) | Save through Raykit `JsonStore` (temp file then rename, unreadable save kept as `.bad`; tested on a copy of the real save, a broken file and a round trip). Roster and unused sheets left out of the build (21 MB to 6.9 MB installed; stale copies removed from the install folder). Order shot and hand-over share `DrawCounterShot` (shots unchanged). | ImGui ships unused (2.9 MB) |
| 2026-12-05 | 0.24.5 | follow-up (owner: "Don't ship ImGui if we're not using it and fix the font error") | ImGui.NET, rlImGui and cimgui left out of the install through `../raykit/NoImGui.props` (Raykit 0.4.1; Raykit itself is unchanged for the six apps that use ImGui; deps.json clean, the game runs). The font is baked without `|` (94 glyphs, no warning; label shot unchanged). | None open |
| 2026-12-30 | 0.27.1 | bloat, health, speed | Unused constant `WeighStation.PuffSpeed` removed (0 warnings, weigh shot looks the same). | None serious: play log errors are silent |

Note (2026-12-05, 0.25.0): the weigh station was rebuilt as the flick lane, so the speed run's `--shot` scene changed and `--shot-pour` became `--shot-flick`. Weigh-scene numbers from before 0.25.0 do not compare with later runs; the other six scenes still do.
