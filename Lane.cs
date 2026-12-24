using System.Numerics;
using System.Text.Json;
using BirbEngine;
using Raylib_cs;

namespace DustysGanjaria;

// The weigh station's lane: the 3D scene seen from behind the flick spoon. Blender draws the parts that never move
// (art/blender/lane.py writes resources/sprites/weigh-lane.png) and the same script writes weigh-lane.json, the one
// place the camera and the scene's sizes live; this reads it, so a nug flying in 3D lands on screen exactly where
// the picture shows the lane, hoop and sign. Units are metres: X across (right +), Y down the lane (away +), Z up.
static class Lane
{
    public static Vector3 CamPos = new(0, -1.6f, 0.8f), CamTarget = new(0, 1.25f, 0.4f);
    public static float Lens = 24, Sensor = 36;
    public static float LaneTop = 0.05f, LaneHalf = 0.45f, LaneNear = 0.8f, LaneFar = 2.4f;
    public static float RailHalf = 0.49f, RailNear = 0.25f;
    public static Vector3 Anchor = new(0, 0.95f, 0.13f), TipRest = new(0, 0.42f, 0.16f);
    public static Vector3 Hoop = new(0, 2.0f, 0.55f);
    public static float HoopRadius = 0.2f;
    public static float BoardY = 2.22f, BoardHalf = 0.4f, BoardBottom = 0.62f, BoardTop = 1.15f;
    public static Vector3 Dial = new(1.075f, 2.23f, 0.6f);
    public static float DialRadius = 0.3f;
    // A nug's size in the lane: metres per pixel of its radius at the jars (a 1 g nug is 26 px there).
    public static float NugMetresPerPixel = 0.0025f;

    static Vector3 fwd, right, up;
    static float focal;
    static Texture2D background;
    static bool hasBackground;

    // Empty when the game's projection matches the points Blender wrote; otherwise what is off (shown on F1).
    public static string Mismatch { get; private set; } = "";

    // Reads the scene numbers and the background picture. A missing file keeps the built-in numbers and draws the
    // lane from plain shapes instead.
    public static void Load()
    {
        string json = Paths.Resource(Path.Combine("sprites", "weigh-lane.json"));
        JsonElement? check = null;
        if (File.Exists(json))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(json));
                var r = doc.RootElement;
                var cam = r.GetProperty("camera");
                CamPos = V3(cam.GetProperty("pos"));
                CamTarget = V3(cam.GetProperty("target"));
                Lens = cam.GetProperty("lens").GetSingle();
                Sensor = cam.GetProperty("sensor").GetSingle();
                LaneTop = r.GetProperty("laneTop").GetSingle();
                LaneHalf = r.GetProperty("laneHalf").GetSingle();
                LaneNear = r.GetProperty("laneNear").GetSingle();
                LaneFar = r.GetProperty("laneFar").GetSingle();
                RailHalf = r.GetProperty("railHalf").GetSingle();
                RailNear = r.GetProperty("railNear").GetSingle();
                Anchor = V3(r.GetProperty("anchor"));
                TipRest = V3(r.GetProperty("tipRest"));
                Hoop = V3(r.GetProperty("hoop"));
                HoopRadius = r.GetProperty("hoopRadius").GetSingle();
                BoardY = r.GetProperty("boardY").GetSingle();
                BoardHalf = r.GetProperty("boardHalf").GetSingle();
                BoardBottom = r.GetProperty("boardBottom").GetSingle();
                BoardTop = r.GetProperty("boardTop").GetSingle();
                Dial = V3(r.GetProperty("dial"));
                DialRadius = r.GetProperty("dialRadius").GetSingle();
                NugMetresPerPixel = r.GetProperty("nugMetresPerPixel").GetSingle();
                check = r.GetProperty("check").Clone();
            }
            catch (Exception e) { Mismatch = "weigh-lane.json unreadable: " + e.Message; }
        }
        SetCamera();
        if (check is { } c) CheckAgainst(c);

        string png = Paths.Resource(Path.Combine("sprites", "weigh-lane.png"));
        if (File.Exists(png))
        {
            background = Raylib.LoadTexture(png);
            hasBackground = background.Id > 0;
            if (hasBackground) Raylib.SetTextureFilter(background, TextureFilter.Bilinear);
        }
    }

    // Frees the background picture.
    public static void Unload()
    {
        if (hasBackground) Raylib.UnloadTexture(background);
        hasBackground = false;
    }

    static Vector3 V3(JsonElement a) => new(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle());

    // Works out the camera's axes the way Blender points a camera at a target (Z stays up).
    static void SetCamera()
    {
        fwd = Vector3.Normalize(CamTarget - CamPos);
        right = Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitZ));
        up = Vector3.Cross(right, fwd);
        focal = Lens / Sensor * Program.Width;
    }

    // Compares this projection with the screen points Blender gave for the same spots.
    static void CheckAgainst(JsonElement check)
    {
        var off = new List<string>();
        foreach (var p in check.EnumerateObject())
        {
            var world = V3(p.Value.GetProperty("world"));
            var s = p.Value.GetProperty("screen");
            var want = new Vector2(s[0].GetSingle(), s[1].GetSingle());
            float miss = Vector2.Distance(Project(world), want);
            if (miss > 1.5f) off.Add($"{p.Name} {miss:0.0} px");
        }
        if (off.Count > 0) Mismatch = "Lane projection off: " + string.Join(", ", off);
    }

    // Where a point in the lane shows on screen (game units).
    public static Vector2 Project(Vector3 p) => Project(p, out _);

    // Where a point shows on screen, and how many pixels a metre is at its distance.
    public static Vector2 Project(Vector3 p, out float pixelsPerMetre)
    {
        var d = p - CamPos;
        float depth = MathF.Max(0.01f, Vector3.Dot(d, fwd));
        pixelsPerMetre = focal / depth;
        return new Vector2(Program.Width / 2f + Vector3.Dot(d, right) * pixelsPerMetre,
                           Program.Height / 2f - Vector3.Dot(d, up) * pixelsPerMetre);
    }

    // Distance from the camera along its view, for drawing far things first.
    public static float Depth(Vector3 p) => Vector3.Dot(p - CamPos, fwd);

    // Height of whatever a falling nug would land on at this spot: the lane's surface, or the counter around it.
    public static float SurfaceAt(Vector3 p) =>
        MathF.Abs(p.X) <= LaneHalf && p.Y >= LaneNear && p.Y <= LaneFar ? LaneTop : 0f;

    // Draws the still background: Blender's picture, or plain shapes if it is missing.
    public static void DrawBackground()
    {
        if (hasBackground && !Tofu.On)
        {
            Raylib.DrawTexture(background, 0, 0, Color.White);
            return;
        }
        Raylib.DrawRectangle(0, 0, Program.Width, Program.Height, Tofu.On ? Tofu.Background : new Color(58, 52, 64, 255));
        var horizon = Project(new Vector3(0, 6, 0));
        Raylib.DrawRectangle(0, (int)horizon.Y, Program.Width, Program.Height - (int)horizon.Y, Tofu.On ? Tofu.Wall : new Color(138, 90, 60, 255));
        Quad(new(-LaneHalf, LaneNear, LaneTop), new(LaneHalf, LaneNear, LaneTop), new(LaneHalf, LaneFar, LaneTop),
             new(-LaneHalf, LaneFar, LaneTop), Tofu.On ? Tofu.Ground : new Color(54, 126, 122, 255));
        Quad(new(-BoardHalf, BoardY, BoardBottom), new(BoardHalf, BoardY, BoardBottom), new(BoardHalf, BoardY, BoardTop),
             new(-BoardHalf, BoardY, BoardTop), new Color(243, 236, 217, 255));
        // The dial's sign: its target weight is dark text, unreadable without it.
        var dial = Project(Dial, out float ppm);
        float half = DialRadius * ppm + 16;
        Raylib.DrawRectangleRec(new Rectangle(dial.X - half, dial.Y - half - 36, half * 2, half + 52), new Color(243, 236, 217, 255));
    }

    // Fills a flat four-cornered patch of the scene.
    static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        Vector2 pa = Project(a), pb = Project(b), pc = Project(c), pd = Project(d);
        Raylib.DrawTriangle(pa, pc, pb, color);
        Raylib.DrawTriangle(pa, pb, pc, color);
        Raylib.DrawTriangle(pa, pd, pc, color);
        Raylib.DrawTriangle(pa, pc, pd, color);
    }
}
