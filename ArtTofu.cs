global using Tofu = BirbEngine.Tofu;
using System.Numerics;
using BirbEngine;
using Raylib_cs;

namespace DustysGanjaria;

// Art part 9: the tofu test (Birb Engine Tofu, F7). The game with its art, sound and juice stripped, to check whether
// the play underneath is fun: people, nugs, the room and hands are plain blocks, nothing puffs, shakes, hops or
// breathes. What tells the player something stays: strain colours, nug sizes, shake apart from buds, clothes and hair
// colours (the ID photo check needs them), names, patience, tickets, dials and gauges. The drawing functions in the
// other Art files hand over to these while Tofu.On.
static partial class Art
{
    // Sets up the F7 tester: notes go to tofu\ beside the save, its text and boxes use the game's own look.
    public static void SetUpTofu(Settings settings, Func<IEnumerable<string>> state) => Tofu.Setup(new TofuOptions
    {
        Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DustysGanjaria"),
        App = "Dusty's Ganjaria",
        Version = Program.Version,
        State = state,
        // The volume may have been changed in the pause menu meanwhile; the slider wins over what it was before.
        Mute = on => { if (!on && Raylib.IsAudioDeviceReady()) Raylib.SetMasterVolume(settings.Volume); },
        Style = new TofuStyle
        {
            Measure = (text, size) => (int)MathF.Ceiling(Measure(text, size)),
            Text = (text, x, y, size, color) => Label(text, x, y, size, color),
            Panel = r =>
            {
                Raylib.DrawRectangleRec(r, Panel);
                Raylib.DrawRectangleLinesEx(r, 2, PanelEdge);
            },
            Field = r => Raylib.DrawRectangleRec(r, Background),
            TitleColor = Accent, TextColor = Text, DimColor = Faint,
        },
    });

    // The back wall and floor.
    static void TofuRoom(float top, float floorY)
    {
        Raylib.DrawRectangle(0, (int)top, Program.Width, (int)(floorY - top), Tofu.Background);
        Raylib.DrawRectangle(0, (int)floorY, Program.Width, Program.Height - (int)floorY, Tofu.Wall);
    }

    // A person as three blocks (legs, body, head with a strip of hair), as tall as the drawn person, so names and
    // speech bubbles sit where they always do. The nose shows which way they face.
    static void TofuPerson(Vector2 feet, float height, Color skin, Color? hair, Color shirt, Color trousers, bool faceLeft)
    {
        float w = height * 0.26f, legs = height * 0.36f, head = height * 0.2f, body = height - legs - head;
        Tofu.Block(new Rectangle(feet.X - w * 0.4f, feet.Y - legs, w * 0.8f, legs), trousers);
        Tofu.Block(new Rectangle(feet.X - w / 2, feet.Y - legs - body, w, body), shirt);
        TofuHead(new Rectangle(feet.X - head / 2, feet.Y - height, head, head), skin, hair, faceLeft);
    }

    // A head: a block with its nose, and the hair colour across the top.
    static void TofuHead(Rectangle r, Color skin, Color? hair, bool faceLeft)
    {
        Tofu.Block(r, skin, new Vector2(faceLeft ? -1 : 1, 0));
        if (hair is { } h) Raylib.DrawRectangleRec(new Rectangle(r.X, r.Y, r.Width, r.Height * 0.3f), h);
    }

    // A customer as blocks in their own colours. Returns the top of their head. In the close-up shots short people are
    // lifted like the drawn ones, so the counter hides nobody's face.
    static float TofuCustomer(Customer c, Vector2 feet, float s, bool faceLeft, bool inShot)
    {
        if (KitPersonOf(c.Body) is not { } p)
        {
            float tall = (HeadHeight + HeadRadius) * s;
            TofuPerson(feet, tall, Skin, c.Hair, c.Shirt, c.Trousers, faceLeft);
            return feet.Y - tall;
        }
        float height = p.Height * KitScale(p, s);
        if (inShot) feet.Y -= (FigureHeight * s - height) * ShotLift;
        Color Of(string slot) => p.Colours.GetValueOrDefault(slot, Color.Gray);
        TofuPerson(feet, height, Of("skin"), p.Of("hat") != null ? Of("accent") : Of("hair"), Of("shirt"), Of("trousers"), faceLeft);
        return feet.Y - height;
    }

    // The ID photo: head and shoulders in the colours of whoever is pictured.
    static bool TofuPhoto(Rectangle photo, int body)
    {
        if (KitPersonOf(body) is not { } p) return false;
        Color Of(string slot) => p.Colours.GetValueOrDefault(slot, Color.Gray);
        float head = photo.Width * 0.5f;
        Raylib.DrawRectangleRec(new Rectangle(photo.X + 10, photo.Y + photo.Height * 0.62f, photo.Width - 20, photo.Height * 0.38f), Of("shirt"));
        TofuHead(new Rectangle(photo.X + (photo.Width - head) / 2, photo.Y + photo.Height * 0.2f, head, head),
                 Of("skin"), p.Of("hat") != null ? Of("accent") : Of("hair"), true);
        return true;
    }

    // The budtender from behind in the close-up shots: shoulders, head, and an arm reaching to armX.
    static void TofuStaffBack(float armX)
    {
        Tofu.Block(new Rectangle(250, 535, armX - 250, 50), Tofu.You);
        Tofu.Block(new Rectangle(-10, 500, 340, 240), Tofu.You);
        Tofu.Block(new Rectangle(80, 320, 180, 180), Tofu.You);
    }

    // A nug as a square in its strain's middle colour, as big as it weighs; shake is a flat bar, so the two are told
    // apart. Hovered, it is lighter with a white edge.
    static void TofuBud(Bud bud, Vector2 center, float k, bool highlight)
    {
        float r = bud.Radius * k * 0.9f;
        var size = bud.IsShake ? new Vector2(r * 2.4f, r * 0.9f) : new Vector2(r * 2, r * 2);
        var rect = new Rectangle(center - size / 2, size);
        var color = bud.Strain.Shades[bud.Strain.Shades.Length / 2];
        Raylib.DrawRectangleRec(rect, highlight ? Tofu.Lighter(color, 0.35f) : color);
        Raylib.DrawRectangleLinesEx(rect, MathF.Max(1, r * 0.12f), highlight ? Tofu.You : Raylib.ColorBrightness(color, -0.45f));
    }

    // The heat gauge as a plain bar: the green band, the red zone over it, and a line at the heat.
    static void TofuHeatGauge(Rectangle r, float heat, float low, float high)
    {
        float Y(float v) => r.Y + r.Height * (1 - Math.Clamp(v, 0f, 1f));
        LabelCentered("HEAT", r.X + r.Width / 2, r.Y - 30, 20, Faint);
        Tofu.Block(r, Tofu.Neutral);
        Raylib.DrawRectangleRec(new Rectangle(r.X, r.Y, r.Width, Y(high) - r.Y), Tofu.Danger);
        Raylib.DrawRectangleRec(new Rectangle(r.X, Y(high), r.Width, Y(low) - Y(high)), GaugeGreen);
        float mid = Y((low + high) / 2);
        Raylib.DrawLineEx(new(r.X, mid), new(r.X + r.Width, mid), 2, Tofu.Other);
        Raylib.DrawRectangleRec(new Rectangle(r.X - 8, Y(heat) - 3, r.Width + 16, 6), Tofu.You);
    }

    // The lid's notch dial as a plain disc: the window to click in, the hand going round, a square per turn made.
    static void TofuNotchDial(Vector2 c, float radius, float angle, float window, int turns, int total)
    {
        Raylib.DrawCircleV(c, radius + 13, Tofu.Neutral);
        Raylib.DrawRing(c, 0, radius + 13, -90 - window, -90 + window, 16, GaugeGreen);
        float a = angle * MathF.PI / 180f;
        Raylib.DrawLineEx(c, c + new Vector2(MathF.Sin(a), -MathF.Cos(a)) * (radius + 10), 7, Tofu.Other);
        for (int i = 0; i < total; i++)
            Raylib.DrawRectangleV(c + new Vector2((i - (total - 1) / 2f) * 14 - 5, radius * 0.45f), new Vector2(10), i < turns ? Tofu.You : Tofu.Wall);
    }

    // A strain's labels as a block in its colour, with the end to pull and the name under it.
    static void TofuLabelRoll(Vector2 c, float r, float tailLen, float tailH, Strain s, bool hover)
    {
        Tofu.Block(new Rectangle(c.X - r - tailLen, c.Y + r - tailH, tailLen + r, tailH), Paper);
        Tofu.Block(new Rectangle(c.X - r, c.Y - r, r * 2, r * 2), hover ? Tofu.Lighter(s.Tag, 0.35f) : s.Tag);
        LabelCentered(s.Name, c.X - tailLen / 2, c.Y + r + 6, 16, Text);
    }

    // A hand at a point.
    static void TofuHand(Vector2 at, float size, float alpha = 1) =>
        Raylib.DrawRectangleV(at - new Vector2(size / 2), new Vector2(size), Raylib.ColorAlpha(Tofu.You, alpha));
}
