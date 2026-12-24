using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

// The kit importer: turns the owner's Inkscape kit pieces (art/inkscape/kit/<kind>-<name>.svg, plus kit.json) into
// resources/sprites/customer-kit.png + .json for ArtRig.cs, which assembles customers from them.
//
//   dotnet run --project tools/Cutter -- kit
//       Every piece is drawn on the same 422 x 705 page (feet on y 692), so a piece's place on the page is where it
//       goes on the person. Each part of a piece (a layer, or a few layers together, see KitParts) is rendered by
//       Inkscape twice with only its layers showing: once in its own colours, and once as a slot mask, where shapes in
//       a slot colour (kit.json "slots") are pure red, green or blue (at most three slots per part) and everything else
//       is black. The game adds (customer colour - slot colour) x mask, so slot colours are swapped per customer with
//       their soft edges intact. Colours go in the left half of the sheet, masks in the right half at the same place.
//       Also writes art/inkscape/preview/base.png: the first piece of each kind put together (calm, drawn colours, no
//       hat or glasses), the faint person under every kit file.
static partial class Cutter
{
    // The parts each kind of piece has, and the layers that make each part.
    static readonly Dictionary<string, (string Part, string[] Layers)[]> KitParts = new()
    {
        ["body"] = new[]
        {
            ("farHand", new[] { "Far hand" }), ("farFoot", new[] { "Far foot" }), ("legs", new[] { "Legs" }), ("body", new[] { "Body", "Arms" }),
            ("nearFoot", new[] { "Near foot" }), ("nearHand", new[] { "Near hand" }),
        },
        ["head"] = new[] { ("head", new[] { "Head" }) },
        ["hair"] = new[] { ("back", new[] { "Hair back" }), ("front", new[] { "Hair" }) },
        ["eyes"] = Moods(), ["brows"] = Moods(), ["mouth"] = Moods(),
        ["nose"] = new[] { ("nose", new[] { "Nose" }) },
        ["lines"] = new[] { ("lines", new[] { "Lines" }) },
        ["beard"] = new[] { ("beard", new[] { "Beard" }) },
        ["hat"] = new[] { ("hat", new[] { "Hat" }) },
        ["glasses"] = new[] { ("glasses", new[] { "Glasses" }) },
    };
    static (string, string[])[] Moods() =>
        new[] { ("calm", new[] { "Calm" }), ("happy", new[] { "Happy" }), ("cross", new[] { "Cross" }), ("hmm", new[] { "Hmm" }) };

    const int PageW = 422, PageH = 705, GroundY = 692;  // the kit page, same as a roster cell
    const int PartPad = 6;                              // empty pixels kept around each part (mipmaps blend into them)
    const int KitHalf = 1024;                           // width of the colour half of the sheet (the masks are the other half)

    sealed record KitPart(string Piece, string Kind, string Part, int X, int Y, int W, int H, int[] Colour, int[] Mask, string[] Slots);

    static void Kit()
    {
        string kitDir = Path.Combine(Root, "art", "inkscape", "kit");
        string settingsPath = Path.Combine(kitDir, "kit.json");
        if (!File.Exists(settingsPath)) throw new Exception("art/inkscape/kit/kit.json is missing.");
        using var settings = JsonDocument.Parse(File.ReadAllText(settingsPath));
        // Slot names and their colours, in kit.json's order.
        var slots = settings.RootElement.GetProperty("slots").EnumerateObject()
            .Select(p => (Name: p.Name, Hex: p.Value.GetString()!.TrimStart('#').ToLowerInvariant())).ToArray();

        var files = Directory.GetFiles(kitDir, "*.svg").OrderBy(f => f).ToList();
        string inkscape = FindInkscape();
        string tmp = Path.Combine(Path.GetTempPath(), "ganjaria-kit");
        Directory.CreateDirectory(tmp);

        // Every part of every piece, rendered in parallel (Inkscape is slow to start).
        var jobs = new List<(string Piece, string Kind, string Part, string[] Layers, string Svg)>();
        foreach (var file in files)
        {
            string piece = Path.GetFileNameWithoutExtension(file), kind = piece.Split('-')[0];
            if (!KitParts.TryGetValue(kind, out var parts))
                throw new Exception($"{piece}.svg: unknown kind \"{kind}\" (the name starts with one of {string.Join(", ", KitParts.Keys)}).");
            string svg = File.ReadAllText(file);
            foreach (var (part, layers) in parts) jobs.Add((piece, kind, part, layers, svg));
        }
        var results = new KitPart?[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
        {
            var (piece, kind, part, layers, svg) = jobs[i];
            string shown = OnlyLayers(svg, layers);
            // Which slots this part uses: slot colours in the shown layers' text.
            string text = LayerText(svg, layers);
            var used = slots.Where(s => Regex.IsMatch(text, "#" + s.Hex + @"\b", RegexOptions.IgnoreCase)).Select(s => s.Name).ToArray();
            if (used.Length > 3) throw new Exception($"{piece} {part}: uses {used.Length} slot colours ({string.Join(", ", used)}); a part can have at most 3.");
            var colour = Render(inkscape, tmp, $"{piece}-{part}", shown);
            if (Trim(colour, PageW, PageH) is not { } box) return;
            var mask = Render(inkscape, tmp, $"{piece}-{part}-mask", MaskColours(shown, slots.Select(s => s.Hex).ToArray(), used, slots));
            var (bx, by, bw, bh) = box;
            results[i] = new KitPart(piece, kind, part, bx, by, bw, bh, CutBox(colour, box), CutBox(mask, box), used);
        });
        var all = results.Where(r => r != null).Select(r => r!).ToList();
        foreach (var p in all) { Bleed(p.Colour, p.W, p.H); Bleed(p.Mask, p.W, p.H); }
        foreach (var g in all.GroupBy(p => p.Piece)) Console.WriteLine($"{g.Key}: {string.Join(", ", g.Select(p => p.Part + (p.Slots.Length > 0 ? $" [{string.Join(" ", p.Slots)}]" : "")))}");
        foreach (var f in files.Select(Path.GetFileNameWithoutExtension).Where(f => all.All(p => p.Piece != f)))
            Console.WriteLine($"{f}: empty, skipped");

        // Shelf packing in the colour half, tallest first; the mask goes at the same place in the right half.
        var placed = new Dictionary<KitPart, (int X, int Y)>();
        int cx = 0, cy = 0, rowH = 0;
        foreach (var q in all.OrderByDescending(q => q.H))
        {
            if (q.W > KitHalf) throw new Exception($"{q.Piece} {q.Part} is wider than {KitHalf} px.");
            if (cx + q.W > KitHalf) { cx = 0; cy += rowH; rowH = 0; }
            placed[q] = (cx, cy);
            cx += q.W; rowH = Math.Max(rowH, q.H);
        }
        int sheetW = 2 * KitHalf, sheetH = cy + rowH;
        var sheet = new int[sheetW * sheetH];
        foreach (var q in all)
        {
            var (sx, sy) = placed[q];
            for (int y = 0; y < q.H; y++)
            {
                Array.Copy(q.Colour, y * q.W, sheet, (sy + y) * sheetW + sx, q.W);
                Array.Copy(q.Mask, y * q.W, sheet, (sy + y) * sheetW + KitHalf + sx, q.W);
            }
        }
        string outDir = Path.Combine(Root, "resources", "sprites");
        Save(sheet, sheetW, sheetH, Path.Combine(outDir, "customer-kit.png"));

        var json = new
        {
            format = "straight-alpha colour in the left half, slot masks (r, g, b = the part's slots in order) at the same place plus maskShift in the right half; part rect sx, sy, w, h on the sheet, x, y = top-left on the 422 x 705 page",
            cellW = PageW,
            cellH = PageH,
            feetY = GroundY,
            pad = PartPad,
            maskShift = KitHalf,
            settings = settings.RootElement,
            pieces = all.GroupBy(p => p.Piece).Select(g => new
            {
                id = g.Key,
                kind = g.First().Kind,
                parts = g.Select(q => new { name = q.Part, sx = placed[q].X, sy = placed[q].Y, w = q.W, h = q.H, x = q.X, y = q.Y, slots = q.Slots }),
            }),
        };
        File.WriteAllText(Path.Combine(outDir, "customer-kit.json"), JsonSerializer.Serialize(json, new JsonSerializerOptions { WriteIndented = true }));

        // The base person: the pieces kit.json names in "base", else the first piece of each kind that suits anyone (kit.json "pieces" limits the rest), calm,
        // drawn colours, see-through around them.
        var page = new int[PageW * PageH];
        var limited = settings.RootElement.TryGetProperty("pieces", out var lim) ? lim.EnumerateObject().Select(p => p.Name).ToHashSet() : new HashSet<string>();
        var named = settings.RootElement.TryGetProperty("base", out var bs) ? bs.EnumerateArray().Select(x => x.GetString()!).ToArray() : Array.Empty<string>();
        string FirstOf(string kind) => named.FirstOrDefault(n => n.StartsWith(kind + "-")) ?? all.Where(p => p.Kind == kind).Select(p => p.Piece).Distinct().OrderBy(n => limited.Contains(n)).ThenBy(n => n).FirstOrDefault() ?? "";
        var order = new[] { ("hair", "back"), ("body", "farHand"), ("body", "farFoot"), ("body", "legs"), ("body", "body"), ("body", "nearFoot"), ("body", "nearHand"),
                            ("head", "head"), ("eyes", "calm"), ("nose", "nose"), ("mouth", "calm"), ("hair", "front"), ("brows", "calm") };
        foreach (var (kind, part) in order)
            if (all.FirstOrDefault(p => p.Piece == FirstOf(kind) && p.Part == part) is { } q) Over(page, q);
        Save(page, PageW, PageH, Path.Combine(Root, "art", "inkscape", "preview", "base.png"));
        Console.WriteLine($"Wrote resources/sprites/customer-kit.png ({sheetW} x {sheetH}) + .json and art/inkscape/preview/base.png");
    }

    // Lays a part over a see-through page (straight alpha).
    static void Over(int[] page, KitPart q)
    {
        for (int y = 0; y < q.H; y++)
            for (int x = 0; x < q.W; x++)
            {
                int c = q.Colour[y * q.W + x], a = (c >> 24) & 255, at = (q.Y + y) * PageW + q.X + x;
                if (a == 0) continue;
                int b = page[at], ba = (b >> 24) & 255;
                int oa = a + ba * (255 - a) / 255;
                int Ch(int sh) => ((((c >> sh) & 255) * a + ((b >> sh) & 255) * ba * (255 - a) / 255) / Math.Max(1, oa)) << sh;
                page[at] = (oa << 24) | Ch(16) | Ch(8) | Ch(0);
            }
    }

    // The pixels inside a box of a full page.
    static int[] CutBox(int[] px, (int X, int Y, int W, int H) box)
    {
        var cut = new int[box.W * box.H];
        for (int y = 0; y < box.H; y++) Array.Copy(px, (box.Y + y) * PageW + box.X, cut, y * box.W, box.W);
        return cut;
    }

    // Renders an SVG text to a full-page picture with Inkscape.
    static int[] Render(string inkscape, string tmp, string name, string svg)
    {
        string one = Path.Combine(tmp, name + ".svg"), png = Path.ChangeExtension(one, ".png");
        File.WriteAllText(one, svg);
        Run(inkscape, $"\"{one}\" --export-type=png --export-area-page --export-dpi=96 --export-filename=\"{png}\"");
        var (px, w, h) = Load(png);
        if (w != PageW || h != PageH) throw new Exception($"{name}: the page is {w} x {h}, not {PageW} x {PageH}.");
        return px;
    }

    // The colour attributes inside the given layers (to find which slot colours a part uses).
    static string LayerText(string svg, string[] layers)
    {
        XNamespace ink = "http://www.inkscape.org/namespaces/inkscape";
        var doc = XDocument.Parse(svg);
        var inside = doc.Descendants().Where(e => e.Name.LocalName == "g" && (string?)e.Attribute(ink + "groupmode") == "layer"
                                                  && layers.Contains((string?)e.Attribute(ink + "label")));
        return string.Join(" ", inside.SelectMany(l => l.Descendants()).SelectMany(e => e.Attributes())
            .Where(a => a.Name.LocalName is "style" or "fill" or "stroke").Select(a => a.Value));
    }

    // The SVG with every colour swapped for the mask: a used slot's colour becomes pure red, green or blue (its place in
    // used), anything else black.
    static string MaskColours(string svg, string[] slotHex, string[] used, (string Name, string Hex)[] slots)
    {
        string Key(string hex)
        {
            var slot = slots.FirstOrDefault(s => s.Hex == hex.ToLowerInvariant());
            int i = slot.Name == null ? -1 : Array.IndexOf(used, slot.Name);
            return i switch { 0 => "#ff0000", 1 => "#00ff00", 2 => "#0000ff", _ => "#000000" };
        }
        // Colours in style="fill:#...;stroke:#..." and in fill="#..." / stroke="#..." attributes.
        svg = Regex.Replace(svg, @"((?:fill|stroke)\s*:\s*)#([0-9a-fA-F]{6})\b", m => m.Groups[1].Value + Key(m.Groups[2].Value));
        svg = Regex.Replace(svg, @"((?:fill|stroke)="")#([0-9a-fA-F]{6})""", m => m.Groups[1].Value + Key(m.Groups[2].Value) + "\"");
        return svg;
    }

    // The SVG with only the given layers showing (the reference, guides and every other layer hidden).
    static string OnlyLayers(string svg, string[] layers) =>
        Regex.Replace(svg.Replace("\r\n", "\n"), @"<g\b[^>]*?inkscape:groupmode=""layer""[^>]*>", m =>
        {
            var label = Regex.Match(m.Value, @"inkscape:label=""([^""]*)""").Groups[1].Value;
            string tag = Regex.Replace(m.Value, @"\sstyle=""[^""]*""", "");
            return tag[..^1] + $" style=\"display:{(layers.Contains(label) ? "inline" : "none")}\">";
        });

    // The box around the visible pixels, grown by PartPad and kept on the page; null when nothing shows.
    static (int X, int Y, int W, int H)? Trim(int[] px, int w, int h)
    {
        int x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (((px[y * w + x] >> 24) & 255) > 0) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        if (x1 < 0) return null;
        x0 = Math.Max(0, x0 - PartPad); y0 = Math.Max(0, y0 - PartPad);
        x1 = Math.Min(w - 1, x1 + PartPad); y1 = Math.Min(h - 1, y1 + PartPad);
        return (x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    // Gives the see-through pixels the colour of the art next to them (alpha stays 0), so the mipmapped, filtered
    // sprite fades out in its own colours instead of toward black.
    static void Bleed(int[] px, int w, int h)
    {
        var known = px.Select(c => ((c >> 24) & 255) > 0).ToArray();
        for (int pass = 0; pass < PartPad + 2; pass++)
        {
            var next = (bool[])known.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (known[i]) continue;
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h || !known[ny * w + nx]) continue;
                            int c = px[ny * w + nx];
                            r += (c >> 16) & 255; g += (c >> 8) & 255; b += c & 255; n++;
                        }
                    if (n == 0) continue;
                    px[i] = ((r / n) << 16) | ((g / n) << 8) | (b / n);
                    next[i] = true;
                }
            known = next;
        }
    }

    // Inkscape's command-line exe: INKSCAPE if set, else the usual install folders.
    static string FindInkscape()
    {
        var tries = new[]
        {
            Environment.GetEnvironmentVariable("INKSCAPE"),
            @"D:\Program Files\Inkscape\bin\inkscape.com",
            @"C:\Program Files\Inkscape\bin\inkscape.com",
        };
        return tries.FirstOrDefault(p => !string.IsNullOrEmpty(p) && File.Exists(p))
            ?? throw new Exception("Inkscape not found: set INKSCAPE to its bin\\inkscape.com.");
    }

    // Runs a program and waits; throws with its error output if it fails.
    static void Run(string exe, string args)
    {
        var psi = new ProcessStartInfo(exe, args) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        // Several Inkscapes at once can crash on a DBus error (Gio::DBus::Error); none of the exports need DBus.
        psi.Environment["DBUS_SESSION_BUS_ADDRESS"] = "disabled:";
        using var p = Process.Start(psi)!;
        var err = p.StandardError.ReadToEndAsync();
        p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0) throw new Exception($"Inkscape failed: {err.Result}");
    }
}
