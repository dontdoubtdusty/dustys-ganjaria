using System.Numerics;
using Raylib_cs;

namespace DustysGanjaria;

// The label station: the closed container from Pack stands on the mat, and a roll of labels per menu strain hangs on
// the right. Press on a roll and drag: the label peels off the roll and, once pulled far enough, tears free and hangs
// from the hand by its top edge, swinging with the hand's speed. Let go over the container and it sticks right where
// it is: scored on how close it is to the guide marks and how straight it hangs. Let go anywhere else and it is
// dropped (time lost; pull another). Let go before it tears and it rolls back up. The shop hands it each ticket with
// Start and collects the result with TakeShipped.
sealed class LabelStation
{
    const float FloorY = 665;
    static readonly Rectangle TicketRect = new(50, 150, 330, 110);
    // The container stands on the mat at MatX, drawn Zoom times its pack station size so placing is readable.
    const float MatX = 560, Zoom = 1.5f;
    // The label rolls: one per strain on the menu, stacked down the right side; centre x, first centre y, gap, radius.
    const float RollX = 1110, RollTop = 345, RollGap = 125, RollR = 40;
    // The free end of each roll: this long, poking out to the left along the roll's bottom.
    const float TailLen = 54, TailH = 22;
    // A label's size as a share of the container's front, and where the guide centre sits (share of the height).
    const float LabelW = 0.72f, LabelH = 0.3f, GuideY = 0.58f;
    // Peeling: how far from the roll's free end the hand must pull before the label tears off.
    const float PeelPull = 120f;
    // The hanging label: it tilts toward SwingPerSpeed degrees per px/s of sideways hand speed (up to MaxSwing), on a
    // spring (stiffness, damping), so a fast hand leaves it swinging and a still one lets it settle straight.
    const float SwingPerSpeed = 0.035f, MaxSwing = 32f, SwingStiff = 140f, SwingDamp = 11f;
    // How much of the new hand speed is taken each frame (smooths out mouse jitter).
    const float SpeedSmooth = 0.35f;
    // The stick: seconds for the hand to press it on, stay pressed, then lift away.
    const float SlamTime = 0.06f, PressTime = 0.12f, LiftTime = 0.22f;
    // The jolt after the stick: the container squashes by this share and wobbles back (decay per second, wobble speed
    // in radians a second); the station shakes up to ShakePx pixels for ShakeTime seconds.
    const float JoltAmp = 0.05f, JoltDecay = 9f, JoltFreq = 30f, ShakePx = 5f, ShakeTime = 0.2f;
    // Pause between the label going on and the order counting as done, so the finish can be seen.
    const float ResultDelay = 0.9f;

    enum Phase { Idle, Pick, Peel, Carry, Done }

    static readonly Color Paper = new(245, 240, 225, 255);

    readonly Random rng;
    readonly Effects fx;
    Phase phase;
    Strain wantedStrain = Strains.All[0];
    Container container;
    // The nugs sealed in the bag inside it (they show through a jar's glass).
    BagFill? fill;
    Strain[] menu = Array.Empty<Strain>();
    // The bag's weight as the label prints it, like "3.62 g".
    string netText = "";

    // The label in play (null for none) and the roll it came from; where the hand holds it (the middle of its top
    // edge), its tilt (degrees, clockwise) and how fast that changes, and the hand's smoothed sideways speed.
    Strain? label;
    int fromRoll = -1;
    Vector2 hold;
    float swing, swingVel, handSpeed;
    // A dropped label falling away: where, how fast, its turn and spin (degrees), its strain, seconds left on screen.
    Vector2 dropPos, dropVel;
    float dropAngle, dropSpin, dropLife;
    Strain? dropped;
    // Seconds from the ticket's start to the first tear-off, and how many labels were dropped.
    float peelSeconds;
    int tossed;
    // Seconds since the label went on (below zero before), and where it went: pixels off the guide, its tilt, and
    // the offset as a share of the front (for the hand-over).
    float slamT = -1f, stuckOff, stuckAngle;
    Vector2 stuckAt;
    float seconds, doneTime;
    // started: the clock runs. frozen: a staged screenshot, held still.
    bool started, frozen;
    LabelResult? scored, shipped;

    public LabelStation(Random rng)
    {
        this.rng = rng;
        fx = new Effects(rng);
        Clear();
    }

    // True when the station has no ticket and can take the next one.
    public bool IsIdle => phase == Phase.Idle;

    bool Stuck => slamT >= 0;

    // The container's front on the mat.
    Rectangle Front
    {
        get
        {
            var s = Containers.Inside(container.Large) * Zoom;
            return new Rectangle(MatX - s.X / 2, FloorY - s.Y, s.X, s.Y);
        }
    }

    // A label's centre and size on a container front, at an offset from the guide given as a share of the front's
    // size (zero = dead on the guide). Shared with the hand-over, which draws the label where it actually went.
    public static (Vector2 Center, Vector2 Size) LabelOn(Rectangle front, Vector2 at)
    {
        var size = new Vector2(front.Width * LabelW, front.Height * LabelH);
        var guide = new Vector2(front.X + front.Width / 2, front.Y + front.Height * GuideY);
        return (guide + at * new Vector2(front.Width, front.Height), size);
    }

    Vector2 LabelSize => LabelOn(Front, Vector2.Zero).Size;
    Vector2 Guide => LabelOn(Front, Vector2.Zero).Center;

    // The hanging label's centre: half its height below the hand, turned with its tilt.
    Vector2 HangCenter => hold + Turn(new Vector2(0, LabelSize.Y / 2), swing);

    static Vector2 Turn(Vector2 v, float degrees)
    {
        float a = degrees * MathF.PI / 180f;
        return new(v.X * MathF.Cos(a) - v.Y * MathF.Sin(a), v.X * MathF.Sin(a) + v.Y * MathF.Cos(a));
    }

    static Vector2 RollCenter(int i) => new(RollX, RollTop + i * RollGap);
    // The tip of a roll's free end, where the label is pulled from.
    static Vector2 TailTip(int i) => RollCenter(i) + new Vector2(-RollR - TailLen, RollR - TailH / 2);

    // Starts a ticket: the closed container from Pack on the mat, and a label roll for each strain on the menu. grams
    // is what the bag weighed; the label prints it. bagFill is the nugs in the bag. rank is not used by this station.
    public void Start(Customer c, Container used, Strain[] dayMenu, float grams, BagFill? bagFill, int rank)
    {
        Reset();
        netText = $"{grams:0.00} g";
        wantedStrain = c.Strain;
        container = used;
        fill = bagFill;
        menu = dayMenu;
        phase = Phase.Pick;
    }

    // Empties the station with no ticket.
    public void Clear()
    {
        Reset();
        phase = Phase.Idle;
    }

    void Reset()
    {
        label = null;
        fromRoll = -1;
        swing = swingVel = handSpeed = 0;
        dropLife = 0;
        peelSeconds = 0;
        tossed = 0;
        slamT = -1f;
        stuckOff = stuckAngle = 0;
        stuckAt = Vector2.Zero;
        seconds = 0;
        started = false;
        scored = shipped = null;
        fx.Clear();
    }

    // Placement if the label went on now: pixels off the guide and degrees off straight (null when not over the front).
    (float Off, float Angle)? WouldLand()
    {
        if (phase != Phase.Carry) return null;
        var c = HangCenter;
        if (!Raylib.CheckCollisionPointRec(c, Front)) return null;
        return (Vector2.Distance(c, Guide), MathF.Abs(swing));
    }

    // Live values for the F1 tuning panel: the strain wanted and pulled, the swing, the placement a drop would score
    // now, and time against par.
    public List<TuningLine> TuningLines()
    {
        if (phase == Phase.Idle) return new() { new("No ticket on the station.") };
        var lines = new List<TuningLine>
        {
            new($"Wants {wantedStrain.Name}, pulled: {label?.Name ?? "nothing"}", label != null && label != wantedStrain),
            new($"Swing {swing:0.0} deg (target {SwingPerSpeed} deg per px/s, max {MaxSwing:0}), hand {handSpeed:0} px/s"),
        };
        if (WouldLand() is { } w)
        {
            lines.Add(new($"Off the guide {w.Off:0} px (full within {Scoring.OffFull:0}, zero at {Scoring.OffZero:0}), tilt {w.Angle:0.0} deg (full within {Scoring.AngleFull:0}, zero at {Scoring.AngleZero:0})", w.Off > Scoring.OffFull || w.Angle > Scoring.AngleFull));
            lines.Add(new($"Placement if dropped now: {Scoring.PlacementFor(w.Off, w.Angle)}"));
        }
        if (Stuck) lines.Add(new($"Stuck {stuckOff:0} px off, {stuckAngle:0.0} deg: placement {Scoring.PlacementFor(stuckOff, stuckAngle)}"));
        lines.Add(new($"Dropped {tossed}, first tear at {peelSeconds:0.0} s"));
        lines.Add(new($"Time {seconds:0.0} s, par {Scoring.LabelPar:0.0} s", seconds > Scoring.LabelPar));
        return lines;
    }

    // Hands over the labeled order's result once.
    public LabelResult? TakeShipped()
    {
        var done = shipped;
        shipped = null;
        return done;
    }

    // Sets up the station for a screenshot, the right label pulled: "peel" half pulled off its roll, "slap" the
    // instant it goes on (a little off and tilted), anything else hanging from the hand just short of the guide marks.
    public void StageForScreenshot(string kind)
    {
        frozen = true;
        started = true;
        int i = Math.Max(0, Array.IndexOf(menu, wantedStrain));
        label = wantedStrain;
        fromRoll = i;
        seconds = 1.2f;
        if (kind == "peel")
        {
            phase = Phase.Peel;
            hold = TailTip(i) + new Vector2(-75, 20);
            swing = 8f;
            return;
        }
        peelSeconds = 0.9f;
        phase = Phase.Carry;
        hold = Guide - new Vector2(0, LabelSize.Y / 2) + new Vector2(kind == "slap" ? 7 : 26, kind == "slap" ? 3 : -30);
        swing = kind == "slap" ? 2.5f : 6f;
        seconds = 2.1f;
        if (kind == "slap")
        {
            Stick();
            fx.Clear();
            slamT = SlamTime + 0.03f;
        }
    }

    // Handles input for one frame.
    public void Update(float dt, bool input)
    {
        if (frozen) return;
        dt = MathF.Min(dt, 1f / 30f);
        var mouse = Raylib.GetMousePosition();
        // Clicks count only on the station itself, between the ticket rail and the tab bar.
        bool onStation = mouse.Y > TicketRail.Height && mouse.Y < FloorY + 8;
        bool click = input && Raylib.IsMouseButtonPressed(MouseButton.Left) && onStation;
        bool down = input && Raylib.IsMouseButtonDown(MouseButton.Left);
        fx.Update(dt);
        UpdateDropped(dt);
        if (Stuck) slamT += dt;

        if (phase == Phase.Done)
        {
            doneTime += dt;
            if (scored != null && doneTime >= ResultDelay) { shipped = scored; scored = null; }
            return;
        }
        if (phase == Phase.Idle) return;
        if (started) seconds += dt;

        // The hand's sideways speed, smoothed, and the hanging label's swing toward the tilt it sets.
        float vx = dt > 0 ? (mouse.X - hold.X) / dt : 0;
        if (phase is Phase.Peel or Phase.Carry)
        {
            handSpeed += (vx - handSpeed) * SpeedSmooth;
            hold = mouse;
            float target = Math.Clamp(handSpeed * SwingPerSpeed, -MaxSwing, MaxSwing);
            swingVel += (SwingStiff * (target - swing) - SwingDamp * swingVel) * dt;
            swing += swingVel * dt;
        }

        switch (phase)
        {
            case Phase.Pick:
                if (click && RollAt(mouse) is int r and >= 0) Grab(r, mouse);
                break;
            case Phase.Peel:
                if (!down) { LetGoOfPeel(); break; }
                if (Vector2.Distance(hold, TailTip(fromRoll)) >= PeelPull) TearOff();
                break;
            case Phase.Carry:
                if (!down)
                {
                    if (WouldLand() != null) Stick();
                    else Drop();
                }
                break;
        }
    }

    // The roll (or its free end) under the mouse, or -1.
    int RollAt(Vector2 mouse)
    {
        for (int i = 0; i < menu.Length; i++)
        {
            var c = RollCenter(i);
            var tail = new Rectangle(c.X - RollR - TailLen - 10, c.Y + RollR - TailH - 10, TailLen + RollR + 10, TailH + 20);
            if (Vector2.Distance(mouse, c) <= RollR + 8 || Raylib.CheckCollisionPointRec(mouse, tail)) return i;
        }
        return -1;
    }

    // Takes hold of a roll's free end and starts peeling its label off.
    void Grab(int roll, Vector2 mouse)
    {
        fromRoll = roll;
        label = menu[roll];
        hold = mouse;
        swing = swingVel = handSpeed = 0;
        started = true;
        phase = Phase.Peel;
        Audio.Play(Audio.Pluck, 0.5f, 1.4f);
    }

    // Let go before the label tore off: it rolls back up.
    void LetGoOfPeel()
    {
        label = null;
        fromRoll = -1;
        phase = Phase.Pick;
        Audio.Play(Audio.Pluck, 0.3f, 0.9f);
    }

    // Pulled far enough: the label tears off the roll and hangs from the hand.
    void TearOff()
    {
        if (peelSeconds <= 0) peelSeconds = seconds;
        phase = Phase.Carry;
        Audio.Play(Audio.Peel, 0.8f);
        fx.Puff(TailTip(fromRoll), 5, 90f, new[] { Paper });
    }

    // Let go away from the container: the label falls away and is lost; pull another.
    void Drop()
    {
        dropped = label;
        dropPos = HangCenter;
        dropVel = new Vector2(handSpeed * 0.4f, -60f);
        dropAngle = swing;
        dropSpin = (handSpeed >= 0 ? 1f : -1f) * 220f;
        dropLife = 1.2f;
        tossed++;
        fx.Say("Dropped it", hold + new Vector2(0, -40), Art.Text, 22);
        label = null;
        fromRoll = -1;
        phase = Phase.Pick;
        Audio.Play(Audio.Pluck, 0.4f, 0.7f);
    }

    // Moves a dropped label as it falls away.
    void UpdateDropped(float dt)
    {
        if (dropLife <= 0) return;
        dropLife -= dt;
        dropVel.Y += Physics.Gravity * 0.5f * dt;
        dropVel.X *= MathF.Exp(-2f * dt);
        dropPos += dropVel * dt;
        dropAngle += dropSpin * dt;
    }

    // Let go over the container: the label goes on right where it hangs, pressed flat by the hand. Scored now.
    void Stick()
    {
        var c = HangCenter;
        slamT = 0;
        stuckOff = Vector2.Distance(c, Guide);
        stuckAngle = swing;
        var f = Front;
        stuckAt = (c - Guide) / new Vector2(f.Width, f.Height);
        Audio.Play(Audio.Slap, 0.8f);

        fx.Puff(c, 10, 150f, new[] { Paper, label!.Tag });
        var pop = new Vector2(MatX, Front.Y - 70);
        int place = Scoring.PlacementFor(stuckOff, MathF.Abs(stuckAngle));
        if (label != wantedStrain) fx.Say($"Wrong label! (they wanted {wantedStrain.Name})", pop, Art.Warn, 22);
        else if (place >= 95) fx.Say("Dead on!", pop, Art.Accent);
        else if (place >= 70) fx.Say("Nice", pop, Art.Accent, 26);
        else fx.Say(MathF.Abs(stuckAngle) > Scoring.AngleFull * 3 ? "A bit crooked" : "A bit off", pop, Art.Text, 26);

        scored = Scoring.ScoreLabel(wantedStrain, label!, seconds, stuckOff, MathF.Abs(stuckAngle), stuckAt, peelSeconds, tossed);
        doneTime = 0;
        phase = Phase.Done;
    }

    // Draws the station. The ticket holder glows while a ticket is dragged toward an idle station. After the label
    // goes on, the whole station shakes for a moment.
    public void Draw(Customer? customer, int ticketNumber, bool dropGlow)
    {
        var mouse = Raylib.GetMousePosition();
        var shake = Shake();
        Rlgl.PushMatrix();
        Rlgl.Translatef(shake.X, shake.Y, 0);

        Art.DrawTable(FloorY);
        Art.DrawTicket(TicketRect, customer, ticketNumber, dropGlow && phase == Phase.Idle);
        if (phase != Phase.Idle)
        {
            Art.DrawLabelRack(new Rectangle(RollX - RollR - TailLen - 30, RollTop - RollR - 30, RollR * 2 + TailLen + 60,
                                            (menu.Length - 1) * RollGap + RollR * 2 + 60));
            for (int i = 0; i < menu.Length; i++)
            {
                bool hover = phase == Phase.Pick && RollAt(mouse) == i;
                Art.DrawLabelRoll(RollCenter(i), RollR, TailLen, TailH, menu[i], hover);
            }
        }

        Art.DrawMat(MatX, FloorY, false, phase == Phase.Idle, "LABEL HERE");
        if (phase != Phase.Idle)
        {
            var front = JoltedFront();
            Art.DrawPackedContainer(front, container, wantedStrain, true, fill);
            if (!Stuck)
            {
                // The guide marks light up when a drop now would be dead on.
                bool deadOn = WouldLand() is { } w && Scoring.PlacementFor(w.Off, w.Angle) >= 95;
                Art.DrawLabelGuide(Guide, LabelSize, deadOn ? Art.Accent : null);
            }
            if (label != null) DrawLabel(front);
        }
        if (dropLife > 0 && dropped != null)
            Art.DrawStrainLabel(dropPos, LabelSize, dropAngle, dropped, true, false, 0, false);

        fx.Draw();
        Rlgl.PopMatrix();
        DrawHud();
    }

    // The station's shake offset just after the label goes on: strong at the hit, gone after ShakeTime.
    Vector2 Shake()
    {
        if (!Stuck || slamT < SlamTime || slamT > SlamTime + ShakeTime) return Vector2.Zero;
        float u = slamT - SlamTime, k = 1f - u / ShakeTime;
        return new Vector2(MathF.Sin(u * 97f), MathF.Cos(u * 71f) * 0.6f) * ShakePx * k * k;
    }

    // The container's front squashed by the jolt after the stick (bottom stays on the mat), wobbling back to rest.
    Rectangle JoltedFront()
    {
        var f = Front;
        if (!Stuck || slamT < SlamTime) return f;
        float u = slamT - SlamTime;
        float sq = JoltAmp * MathF.Exp(-u * JoltDecay) * MathF.Cos(u * JoltFreq);
        float w = f.Width * (1f + sq * 0.5f), h = f.Height * (1f - sq);
        return new Rectangle(f.X + (f.Width - w) / 2, f.Y + f.Height - h, w, h);
    }

    // Draws the label: peeling off its roll (a strip still joins it to the roll), hanging from the hand, or stuck on
    // with the hand pressing it flat and lifting away.
    void DrawLabel(Rectangle front)
    {
        var size = LabelSize;
        if (!Stuck)
        {
            var c = HangCenter;
            if (phase == Phase.Peel)
            {
                // The strip still on the roll, from its free end to the label's near top corner.
                var corner = hold + Turn(new Vector2(size.X / 2, 0), swing);
                Raylib.DrawLineEx(TailTip(fromRoll), corner, TailH * 0.8f, Paper);
                Raylib.DrawLineEx(TailTip(fromRoll), corner, 2f, label!.Tag);
            }
            Art.DrawStrainLabel(c, size, swing, label!, true, false, 0, false, netText);
            Art.DrawPinchHand(hold);
            return;
        }

        var (at, landSize) = LabelOn(front, stuckAt);
        if (slamT >= SlamTime)
        {
            float u = MathF.Max(0, 1f - (slamT - SlamTime) * 4f);
            landSize *= new Vector2(1f + 0.05f * u, 1f - 0.08f * u);
        }
        Art.DrawStrainLabel(at, landSize, stuckAngle, label!, false, false, 0, false, netText);

        // The hand presses, then lifts up and away, fading.
        float lift = Math.Clamp((slamT - SlamTime - PressTime) / LiftTime, 0f, 1f);
        if (lift < 1f)
        {
            float pressed = slamT >= SlamTime && lift <= 0 ? 1.06f : 1f;
            var hand = at + new Vector2(landSize.X * 0.5f + 4f, -landSize.Y * 0.18f) + new Vector2(30f, -70f) * lift;
            Art.DrawSlapHand(hand, landSize.Y / 80f * pressed * (1f + 0.25f * lift), 1f - lift);
        }
    }

    // Draws the hint for the current step and the timer.
    void DrawHud()
    {
        string hint = phase switch
        {
            Phase.Idle => "No ticket on the station. Drag a packed ticket down from the rail.",
            Phase.Pick => "Press on the order's strain roll and pull a label off.",
            Phase.Peel => "Keep pulling to tear it off.",
            Phase.Carry => "Let go over the corner marks. Slow down so it hangs straight.",
            _ => "",
        };
        Art.Label(hint, 420, 150, 22, Art.Faint);
        if (phase != Phase.Idle)
            Art.Label($"Time {seconds:0.0} s", 420, 214, 20, Art.Faint);
    }
}
