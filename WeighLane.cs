using System.Numerics;
using Raylib_cs;

namespace DustysGanjaria;

// The weigh station's lane (see WeighStation.cs for the whole station): the flick spoon, nugs flying down the lane in
// 3D (Lane.cs puts them on screen over Blender's background), the hoop with the bag under it, and the strain jars
// drawn shrunk in the bottom-left corner. Numbers come from the "Flick launcher game feel" report
// (claude/reports/): power from pull depth only, speed from the square root of the pull, heavier nugs slower through
// one shared-energy factor, and a damped spring that whips the arm back in a few frames, then wobbles.
sealed partial class WeighStation
{
    // ---------- The spoon ----------
    // Pixels of pull for full power; a press must move this far down before it counts as a pull (less is a click,
    // which snips); a pull shallower than MinFlick springs back without a shot.
    const float MaxPull = 160f, DragFrom = 8f, MinFlick = 0.06f;
    // The arm's spring: about 5 wobbles a second, the wobble halving every 0.1 s.
    const float SpringStiffness = 987f, SpringDamping = 13.9f;
    // How high the cup sits above the tip, and how wide the arm and cup are, in metres.
    const float CupLift = 0.012f, ArmWidth = 0.056f, CupWidth = 0.06f;

    // ---------- The flight ----------
    // Launch angle and gravity; a RefGrams nug lands dead centre at SweetSpot of a full pull. Heavier nugs fly
    // slower: speed x sqrt((arm + ref) / (arm + grams)), the arm weighing ArmShare x RefGrams.
    const float LaunchDegrees = 52f, Gravity = 7f, SweetSpot = 0.65f, RefGrams = 1f, ArmShare = 2f;
    // Share of speed kept bouncing off the lane, the rim and the backboard; how fast a rolling nug slows (m/s per
    // second); below this upward speed a bouncing nug starts to roll.
    const float LaneBounce = 0.35f, RimBounce = 0.45f, BoardBounce = 0.45f, RollFriction = 2.5f, RollFrom = 0.4f;
    // A landing within this share of the hoop's radius from its centre is a swish.
    const float SwishWithin = 0.35f;
    // The bag under the hoop: metres of depth per pixel of the bench bag's height.
    const float BagDepthPerPixel = 0.0022f;

    // ---------- The jars, drawn shrunk ----------
    // Jar coordinates from JarOrigin are drawn at PanelScale from PanelAt.
    const float PanelScale = 0.44f;
    static readonly Vector2 PanelAt = new(8, 520), JarOrigin = new(30, 330);
    // A nug hopping from a jar (or the lane) onto the spoon takes this long and rises this high.
    const float HopTime = 0.35f, HopArc = 90f;

    // A nug flying, bouncing or rolling down the lane, in metres.
    sealed class Shot
    {
        public required Bud Bud;
        public Vector3 Pos, Vel;
        public bool Rolling, HitBoard, Called;
    }

    // A nug hopping onto the spoon, on screen.
    sealed class Hop
    {
        public required Bud Bud;
        public Vector2 From;
        public float FromScale, T;
    }

    readonly List<Shot> shots = new();
    readonly List<Shot> lying = new();
    Bud? loaded;
    Hop? hop;
    // The spoon: bend 0 at rest, 1 at full pull (negative while it whips past rest), its speed, whether a released
    // pull will launch when the arm passes rest and with what power, and the last flick's power (the meter's notch).
    float bend, bendVel, launchPower, lastPower = -1;
    bool launchArmed, pullStarted;
    Vector2 pressAt;
    // Screenshots: nugs in the air stay where they are.
    bool freezeShots;

    // Launch speed at a full pull for a RefGrams nug, worked out from the scene so the sweet spot lands in the hoop.
    float vMax;

    // A nug's radius in the lane, in metres.
    static float NugRadius(Bud b) => b.Radius * Lane.NugMetresPerPixel;

    // Where a nug on the spoon starts its flight.
    static Vector3 LaunchPoint(Bud b) => Lane.TipRest + new Vector3(0, 0, CupLift + NugRadius(b));

    // The speed that carries a nug from a point to the centre of the hoop at the launch angle.
    static float SpeedToHoop(Vector3 from)
    {
        float a = LaunchDegrees * MathF.PI / 180f, cos = MathF.Cos(a);
        float dy = Lane.Hoop.Y - from.Y, dz = Lane.Hoop.Z - from.Z;
        return MathF.Sqrt(Gravity * dy * dy / (2 * cos * cos * MathF.Max(0.01f, dy * MathF.Tan(a) - dz)));
    }

    // The shared-energy factor: 1 for a RefGrams nug, above 1 for lighter ones, below for heavier.
    static float WeightFactor(float grams) => MathF.Sqrt((ArmShare * RefGrams + RefGrams) / (ArmShare * RefGrams + grams));

    // The pull (0-1) that would land this nug dead centre.
    float SweetPull(Bud b) => MathF.Pow(SpeedToHoop(LaunchPoint(b)) / (vMax * WeightFactor(b.Grams)), 2);

    // Empties the lane for a new ticket.
    void ResetLane()
    {
        shots.Clear();
        lying.Clear();
        loaded = null;
        hop = null;
        bend = bendVel = launchPower = 0;
        lastPower = -1;
        launchArmed = pullStarted = freezeShots = false;
        vMax = SpeedToHoop(Lane.TipRest + new Vector3(0, 0, CupLift + 26f * Lane.NugMetresPerPixel)) / MathF.Sqrt(SweetSpot);
    }

    // Puts every nug on the lane, on the spoon or hopping back in its jar (cutting to the bench, or a new ticket).
    void SendLaneHome()
    {
        foreach (var s in shots.Concat(lying)) SendToJar(s.Bud);
        shots.Clear();
        lying.Clear();
        if (loaded != null) SendToJar(loaded);
        if (hop != null) SendToJar(hop.Bud);
        loaded = null;
        hop = null;
        CancelPull();
    }

    // Lets the spoon spring back without a shot.
    void CancelPull()
    {
        if (drag == Drag.Pull) drag = Drag.None;
        launchArmed = false;
        pullStarted = false;
    }

    // Drops a nug back into the top of its strain's jar, full size, under physics again.
    void SendToJar(Bud b)
    {
        var jar = jars.FirstOrDefault(j => j.Strain == b.Strain).Rect;
        b.Scale = 1f;
        b.Sealed = false;
        b.Vel = new Vector2(0, 60);
        b.Pos = new Vector2(jar.X + jar.Width / 2 + Range(-jar.Width * 0.3f, jar.Width * 0.3f), jar.Y - b.Radius);
        if (!buds.Contains(b)) buds.Add(b);
    }

    // Jar coordinates to screen, and back.
    static Vector2 JarToScreen(Vector2 p) => PanelAt + (p - JarOrigin) * PanelScale;
    static Vector2 ScreenToJar(Vector2 p) => JarOrigin + (p - PanelAt) / PanelScale;

    // Where the spoon's tip is on screen now, and pixels per metre there.
    Vector2 TipScreen(out float pixelsPerMetre) => Lane.Project(Lane.TipRest, out pixelsPerMetre) + new Vector2(0, bend * MaxPull);

    // Where a nug sits on the spoon (its centre on screen) and its drawing size there.
    Vector2 OnSpoon(Bud b, out float scale)
    {
        var tip = TipScreen(out float ppm);
        scale = Lane.NugMetresPerPixel * ppm;
        return tip - new Vector2(0, (CupLift + NugRadius(b)) * ppm);
    }

    // The bag under the hoop on screen: its rim's left and right ends and its bottom corners.
    (Vector2 TopLeft, Vector2 TopRight, Vector2 BottomRight, Vector2 BottomLeft) BagOnScreen()
    {
        float r = Lane.HoopRadius, depth = bag.Size.Y * BagDepthPerPixel;
        var h = Lane.Hoop;
        return (Lane.Project(h + new Vector3(-r, 0, 0)), Lane.Project(h + new Vector3(r, 0, 0)),
                Lane.Project(h + new Vector3(r * 0.8f, 0, -depth)), Lane.Project(h + new Vector3(-r * 0.8f, 0, -depth)));
    }

    // The bag's click area on screen.
    Rectangle BagClickRect()
    {
        var (tl, tr, br, bl) = BagOnScreen();
        float x0 = MathF.Min(tl.X, bl.X) - 12, x1 = MathF.Max(tr.X, br.X) + 12;
        return new Rectangle(x0, tl.Y - 24, x1 - x0, bl.Y - tl.Y + 36);
    }

    // One frame of the lane: the spoon's spring, nugs hopping and flying, and the mouse.
    void UpdateLane(Vector2 mouse, bool press, bool release, float dt)
    {
        if (phase == Phase.Idle) return;
        if (loaded != null) loaded.Pos = OnSpoon(loaded, out loaded.Scale);

        if (press && drag == Drag.None) BeginLanePress(mouse);
        if (drag == Drag.Pull)
        {
            float moved = mouse.Y - pressAt.Y;
            if (!pullStarted && moved > DragFrom) pullStarted = true;
            bend = pullStarted ? Math.Clamp(moved / MaxPull, 0f, 1f) : 0f;
            bendVel = 0;
            if (release) ReleasePull(mouse);
        }
        else
        {
            // The spring, in small steps so the stiff arm stays steady.
            const int Steps = 4;
            float h = dt / Steps;
            for (int i = 0; i < Steps; i++)
            {
                float before = bend;
                bendVel += (-SpringStiffness * bend - SpringDamping * bendVel) * h;
                bend += bendVel * h;
                if (launchArmed && before > 0 && bend <= 0) Launch();
            }
        }

        if (hop != null) UpdateHop(dt);
        if (!freezeShots) UpdateShots(dt);
    }

    // A fresh press on the lane: the nug on the spoon (pull it, or click to snip), a nug in a jar or on the lane
    // (onto the spoon), or the bag (to the bench).
    void BeginLanePress(Vector2 mouse)
    {
        if (loaded != null && !launchArmed)
        {
            var center = OnSpoon(loaded, out float k);
            var tip = TipScreen(out _);
            if (Vector2.Distance(mouse, center) <= loaded.Radius * k + 6 || Vector2.Distance(mouse, tip) <= 30)
            {
                drag = Drag.Pull;
                pressAt = mouse;
                pullStarted = false;
                started = true;
                return;
            }
        }

        var inJar = JarBudAt(ScreenToJar(mouse));
        if (inJar != null) { Load(inJar, JarToScreen(inJar.Pos), PanelScale); return; }

        var onLane = LyingAt(mouse);
        if (onLane != null)
        {
            lying.Remove(onLane);
            Load(onLane.Bud, onLane.Bud.Pos, onLane.Bud.Scale);
            return;
        }

        if (Raylib.CheckCollisionPointRec(mouse, BagClickRect()))
        {
            if (bagBuds.Count == 0) Say("Flick some nugs into the bag first");
            else if (shots.Count > 0 || hop != null || launchArmed) Say("Wait for the nug to land");
            else GoToBench();
        }
    }

    // Sends a nug hopping onto the spoon from a point on screen; one already on the spoon goes back to its jar.
    void Load(Bud b, Vector2 from, float fromScale)
    {
        if (hop != null || launchArmed) return;
        started = true;
        if (loaded != null) SendToJar(loaded);
        loaded = null;
        buds.Remove(b);
        b.Vel = Vector2.Zero;
        hop = new Hop { Bud = b, From = from, FromScale = fromScale };
        Audio.Play(Audio.Pluck, b.IsShake ? 0.35f : 0.6f, 1.3f - 0.4f * MathF.Min(1f, b.Radius / 26f));
    }

    // Moves the hopping nug along its arc; it lands in the spoon's cup.
    void UpdateHop(float dt)
    {
        var h = hop!;
        h.T += dt / HopTime;
        float t = MathF.Min(1f, h.T);
        var to = OnSpoon(h.Bud, out float k);
        h.Bud.Pos = Vector2.Lerp(h.From, to, t) + new Vector2(0, -HopArc * 4f * t * (1f - t));
        h.Bud.Scale = h.FromScale + (k - h.FromScale) * t;
        h.Bud.Angle += dt * 3f;
        if (t < 1f) return;
        loaded = h.Bud;
        hop = null;
        Audio.Play(Audio.Tick, 0.5f, 1.2f);
    }

    // Lets go of the spoon: a click snips the nug, a real pull arms the flick, a tiny one springs back.
    void ReleasePull(Vector2 mouse)
    {
        drag = Drag.None;
        if (!pullStarted)
        {
            if (loaded != null)
            {
                var center = OnSpoon(loaded, out float k);
                if (Vector2.Distance(mouse, center) <= loaded.Radius * k + 6) SnipOnSpoon(mouse.X);
            }
            return;
        }
        pullStarted = false;
        if (bend < MinFlick) return;
        launchArmed = true;
        launchPower = bend;
        lastPower = bend;
        Audio.Play(Audio.Pluck, 0.8f, 1.6f);
    }

    // The arm has whipped past rest: the nug leaves the spoon.
    void Launch()
    {
        launchArmed = false;
        if (loaded == null) return;
        float a = LaunchDegrees * MathF.PI / 180f;
        float speed = vMax * MathF.Sqrt(launchPower) * WeightFactor(loaded.Grams);
        shots.Add(new Shot { Bud = loaded, Pos = LaunchPoint(loaded), Vel = new Vector3(0, MathF.Cos(a), MathF.Sin(a)) * speed });
        loaded = null;
    }

    // Moves every nug on the lane: flying under gravity, through the hoop, off the rim, the bag, the backboard and
    // the lane; a slow one rolls to a stop and lies there to be picked up again.
    void UpdateShots(float dt)
    {
        const int Steps = 4;
        float h = dt / Steps;
        float hoopR = Lane.HoopRadius, bagDepth = bag.Size.Y * BagDepthPerPixel;
        var hoop = Lane.Hoop;
        foreach (var s in shots.ToList())
        {
            float r = NugRadius(s.Bud);
            for (int i = 0; i < Steps && shots.Contains(s); i++)
            {
                var prev = s.Pos;
                if (!s.Rolling) s.Vel.Z -= Gravity * h;
                s.Pos += s.Vel * h;
                var flat = new Vector2(s.Pos.X - hoop.X, s.Pos.Y - hoop.Y);
                float off = flat.Length();
                var outward = off > 0.0001f ? flat / off : new Vector2(0, -1);

                // Through the hoop's plane, falling: in if the centre is inside the ring, off the rim if it clips it.
                if (prev.Z > hoop.Z && s.Pos.Z <= hoop.Z)
                {
                    if (off < hoopR) { Sink(s, off); break; }
                    if (off < hoopR + r)
                    {
                        var hv = new Vector2(s.Vel.X, s.Vel.Y);
                        var bounced = outward * hv.Length() * RimBounce;
                        s.Vel = new Vector3(bounced.X, bounced.Y, MathF.Abs(s.Vel.Z) * RimBounce);
                        s.Pos.Z = hoop.Z + 0.002f;
                        Audio.Play(Audio.Thump, 0.4f, 1.4f);
                        fx.Puff(Lane.Project(s.Pos), 3, 120f, LeafBits);
                    }
                }
                // The bag's side, below the rim: it pushes the nug back out.
                if (s.Pos.Z < hoop.Z && s.Pos.Z > hoop.Z - bagDepth && off < hoopR + r && off >= hoopR * 0.5f)
                {
                    var p = new Vector2(hoop.X, hoop.Y) + outward * (hoopR + r);
                    s.Pos = new Vector3(p.X, p.Y, s.Pos.Z);
                    var hv = new Vector2(s.Vel.X, s.Vel.Y);
                    var back = outward * MathF.Max(0.2f, hv.Length() * 0.3f);
                    s.Vel = new Vector3(back.X, back.Y, s.Vel.Z);
                }
                // The backboard, and an invisible net above it, stop anything flying past the hoop.
                if (s.Pos.Y > Lane.BoardY - r && prev.Y <= Lane.BoardY - r && s.Pos.Z > Lane.BoardBottom - r)
                {
                    s.Pos.Y = Lane.BoardY - r;
                    s.Vel.Y = -MathF.Abs(s.Vel.Y) * BoardBounce;
                    s.HitBoard = true;
                    Audio.Play(Audio.Thump, 0.5f, 0.9f);
                }
                if (s.Pos.Y > Lane.BoardY - r && s.Pos.Z <= Lane.BoardBottom - r && s.Vel.Y > 0) s.Vel.Y *= -0.3f;

                // The lane (or the counter beside it).
                float floor = Lane.SurfaceAt(s.Pos) + r;
                if (s.Pos.Z < floor)
                {
                    s.Pos.Z = floor;
                    if (!s.Rolling && s.Vel.Z < 0)
                    {
                        float hit = -s.Vel.Z;
                        s.Vel.Z = hit * LaneBounce;
                        s.Vel.X *= 0.7f;
                        s.Vel.Y *= 0.7f;
                        Audio.Play(Audio.Tick, Math.Clamp(hit / 3f, 0.2f, 0.8f), 1.2f);
                        if (!s.Called) CallMiss(s);
                        if (s.Vel.Z < RollFrom) { s.Rolling = true; s.Vel.Z = 0; }
                    }
                }
                else if (s.Rolling && s.Pos.Z > floor + 0.005f) s.Rolling = false;

                if (s.Rolling)
                {
                    float sp = new Vector2(s.Vel.X, s.Vel.Y).Length();
                    float slow = MathF.Max(0, sp - RollFriction * h);
                    if (sp > 0) { s.Vel.X *= slow / sp; s.Vel.Y *= slow / sp; }
                    if (slow < 0.05f)
                    {
                        shots.Remove(s);
                        s.Vel = Vector3.Zero;
                        lying.Add(s);
                    }
                }
            }
            s.Bud.Angle += dt * (s.Rolling ? 4f : 7f);
        }
    }

    // Says once, where a missed nug first lands, whether it was short or long.
    void CallMiss(Shot s)
    {
        s.Called = true;
        var at = Lane.Project(s.Pos) + new Vector2(0, -30);
        fx.Say(s.Pos.Y < Lane.Hoop.Y ? "Short" : "Long", at, Art.Faint, 22);
    }

    // A nug drops into the bag: a clean one through the middle is a swish, off the backboard a bank shot.
    void Sink(Shot s, float off)
    {
        shots.Remove(s);
        s.Bud.Scale = 1f;
        bagBuds.Add(s.Bud);
        var at = Lane.Project(Lane.Hoop) + new Vector2(0, -40);
        if (s.HitBoard) fx.Say("Bank!", at, Art.Accent, 24);
        else if (off < Lane.HoopRadius * SwishWithin)
        {
            fx.Say("Swish!", at, Art.Accent, 26);
            Audio.Play(Audio.Pop, 0.6f, 1.2f);
        }
        Audio.Play(Audio.Crinkle, 0.5f, 1.2f);
    }

    // The top-most jar nug under a point in jar coordinates, or null.
    Bud? JarBudAt(Vector2 point)
    {
        for (int i = buds.Count - 1; i >= 0; i--)
            if (buds[i].Contains(point)) return buds[i];
        return null;
    }

    // The missed nug lying under a point on screen, or null (a little slack, since far ones are small).
    Shot? LyingAt(Vector2 point)
    {
        foreach (var s in lying)
        {
            var at = Lane.Project(s.Pos, out float ppm);
            if (Vector2.Distance(point, at) <= MathF.Max(14f, NugRadius(s.Bud) * ppm + 4)) return s;
        }
        return null;
    }

    // Where a snip at x would cut this nug: (whole, grams cut off). Left of WholeFrom, or for shake or a nug too
    // small to split, the whole nug goes; else the part right of the line, by its share of the nug's area. x is in
    // the nug's own full-size units around its Pos.
    (bool Whole, float Cut) SnipAt(Bud b, float x)
    {
        float t = Math.Clamp((x - b.Pos.X) / b.Radius, -1f, SnipMost);
        if (b.IsShake || t <= -WholeFrom) return (true, b.Grams);
        float share = (MathF.Acos(t) - t * MathF.Sqrt(1 - t * t)) / MathF.PI;
        float cut = MathF.Max(MinSnip, MathF.Round(b.Grams * share, 2));
        return b.Grams - cut < MinSnip ? (true, b.Grams) : (false, cut);
    }

    // The screen x where the cut line shows for a mouse x over the nug on the spoon.
    float SnipLineX(Bud b, Vector2 center, float k, float mouseX) =>
        Math.Clamp(mouseX, center.X - b.Radius * k * WholeFrom - 4, center.X + b.Radius * k * SnipMost);

    // A mouse x on screen over the nug on the spoon, in the nug's own full-size units (for SnipAt).
    static float SpoonToNug(Bud b, Vector2 center, float k, float x) => b.Pos.X + (x - center.X) / k;

    // Snips the nug on the spoon at a screen x: the piece right of the line (or the whole nug) goes back to its jar.
    void SnipOnSpoon(float mouseX)
    {
        var b = loaded!;
        var center = OnSpoon(b, out float k);
        b.Pos = center;
        float x = SnipLineX(b, center, k, mouseX);
        var (whole, cut) = SnipAt(b, SpoonToNug(b, center, k, x));
        snipSnap = SnipSnap;
        Audio.Play(Audio.ZipTooth, 0.9f, 1.7f);
        if (whole) { loaded = null; SendToJar(b); return; }
        snips++;
        b.Chip(cut);
        SendToJar(new Bud(cut, b.Strain, rng, false, false));
        fx.Puff(new Vector2(x, center.Y), 5, 120f, LeafBits);
    }

    // Live values for the F1 tuning panel.
    IEnumerable<TuningLine> LaneTuningLines()
    {
        yield return new($"Spoon bend {bend * 100:0}%, last flick {(lastPower < 0 ? "-" : $"{lastPower * 100:0}%")}, v max {vMax:0.00} m/s");
        if (loaded != null)
            yield return new($"On spoon {loaded.Grams:0.00} g, weight factor {WeightFactor(loaded.Grams):0.00}, sweet pull {SweetPull(loaded) * 100:0}%");
        yield return new($"Flying {shots.Count}, lying on the lane {lying.Count}");
        if (Lane.Mismatch != "") yield return new(Lane.Mismatch, true);
    }

    // The --shot lane: a nug of the order on the spoon, pulled half way down, with the last flick's notch on the meter
    // and a missed nug lying on the lane short of the hoop.
    void StageLaneShot()
    {
        var b = buds.Where(x => x.Strain == wanted && !x.IsShake).OrderByDescending(x => x.Grams).FirstOrDefault();
        if (b != null)
        {
            buds.Remove(b);
            loaded = b;
            var center = OnSpoon(b, out _);
            drag = Drag.Pull;
            pullStarted = true;
            pressAt = center;
            fakeMouse = center + new Vector2(0, MaxPull * 0.5f);
        }
        lastPower = 0.62f;
        var miss = buds.FirstOrDefault(x => x.Strain == wanted && !x.IsShake);
        if (miss != null)
        {
            buds.Remove(miss);
            lying.Add(new Shot { Bud = miss, Pos = new Vector3(0.05f, 1.35f, Lane.LaneTop + NugRadius(miss)) });
        }
    }

    // The --shot-flick scene: half the order in the bag and a nug caught in the air on its way to the hoop.
    public void StageFlick()
    {
        phase = Phase.Fill;
        started = true;
        bagBuds.AddRange(TakeOrder(0.5f));
        var b = buds.Where(x => x.Strain == wanted && !x.IsShake).OrderBy(x => x.Grams).FirstOrDefault();
        if (b == null) return;
        buds.Remove(b);
        loaded = b;
        launchPower = SweetPull(b);
        lastPower = launchPower;
        Launch();
        // Fly it to just past the top of its arc, then hold it there.
        for (int i = 0; i < 24; i++) UpdateShots(1f / 60f);
        freezeShots = true;
        bend = -0.12f;
    }

    // The --shot-snip scene: half the order in the bag, the biggest nug of the order on the spoon, and the scissors
    // over it showing a cut.
    public void StageSnip()
    {
        phase = Phase.Fill;
        started = true;
        bagBuds.AddRange(TakeOrder(0.5f));
        var b = buds.Where(x => x.Strain == wanted && !x.IsShake).OrderByDescending(x => x.Grams).FirstOrDefault();
        if (b == null) return;
        buds.Remove(b);
        loaded = b;
        var center = OnSpoon(b, out float k);
        fakeMouse = center + new Vector2(b.Radius * k * 0.25f, 0);
    }

    // Draws the lane: the background, the dial on its sign, the hoop and bag, the nugs, the spoon and its power
    // meter, and the jars.
    void DrawLane()
    {
        var mouse = Mouse;
        Lane.DrawBackground();
        bool working = phase != Phase.Idle;

        var dial = Lane.Project(Lane.Dial, out float dialPpm);
        float ghost = loaded != null ? BagGrams + loaded.Grams : -1;
        Art.DrawDial(dial, Lane.DialRadius * dialPpm, needle, target, room, GaugeMax, greenGlow, 0, Scoring.ExactWithin, ghost, 20);

        if (working) DrawBagBack();

        // Shadows under nugs in the air.
        foreach (var s in shots)
        {
            float ground = Lane.SurfaceAt(s.Pos);
            float height = s.Pos.Z - NugRadius(s.Bud) - ground;
            if (height < 0.005f) continue;
            var at = Lane.Project(new Vector3(s.Pos.X, s.Pos.Y, ground), out float ppm);
            float rx = NugRadius(s.Bud) * ppm * 1.2f;
            int alpha = (int)(130 * Math.Clamp(1f - height / 1.5f, 0.6f, 1f));
            Raylib.DrawEllipse((int)at.X, (int)at.Y, rx, rx * 0.45f, new Color(15, 25, 25, alpha));
        }

        // Nugs on the lane and in the air, far ones first; the hoop's front rim goes over the ones behind it.
        var all = shots.Concat(lying).OrderByDescending(s => Lane.Depth(s.Pos)).ToList();
        var hovered = drag == Drag.None ? LyingAt(mouse) : null;
        bool rimDrawn = false;
        foreach (var s in all)
        {
            if (!rimDrawn && working && s.Pos.Y < Lane.Hoop.Y - Lane.HoopRadius) { DrawHoopFront(); rimDrawn = true; }
            s.Bud.Pos = Lane.Project(s.Pos, out float ppm);
            s.Bud.Scale = Lane.NugMetresPerPixel * ppm;
            Art.DrawBud(s.Bud, s == hovered && drag == Drag.None, false);
        }
        if (!rimDrawn && working) DrawHoopFront();

        DrawSpoon();
        DrawMeter();

        // The nug on the spoon (with the snip preview while the mouse is over it), or the one hopping onto it.
        bool snipping = false;
        if (loaded != null)
        {
            var center = OnSpoon(loaded, out float k);
            loaded.Pos = center;
            loaded.Scale = k;
            snipping = drag == Drag.None && !launchArmed && Vector2.Distance(mouse, center) <= loaded.Radius * k + 6;
            Art.DrawBud(loaded, false, drag == Drag.Pull && pullStarted);
            if (snipping)
            {
                float x = SnipLineX(loaded, center, k, mouse.X);
                Art.DrawSnipPreview(center, loaded.Radius * k, x, SnipAt(loaded, SpoonToNug(loaded, center, k, x)).Whole);
                Art.DrawScissors(new Vector2(x, center.Y - loaded.Radius * k - 26), snipSnap > 0 ? 0 : 1);
            }
        }
        if (hop != null) Art.DrawBud(hop.Bud, false, true);
        if (!snipping && snipSnap > 0) Art.DrawScissors(mouse, 0);

        DrawJars(mouse);
    }

    // Draws the bag hanging under the hoop and the back half of the ring.
    void DrawBagBack()
    {
        var (tl, tr, br, bl) = BagOnScreen();
        var fill = new Color(170, 205, 220, 110);
        Raylib.DrawTriangle(tl, bl, br, fill);
        Raylib.DrawTriangle(tl, br, tr, fill);
        DrawRing(back: true);
    }

    // Draws the front half of the ring and the bag's edges.
    void DrawHoopFront()
    {
        var (tl, tr, br, bl) = BagOnScreen();
        var edge = new Color(230, 242, 246, 200);
        Raylib.DrawLineEx(tl, bl, 2, edge);
        Raylib.DrawLineEx(tr, br, 2, edge);
        Raylib.DrawLineEx(bl, br, 2, edge);
        DrawRing(back: false);
    }

    // Draws half the hoop's ring: the far half (back) or the near half.
    static void DrawRing(bool back)
    {
        const int Segments = 32;
        var orange = new Color(224, 122, 44, 255);
        for (int i = 0; i < Segments; i++)
        {
            float a0 = MathF.Tau * i / Segments, a1 = MathF.Tau * (i + 1) / Segments;
            var p0 = Lane.Hoop + new Vector3(MathF.Cos(a0), MathF.Sin(a0), 0) * Lane.HoopRadius;
            var p1 = Lane.Hoop + new Vector3(MathF.Cos(a1), MathF.Sin(a1), 0) * Lane.HoopRadius;
            bool far = (p0.Y + p1.Y) / 2 > Lane.Hoop.Y;
            if (far != back) continue;
            Raylib.DrawLineEx(Lane.Project(p0), Lane.Project(p1), back ? 3 : 5, orange);
        }
    }

    // Draws the flick spoon: a springy arm from the block to the tip, bent by the pull, with the cup at the tip.
    void DrawSpoon()
    {
        var anchor = Lane.Project(Lane.Anchor, out float ppmA);
        var rest = Lane.Project(Lane.TipRest, out float ppmT);
        const int Segments = 12;
        var points = new Vector2[Segments + 1];
        var widths = new float[Segments + 1];
        for (int i = 0; i <= Segments; i++)
        {
            float s = (float)i / Segments;
            points[i] = Vector2.Lerp(anchor, rest, s) + new Vector2(0, bend * MaxPull * (3 * s * s - s * s * s) / 2);
            widths[i] = ArmWidth * (ppmA + (ppmT - ppmA) * s);
        }
        var outline = new Color(42, 30, 36, 255);
        var orange = new Color(224, 122, 44, 255);
        for (int pass = 0; pass < 2; pass++)
        {
            float grow = pass == 0 ? 4 : 0;
            var c = pass == 0 ? outline : orange;
            for (int i = 0; i < Segments; i++)
            {
                Raylib.DrawLineEx(points[i], points[i + 1], widths[i] + grow, c);
                Raylib.DrawCircleV(points[i + 1], (widths[i + 1] + grow) / 2, c);
            }
        }
        var tip = points[Segments];
        float rx = CupWidth * ppmT;
        Raylib.DrawEllipse((int)tip.X, (int)tip.Y, rx + 2, rx * 0.45f + 2, outline);
        Raylib.DrawEllipse((int)tip.X, (int)tip.Y, rx, rx * 0.45f, new Color(201, 191, 166, 255));
    }

    // Draws the power meter beside the spoon: how far the tip is pulled, marks at a quarter, half and three quarters,
    // and a notch where the last flick was let go.
    void DrawMeter()
    {
        var rest = Lane.Project(Lane.TipRest);
        var bar = new Rectangle(rest.X + 64, rest.Y, 22, MaxPull);
        Art.Label("POWER", bar.X - 14, bar.Y - 24, 16, Art.Text);
        Raylib.DrawRectangleRounded(bar, 0.3f, 6, new Color(58, 52, 64, 255));
        float fill = Math.Clamp(bend, 0f, 1f) * MaxPull;
        if (fill > 1) Raylib.DrawRectangleRounded(new Rectangle(bar.X, bar.Y, bar.Width, fill), 0.3f, 6, new Color(207, 159, 37, 255));
        foreach (float q in new[] { 0.25f, 0.5f, 0.75f })
            Raylib.DrawLineEx(new(bar.X - 4, bar.Y + q * MaxPull), new(bar.X + bar.Width + 4, bar.Y + q * MaxPull), 2, new Color(243, 236, 217, 110));
        if (lastPower >= 0)
        {
            float y = bar.Y + lastPower * MaxPull;
            Raylib.DrawTriangle(new(bar.X - 2, y), new(bar.X - 12, y - 6), new(bar.X - 12, y + 6), new Color(217, 69, 58, 255));
        }
    }

    // Draws the strain jars shrunk in the bottom-left corner, with their tags at a readable size.
    void DrawJars(Vector2 mouse)
    {
        var hover = drag == Drag.None && hop == null && !launchArmed ? JarBudAt(ScreenToJar(mouse)) : null;
        Rlgl.PushMatrix();
        Rlgl.Translatef(PanelAt.X - JarOrigin.X * PanelScale, PanelAt.Y - JarOrigin.Y * PanelScale, 0);
        Rlgl.Scalef(PanelScale, PanelScale, 1);
        foreach (var (_, jar) in jars) Art.DrawJarBack(jar);
        foreach (var b in buds) Art.DrawBud(b, b == hover, false);
        foreach (var (strain, jar) in jars) Art.DrawJarFront(jar, strain, tag: false);
        Rlgl.PopMatrix();
        foreach (var (strain, jar) in jars)
        {
            var top = JarToScreen(new Vector2(jar.X + jar.Width / 2, jar.Y));
            Art.DrawStrainTag(strain, top.X, top.Y - 26, 14);
        }
    }
}
