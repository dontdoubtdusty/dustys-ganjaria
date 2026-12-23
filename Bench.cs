using System.Diagnostics;
using Raylib_cs;

namespace DustysGanjaria;

// --bench: a fixed, repeatable speed run for checkups (../claude/checkup.md, results in claude/checkup.md). Plays each
// screenshot scene live (seed 7, fixed 1/60 s steps, no input) for a set number of frames, muted, never touching the
// save or the play log, then writes bench.txt next to the exe and quits. Keep it unchanged so numbers from different
// checkups compare.
static class Bench
{
    // The scenes, in order: shop view with a line, order shot, the weigh station mid-order, the tray pour, pack,
    // label, the hand-over and the day results.
    static readonly string[] Scenes =
        { "--shot-counter", "--shot-order", "--shot", "--shot-flick", "--shot-pack-jar", "--shot-label", "--shot-handover", "--shot-results" };
    const int Warmup = 30;     // frames per scene left out of the stats
    const int Frames = 300;    // frames measured per scene (5 s of game time)

    static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    // avg, 99th percentile and worst of a list of times in ms.
    static string Stats(List<double> v)
    {
        if (v.Count == 0) return "none";
        var s = v.OrderBy(x => x).ToList();
        double p99 = s[(int)Math.Min(s.Count - 1, Math.Ceiling(s.Count * 0.99) - 1)];
        return $"avg {v.Average():F2} ms, p99 {p99:F2} ms, worst {s[^1]:F2} ms ({v.Count})";
    }

    // Runs every scene and writes bench.txt. Called after the window, font, sprites and sounds are loaded.
    public static void Run()
    {
        double startupMs = 0;
        var work = new List<double>();
        var gap = new List<double>();
        var lines = new List<string>();
        int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
        bool first = true;

        foreach (string scene in Scenes)
        {
            var shop = new Shop(new Random(7), new Progress(), persistent: false);
            shop.StageForScreenshot(scene);
            var sceneWork = new List<double>();
            long last = 0;
            for (int f = 1; f <= Warmup + Frames && !Raylib.WindowShouldClose(); f++)
            {
                long start = Stopwatch.GetTimestamp();
                if (f > Warmup + 1) gap.Add(Ms(start - last));
                last = start;

                View.Update();
                shop.Update(1f / 60f);
                Raylib.BeginDrawing();
                Raylib.ClearBackground(Color.Black);
                Raylib.BeginMode2D(View.Camera);
                Raylib.DrawRectangle(0, 0, Program.Width, Program.Height, Art.Background);
                shop.Draw();
                Raylib.EndMode2D();
                View.DrawBars();

                double ms = Ms(Stopwatch.GetTimestamp() - start);
                if (first) { startupMs = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds; first = false; }
                if (f > Warmup) { work.Add(ms); sceneWork.Add(ms); }
                Raylib.EndDrawing();
            }
            lines.Add($"  {scene,-16} {Stats(sceneWork)}");
        }

        var p = Process.GetCurrentProcess();
        var output = new List<string>
        {
            $"{Program.Version} bench, {DateTime.Now:yyyy-MM-dd HH:mm}, {Scenes.Length} scenes x {Frames} frames after {Warmup} warm-up, seed 7",
            $"start-up to first frame: {startupMs:F0} ms",
            $"frame work (update + draw): {Stats(work)}",
            $"frame interval (60 fps cap): {Stats(gap)}",
            "frame work per scene:",
        };
        output.AddRange(lines);
        output.Add($"memory: working set {p.WorkingSet64 / 1048576.0:F0} MB, managed heap {GC.GetTotalMemory(false) / 1048576.0:F1} MB");
        output.Add($"GCs during the run: gen0 {GC.CollectionCount(0) - gc0}, gen1 {GC.CollectionCount(1) - gc1}, gen2 {GC.CollectionCount(2) - gc2}");
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "bench.txt"), output);
    }
}
