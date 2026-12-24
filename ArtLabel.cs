using System.Numerics;
using Raylib_cs;

namespace DustysGanjaria;

// Placeholder drawing for the label station: the rack, the label rolls, the guide marks, the strain labels, and the
// hands that hold and press them.
static partial class Art
{
    // Draws the board the label rolls hang on, with its title.
    public static void DrawLabelRack(Rectangle r)
    {
        if (Tofu.On) Tofu.Block(r, Tofu.Wall);
        else
        {
            Raylib.DrawRectangleRounded(r, 0.06f, 8, new Color(84, 64, 50, 255));
            Raylib.DrawRectangleRoundedLinesEx(r, 0.06f, 8, 3, WoodLight);
        }
        LabelCentered("LABELS", r.X + r.Width / 2, r.Y - 34, 28, Faint);
    }

    // Draws a roll of one strain's labels on its peg: paper wound round a core, edged in the strain's colour, with
    // the next label's free end poking out to the left along the bottom, and the strain's name under it. hover rings it.
    public static void DrawLabelRoll(Vector2 c, float r, float tailLen, float tailH, Strain s, bool hover)
    {
        if (Tofu.On) { TofuLabelRoll(c, r, tailLen, tailH, s, hover); return; }
        var tail = new Rectangle(c.X - r - tailLen, c.Y + r - tailH, tailLen + r, tailH);
        Raylib.DrawRectangleRec(new Rectangle(tail.X + 2, tail.Y + 3, tail.Width, tail.Height), new Color(0, 0, 0, 60));
        Raylib.DrawRectangleRec(tail, Paper);
        Raylib.DrawRectangleRec(new Rectangle(tail.X, tail.Y, tail.Width, tail.Height * 0.35f), s.Tag);
        Raylib.DrawCircleV(c + new Vector2(3, 4), r, new Color(0, 0, 0, 70));
        Raylib.DrawCircleV(c, r, Paper);
        Raylib.DrawRing(c, r - 6, r, 0, 360, 36, s.Tag);
        for (int i = 1; i <= 3; i++)
        {
            float rr = r * (0.38f + i * 0.13f);
            Raylib.DrawRing(c, rr, rr + 1, 0, 360, 36, new Color(200, 192, 172, 255));
        }
        Raylib.DrawCircleV(c, r * 0.36f, new Color(150, 120, 90, 255));
        Raylib.DrawCircleV(c, r * 0.14f, new Color(60, 48, 40, 255));
        int size = 18;
        while (size > 10 && Measure(s.Name, size) > r * 2 + tailLen) size--;
        LabelCentered(s.Name, c.X - tailLen / 2, c.Y + r + 6, size, Text);
        if (hover) Raylib.DrawRing(c, r + 5, r + 8, 0, 360, 36, Accent);
    }

    // Draws corner marks where the label should go on the container front (white), or, given a colour, where the
    // held label would land.
    public static void DrawLabelGuide(Vector2 center, Vector2 size, Color? color = null)
    {
        var col = color ?? new Color(250, 250, 250, 120);
        float l = center.X - size.X / 2, r = center.X + size.X / 2, t = center.Y - size.Y / 2, b = center.Y + size.Y / 2;
        const float arm = 14;
        foreach (var (x, y, dx, dy) in new[] { (l, t, 1f, 1f), (r, t, -1f, 1f), (l, b, 1f, -1f), (r, b, -1f, -1f) })
        {
            Raylib.DrawLineEx(new(x, y), new(x + arm * dx, y), 3, col);
            Raylib.DrawLineEx(new(x, y), new(x, y + arm * dy), 3, col);
        }
    }

    // Draws a strain label centred on a point, turned by degrees (clockwise): a paper label with a band in the
    // strain's colour and its name. lifted (carried) casts a deep shadow and loose (stuck on, not pressed) a thin
    // one; hover outlines it. press (0-1) fills a ring while it is being pressed down. net, when given, is the
    // weight printed at the bottom (deli labels carry the weight the scale showed).
    public static void DrawStrainLabel(Vector2 center, Vector2 size, float degrees, Strain s, bool lifted, bool loose,
                                       float press, bool hover, string? net = null)
    {
        float a = degrees * MathF.PI / 180f;
        Vector2 Turn(Vector2 v) => new(v.X * MathF.Cos(a) - v.Y * MathF.Sin(a), v.X * MathF.Sin(a) + v.Y * MathF.Cos(a));
        void Box(Vector2 offset, Vector2 dims, Color c) =>
            Raylib.DrawRectanglePro(new Rectangle(center.X + Turn(offset).X, center.Y + Turn(offset).Y, dims.X, dims.Y),
                                    dims / 2, degrees, c);

        if (lifted || loose)
        {
            var shadow = lifted ? new Vector2(6, 9) : new Vector2(2, 3);
            Raylib.DrawRectanglePro(new Rectangle(center.X + shadow.X, center.Y + shadow.Y, size.X, size.Y), size / 2, degrees,
                                    new Color(0, 0, 0, lifted ? 80 : 50));
        }
        Box(Vector2.Zero, size, Paper);
        float band = size.Y * 0.32f;
        Box(new Vector2(0, -size.Y / 2 + band / 2), new Vector2(size.X, band), s.Tag);

        int small = (int)Math.Clamp(band * 0.62f, 7f, 20f);
        LabelTurned("DUSTY'S GANJARIA", center, new Vector2(0, -size.Y / 2 + band / 2), degrees, small, new Color(250, 248, 240, 255));
        int big = (int)Math.Clamp(size.Y * (net == null ? 0.36f : 0.3f), 8f, 30f);
        while (big > 8 && Measure(s.Name, big) > size.X * 0.9f) big--;
        float nameY = net == null ? band / 2 : band / 2 - size.Y * 0.1f;
        LabelTurned(s.Name, center, new Vector2(0, nameY), degrees, big, Ink);
        if (net != null)
        {
            int tiny = (int)Math.Clamp(size.Y * 0.2f, 7f, 18f);
            LabelTurned($"NET WT {net}", center, new Vector2(0, size.Y / 2 - size.Y * 0.15f), degrees, tiny, Ink);
        }

        if (hover || press > 0)
        {
            var half = size / 2;
            var corners = new[] { new Vector2(-half.X, -half.Y), new(half.X, -half.Y), new(half.X, half.Y), new(-half.X, half.Y) }
                .Select(v => center + Turn(v)).ToArray();
            for (int i = 0; i < 4; i++) Raylib.DrawLineEx(corners[i], corners[(i + 1) % 4], 3, Accent);
        }
        if (press > 0)
        {
            Raylib.DrawRing(center, 14, 21, 0, 360, 24, new Color(0, 0, 0, 90));
            Raylib.DrawRing(center, 14, 21, -90, -90 + 360 * Math.Clamp(press, 0f, 1f), 24, Accent);
        }
    }

    static readonly Color HandLine = new(120, 82, 60, 255);

    // Draws a thumb and finger pinching the top edge of a held label at a point, the hand above it.
    public static void DrawPinchHand(Vector2 at)
    {
        if (Tofu.On) { TofuHand(at + new Vector2(0, -8), 18); return; }
        Raylib.DrawCircleV(at + new Vector2(0, -18), 15, HandLine);
        Raylib.DrawCircleV(at + new Vector2(0, -18), 12.5f, Skin);
        foreach (float x in new[] { -6f, 6f })
        {
            Raylib.DrawLineEx(at + new Vector2(x, -10), at + new Vector2(x * 0.7f, 5), 11, HandLine);
            Raylib.DrawLineEx(at + new Vector2(x, -10), at + new Vector2(x * 0.7f, 5), 7.5f, Skin);
        }
    }

    // Draws the back of an open right hand, fingers up and thumb out to the left, its palm centred on a point.
    // scale 1 is about 50 px across the palm; alpha (0-1) fades it.
    public static void DrawSlapHand(Vector2 palm, float scale, float alpha)
    {
        if (alpha <= 0) return;
        if (Tofu.On) { TofuHand(palm, 50 * scale, Math.Clamp(alpha, 0f, 1f)); return; }
        float s = scale;
        // Fingers and thumb as (base, tip, width) in palm units.
        var digits = new (Vector2 Base, Vector2 Tip, float W)[]
        {
            (new(-17, -14), new(-21, -50), 11f), (new(-6, -16), new(-7, -56), 11.5f),
            (new(6, -16), new(7, -54), 11.5f), (new(17, -14), new(21, -44), 10f),
            (new(-20, 10), new(-42, -10), 13f),
        };
        alpha = Math.Clamp(alpha, 0f, 1f);
        var line = Raylib.ColorAlpha(HandLine, alpha);
        var skin = Raylib.ColorAlpha(Skin, alpha);
        // The outline first (everything a little fatter in the line colour), then the skin over it.
        for (int pass = 0; pass < 2; pass++)
        {
            var col = pass == 0 ? line : skin;
            float grow = pass == 0 ? 2.5f : 0f;
            var body = new Rectangle(palm.X - 25 * s - grow, palm.Y - 23 * s - grow, 50 * s + 2 * grow, 46 * s + 2 * grow);
            Raylib.DrawRectangleRounded(body, 0.45f, 8, col);
            foreach (var (b, t, w) in digits)
            {
                var from = palm + b * s;
                var to = palm + t * s;
                float width = w * s + 2 * grow;
                Raylib.DrawLineEx(from, to, width, col);
                Raylib.DrawCircleV(from, width / 2, col);
                Raylib.DrawCircleV(to, width / 2, col);
            }
        }
        // Knuckle creases.
        var crease = Raylib.ColorAlpha(HandLine, alpha * 0.45f);
        foreach (float x in new[] { -17f, -6f, 6f, 17f })
            Raylib.DrawLineEx(palm + new Vector2(x - 3, -12) * s, palm + new Vector2(x + 3, -12) * s, 1.5f, crease);
    }
}
