using System.Numerics;
using Raylib_cs;

namespace DustysGanjaria;

// The weigh station, a tabletop basketball game (vision.md, "Weigh station: tabletop basketball"). Two views:
// - The lane (WeighLane.cs), seen from behind a flick spoon: click a nug in one of the strain jars and it drops onto
//   the spoon's tip; snip it there if it is too heavy; pull the tip down and let go, and the spoon whips up and flings
//   the nug down the lane at the bag hanging under the backboard as the hoop. Pull depth sets the power, and heavier
//   nugs fly shorter. The dial on the sign shows the bag's weight, with a ghost needle for the nug on the spoon.
// - The bench: click the bag when it is full and the view cuts to it standing on the scale; zip it and throw it into
//   the OUT bin, as before. Until the zip starts, "Back to the lane" returns to fill more.
// Aim for the needle between the order weight and the weigh-heavy cap (never under); the gold sliver at the start of
// the band is an exact hit, and exact bags in a row build a streak that adds to the tip.
// The shop hands it each ticket with Start and collects the finished bag with TakeShipped.
sealed partial class WeighStation
{
    const int MinShake = 8;
    // The zip slips open if the mouse strays this far from the zip line, or moves faster than this.
    const float ZipSlipDistance = 24f;
    const float ZipMaxSpeed = 1500f;
    const float ZipGrabRadius = 22f;
    // A thrown sealed bag flies with the mouse's speed, up to this.
    const float MaxToss = 1800f;
    // How far above the top of the screen the side walls go: higher than anything can be thrown.
    const float WallsAbove = 3000f;

    const float FloorY = 665;
    static readonly Rectangle TicketRect = new(50, 150, 330, 110);
    // The strain jars, in their own coordinates (the lane draws them shrunk, see WeighLane.cs): side by side from
    // JarsLeft, one per strain on the menu.
    const float JarsLeft = 40, JarWidth = 170, JarGap = 20, JarTop = 330, JarBottom = 640;
    // Grams in each jar: enough for the order with plenty to spare, the same in every jar.
    const float FillPerGram = 1.3f, FillExtra = 2f;
    // Small buds and shake in every jar always add up to the order (or the strain's largest bud, if that is less)
    // plus the room plus this many grams, so the order can be made from small pieces alone, or from large buds
    // topped up with small ones. Without it a 1 g order from a chunky strain could leave only big nugs.
    const float SmallSpare = 0.5f;
    // Nugs are never broken, so each jar is also checked for some set of whole pieces that lands between the order
    // weight and the cap; small pieces are added (at most this many) until one does.
    const int MostTopUps = 40;
    // The bench: the scale (the bag stands on its plate), its dial and the bin.
    static readonly Rectangle PlateRect = new(620, 500, 240, 12);
    static readonly Rectangle ScaleBody = new(620, 500, 240, FloorY - 500);
    static readonly Vector2 DialCenter = new(740, 650);
    const float DialRadius = 80;
    static readonly Rectangle BinRect = new(1105, 480, 160, FloorY - 480);
    static readonly Rectangle BackButton = new(380, 560, 220, 56);
    // A sealed bag is pressed flat to this share of its size, so even the biggest fits the bin.
    const float SealedScale = Bag.SealedScale;
    // How long a bag must sit still in the bin before the order counts as shipped.
    const float BinRestSeconds = 0.25f;
    // Pause between the bag landing and the order counting as done (the hand-over shot), so the landing (wobble,
    // clean-throw pop) can be seen.
    const float ResultDelay = 0.9f;

    // Snipping: the cut line can sit from WholeFrom (share of the radius left of centre; further left, the whole nug
    // goes back) to SnipMost right of centre. No piece is smaller than MinSnip grams; shake always goes back whole.
    const float WholeFrom = 0.7f, SnipMost = 0.9f, MinSnip = 0.02f;
    // Seconds the scissors stay snapped shut after a snip.
    const float SnipSnap = 0.15f;

    // Fill: the lane. Seal: the bench, bag open on the scale. Ship: sealed, to be thrown. Done: landed in the bin.
    enum Phase { Idle, Fill, Seal, Ship, Done }
    enum Drag { None, Pull, Zip, Bag }

    readonly Random rng;
    readonly Physics physics = new();
    // The nugs in the jars (jar coordinates, under physics) and the ones that went in the bag.
    readonly List<Bud> buds = new();
    readonly List<Bud> bagBuds = new();
    readonly List<Segment> jarWalls = new();
    readonly List<Segment> benchWalls = new();
    readonly List<Segment> walls = new();

    // The jars, one per strain on the day's menu, and the strain this order asks for.
    readonly List<(Strain Strain, Rectangle Rect)> jars = new();
    Strain? wanted;

    Bag bag = null!;
    float target, room, needle, seconds;
    bool started;
    int slips;
    Phase phase;
    Drag drag;
    WeighResult? shipped;
    WeighResult? scored;
    float doneTime;
    string message = "";
    float messageTime;
    float binRest;
    // Snips this order, seconds left of the scissors' snap, and exact bags in a row today.
    int snips;
    float snipSnap;
    int streak;
    Vector2 grabOffset, lastMouse, mouseVel;

    // A fixed mouse position for screenshots; null in play.
    Vector2? fakeMouse;

    // ---------- Feedback (sound and visuals only; none of this changes the score) ----------
    // The needle is a spring: it overshoots and wobbles before it settles.
    const float NeedleStiffness = 170f, NeedleDamping = 10f;
    // A bud hitting something faster than this ticks; faster than PuffSpeed it also throws off leaf bits.
    const float TickSpeed = 220f, PuffSpeed = 650f, HardHit = 1400f;
    const int MaxTicksPerFrame = 3;
    // The weight must sit in the band this long before the ding, and leave it this long before it can ding again.
    const float DingAfter = 0.25f, DingResetAfter = 0.3f;
    // Spacing of the zip teeth; each one clicks as the tab passes it.
    const float ZipToothGap = 12f;
    // How close to slipping (0-1) the zip starts to shake.
    const float ZipShakeFrom = 0.55f;
    static readonly Color[] LeafBits = { new(96, 150, 70, 255), new(140, 170, 90, 255), new(214, 140, 70, 255) };

    readonly Effects fx;
    float needleVel, greenTime, outTime, greenGlow, zipDanger, binWobble, clock;
    bool dinged, landed, touched;
    int teethClosed;

    public WeighStation(Random rng)
    {
        this.rng = rng;
        fx = new Effects(rng);
        BuildBenchWalls();
        Clear();
    }

    // True when the station has no ticket and can take the next one.
    public bool IsIdle => phase == Phase.Idle;
    // The nugs in the sealed bag as they lay when it closed (null until it is sealed); the shop keeps it on the
    // ticket so the later stations draw the same pile.
    public BagFill? Fill { get; private set; }

    // Full-scale on the dial; smaller means a wider band.
    float GaugeMax => MathF.Max(target, 1f) * 1.35f;

    // Where the open bag stands on the bench: on the scale's plate.
    Vector2 BagHome => new(PlateRect.X + PlateRect.Width / 2 - bag.Size.X / 2, PlateRect.Y - bag.Size.Y);

    // Grams in the bag.
    float BagGrams => bagBuds.Sum(b => b.Grams);

    // Live values for the F1 tuning panel.
    public List<TuningLine> TuningLines()
    {
        if (phase == Phase.Idle) return new() { new("No ticket on the station.") };
        float right = bagBuds.Where(b => b.Strain == wanted).Sum(b => b.Grams);
        float par = Scoring.WeighPar(target);
        var lines = new List<TuningLine>
        {
            new($"Target {target:0.0#} g {wanted?.Name}, room +{room:0.00} g (cap {target + room:0.00} g)"),
            new($"Bag {BagGrams:0.00} g, right strain {right:0.00} g, wrong pieces {bagBuds.Count(b => b.Strain != wanted)}",
                bagBuds.Any(b => b.Strain != wanted)),
            new($"Snips {snips}, exact within +{Scoring.ExactWithin:0.00} g, streak {streak}"),
            new($"Time {seconds:0.0} s, par {par:0.0} s", seconds > par),
            new($"Zip slips {slips}, slip danger {zipDanger * 100:0}%", zipDanger >= ZipShakeFrom),
        };
        lines.AddRange(LaneTuningLines());
        return lines;
    }

    // Puts a jar of each strain on the day's menu out, and empties the station.
    public void SetMenu(Strain[] menu)
    {
        jars.Clear();
        for (int i = 0; i < menu.Length; i++)
            jars.Add((menu[i], new Rectangle(JarsLeft + i * (JarWidth + JarGap), JarTop, JarWidth, JarBottom - JarTop)));
        BuildJarWalls();
        streak = 0;
        Clear();
    }

    // The jars' sides and bottoms as physics walls (jar coordinates).
    void BuildJarWalls()
    {
        jarWalls.Clear();
        void Add(float x1, float y1, float x2, float y2) => jarWalls.Add(new Segment(new(x1, y1), new(x2, y2)));
        foreach (var (_, jar) in jars)
        {
            float jl = jar.X, jr = jar.X + jar.Width, jt = jar.Y, jb = jar.Y + jar.Height;
            Add(jl, jt - WallsAbove, jl, jb);
            Add(jl, jb, jr, jb);
            Add(jr, jt - WallsAbove, jr, jb);
        }
    }

    // The bench's table, screen edges, scale and bin as physics walls.
    void BuildBenchWalls()
    {
        benchWalls.Clear();
        void Add(float x1, float y1, float x2, float y2) => benchWalls.Add(new Segment(new(x1, y1), new(x2, y2)));

        // The side walls reach far above the screen, so a bag thrown up past the top edge still comes back.
        Add(0, FloorY, Program.Width, FloorY);
        Add(0, -WallsAbove, 0, FloorY);
        Add(Program.Width, -WallsAbove, Program.Width, FloorY);

        float pl = PlateRect.X, pr = PlateRect.X + PlateRect.Width, pt = PlateRect.Y;
        Add(pl, pt, pr, pt);
        Add(pl, pt, pl, FloorY);
        Add(pr, pt, pr, FloorY);

        float bl = BinRect.X, br = BinRect.X + BinRect.Width, bt = BinRect.Y;
        Add(bl, bt, bl, FloorY);
        Add(br, bt, br, FloorY);
    }

    // Starts a ticket: the weight and strain to bag, an empty bag hanging under the hoop and freshly filled jars.
    public void Start(float grams, Strain strain)
    {
        wanted = strain;
        Reset(grams);
        phase = Phase.Fill;
    }

    // Empties the station with no ticket (at the start, after a bag ships, or when the customer walks out).
    public void Clear()
    {
        wanted = null;
        Reset(0);
        phase = Phase.Idle;
    }

    // Hands over the finished bag's result once. The bag stays in the bin until the shop calls Clear.
    public WeighResult? TakeShipped()
    {
        var done = shipped;
        shipped = null;
        return done;
    }

    // Drops whatever the mouse is holding; used when the player switches to another screen, where a half-done zip
    // slips open and a pulled spoon springs back without a shot. Pausing (pausing = true) lets go of the zip without
    // a slip, as a normal release would.
    public void LetGo(bool pausing = false)
    {
        if (drag == Drag.Zip && !pausing) Slip("Zip slipped: you let go");
        if (drag == Drag.Pull) CancelPull();
        drag = Drag.None;
    }

    // Puts every per-order value back to the start for a target weight (0 = no ticket).
    void Reset(float grams)
    {
        target = grams;
        room = Scoring.RoomFor(target);
        shipped = null;
        scored = null;
        Fill = null;
        needle = 0;
        seconds = 0;
        started = false;
        slips = 0;
        snips = 0;
        snipSnap = 0;
        drag = Drag.None;
        messageTime = 0;
        binRest = 0;
        needleVel = greenTime = outTime = greenGlow = zipDanger = binWobble = 0;
        dinged = landed = touched = false;
        teethClosed = 0;
        fx.Clear();
        fakeMouse = null;
        bagBuds.Clear();
        ResetLane();

        bag = new Bag(Bag.SizeFor(target));
        bag.Placed = true;
        bag.Pos = BagHome;

        FillJar();
    }

    // Drops a fresh mix of buds and shake into every jar, each in its strain's size mix, tops it up so the order can
    // always be made, and lets it settle.
    void FillJar()
    {
        buds.Clear();
        foreach (var (strain, jar) in jars)
        {
            var inJar = new List<Bud>();
            float total = 0, small = 0;
            int shake = 0;
            void Add(float grams, bool isSmall, bool isShake = false)
            {
                var bud = new Bud(MathF.Round(grams, 2), strain, rng, isShake, !isSmall);
                bud.Pos = new Vector2(
                    Range(jar.X + bud.Radius + 4, jar.X + jar.Width - bud.Radius - 4),
                    Range(jar.Y + bud.Radius, jar.Y + jar.Height - bud.Radius - 4));
                buds.Add(bud);
                inJar.Add(bud);
                total += bud.Grams;
                if (isSmall) small += bud.Grams;
            }

            while (total < target * FillPerGram + FillExtra || shake < MinShake)
            {
                double roll = rng.NextDouble();
                if (shake < MinShake || roll < strain.ShakeShare) { Add(Range(0.05f, 0.15f), true, true); shake++; }
                else if (roll < strain.ShakeShare + strain.SmallShare) Add(Range(strain.SmallMin, strain.SmallMax), true);
                else Add(Range(strain.LargeMin, strain.LargeMax), false);
            }

            // Top up with small buds until the order can be made without any large ones (see SmallSpare).
            float smallNeeded = MathF.Min(target, strain.LargeMax) + room + SmallSpare;
            while (small < smallNeeded) Add(Range(strain.SmallMin, strain.SmallMax), true);

            // Whole pieces must be able to land in the band (nugs are never broken).
            for (int i = 0; target > 0 && i < MostTopUps && !CanLandInBand(inJar); i++)
                Add(i % 2 == 0 ? Range(0.05f, 0.15f) : Range(strain.SmallMin, strain.SmallMax), true);
        }

        // Run the physics for a couple of seconds so the pile has settled before the player sees it.
        for (int i = 0; i < 150; i++)
            physics.Step(buds, jarWalls, null, 1f / 60f);
        foreach (var b in buds) { b.Vel = Vector2.Zero; b.Impact = 0; }
    }

    // True if some set of these pieces adds up to between the order weight and the cap (in hundredths of a gram).
    bool CanLandInBand(List<Bud> pieces)
    {
        int lo = (int)MathF.Round(target * 100), hi = (int)MathF.Floor((target + room) * 100 + 0.001f);
        var can = new bool[hi + 1];
        can[0] = true;
        foreach (var b in pieces)
        {
            int w = (int)MathF.Round(b.Grams * 100);
            for (int s = hi; s >= w; s--)
                if (can[s - w]) can[s] = true;
        }
        for (int s = lo; s <= hi; s++)
            if (can[s]) return true;
        return false;
    }

    // The ordered strain's nugs that add up to the order, taken out of their jar (for the screenshot set-ups).
    List<Bud> TakeOrder(float share)
    {
        var taken = new List<Bud>();
        float sum = 0;
        foreach (var b in buds.Where(b => !b.IsShake && b.Strain == wanted).OrderBy(b => share < 1f ? b.Grams : 0f).ToList())
        {
            if (sum >= target * share) break;
            taken.Add(b);
            buds.Remove(b);
            sum += b.Grams;
        }
        return taken;
    }

    // Sets up the --shot scene: about half the order already in the bag, a nug on the spoon pulled half way down,
    // with the last shot's notch on the meter and a missed nug lying on the lane. With throwBag the whole order goes
    // in, the view cuts to the bench, and the bag is sealed and thrown at the bin (to check that a throw ships; the
    // shop also uses it to make a real bag for the later stations' shots).
    public void StageForScreenshot(bool throwBag)
    {
        phase = Phase.Fill;
        started = true;
        if (throwBag)
        {
            bagBuds.AddRange(TakeOrder(1f));
            GoToBench();
            Seal();
            bag.Vel = new Vector2(445, -1000);
            return;
        }
        bagBuds.AddRange(TakeOrder(0.5f));
        StageLaneShot();
    }

    // The mouse, or the staged one in a screenshot run.
    Vector2 Mouse => fakeMouse ?? Raylib.GetMousePosition();

    // Handles input and physics for one frame. Without input (another screen is showing) the physics still runs.
    public void Update(float dt, bool input)
    {
        dt = MathF.Min(dt, 1f / 30f);
        var mouse = Mouse;
        bool press = input && Raylib.IsMouseButtonPressed(MouseButton.Left);
        bool release = input && Raylib.IsMouseButtonReleased(MouseButton.Left);
        if (dt > 0) mouseVel = Vector2.Lerp(mouseVel, (mouse - lastMouse) / dt, 0.5f);
        lastMouse = mouse;
        if (messageTime > 0) messageTime -= dt;
        clock += dt;
        fx.Update(dt);
        binWobble = MathF.Max(0, binWobble - dt * 2.5f);
        if (drag != Drag.Zip) zipDanger = MathF.Max(0, zipDanger - dt * 4f);
        snipSnap = MathF.Max(0, snipSnap - dt);

        if (phase == Phase.Done)
        {
            // Hand the result over once the landing has had a moment on screen.
            doneTime += dt;
            if (scored != null && doneTime >= ResultDelay) { shipped = scored; scored = null; }
            return;
        }

        if (started) seconds += dt;

        // The jars' piles keep settling whichever view shows.
        physics.Step(buds, jarWalls, null, dt);
        ReactToImpacts(buds, dt);

        if (phase == Phase.Fill || phase == Phase.Idle)
        {
            UpdateLane(mouse, press, release, dt);
        }
        else
        {
            if (press && drag == Drag.None) BeginBenchDrag(mouse);
            if (drag == Drag.Zip) UpdateZip(mouse, release);
            if (drag == Drag.Bag) UpdateShipBag(mouse, release);
            if (!bag.Sealed)
            {
                walls.Clear();
                walls.AddRange(benchWalls);
                walls.AddRange(bag.Walls);
                physics.Step(bagBuds, walls, null, dt);
            }
            if (phase == Phase.Ship && drag != Drag.Bag) UpdateFlyingBag(dt);
        }

        UpdateNeedle(dt);
    }

    // Turns this frame's bud hits into ticks, squash and leaf bits. The hardest few hits make a sound, so a whole
    // pile settling does not become a rattle.
    void ReactToImpacts(List<Bud> pile, float dt)
    {
        foreach (var b in pile)
        {
            b.Squash = MathF.Max(0, b.Squash - dt * 6f);
            if (b.TickCooldown > 0) b.TickCooldown -= dt;
        }

        var hits = pile.Where(b => !b.Sealed && b.Impact > TickSpeed && b.TickCooldown <= 0)
                       .OrderByDescending(b => b.Impact).Take(MaxTicksPerFrame);
        foreach (var b in hits)
        {
            float strength = MathF.Min(1f, b.Impact / HardHit);
            b.Squash = MathF.Max(b.Squash, strength);
            b.TickCooldown = 0.08f;
            // Bigger buds knock lower; shake barely makes a sound.
            float size = MathF.Min(1f, b.Radius / 26f);
            Audio.Play(Audio.Tick, MathF.Max(0.15f, strength) * (b.IsShake ? 0.4f : 1f), 1.5f - 0.6f * size);
        }
        foreach (var b in pile) b.Impact = 0;
    }

    // Moves the needle like a spring toward the bag's weight, and rings a ding once the weight has settled in the
    // band. The band glows while the needle is in it.
    void UpdateNeedle(float dt)
    {
        bool open = phase == Phase.Fill || phase == Phase.Seal;
        float goal = open ? BagGrams : 0;
        needleVel += ((goal - needle) * NeedleStiffness - needleVel * NeedleDamping) * dt;
        needle += needleVel * dt;
        if (needle < 0) { needle = 0; needleVel = -needleVel * 0.3f; }

        bool InBand(float g) => target > 0 && g >= target - 0.001f && g <= target + room + 0.001f;
        bool weightIn = open && InBand(goal);
        greenGlow += ((open && InBand(needle) ? 1f : 0f) - greenGlow) * MathF.Min(1f, dt * 10f);

        if (weightIn)
        {
            outTime = 0;
            greenTime += dt;
            if (greenTime >= DingAfter && !dinged)
            {
                dinged = true;
                Audio.Play(Audio.Ding, 0.6f);
            }
        }
        else
        {
            greenTime = 0;
            outTime += dt;
            if (outTime >= DingResetAfter) dinged = false;
        }
    }

    // Cuts to the bench: the bag stands on the scale with everything that went in, settled at the bottom.
    void GoToBench()
    {
        SendLaneHome();
        phase = Phase.Seal;
        drag = Drag.None;
        bag.Zip = 0;
        teethClosed = 0;
        bag.Pos = BagHome;
        for (int i = 0; i < bagBuds.Count; i++)
        {
            var b = bagBuds[i];
            b.Scale = 1f;
            b.Vel = Vector2.Zero;
            b.Pos = new Vector2(bag.Pos.X + b.Radius + 4 + Range(0, MathF.Max(0, bag.Size.X - 2 * b.Radius - 8)),
                                bag.Pos.Y + bag.Size.Y - 20 - i * 22);
        }
        walls.Clear();
        walls.AddRange(benchWalls);
        walls.AddRange(bag.Walls);
        for (int i = 0; i < 180; i++) physics.Step(bagBuds, walls, null, 1f / 60f);
        foreach (var b in bagBuds) { b.Vel = Vector2.Zero; b.Impact = 0; }
        Audio.Play(Audio.Crinkle, 0.6f);
    }

    // Works out what a fresh mouse press does on the bench: the zip tab, the sealed bag, or the way back to the lane.
    void BeginBenchDrag(Vector2 mouse)
    {
        if (phase == Phase.Ship)
        {
            if (Raylib.CheckCollisionPointRec(mouse, bag.Rect))
            {
                drag = Drag.Bag;
                grabOffset = mouse - bag.Pos;
                Audio.Play(Audio.Pluck, 0.7f, 0.8f);
            }
            return;
        }
        if (CanGoBack && Raylib.CheckCollisionPointRec(mouse, BackButton))
        {
            phase = Phase.Fill;
            Audio.Play(Audio.Pluck, 0.5f, 1.2f);
            return;
        }
        if (Vector2.Distance(mouse, bag.ZipPoint) <= ZipGrabRadius) drag = Drag.Zip;
    }

    // True while the bag on the bench can still go back to the lane (nothing zipped yet).
    bool CanGoBack => phase == Phase.Seal && bag.Zip <= 0 && drag == Drag.None;

    // Drags the zip tab along the bag top; straying off the line or going too fast makes it slip open.
    // Each tooth clicks as the tab passes it, a little higher as the zip closes; the tab shakes when close to slipping.
    void UpdateZip(Vector2 mouse, bool release)
    {
        float p = (mouse.X - bag.Pos.X) / bag.Size.X;
        // How close each slip rule is to tripping (1 = slips); the worst one sets the shake.
        zipDanger = MathF.Max(MathF.Abs(mouse.Y - bag.ZipY) / ZipSlipDistance,
                    MathF.Max(mouseVel.X / ZipMaxSpeed, (p - bag.Zip) / 0.2f));

        if (MathF.Abs(mouse.Y - bag.ZipY) > ZipSlipDistance) { Slip("Zip slipped: stay on the line"); return; }
        if (mouseVel.X > ZipMaxSpeed) { Slip("Zip slipped: too fast"); return; }
        if (p > bag.Zip + 0.2f) { Slip("Zip slipped: too fast"); return; }
        if (p > bag.Zip) bag.Zip = MathF.Min(1f, p);

        int teeth = (int)(bag.Zip * bag.Size.X / ZipToothGap);
        int clicks = 0;
        while (teethClosed < teeth)
        {
            teethClosed++;
            if (clicks++ < 2) Audio.Play(Audio.ZipTooth, 0.5f, 0.85f + 0.5f * bag.Zip);
        }

        if (bag.Zip >= 0.98f) { Seal(); return; }
        if (release) drag = Drag.None;
    }

    // Opens the zip back up and counts the slip.
    void Slip(string why)
    {
        bag.Zip = 0;
        slips++;
        teethClosed = 0;
        zipDanger = 0;
        drag = Drag.None;
        Say(why);
        Audio.Play(Audio.Slip, 0.8f);
    }

    // Closes the bag: everything inside is locked in, the bag is pressed flat and can be thrown.
    void Seal()
    {
        bag.Zip = 1;
        bag.Sealed = true;
        drag = Drag.None;
        phase = Phase.Ship;

        var oldPos = bag.Pos;
        var bottomCenter = new Vector2(bag.Center.X, bag.Pos.Y + bag.Size.Y);
        bag.Size *= SealedScale;
        bag.Pos = bottomCenter - new Vector2(bag.Size.X / 2, bag.Size.Y);
        bag.Vel = Vector2.Zero;

        foreach (var b in bagBuds)
        {
            b.Sealed = true;
            b.Vel = Vector2.Zero;
            b.Scale = SealedScale;
            // Keep every nug inside the pressed bag, even one that sat high in the open bag.
            var local = (b.Pos - oldPos) * SealedScale;
            local.X = Math.Clamp(local.X, 4, bag.Size.X - 4);
            local.Y = Math.Clamp(local.Y, 4, bag.Size.Y - 4);
            b.LocalOffset = local;
        }
        MoveBag(bag.Pos);
        Fill = new BagFill(bag.Size, bagBuds.Select(b => (b, b.LocalOffset)).ToList());

        // Say how the weight came out, right where the player is looking.
        Audio.Play(Audio.Seal, 0.8f);
        float counted = bagBuds.Where(b => b.Strain == wanted).Sum(b => b.Grams);
        var at = new Vector2(bag.Center.X, bag.Pos.Y - 30);
        bool wrong = bagBuds.Any(b => b.Strain != wanted);
        bool exact = !wrong && counted >= target - 0.001f && counted <= target + Scoring.ExactWithin + 0.001f;
        streak = exact ? streak + 1 : 0;
        if (wrong) fx.Say("Wrong strain in the bag!", at, Art.Warn);
        else if (counted < target - 0.001f) fx.Say($"{target - counted:0.00} g short!", at, Art.Warn);
        else if (exact)
        {
            fx.Say(streak > 1 ? $"EXACT! x{streak}" : "EXACT!", at, Art.ExactGold, 40);
            fx.Puff(at + new Vector2(0, 30), 14, 260f, new[] { Art.ExactGold, new Color(255, 240, 180, 255) });
            Audio.Play(Audio.Ding, 0.8f, 1f + 0.08f * MathF.Min(streak, 6));
        }
        else if (counted <= target + room + 0.001f) fx.Say("In the green", at, Art.Accent);
        else fx.Say($"{counted - target:0.00} g over the cap", at, Art.Warn);
    }

    // Carries the sealed bag; letting go throws it with the mouse's speed.
    void UpdateShipBag(Vector2 mouse, bool release)
    {
        // The bag stays inside the screen's sides, so letting go never leaves it outside a wall.
        var pos = mouse - grabOffset;
        pos.X = Math.Clamp(pos.X, 0, Program.Width - bag.Size.X);
        MoveBag(pos);
        bag.Vel = ClampLength(mouseVel, MaxToss);
        if (!release) return;
        drag = Drag.None;
        landed = touched = false;
    }

    // Lets a thrown bag fly and land; once it sits still inside the bin, the order is shipped.
    // A throw whose first touch is the bottom of the bin counts as clean (a pop, no points).
    void UpdateFlyingBag(float dt)
    {
        float hit = Physics.StepBox(ref bag.Pos, ref bag.Vel, bag.Size, benchWalls, dt);
        MoveBag(bag.Pos);

        bool overBin = bag.Pos.X >= BinRect.X - 1 && bag.Pos.X + bag.Size.X <= BinRect.X + BinRect.Width + 1;
        bool inBin = overBin && bag.Pos.Y + bag.Size.Y >= FloorY - 2;
        if (hit > 0 && !landed)
        {
            if (inBin)
            {
                landed = true;
                binWobble = MathF.Min(1f, hit / 900f);
                if (!touched)
                {
                    Audio.Play(Audio.Pop, 0.7f);
                    fx.Say("Clean throw!", new Vector2(BinRect.X + BinRect.Width / 2, BinRect.Y - 70), Art.Accent);
                }
            }
            else touched = true;
        }
        if (hit > 150f) Audio.Play(Audio.Thump, Math.Clamp(hit / 1500f, 0.2f, 1f));
        if (inBin && bag.Vel.Length() < 40f)
        {
            binRest += dt;
            if (binRest >= BinRestSeconds) Finish();
        }
        else binRest = 0;
    }

    // Moves the sealed bag and its contents together.
    void MoveBag(Vector2 pos)
    {
        bag.Pos = pos;
        foreach (var b in bagBuds) b.Pos = bag.Pos + b.LocalOffset;
    }

    // Scores the shipped bag and holds the result for the shop to collect. A missed flick costs time only, so
    // nothing counts as spilled.
    void Finish()
    {
        float grams = bagBuds.Sum(b => b.Grams);
        var wrong = bagBuds.Where(b => b.Strain != wanted).ToList();
        int shakePieces = bagBuds.Count(b => b.IsShake);
        float big = bagBuds.Where(b => b.IsLarge).Sum(b => b.Grams);
        float bigShare = grams > 0 ? big / grams : 0;
        scored = Scoring.Score(target, room, grams, seconds, slips, 0, wrong.Sum(b => b.Grams), wrong.Count,
                               0, 0, shakePieces, bigShare) with { Streak = streak, Snips = snips };
        doneTime = 0;
        phase = Phase.Done;
    }

    // Shows a short message.
    void Say(string text)
    {
        message = text;
        messageTime = 1.6f;
    }

    // Draws the station. The ticket holder shows whose order it is and their patience; it glows while a ticket is dragged.
    public void Draw(Customer? customer, int ticketNumber, bool dropGlow)
    {
        if (phase == Phase.Fill || phase == Phase.Idle) DrawLane();
        else DrawBench();
        Art.DrawTicket(TicketRect, customer, ticketNumber, dropGlow && phase == Phase.Idle);
        fx.Draw();
        DrawHud();
    }

    // Draws the bench: the bag on the scale, the bin, and the way back to the lane while the bag is still open.
    void DrawBench()
    {
        var mouse = Mouse;
        Art.DrawTable(FloorY);
        Art.DrawScale(ScaleBody, PlateRect, DialCenter, DialRadius, needle, target, room, GaugeMax, greenGlow,
                      0, Scoring.ExactWithin);
        // The bin shakes side to side for a moment after a bag lands in it (drawing only; its walls stay put).
        var bin = BinRect;
        if (!Tofu.On) bin.X += MathF.Sin(clock * 45f) * binWobble * 5f;
        Art.DrawBinBack(bin, phase == Phase.Ship);

        Art.DrawBagBack(bag.Rect);
        foreach (var bud in bagBuds) Art.DrawBud(bud, false, false);
        bool zipHot = drag == Drag.Zip || (drag == Drag.None && phase == Phase.Seal && Vector2.Distance(mouse, bag.ZipPoint) <= ZipGrabRadius);
        float shake = Math.Clamp((zipDanger - ZipShakeFrom) / (1f - ZipShakeFrom), 0f, 1f);
        var jitter = new Vector2(MathF.Sin(clock * 90f), MathF.Cos(clock * 77f)) * shake * (Tofu.On ? 0f : 4f);
        Art.DrawBagFront(bag.Rect, bag.Zip, bag.Sealed, zipHot, shake, jitter, ZipToothGap);
        Art.DrawBinFront(bin);

        if (CanGoBack) Art.DrawButton(BackButton, "Back to the lane", Raylib.CheckCollisionPointRec(mouse, BackButton), true);
    }

    // Draws the timer, the hint for the current step and any short message.
    void DrawHud()
    {
        Art.Label($"Time {seconds:0.0} s", 1060, 150, 30, Art.Text);
        if (phase == Phase.Seal || phase == Phase.Ship) Art.Label($"Zip slips {slips}", 1060, 188, 20, Art.Faint);
        if (streak > 0) Art.Label($"Exact streak x{streak}", 1060, 214, 22, Art.ExactGold);

        string hint = phase switch
        {
            Phase.Fill => $"Click a {wanted?.Name} nug: it drops on the spoon.\nClick it there to snip it. Pull the tip\ndown and let go to flick it at the bag.\nClick the bag when it is full.",
            Phase.Seal => "Zip the bag shut: drag the tab along the top.",
            Phase.Ship => "Grab the sealed bag and throw it into the OUT bin.",
            Phase.Idle => "No ticket on the station.\nDrag one down from the rail.",
            _ => "",
        };
        if (phase == Phase.Fill || phase == Phase.Idle) Art.Label(hint, 880, 560, 20, Art.Text);
        else Art.Label(hint, 420, 150, 22, Art.Faint);

        if (messageTime > 0)
        {
            var at = phase == Phase.Fill ? new Vector2(640, 170) : new Vector2(bag.Center.X, bag.Pos.Y - 50);
            Art.LabelCentered(message, at.X, at.Y, 24, Art.Warn);
        }
    }

    static Vector2 ClampLength(Vector2 v, float max) =>
        v.LengthSquared() > max * max ? Vector2.Normalize(v) * max : v;

    float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);
}
