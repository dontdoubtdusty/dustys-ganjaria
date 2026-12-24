# Dusty's Ganjaria: style guide

How the game looks and moves. The owner's base person (m-cap-teal, the first kit pieces) is the reference: when in doubt, make it look like it belongs next to him. How to draw in Inkscape and how pieces get into the game is in `art/inkscape/GUIDE.md`; this file says what to draw.

![The base person](../art/inkscape/preview/base.png)

## 1. The look in one line
Mid-century modern cut-paper: flat colour shapes with straight edges, no outlines, a small limited palette, people who are a little loose at the joints and never stand quite still.

## 2. What makes the base person work
These are the rules to copy, read straight off the drawing.

- **Round for flesh, straight for cloth.** The head, ear and hands are soft ovals. Everything else (shirt, sleeves, trousers, shoes, hair, nose) is straight-edged polygons. That contrast is most of the style.
- **Few shapes.** Torso, two sleeves, two legs, two shoes, two hands, head, ear, hair, nose, eyes, mouth, belt: about 15 shapes for a whole person. A piece is a handful of shapes; a person stays under 40.
- **Bends are corners, not curves.** The elbows and knees are a single kink in a straight edge. Sleeves and legs taper toward the end.
- **Floating hands, feet and head.** No neck, no wrists, no ankles: 15 to 20 px gaps. The body (torso, arms, legs) is one solid piece; the floating parts move on their own in the game.
- **Mitten hands.** Ovals, no fingers. A hand in a pocket is no hand.
- **The nose breaks the outline.** A wedge that pokes out past the face toward the direction the person faces. It is the most characterful shape on the face; vary it per nose piece (wedge, hook, button, long).
- **One detail line between big areas.** The belt is a thin dark bar, slightly tilted. Use one such line where two large shapes meet (collar, cuff, hem), not more.
- **Long and narrow.** The head is about a quarter larger than in the approved line-ups (owner's pick, 2026-12-24), legs are about a third, shoulders are not much wider than the hips. Keep new bodies in that family: heavier or slimmer, never chibi or heroic.
- **Casual three-quarter pose.** Turned toward the right, weight a little off centre, feet in a loose half-step, arms a little away from the body. Nobody stands at attention.
- **Hair as a hard shape.** A flat cap of colour with a cut edge (the zigzag fringe), not strands.

## 3. Palette
Every fill comes from these 19 colours (`art/inkscape/ganjaria.gpl`). Do not invent shades: if two touching parts share a colour, pick a neighbour from the palette.

| Colour | Hex | Main use |
|---|---|---|
| charcoal | `#383E40` | dark clothes, dark props, shadows of the world |
| near-black | `#2A2A25` | shoes, eyes, mouths, the belt, darkest details |
| burnt orange | `#C25628` | clothes, warm accents |
| teal | `#367E7A` | **shirt slot** |
| mustard | `#CF9F25` | **accent slot** (hats, details) |
| dusty pink | `#C48075` | clothes |
| cream | `#E9E2B6` | paper, light trousers, light props |
| olive | `#A8923B` | clothes |
| slate blue | `#4F6D8F` | clothes |
| plum | `#6E3B55` | clothes |
| brick red | `#9E3B2E` | clothes, red hair |
| white | `#EDEBE0` | white clothes, white hair, highlights |
| warm gray | `#9A948A` | **trousers slot**, grey hair |
| skin pale | `#E8C3A0` | **skin slot** |
| skin tan | `#D1995C` | skin tone |
| skin brown | `#A86B3C` | **skinshade slot** (nose, ear line); skin tone |
| skin deep brown | `#6B3F22` | skin tone |
| hair dark brown | `#4D2C17` | **hair slot** |
| hair mid brown | `#86582C` | hair colour |

**Slot colours** are recoloured per customer; anything else stays as drawn. Draw shirts teal, trousers warm gray, skin pale, hair dark brown, hats mustard, skin shading in the skin shade. Never use skin brown as a fixed colour on a face: on brown skin it vanishes (the 0.24.0 nose bug).

**Colour pairings that work:** one warm and one cool garment (red shirt, slate trousers); a muted shirt with a bright accent hat; near-black only for small details, never for a whole garment on a dark background.

## 4. Faces and moods
- The face is tiny in the game. Eyes are dots, brows are short bars, the mouth is at least 4 px tall at drawing size.
- Every head shares one face spot (marked on the template), so any eyes, nose and mouth fit any head.
- Moods are face swaps, not new heads: **calm** (flat mouth), **happy** (mouth up, brows up), **cross** (brows angled in, mouth down; the current cross mouth is still flat and needs redrawing), **hmm** (one brow up, mouth off to one side). The mouth carries most of a mood; brows carry the rest.
- Faces read best with nothing else moving on them: no cheeks, no blush. Teeth only as one plain white strip in the happy lips mouth (since 0.27.0).

## 5. Ages at a glance
The ID check depends on telling ages apart at line size, so age is a shape language, not a detail.
- **Young:** rounder head, bigger eyes, no lines, bright hair and clothes allowed.
- **Unclear:** the base person. Plain, mid-20s to 30s; this is where the hard ID calls live.
- **Old:** grey or white hair (free, it is a colour), lines at the eyes, glasses half the time, a smaller mouth. A slight stoop of the head is an idea, not built.
Each piece says which looks it suits in `kit.json`.

## 6. Size and readability
- People are drawn in a 422 x 705 cell (feet on the ground line) and shown at about a sixth of that in the line and larger in the shots. Check every piece at 50% zoom in Inkscape and at the size of the screenshot shop view.
- If a detail is under 4 px at drawing size it disappears; if it looks fussy at 100%, it looks worse in the game.
- Silhouette test: fill the whole person in near-black. A good customer still reads as someone specific (hat, hair shape, body, nose).

## 7. Motion is part of the style
A still of a floating-parts person looks broken; the style is judged moving, in the game.
- The body breathes; the head trails the body's bob and tilts with mood (happy nods, cross tips back, hmm cocks the head).
- Hands bob a beat behind the body and swing opposite each other when walking; feet step in turn and stay planted when standing.
- On a happy hop, hands and feet lag and land after the body.
- Motion is small and springy, never smooth tweening from A to B. Everything overshoots a little and settles.
- Feedback follows the same rule at the stations: a squash on landing, a wobble on the bin, a pop of text, a sound with a random pitch.

## 8. Nugs
Mid-century nugs: flat overlapping shapes, no outlines, dry-brush grain, trichome specks. Gray-mask sheets (R shading, G hair mask) coloured per strain in the game, so one set of shapes serves every strain. No large nug is perfectly round. Shake is flat leafy crumbs and torn leaves, clearly unlike buds.

## 9. The world (not yet in the style)
The shop, stations and interface are still placeholder colours from before the mid-century decision: a purple-grey backdrop, bright UI green, a blue zip, saturated strain chips. Next to the drawn people they read as a different game. When they move over, the same rules apply as for people: palette only, flat, no outlines, straight edges, a few shapes per prop. Suggested mapping (Claude's proposal, not decided):
- Back wall: charcoal; floor and counter: warm browns from the skin and hair range; paper (tickets, notepad, labels, speech bubbles): cream; text and ink: near-black on paper, white on dark.
- Props are shapes first: a jar is a rectangle and an ellipse, a scale is a trapezoid and a disc, a bag is a tapered rectangle.
- The dry-brush grain is a game overlay over everything, not drawn into pieces (planned, not built).

**Open decision:** the palette has no clear "good" green. The game uses bright green for go and success (Take order, the dial's band, fresh tickets, the OPEN sign) and every strain needs a colour that stays apart from the others. Options: add one muted mid-century green (a sage) to the palette for "good" and Prairie Haze, or move "good" to teal and keep the palette at 19. Strain chip colours should come from the palette either way (Midnight Kush to plum, Copper Sun to burnt orange or mustard).

## 10. Interface
- Font: Lilita One (chunky, rounded, SIL OFL) for all text, always through `Art.Label`. No second font.
- Cards and paper are cream with near-black ink; tickets get one strong stripe of colour at the top.
- Icons are simple flat shapes in the same style (the crossed-out shake crumb on the ticket is the model). No emoji, no icon fonts.
- Pointers for new players are one bouncing arrow and a few words, never a card of text.

## 11. Do not
- Outlines, gradients, blur, drop shadows, glow on characters.
- Freehand wobbly curves; rounded corners on clothes.
- Fingers, separate teeth, detailed hair strands, noses that sit inside the face.
- Colours outside the palette, or a slot colour used where it should not recolour.
- Anything from another game, brand logos, real product names or label text.
- Stiff, front-facing, at-attention poses.
