# Drawing customers in Inkscape

A quick guide for drawing the customers yourself, from shapes, with a mouse. The game does not use whole drawn people: it puts every customer together from a **kit of pieces** (bodies, heads, eyes, brows, noses, mouths, hair, hats, glasses) and recolours clothes, skin and hair per customer, so a few pieces make a whole crowd. The AI-made characters are only inspiration now.

Files in this folder:
- `kit-drawn/`: your own pieces, in the game until 0.26.0. Kept safe, not read by the game.
- `kit/`: the pieces in the game (since 0.27.0 drawn by Claude's script `make_people.py`, which overwrites this folder: tell Claude before editing one by hand), one `.svg` each, named `<kind>-<name>.svg` (`hair-spiky.svg`), plus `kit.json` (who each piece suits, the colour lists). Bodies have a `Legs` layer cut on its own, `beard-` pieces have one layer, `Beard`, and a part can hold at most 3 recoloured colours.
- `preview/base.png`: the base person (the first piece of each kind), shown faintly under every kit file. Made by the importer.
- `m-cap-teal.svg`: your first person, the source of the first pieces. The game no longer reads it.
- `example-arms.svg`: an early worked example (pocket arm, hanging arm, mitten hand).
- `ganjaria.gpl`: the game's palette (19 colours) for Inkscape's swatch bar.

## 1. Set up (once)

1. Inkscape 1.4.4 is installed in `D:\Program Files\Inkscape` (Start menu: Inkscape).
2. The palette is already copied to `%APPDATA%\inkscape\palettes\`. If you change `ganjaria.gpl`, copy it there again and restart Inkscape.
3. In Inkscape, open the palette menu at the right end of the swatch bar along the bottom and pick **Dusty's Ganjaria**.
4. To make a new piece, **File > Open** (`Ctrl+O`) a kit file of the same kind, then **File > Save As** a new name in `kit/` (for example open `hair-spiky.svg`, save as `hair-bob.svg`) and redraw it. Use Open, never **File > Import** or dragging the file into a blank window: that puts it inside a new A4 page as one shrunken group, and the size and layers are wrong.

## 2. Inkscape in ten minutes

You only need these tools. Press the key with the mouse over the canvas.

| Key | Tool | What it does for you |
|---|---|---|
| `S` | Select | Click to pick, drag to move, drag corner handles to resize; click again for rotate handles. |
| `N` | Node | Move the points of a shape, the way you reshape a polygon. |
| `R` | Rectangle | Torsos, legs, arms, bags. |
| `E` | Ellipse | Heads, hands, eyes, hair puffs. |
| `*` | Star/Polygon | Triangles and wedges (set Corners to 3 in the top bar, and turn off Star). |
| `B` | Pen (Bezier) | Click point by point to make any angular shape; Enter to finish, Esc to cancel. With a mouse, click only, never drag: dragging makes curves. |
| `X` | Shape Builder | Select overlapping shapes, press X, then click pieces to join them or Alt-click to remove them. The easiest way to make a new shape out of simple ones. |

Other things you will use all the time:
- **Colour:** select a shape, click a swatch to fill it, **Shift+click** the X at the left of the swatch bar to remove the outline. Every shape: fill yes, outline no.
- **Layers and Objects** (`Ctrl+Shift+L`): shows the layers. The eye hides a layer, the lock stops clicks. Click a layer to draw into it.
- **Order:** `Page Up` / `Page Down` move a shape above or below others in the same layer.
- **Duplicate** `Ctrl+D`, **flip** `H` (left-right) and `V`, **group** `Ctrl+G`, **ungroup** `Ctrl+Shift+G`.
- **Zoom:** scroll with Ctrl, `5` fits the page, `3` zooms to the selection (the plain keys, without Ctrl: `Ctrl` + keypad `5` switches the display mode, see Mistakes). Pan with the middle mouse button or scroll and Shift+scroll.
- **Undo** `Ctrl+Z`. Nothing is lost while you can undo, so experiment.

### Shaping a rectangle (legs, arms, torsos)

A rectangle only resizes as a box until you turn it into a path:
- **Tilt:** with `S`, click the shape a second time; the arrows turn curved. Drag a corner arrow to rotate (`Ctrl` snaps to 15 degrees), a side arrow to skew. `[` and `]` rotate in small steps.
- **Move each corner (best for legs):** select it, `Ctrl+Shift+C` (Path > Object to Path), then `N` and drag each corner onto the reference: wide at the hip, narrow at the ankle. Double-click an edge to add a point (a knee), `Del` removes one, drag a box around points to move several. Drag points, never the lines between them: dragging a line curves it.
- **Point by point:** the Pen (`B`), clicking hip, knee, ankle and back up; Enter or click the first point to finish.
- The little circle at a rectangle's top-right corner (Rectangle tool) rounds its corners; leave it alone.
- Second leg: `Ctrl+D` the first one, drag it over, fix its corners with `N`.

In C# terms: an SVG is a tree of objects (layers are groups, shapes are nodes), drawn in order with later ones on top, which is what the Objects panel shows.

## 3. The kit

Every piece is drawn on the same page (422 x 705 px, feet on the orange ground line) **where it belongs on the person**, over the faint base person: eyes go where eyes go. That place is all the game needs; nothing else to mark.

| File name starts with | Layers (exactly these names) | Notes |
|---|---|---|
| `body-` | Far hand, Far foot, Legs, Near foot, Body, Arms, Near hand | One solid body; hands and feet float 15 to 20 px from it. A hand in a pocket is an empty layer. |
| `head-` | Head | The head shape and ear, skin colour. Keep the face inside the dashed **face spot** so every face fits every head. |
| `hair-` | Hair back, Hair | Hair: the part over the head. Hair back: long hair or a ponytail, drawn behind the body (leave it empty if none). |
| `eyes-`, `brows-`, `mouth-` | Calm, Happy, Cross, Hmm | One layer per mood. An empty mood uses the calm one; empty calm brows means no brows. |
| `nose-` | Nose | |
| `hat-` | Hat | Sits over the hair. |
| `glasses-` | Glasses | |
| `lines-` | Lines | Age lines at the eyes and mouth, for old people. |

Other layers (Reference, Guide) are ignored. Draw only the piece itself in each file: a new eyes file has eyes and nothing else.

**Floating hands, feet and head.** The body (torso, arms, legs) is one piece; the hands, feet and head float a little apart from it, and the game moves them on their own (hands drift and swing, feet step, the head trails the body and nods). Keep gaps of **15 to 20 px** at the wrists, ankles and neck: the line shows people at about a sixth of the drawing size. No neck.

## 4. Slot colours (recolouring)

Shapes filled with exactly one of these swatches are recoloured per customer; everything else keeps its colour:

| Swatch | Slot | Becomes |
|---|---|---|
| Skin `#E8C3A0` (lightest skin) | skin | one of the four skin tones |
| Teal `#367E7A` | shirt | a shirt colour |
| Warm gray `#9A948A` | trousers | a trouser colour |
| Hair `#4D2C17` (dark brown) | hair | a hair colour that fits the age: grey and white for old people |
| Mustard `#CF9F25` | accent | a hat or detail colour |
| Tan `#A86B3C` (skin shade) | skinshade | a darker shade of that customer's skin, so a nose or ear line shows on every skin tone |

So draw shirts in teal, trousers in warm gray, skin in the lightest skin, hair in dark brown, hats in mustard. Details that should stay put (belts, shoes, eyes) use any other palette colour. Shading on skin (a nose, an ear line) uses the skin shade, never a fixed brown, or it vanishes on darker skin. A single layer can use at most three slot colours.

## 5. Who a piece suits (ages and looks)

Every customer gets an age look: **young** (18 to 24, can carry an underage ID), **unclear** (22 to 40) or **old** (62 to 84). Hair colour follows the look. A piece can be limited to a look or to men or women in `kit/kit.json`, under "pieces": for example `"lines-crow": { "looks": ["old"] }` or `"hair-bob": { "lean": "f" }`. Pieces not listed suit anyone. Tell Claude if you would rather not edit the file.

Ideas that read as an age at this size: young = round face, bigger eyes, no lines, bright clothes; old = grey or white hair (free, it is a colour), lines at the eyes, glasses, a smaller mouth. Unclear is the mid-20s look, where the hardest ID calls belong.

## 6. Style rules

The full style guide (what makes the base person work, palette roles, faces, ages, motion) is `claude/style-guide.md`. The short version while drawing:

- **No outlines.** Shapes are told apart by colour only. If two touching parts are the same colour, make one darker (use the palette, do not invent colours).
- **Few shapes.** A piece is a handful of shapes; a whole person 20 to 40.
- **Angles over curves.** Trapezoids, wedges and straight edges look mid-century. Wobbly freehand curves do not.
- **Palette only.** Every fill comes from the swatch bar.
- **Small faces.** The face is tiny in the game: dots and short lines, a mouth at least 4 px tall. The mouth carries most of a mood.
- **Flat colour.** No gradients, no blur, no shadows.
- **Facing:** three-quarter turned toward the right of the screen. The game mirrors people facing left.
- **Height and size:** stay close to the base person; the game varies everyone's height a little by itself.

## 7. Hand over

There is no export step. Save the piece in `kit/` and tell Claude. Claude runs the importer (`dotnet run --project tools/Cutter -- kit`): it reads every kit file with Inkscape, cuts out each part with its position and slot colours, packs them into the game (`resources/sprites/customer-kit.png`), updates `preview/base.png`, and lists every piece it found, so a misnamed layer shows up as a missing part. Then Claude builds and takes screenshots. New pieces show up in random customers right away.

## Mistakes to expect

- **Everything turned into thin red outlines and boxes with an X, and the title bar says "(outline)":** the display mode changed (`Ctrl` + keypad `5` cycles it). **View > Display Mode > Normal** puts it back. Nothing in the drawing changed.
- **The page is a big A4 sheet, the layers sit inside "Layer 1" and a group, and sizes show in mm:** the file was imported instead of opened. Close without saving and open it with File > Open.
- **Shapes with a thin black outline:** the default style has one. Shift+click the X swatch to remove it, or set the style once: draw a shape the way you want, then double-click the tool icon and choose "This tool's own style" or "Last used style".
- **Drawing into the wrong layer:** check the layer name in the bottom bar before drawing. Lock layers you are done with. A shape in a layer the game does not know (say a typo in "Near hand") is left out.
- **A colour does not recolour:** it is not exactly the slot swatch (a shade picked by hand). Click the swatch again.
- **Curves you did not want from the Pen:** you dragged. Undo and click instead.
- **Tiny gaps between parts showing the background:** overlap parts a little instead of butting them edge to edge.
- **Too much detail:** if it looks fussy at 100% zoom (`1`), it will look worse in the game, where people are smaller. Check at 50% often.
