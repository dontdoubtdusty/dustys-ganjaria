using System.Numerics;
using System.Text.Json;
using Raylib_cs;

namespace DustysGanjaria;

// Art part 8: customers put together from the owner's kit (drawn in Inkscape, art/inkscape/kit/<kind>-<name>.svg, cut
// by tools/Cutter kit into resources/sprites/customer-kit.png + .json). Every piece is drawn on the same 422 x 705 page
// (the roster cell, feet on its ground line), so a part's place on the page is where it goes on the person. A customer
// is a recipe: one piece per kind (body, head, eyes, brows, nose, mouth, hair; sometimes a hat, glasses, lines) and a
// colour per slot (skin, shirt, trousers, hair, accent). Slot colours are swapped in a shader from the part's slot mask,
// so one drawing gives many people. The parts are drawn one by one: hands, feet and head float a little apart from the
// body and move on their own. While the kit exists, it is the whole cast (the roster people are only inspiration).
static partial class Art
{
    // One part of a piece: where it is on the sheet, where its top-left sits on the page, and its slots (mask r, g, b).
    sealed record KitPart(Rectangle Src, float X, float Y, string[] Slots)
    {
        public float W => Src.Width;
        public float H => Src.Height;
    }

    // One kit piece (one SVG): its parts by name, and who it suits (lean "m", "f" or anyone; looks, empty = all).
    sealed record KitPiece(string Id, string Kind, Dictionary<string, KitPart> Parts, string Lean, string[] Looks, bool NoHat)    // NoHat: hair too big for a hat
    {
        public KitPart? Part(string name) => Parts.GetValueOrDefault(name);
        // The part for a mood (eyes, brows, mouth), else the calm one, else none.
        public KitPart? Mood(string mood) => Parts.GetValueOrDefault(mood) ?? Parts.GetValueOrDefault("calm");
    }

    // A customer's recipe: one piece per kind (optional kinds may be missing) and a colour per slot. Plain data, so a
    // character creator can build and save one later (vision.md).
    sealed class KitPerson
    {
        public required Dictionary<string, KitPiece> Pieces;
        public required Dictionary<string, Color> Colours;
        public bool Feminine;
        public string Look = "unclear";
        public (int Min, int Max) Ages;
        public float Scale = 1;
        // Where the feet and face are on the page, and the top of the head (hair and hat included).
        public float FeetX, HeadX, HeadTop;
        public float Height => KitFeetY - HeadTop;
        public KitPiece? Of(string kind) => Pieces.GetValueOrDefault(kind);
    }

    // The loaded kit: the sheet, the slot colours, the pieces by kind, and the settings from kit.json.
    sealed class KitData
    {
        public Texture2D Tex;
        public float MaskShiftUv;
        public required Dictionary<string, Color> SlotKeys;
        public required Dictionary<string, List<KitPiece>> ByKind;
        public required Dictionary<string, Color[]> Colours;
        public required Dictionary<string, Color[]> HairByLook;
        public required Dictionary<string, (int Min, int Max)> Looks;
        public required Dictionary<string, float> Chances;
        // Shade slots: a slot always coloured as a shade of another (kit.json "shades", e.g. skinshade of skin).
        public required Dictionary<string, string> Shades;
        public int CellW, Pad;
        // The base person's pieces (kit.json "base"); the budtender is drawn from them.
        public string[] Base = Array.Empty<string>();
    }

    static KitData? kit;
    static readonly List<KitPerson> kitPeople = new();
    static int KitFeetY = 692;
    static Shader kitShader;
    static int locDelta0 = -1, locDelta1 = -1, locDelta2 = -1;

    // Kinds every customer has (when the kit has any), and the optional ones, drawn by chance (kit.json "chances").
    static readonly string[] KitRequired = { "body", "head", "eyes", "brows", "nose", "mouth", "hair" };
    static readonly string[] KitOptional = { "beard", "hat", "glasses", "lines" };

    // Part motion, in placeholder units (scaled by s) unless noted. Tuning.
    const float HeadLag = 0.7f;                     // how far (radians of the beat) the head trails the body's bob
    const float HeadFloat = 1.2f;                   // standing: the head drifts up and down this much
    const float HandFloat = 1.8f, HandRate = 1.6f;  // standing: the hands drift this much, this fast, each on its own beat
    const float HandSwing = 6f;                     // walking: the hands swing forward and back this far, opposite the feet
    const float FootLift = 5f, FootReach = 5f;      // walking: a stepping foot rises this high and reaches this far ahead
    const float HopLag = 0.09f;                     // seconds the hands and feet trail the happy hop (the head half that)
    const float NodTilt = 8f, NodTime = 0.45f;      // degrees the head dips (happy) or tips back (cross), and how long
    const float HmmTilt = 6f, HmmEase = 0.25f;      // degrees the head cocks while hmm, and seconds to get there
    const float KitScaleSpread = 0.06f;             // people are drawn up to this much taller or shorter than the base

    // Swaps slot colours: the mask (same place, right half of the sheet) says how much of each pixel is slot r, g, b.
    const string KitFragment = @"#version 330
in vec2 fragTexCoord; in vec4 fragColor;
uniform sampler2D texture0;
uniform vec4 colDiffuse;
uniform vec3 delta0; uniform vec3 delta1; uniform vec3 delta2;
uniform float maskShift;
out vec4 finalColor;
void main() {
    vec4 c = texture(texture0, fragTexCoord);
    vec3 m = texture(texture0, fragTexCoord + vec2(maskShift, 0.0)).rgb;
    vec3 rgb = clamp(c.rgb + m.r * delta0 + m.g * delta1 + m.b * delta2, 0.0, 1.0);
    finalColor = vec4(rgb, c.a) * colDiffuse * fragColor;
}";

    // The kit person a customer is, or null (roster sprites or placeholders).
    static KitPerson? KitPersonOf(int body) => kit != null && body >= 0 && body < kitPeople.Count ? kitPeople[body] : null;

    // Loads the kit sheet, its pieces and settings, and the recolour shader. Nothing happens when the files are missing.
    static void LoadKit()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "resources", "sprites");
        string png = Path.Combine(dir, "customer-kit.png"), json = Path.Combine(dir, "customer-kit.json");
        if (!File.Exists(png) || !File.Exists(json)) return;
        using var doc = JsonDocument.Parse(File.ReadAllText(json));
        var r = doc.RootElement;
        var set = r.GetProperty("settings");

        Color Hex(string h) => new(Convert.ToInt32(h.Substring(1, 2), 16), Convert.ToInt32(h.Substring(3, 2), 16), Convert.ToInt32(h.Substring(5, 2), 16), 255);
        Dictionary<string, Color[]> Lists(JsonElement e) =>
            e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(c => Hex(c.GetString()!)).ToArray());
        var tags = set.TryGetProperty("pieces", out var pe) ? pe : default;

        var byKind = new Dictionary<string, List<KitPiece>>();
        foreach (var p in r.GetProperty("pieces").EnumerateArray())
        {
            string id = p.GetProperty("id").GetString()!, kind = p.GetProperty("kind").GetString()!;
            var parts = new Dictionary<string, KitPart>();
            foreach (var q in p.GetProperty("parts").EnumerateArray())
                parts[q.GetProperty("name").GetString()!] = new KitPart(
                    new Rectangle(q.GetProperty("sx").GetInt32(), q.GetProperty("sy").GetInt32(), q.GetProperty("w").GetInt32(), q.GetProperty("h").GetInt32()),
                    q.GetProperty("x").GetInt32(), q.GetProperty("y").GetInt32(),
                    q.GetProperty("slots").EnumerateArray().Select(x => x.GetString()!).ToArray());
            string lean = "";
            bool noHat = false;
            string[] looks = Array.Empty<string>();
            if (tags.ValueKind == JsonValueKind.Object && tags.TryGetProperty(id, out var t))
            {
                if (t.TryGetProperty("lean", out var l)) lean = l.GetString() ?? "";
                noHat = t.TryGetProperty("noHat", out _);
                if (t.TryGetProperty("looks", out var lk)) looks = lk.EnumerateArray().Select(x => x.GetString()!).ToArray();
            }
            if (!byKind.TryGetValue(kind, out var list)) byKind[kind] = list = new();
            list.Add(new KitPiece(id, kind, parts, lean, looks, noHat));
        }
        // A kit needs at least a body and a head to make anyone.
        if (!byKind.ContainsKey("body") || !byKind.ContainsKey("head")) return;

        var data = new KitData
        {
            SlotKeys = set.GetProperty("slots").EnumerateObject().ToDictionary(p => p.Name, p => Hex(p.Value.GetString()!)),
            ByKind = byKind,
            Colours = Lists(set.GetProperty("colours")),
            HairByLook = Lists(set.GetProperty("hair")),
            Looks = set.GetProperty("looks").EnumerateObject().ToDictionary(p => p.Name, p => (p.Value[0].GetInt32(), p.Value[1].GetInt32())),
            Chances = set.GetProperty("chances").EnumerateObject().ToDictionary(p => p.Name, p => (float)p.Value.GetDouble()),
            Shades = set.TryGetProperty("shades", out var sh) ? sh.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!) : new(),
            CellW = r.GetProperty("cellW").GetInt32(),
            Pad = r.GetProperty("pad").GetInt32(),
            Base = set.TryGetProperty("base", out var bs) ? bs.EnumerateArray().Select(x => x.GetString()!).ToArray() : Array.Empty<string>(),
        };
        KitFeetY = r.GetProperty("feetY").GetInt32();

        data.Tex = Raylib.LoadTexture(png);
        if (data.Tex.Id == 0) return;
        // Mipmaps for the small sizes in the shop; the importer gives see-through pixels the colour of the art next to
        // them, so edges fade in their own colour. The masks sit exactly half the sheet to the right, at every mip level.
        Raylib.GenTextureMipmaps(ref data.Tex);
        Raylib.SetTextureFilter(data.Tex, TextureFilter.Trilinear);
        data.MaskShiftUv = r.GetProperty("maskShift").GetInt32() / (float)data.Tex.Width;

        kitShader = Raylib.LoadShaderFromMemory(NugVertex, KitFragment);
        locDelta0 = Raylib.GetShaderLocation(kitShader, "delta0");
        locDelta1 = Raylib.GetShaderLocation(kitShader, "delta1");
        locDelta2 = Raylib.GetShaderLocation(kitShader, "delta2");
        int locShift = Raylib.GetShaderLocation(kitShader, "maskShift");
        if (locShift >= 0) Raylib.SetShaderValue(kitShader, locShift, data.MaskShiftUv, ShaderUniformDataType.Float);

        kit = data;
        kitPeople.Clear();
        // One scale for everyone: the base person (the first piece of each kind, no hat), head top to feet, is drawn as
        // tall as a placeholder figure; their face sets where faces line up in the shots.
        var b = BasePerson();
        castRefHeight = b.Height;
        castFaceAhead = b.HeadX - b.FeetX;
    }

    static void UnloadKit()
    {
        if (kit != null && kit.Tex.Id != 0) Raylib.UnloadTexture(kit.Tex);
        if (kitShader.Id > 0) Raylib.UnloadShader(kitShader);
        kitShader = default;
        kit = null;
        staff = null;
        kitPeople.Clear();
    }

    // The base person: the pieces kit.json names in "base", else the first piece of each required kind that suits anyone (limited pieces only when there is no
    // other), drawn colours, average height, no optional pieces.
    static KitPerson BasePerson()
    {
        var pieces = KitRequired.Where(k => kit!.ByKind.ContainsKey(k)).ToDictionary(k => k, k => kit!.ByKind[k].OrderBy(p => p.Lean != "" || p.Looks.Length > 0).ThenBy(p => p.Id).First());
        foreach (var id in kit!.Base) if (kit.ByKind.TryGetValue(id.Split('-')[0], out var l) && l.Find(q => q.Id == id) is { } q0) pieces[q0.Kind] = q0;
        var p = new KitPerson { Pieces = pieces, Colours = new(kit!.SlotKeys), Ages = kit.Looks.GetValueOrDefault("unclear", (22, 40)) };
        ApplyShades(p.Colours);
        Measure(p);
        return p;
    }

    // Makes a new random customer from the kit and returns their body number. Screenshot runs with "--body base" get
    // the base person every time, "--body young" (or unclear, old) only people of that look, "--body f" or "m" only women or men.
    static int NewKitPerson(Random rng)
    {
        var k = kit!;
        if (ForceBody == "base") { kitPeople.Add(BasePerson()); return kitPeople.Count - 1; }
        bool fem = ForceBody == "f" || (ForceBody != "m" && rng.Next(2) == 0);
        var lookNames = k.Looks.Keys.ToArray();
        string look = lookNames.Length > 0 ? lookNames[rng.Next(lookNames.Length)] : "unclear";
        if (ForceBody != null && k.Looks.ContainsKey(ForceBody)) look = ForceBody;

        // A piece of a kind that suits this person: their lean (or anyone's) and their look (or every look); when none
        // suits, any piece of the kind.
        KitPiece? Pick(string kind)
        {
            if (!k.ByKind.TryGetValue(kind, out var all)) return null;
            var fit = all.Where(p => (p.Lean == "" || p.Lean == (fem ? "f" : "m")) && (p.Looks.Length == 0 || p.Looks.Contains(look))).ToList();
            if (fit.Count == 0 && KitOptional.Contains(kind)) return null;
            if (fit.Count == 0) fit = all;
            return fit[rng.Next(fit.Count)];
        }
        var pieces = new Dictionary<string, KitPiece>();
        foreach (var kind in KitRequired)
            if (Pick(kind) is { } p) pieces[kind] = p;
        foreach (var kind in KitOptional)
        {
            float chance = k.Chances.TryGetValue(kind + "-" + look, out var c) ? c : k.Chances.GetValueOrDefault(kind);
            if (kind == "hat" && pieces.GetValueOrDefault("hair")?.NoHat == true) continue;
            if (rng.NextDouble() < chance && Pick(kind) is { } p) pieces[kind] = p;
        }

        Color From(Color[]? list, string slot) => list is { Length: > 0 } ? list[rng.Next(list.Length)] : k.SlotKeys.GetValueOrDefault(slot, Color.White);
        var colours = new Dictionary<string, Color>();
        foreach (var slot in k.SlotKeys.Keys)
            colours[slot] = slot == "hair" ? From(k.HairByLook.GetValueOrDefault(look), slot) : From(k.Colours.GetValueOrDefault(slot), slot);
        // Shirt and trousers never match, or they run together.
        while (colours.GetValueOrDefault("trousers").Equals(colours.GetValueOrDefault("shirt"))) colours["trousers"] = From(k.Colours.GetValueOrDefault("trousers"), "trousers");
        ApplyShades(colours);

        var person = new KitPerson
        {
            Pieces = pieces, Colours = colours, Feminine = fem, Look = look,
            Ages = k.Looks.GetValueOrDefault(look, (22, 40)),
            Scale = 1 + ((float)rng.NextDouble() * 2 - 1) * KitScaleSpread,
        };
        Measure(person);
        kitPeople.Add(person);
        return kitPeople.Count - 1;
    }

    // Colours each shade slot from the slot it shades, by the ratio of their two slot colours per channel (the drawn
    // nose is to the drawn skin as this customer's nose is to their skin).
    static void ApplyShades(Dictionary<string, Color> colours)
    {
        foreach (var (shade, of) in kit!.Shades)
        {
            if (!colours.TryGetValue(of, out var c) || !kit.SlotKeys.TryGetValue(of, out var ko) || !kit.SlotKeys.TryGetValue(shade, out var ks)) continue;
            byte Ch(byte want, byte keyShade, byte keyOf) => (byte)Math.Clamp(want * (keyShade / (float)Math.Max(1, (int)keyOf)), 0, 255);
            colours[shade] = new Color(Ch(c.R, ks.R, ko.R), Ch(c.G, ks.G, ko.G), Ch(c.B, ks.B, ko.B), (byte)255);
        }
    }

    // Works out where a person's feet and face are on the page, and the top of their head.
    static void Measure(KitPerson p)
    {
        var body = p.Of("body");
        var feet = new[] { body?.Part("farFoot"), body?.Part("nearFoot") }.Where(f => f != null).Select(f => f!).ToList();
        var bodyPart = body?.Part("body");
        p.FeetX = feet.Count > 0 ? feet.Average(f => f.X + f.W / 2) : bodyPart != null ? bodyPart.X + bodyPart.W / 2 : 211;
        var head = p.Of("head")?.Part("head");
        p.HeadX = head != null ? head.X + head.W / 2 : p.FeetX;
        var tops = new[] { head, p.Of("hair")?.Part("front"), p.Of("hat")?.Part("hat") }.Where(x => x != null).Select(x => x!.Y + kit!.Pad);
        p.HeadTop = tops.Any() ? tops.Min() : KitFeetY - 600;
    }

    // Screen px per page px for a kit person at the placeholder scale s.
    static float KitScale(KitPerson p, float s) => FigureHeight * s / castRefHeight * p.Scale;

    // Draws one part from the kit sheet, its slot colours swapped for the person's.
    static void DrawKitPart(KitPerson p, KitPart part, Rectangle src, Rectangle dest, Vector2 origin, float rot)
    {
        var tex = kit!.Tex;
        if (part.Slots.Length == 0 || kitShader.Id <= 0)
        {
            Raylib.DrawTexturePro(tex, src, dest, origin, rot, Color.White);
            return;
        }
        int[] locs = { locDelta0, locDelta1, locDelta2 };
        for (int i = 0; i < 3; i++)
        {
            var d = Vector3.Zero;
            if (i < part.Slots.Length && p.Colours.TryGetValue(part.Slots[i], out var want) && kit.SlotKeys.TryGetValue(part.Slots[i], out var key))
                d = new Vector3(want.R - key.R, want.G - key.G, want.B - key.B) / 255f;
            if (locs[i] >= 0) Raylib.SetShaderValue(kitShader, locs[i], d, ShaderUniformDataType.Vec3);
        }
        Raylib.BeginShaderMode(kitShader);
        Raylib.DrawTexturePro(tex, src, dest, origin, rot, Color.White);
        Raylib.EndShaderMode();
    }

    // Draws a kit customer with their feet at feet, at the placeholder's scale s, facing left or right, in the mood
    // that fits the moment. Same staging as the roster sprites (DrawCustomerSprite). Returns the top of their head.
    static float DrawKitCustomer(Customer c, KitPerson p, Vector2 feet, float s, bool faceLeft, bool inShot)
    {
        bool moving = !inShot && Vector2.Distance(c.Pos, c.Goal) > 1f;
        double now = Raylib.GetTime();
        string mood = PoseFor(false, c, moving);
        var state = PoseStateOf(c, mood, now);
        return DrawKitPerson(p, feet, s, faceLeft, inShot, moving, mood, PhaseOf(c), (float)(now - state.Since));
    }

    // Draws a kit person with their feet at feet, at the placeholder's scale s, facing left or right, walking or not,
    // in a mood they have been in for since seconds; phase (0-1) sets their own beat. Returns the top of their head.
    static float DrawKitPerson(KitPerson p, Vector2 feet, float s, bool faceLeft, bool inShot, bool moving, string mood, float phase, float since)
    {
        float k = KitScale(p, s), dir = faceLeft ? -1 : 1;
        if (inShot)
        {
            float k0 = k / p.Scale;
            feet.Y -= (castRefHeight * k0 - p.Height * k) * ShotLift;
            feet.X -= (p.HeadX - p.FeetX - castFaceAhead) * k * dir;
        }
        float t = (float)Raylib.GetTime(), ph = phase * MathF.Tau;

        float beat = t * WalkRate + ph;
        float step = moving ? MathF.Sin(beat) : 0;
        float tilt = step * WalkTilt * dir;
        float stretch = moving ? 1 : 1 + Breathe * MathF.Sin(t * BreatheRate + ph);
        float Bob(float lag) => moving ? MathF.Abs(MathF.Sin(beat - lag)) * WalkBob * s : 0;
        float Hop(float lag)
        {
            float u = since - lag;
            return mood == "happy" && u > 0 && u < HopTime ? MathF.Sin(MathF.PI * u / HopTime) * HopHeight * s : 0;
        }

        // A page point as a screen point: around the feet, mirrored when facing left, breathing with the body, swayed
        // with the walk; nudge is in screen px (x forward, y down).
        Vector2 At(float px, float py, Vector2 nudge)
        {
            var v = new Vector2((px - p.FeetX) * k * (2 - stretch) * dir + nudge.X * dir, (py - KitFeetY) * k * stretch + nudge.Y);
            float a = tilt * MathF.PI / 180, cs = MathF.Cos(a), sn = MathF.Sin(a);
            return feet + new Vector2(v.X * cs - v.Y * sn, v.X * sn + v.Y * cs);
        }

        // Draws one part turned around a pivot (a page point), moved by nudge, turned by rot degrees (positive tips it
        // forward), stretched by sx, sy.
        void Draw(KitPart? part, float pivX, float pivY, Vector2 nudge, float rot = 0, float sx = 1, float sy = 1)
        {
            if (part == null) return;
            var at = At(pivX, pivY, nudge);
            var src = part.Src;
            if (faceLeft) src.Width = -src.Width;
            float ox = pivX - part.X;
            if (faceLeft) ox = part.W - ox;
            var origin = new Vector2(ox * k * sx, (pivY - part.Y) * k * sy);
            DrawKitPart(p, part, src, new Rectangle(at.X, at.Y, part.W * k * sx, part.H * k * sy), origin, tilt + rot * dir);
        }

        // Hands: each drifts on its own beat standing, swings opposite its foot walking, trails the hop.
        void Hand(KitPart? hand, float side, float beatShift)
        {
            if (hand == null) return;
            float drift = moving ? 0 : MathF.Sin(t * HandRate + ph * 3 + beatShift) * HandFloat * s;
            Draw(hand, hand.X + hand.W / 2, hand.Y + hand.H / 2, new Vector2(-step * side * HandSwing * s, drift - Bob(HeadLag) - Hop(HopLag)));
        }

        // Feet: planted standing; walking, each lifts and reaches ahead in turn.
        void Foot(KitPart? foot, float side)
        {
            if (foot == null) return;
            float lift = MathF.Max(0, step * side) * FootLift * s + Hop(HopLag);
            Draw(foot, foot.X + foot.W / 2, foot.Y + foot.H, new Vector2(step * side * FootReach * s, -lift));
        }

        // The head and everything on it trail the body's bob and breath, and react to a new mood: a nod when happy,
        // tipped back when cross, cocked while hmm. They turn around the chin.
        var head = p.Of("head")?.Part("head");
        float chinX = head != null ? head.X + head.W / 2 : p.HeadX, chinY = head != null ? head.Y + head.H : p.HeadTop + 120;
        float headDrift = moving ? 0 : -MathF.Sin(t * BreatheRate + ph - HeadLag) * HeadFloat * s;
        var headNudge = new Vector2(0, headDrift - Bob(HeadLag) - Hop(HopLag / 2));
        float headRot = mood switch
        {
            "happy" or "cross" when since < NodTime => MathF.Sin(MathF.PI * since / NodTime) * NodTilt * (mood == "happy" ? 1 : -1),
            "hmm" => -HmmTilt * MathF.Min(1, since / HmmEase),
            _ => 0,
        };
        void HeadPart(KitPart? part) => Draw(part, chinX, chinY, headNudge, headRot);

        var body = p.Of("body");
        HeadPart(p.Of("hair")?.Part("back"));
        Hand(body?.Part("farHand"), -1, 1.9f);
        Foot(body?.Part("farFoot"), -1);
        Draw(body?.Part("legs"), p.FeetX, KitFeetY, new Vector2(0, -Bob(0) - Hop(0)), 0, 2 - stretch, stretch);
        Draw(body?.Part("body"), p.FeetX, KitFeetY, new Vector2(0, -Bob(0) - Hop(0)), 0, 2 - stretch, stretch);
        Foot(body?.Part("nearFoot"), 1);
        Hand(body?.Part("nearHand"), 1, 0);
        foreach (var part in HeadParts(p, mood)) HeadPart(part);
        return feet.Y - p.Height * k;
    }

    // The budtender (you), made from the kit's base pieces in the staff uniform; null without a kit. Kept apart from
    // the customers. A plain recipe, so the player character creator can replace it later (vision.md).
    static KitPerson? staff;
    static KitPerson? Staff()
    {
        if (kit == null) return null;
        if (staff != null) return staff;
        var p = BasePerson();
        p.Colours["shirt"] = Apron;
        p.Colours["trousers"] = new Color(56, 62, 64, 255);
        p.Colours["hair"] = StaffHair;
        ApplyShades(p.Colours);
        return staff = p;
    }

    // Draws the budtender from the kit, standing at feet, facing right, calm; returns the top of the head, or null
    // without a kit.
    static float? DrawKitStaff(Vector2 feet)
    {
        var p = Staff();
        return p == null ? null : DrawKitPerson(p, feet, 1f, false, false, false, "calm", 0.37f, 10f);
    }

    // The parts on a person's head, bottom to top, in a mood (the hair's back piece is drawn behind the body instead).
    static IEnumerable<KitPart?> HeadParts(KitPerson p, string mood)
    {
        yield return p.Of("head")?.Part("head");
        yield return p.Of("lines")?.Part("lines");
        yield return p.Of("eyes")?.Mood(mood);
        yield return p.Of("beard")?.Part("beard");
        yield return p.Of("nose")?.Part("nose");
        yield return p.Of("mouth")?.Mood(mood);
        yield return p.Of("hair")?.Part("front");
        yield return p.Of("brows")?.Mood(mood);
        yield return p.Of("hat")?.Part("hat");
        yield return p.Of("glasses")?.Part("glasses");
    }

    // Draws a kit person's head and shoulders (calm) filling the photo box, like an ID photo: the top 40% of the
    // figure, a little room above the head, centred on the face, each part cut at the crop's edges.
    static void DrawKitPhoto(KitPerson p, Rectangle photo)
    {
        float h = p.Height * 0.40f, w = h * photo.Width / photo.Height;
        float cx = Math.Clamp(p.HeadX - w / 2, 0, kit!.CellW - w), cy = Math.Max(0, p.HeadTop - p.Height * 0.03f);
        float sc = photo.Width / w;
        var body = p.Of("body");
        var parts = new[] { p.Of("hair")?.Part("back"), body?.Part("farHand"), body?.Part("farFoot"), body?.Part("legs"), body?.Part("body"), body?.Part("nearFoot"), body?.Part("nearHand") }
            .Concat(HeadParts(p, "calm"));
        foreach (var part in parts)
        {
            if (part == null) continue;
            float x0 = MathF.Max(part.X, cx), y0 = MathF.Max(part.Y, cy);
            float x1 = MathF.Min(part.X + part.W, cx + w), y1 = MathF.Min(part.Y + part.H, cy + h);
            if (x1 <= x0 || y1 <= y0) continue;
            var src = new Rectangle(part.Src.X + x0 - part.X, part.Src.Y + y0 - part.Y, x1 - x0, y1 - y0);
            var to = new Rectangle(photo.X + (x0 - cx) * sc, photo.Y + (y0 - cy) * sc, (x1 - x0) * sc, (y1 - y0) * sc);
            DrawKitPart(p, part, src, to, Vector2.Zero, 0);
        }
    }
}
