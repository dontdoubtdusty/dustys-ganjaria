# Dusty's Ganjaria: game design document

How the game plays and what it is meant to become. This is the current picture, kept short. The reasons behind each call, and what was tried and dropped, are in `vision.md` (the decision log); exact tuning numbers live in the code (`Scoring.cs`, `Day.cs`, the station files) and on the mechanics page (`design-doc.html`). When a design call changes, update the section here in the same change as the log entry.

Status marks: **built** (in the game, version noted), **planned** (designed, not built), **idea** (not designed yet).

## 1. The pitch
A cozy-but-busy time-management game set behind the counter of a legal cannabis dispensary. Customers walk in and order; you check their ID, weigh the flower, pack it and label it, each on its own hands-on station, then hand it over and watch them react to how well you did. Tips and rank grow day by day and unlock more of the shop.

It is an original game in the order-and-stations genre: it uses the genre's structure and camera conventions, never a specific game's name, characters, art, interface, look or code. Solo project, private, for the owner.

## 2. Pillars
1. **Familiar in a minute.** A genre fan sits down and knows what to do: counter, ticket rail, station tabs, per-station scores at hand-over, tips, ranks, shop days. New players get pointers, not tutorials.
2. **Every station is real budtender work, made into a small skill game.** Abstract the steps that take time but hold no skill; keep the ones that are a skill or a decision. If a step would not happen in a real shop, it does not belong.
3. **Care beats raw speed.** Walkouts happen but are rare if you keep moving. Accuracy and neat handling are worth more than rushing.
4. **Feel first.** A mechanic is judged by playing it, not by screenshots. Every action has a sound, a bit of motion and a visible result.
5. **The owner's own art.** Customers are drawn by the owner in Inkscape from simple shapes and put together by the game (see `style-guide.md`).

## 3. Core loop
**Per order:** customer queues, Take order, ID check, order said and written on a ticket, ticket to the rail, Weigh, Pack, Label, hand-over with scores and a tip.

**Per day:** day card (date, customer count, today's three strains), shop opens at 10 AM, customers arrive with a lunch and an evening rush, doors close at 8 PM, you finish whoever is inside, day results, tip jar, save.

**Across days:** one more customer each day, rank points from order scores, ranks unlock strains (and later stations, customers and upgrades), tips will buy upgrades and cosmetics.

Several orders can be open at once, each at a different station. The ticket rail along the top of every screen is how you juggle them: drag a ticket onto a station to work on it; finishing a station stamps it and sends it back up.

## 4. Screens and camera
- **Shop view (Counter tab), built:** side-on view of the shop floor. Counter, till and budtender on the left; door and waiting bench on the right. Customers walk in right to left, queue facing the counter, sit on the bench while their order is made.
- **Order shot, built:** cut to over the shoulder: the budtender from behind in the foreground, the customer facing the camera across the counter. ID check, then the order said one line at a time in a speech bubble and written onto the notepad.
- **Hand-over shot, built:** same camera. The customer looks the bag over with a neutral "hmm", then each station's score lands and they react; tip last.
- **Stations (Weigh, Pack, Label tabs), built:** one screen each, front-on workbench.
- **Day card, day results, tip jar, pause menu, built.**
- Both shots pause the shop (clock, arrivals, patience).

## 5. Customers
- **Built (0.23.0):** every customer is assembled by the game from the owner's kit of pieces (body, head, hair, eyes, brows, nose, mouth, optional hat, glasses, age lines), recoloured per customer (skin, shirt, trousers, hair, accent), remembered per customer so the ID photo matches.
- **Age looks:** young (18-24, may carry an underage ID), unclear (22-40, where the hardest calls belong), old (62-84: grey hair, eye lines, often glasses). The pieces decide the look.
- **Moods:** calm, happy, cross, hmm, each a face swap (eyes, brows, mouth). Head, hands and feet float and move on their own.
- **Patience:** drains in line and again while waiting; at zero they walk out (counts as a zero for Waiting). Taking an order and handing over pause it.
- **Requests, built:** from day 3, about one ticket in five asks "Big nugs" or "No shake". Checked in the bag check at hand-over: a smile and a tip bonus if met, a frown and a smaller tip if not. Scores do not change.
- **Planned:** named regulars with favourite orders and their own patience, new ones appearing with rank.
- **Kit pieces still to draw (owner):** body-slim, body-heavy, more hair (one leaning feminine), young and old face sets, glasses, lines.

## 6. The stations

### 6.1 Counter: ID check (built 0.13.0, on hold for art)
The customer holds out an ID: name, photo, birth date, expiry. A counter sign shows today's date and the last birth date that is 21, so the check is a glance, not arithmetic. A bad card has exactly one flaw: under 21, expired, or a photo of a different person. Accept a bad one: a fine at the hand-over. Refuse a good one: they walk out. Refuse a bad one: rank points. Bad IDs from day 2, never two in a row. No timer.
On hold (owner): not worked on until there are three bodies and a visible young/old divide; until then a wrong photo is just another random person. **Planned:** subtle wrong photos (same person, one piece changed), harder with rank.

### 6.2 Weigh: tabletop basketball (built 0.25.0, played 2026-12-10: workable, but a bag takes too many nugs; see vision.md, Open questions)
- Seen from behind a flick spoon at the end of a little lane; the bag hangs under the hoop on the backboard, and the dial is on a sign beside it.
- Click a nug in the right strain's jar (drawn small in the corner) and it drops onto the spoon's tip. Click it there to snip it with scissors at the line under the mouse; the cut piece goes back to its jar.
- Pull the tip down and let go: the spoon whips up and flings the nug. Pull depth sets the power (a meter shows it, with a notch at the last flick); heavier nugs fly shorter, so each nug needs its own pull. In the hoop it drops in the bag; a miss lands on the lane and is clicked back onto the spoon (costs time only).
- The dial has no number. Below the order weight is red (fails), from the weight up to the weigh-heavy cap is green, and a gold sliver at the start of the green is EXACT. A faint ghost needle shows where the needle would go if the nug on the spoon went in. Exact bags in a row build a streak that adds to the tip.
- Click the bag when it is full: the view cuts to the bench with the bag on the scale (Back to the lane until the zip starts); zip it (too fast and the zip slips) and throw it into the OUT bin.
- The decision: get close fast with big nugs, then snip the last one to dial it in. Grams over the order weight are given away and cost the shop at day end; a generous bag earns a small tip bump, smaller than its cost.
- Wrong-strain nugs weigh but do not count, and cost handling.

### 6.3 Pack (built 0.20.0)
- Pick a container from the shelf (pouch or jar, small or large; the ticket says which). The bag waits in the IN tray.
- Bag drop: the bag slides on an overhead rail; click to drop it as it passes the container mouth. A miss lands on the table and costs handling.
- Close it: a **jar** lid turns by clicking as a rotating notch lines up, three good clicks; a miss cross-threads. A **pouch** is heat-sealed: hold the sealer, let go in the green (too short leaves gaps, too long scorches).
- Wrong container is locked in once the bag is in; Start over costs time.

### 6.4 Label: pull it off the roll (built 0.24.0, not played yet)
A roll per menu strain on the right. Press and drag: the label peels and tears free. It hangs from the hand by its top edge and swings with sideways speed, so slowing down lets it hang straight; the corner marks turn gold when a drop would be dead on. Let go over the container and it sticks as it hangs. Scored on the worse of position and straightness, plus speed; a wrong strain costs heavily. The label shows the bag's net weight.

### 6.5 Roll (planned, unlocks after a few days)
Pre-roll orders: toss ground flower into a cone up to a fill line, tap to pack, twist the tip with a timing ring. An order is weighed or rolled, never both.

### 6.6 Cure and trim night (idea)
A weekly closed-shop night session whose result sets product quality for the coming week. Not designed.

## 7. Scoring and economy
- Every order is judged on four metrics, each 0 to 100: **Waiting** (time from line to hand-over against a par that grows with grams), **Weighing** (accuracy, speed, handling), **Packing** (right container, speed, handling), **Labeling** (placement, speed; wrong strain costs). Scores land one by one at the hand-over.
- The order score sets the tip. On top: exact streak bonus, request met or missed, heavy-bag bump. Off the day: giveaway grams and ID fines (a day can go below zero; the jar cannot).
- **Day results:** customers served and walked out, service quality, the four metric averages, IDs caught and missed, given away. Then the tip jar counts the day's tips in.
- **Rank, built:** order scores are rank points. Ten ranks of our own, Fresh Hire to Shop Legend.
- **Tip shop, planned:** upgrades (faster needle, bigger jar, comfier waiting area that slows patience drain, decor) and cosmetics (uniform, shop colours, signs).

## 8. Content
| Strain | Look and bud mix | Unlocks |
|---|---|---|
| Prairie Haze | light green, small and fluffy | start |
| Midnight Kush | purple, big and chunky | start |
| Copper Sun | gold, a mixed bag | start |
| Frost Mule | frosty pale, tiny | rank 3 |
| Dust Devil | dusty olive, a wild mix with giant nugs | rank 5 |

The day menu holds three strains (the bench fits three jars): the newest unlocked plus a random pick of the rest. Orders: 1 g, 3.5 g or 7 g of one strain in a pouch or a jar. Every jar is filled so whole nugs can land in the green.

## 9. Controls
Mouse for everything at the stations. `1`-`4` switch tabs, `Enter` takes an order or opens the shop, `Space` drops the bag at Pack, `Esc` pauses, `F11` full screen, `F1` the tuning panel (shows hidden values: a tuning tool, not a way to play).

## 10. Player character (idea)
A character creator for the budtender, built from the same kit (body, head, hair, maybe a uniform), saved with the progress. Today the budtender is the kit's base person in the staff uniform. Open: where it lives, what can be picked, whether the uniform changes with rank.

## 11. Out of scope
First-person or 3D; a grams-number puzzle; story weeks or endless shifts; edibles at the start; slingshots and clump grabs; drum rolls and game-show staging at the hand-over; real brands, logos or label text; anything taken from another game's files.

## 12. Next
1. Owner plays 0.24.0 (toss and snip, label roll) and the tuning questions in `vision.md` get answered from the play log.
2. Owner draws the next kit pieces; then the ID check comes back with subtle wrong photos.
3. Shop and stations move into the art style (see `style-guide.md`, "The world").
4. Tip shop, regulars, Roll, then the cure and trim night.
