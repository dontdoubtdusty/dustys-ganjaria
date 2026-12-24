import re,sys
root=sys.argv[1]
def ed(f,*ps):
    p=root+'/'+f; b=open(p,'rb').read().decode('utf-8').replace('\r\n','\n')
    for o,n in ps:
        assert b.count(o)==1,(f,b.count(o),o); b=b.replace(o,n)
    open(p,'wb').write(b.encode('utf-8'))
E=r'D:\My Documents\rpret\GitHub\birb-engine'
p=root+'/DustysGanjaria.csproj'; b=open(p,encoding='utf-8-sig').read().replace(r'..\birb-engine',E); open(p,'w',encoding='utf-8').write(b)
ed('tools/Cutter/Kit.cs',
('("body", new[] { "Legs", "Body", "Arms" }),','("legs", new[] { "Legs" }), ("body", new[] { "Body", "Arms" }),'),
('        ["hat"] = new','        ["beard"] = new[] { ("beard", new[] { "Beard" }) },\n        ["hat"] = new'))
ed('ArtRig.cs',
('string Lean, string[] Looks)\n','string Lean, string[] Looks, bool NoHat)\n'),
('            string lean = "";\n','            string lean = "";\n            bool noHat = false;\n'),
('                if (t.TryGetProperty("looks"','                noHat = t.TryGetProperty("noHat", out _);\n                if (t.TryGetProperty("looks"'),
('parts, lean, looks));','parts, lean, looks, noHat));'),
('KitOptional = { "hat",','KitOptional = { "beard", "hat",'),
('            if (fit.Count == 0) fit = all;','            if (fit.Count == 0 && KitOptional.Contains(kind)) return null;\n            if (fit.Count == 0) fit = all;'),
('            if (rng.NextDouble() < chance && Pick','            if (kind == "hat" && pieces.GetValueOrDefault("hair")?.NoHat == true) continue;\n            if (rng.NextDouble() < chance && Pick'),
('        ApplyShades(colours);\n\n        var person','        while (colours.GetValueOrDefault("trousers").Equals(colours.GetValueOrDefault("shirt"))) colours["trousers"] = From(k.Colours.GetValueOrDefault("trousers"), "trousers");\n        ApplyShades(colours);\n\n        var person'),
('        var p = new KitPerson { Pieces = pieces, Colours = new(kit!.SlotKeys)','        foreach (var id in kit!.Base) if (kit.ByKind.TryGetValue(id.Split(\'-\')[0], out var l) && l.Find(q => q.Id == id) is { } q0) pieces[q0.Kind] = q0;\n        var p = new KitPerson { Pieces = pieces, Colours = new(kit!.SlotKeys)'),
('        public int CellW, Pad;','        public int CellW, Pad;\n        public string[] Base = Array.Empty<string>();'),
('            Pad = r.GetProperty("pad").GetInt32(),','            Pad = r.GetProperty("pad").GetInt32(),\n            Base = set.TryGetProperty("base", out var bs) ? bs.EnumerateArray().Select(x => x.GetString()!).ToArray() : Array.Empty<string>(),'),
('        Draw(body?.Part("body"), p.FeetX','        Draw(body?.Part("legs"), p.FeetX, KitFeetY, new Vector2(0, -Bob(0) - Hop(0)), 0, 2 - stretch, stretch);\n        Draw(body?.Part("body"), p.FeetX'),
('body?.Part("farFoot"), body?.Part("body")','body?.Part("farFoot"), body?.Part("legs"), body?.Part("body")'),
('        yield return p.Of("nose")','        yield return p.Of("beard")?.Part("beard");\n        yield return p.Of("nose")'),
('    // The parts on a person\'s head','''    // Mockup only: a row of random customers in the four moods, or walking.
    static readonly List<int> row = new();
    public static void DrawCast(bool walk)
    {
        DrawShopRoom(0, 430);
        if (row.Count == 0) { var rng = new Random(11); string[] want = { "f", "m", "f", "m", "f", "m", "f" }; foreach (var w in want) { ForceBody = w; row.Add(NewKitPerson(rng)); } }
        string[] moods = { "calm", "happy", "cross", "hmm", "happy", "calm", "cross" };
        for (int i = 0; i < row.Count; i++)
            DrawKitPerson(kitPeople[row[i]], new Vector2(100 + i * 180, 640), 1.9f, true, false, walk, moods[i], i * 0.137f, walk ? 9 : (float)(Raylib.GetTime() % 2.0));
    }

    // The parts on a person\'s head'''))
ed('Program.cs',('"--shot-flick", "--shot-snip",','"--shot-flick", "--shot-cast", "--shot-walk", "--shot-snip",'),
('            shop.Draw();\n','            if (mode is "--shot-cast" or "--shot-walk") Art.DrawCast(mode == "--shot-walk"); else shop.Draw();\n'),
('            if (shotNow) Shot.Save(shotPath!);','            if (mode is "--shot-cast" or "--shot-walk" && frames % 4 == 0) Shot.Save(shotPath!.Replace(".png", $"-{frames:000}.png"));\n            if (shotNow) Shot.Save(shotPath!);'),
('(mode == "--shot-throw" ? 179 : 59)','(mode is "--shot-throw" or "--shot-cast" or "--shot-walk" ? 129 : 59)'))
