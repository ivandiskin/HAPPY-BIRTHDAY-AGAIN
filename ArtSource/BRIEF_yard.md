# Art brief — "Двор, который притворяется настоящим" (2026-12-21)

Source of truth: Google Doc "HAPPY BIRTHDAY AGAIN concept" (tabs Контент, Двор и визуальный стиль) + user's chat.
This file is the contract between the Blender scripts and the Unity scene builder. Keep names EXACTLY.

## Style
Artificially cartoon-cute, like a kids' indoor play pavilion (refs: painted hill/sky mural walls, artificial turf,
plush/foam round tree crowns, toy house with a red gable roof and arched door).
- Rounded, soft, chunky forms. Bevel every box (no razor edges). Slight handmade wobble is fine, never realistic.
- Saturated, clean colours. Matte paint (roughness 0.8–0.9) + a few glossy bits (cake glaze, mirror, door knob: 0.2–0.35).
- No image textures on models (flat colours via materials); the Unity side adds textures only to walls/ceiling/grass.
- Rainbow paper fringe ORDER (llama, hands, mirror silhouette must match, top→bottom):
  M_FringePink FF4FA3, M_FringeOrange FF8A2B, M_FringeYellow FFD23F, M_FringeGreen 5ED16A, M_FringeBlue 3FB8F0, M_FringePurple 9B5DE5.
- Other shared colours: M_Main E8465B (roof red), M_Yellow F2B33D, M_Teal 3E8E86, M_Cream F1E4C8, M_Kraft C8A06A,
  M_Cardboard 9C7448, M_Ink 2B2420. New colours: register with `C.mat_hex("M_Name", "RRGGBB", rough)` (see common.py).
  Reuse the fringe names above verbatim when you need those colours.

## Pipeline
- Blender 4.5: `"C:/Program Files/Blender Foundation/Blender 4.5/blender.exe" --background --factory-startup --python ArtSource/blender/<script>.py`
- Do NOT use / touch the user's open Blender window. Do NOT edit `common.py` (import it; `C.ROOT` is the repo root).
- One script per asset group, rebuilds from an empty scene, ends with `C.export_fbx(root)`, `C.save_blend(name)`, a render
  via `C.finish_asset(...)` or `C.render_view(...)` into `ArtSource/renders/`, and `C.report(root)`.
- Metres, Z-up, FRONT faces Blender -Y (=Unity +Z). FBX goes to `Assets/_Game/Art/Models/<Name>.fbx`.
- Triangle budget: props ≤ 15k tris, house ≤ 40k, characters ≤ 25k.
- Verify each FBX with `ArtSource/blender/verify_fbx.py -- <Name>`.

## World layout (Unity metres, origin = player feet at spawn, +Z = where the player looks, +X = right)
- Pavilion 12 (X: -6..6) × 12 (Z: -6.5..5.5), ceiling 5 m. Walls/ceiling/grass are built in Unity (painted textures).
- House: door centre at (0, 0, -1.5), door faces +Z (toward the player's back). House body extends to Z ≈ -6.
- Big cake: (-2.4, 0, 3). Mom (day): (-1, 0, 4). Llama: (0.5, ~, 3), belly at fist height (~1.1 m).
- Tree trunk: (2, 0, 3), side branch reaches LEFT (-X) to x≈0.5 where the llama hangs.

## Asset contract
### House.fbx  (agent: house)
Root `House`, origin = floor level, centre of the door opening's threshold. Front (door side) faces -Y.
Exterior like ref 1: low, wide (≈5.2 m X), ≈4.6 m deep, eaves ≈2.6 m, ridge ≤ 4.3 m (must fit under 5 m ceiling),
bright red gable roof with thick rounded overhang, cream/brick-ish cartoon walls with wood trim, one small window,
tall arched door. Children:
- `Shell` (walls, roof, trim, window; inside faces are the bedroom walls — single room interior, floor included).
- `Door` (origin at the hinge, hinge on the door's LEFT edge seen from outside, i.e. at -X side; closed = rotation 0;
  Unity rotates it around local up). Door leaf ≈1.05 × 2.15 m arched top, rounded knob.
- `DoorLightPoint` empty just inside the door at 2.2 m (warm light spot).
- Interior (bedroom): from the doorway you see MIRROR on the LEFT wall, BED on the RIGHT, open space between for mom.
  Empties: `MirrorSpot` (on the left wall, facing into the room), `BedSpot` (bed centre on floor), `MomSpot`
  (floor, between them, facing the door), `SitSpot` (where the hero sits on the bed edge, facing the mirror side),
  `SideCamSpot` (a camera spot looking at SitSpot from the side, framing hero + mom), `CeilingLightPoint`.
  Interior floor = wood/carpet, walls = soft painted colour, low ceiling (≈2.5 m).
### Bed.fbx, Mirror.fbx, SmallCake.fbx  (agent: house)
- `Bed`: kid single bed, headboard, plump pillow, quilted blanket (pastel). Origin floor centre. ≈1.0 × 2.0 m.
- `Mirror`: tall standing/wall mirror with a chunky painted frame. Children `Frame`, `Glass` (a flat quad facing -Y, UVs 0..1 —
  Unity puts a blurred render texture on it). Origin bottom centre, glass ≈0.8 × 1.6 m.
- `SmallCake`: small round cake (≈0.28 m dia) on a plate, glossy pink glaze, ONE red candle child `Candle_Red`
  (origin at candle base) with empty `Flame` at the wick tip. Origin plate bottom centre.
### Pinata_Llama.fbx  (agent: llama+tree+cake)
Rainbow paper-fringe llama (refs: hanging llama, rainbow donkey under spotlight). Same hierarchy as the other piñatas
(see NOTES.md): origin = rope point (all geometry below Z=0), `Whole`, `Dmg1`, `Dmg2`, `Dmg3`, `Pieces/Piece_01..NN`,
`CandyPoint`. Body ≈0.85 long, ≈0.85 tall incl. neck/ears, fringe rows in the rainbow order, big googly eyes, pink ears.
Rope harness from the back up to the origin. Length from origin down to belly ≈0.5 m.
Also `Pinata_Llama_Scraps.fbx`: torn paper bits + empty body shell lying flat on the ground (ref 4), root origin on floor.
### Tree.fbx  (agent: llama+tree+cake)
Foam-toy tree: thick smooth trunk (brown, slight taper), ROUND puffy cluster crown (several overlapping spheres,
bright green, foam-dimpled look via geometry lumps). Trunk origin at floor centre. A thick side branch goes to -X and
ends ≈1.5 m from the trunk axis at height ≈2.35 m; empty `HangPoint` at the branch's underside at its tip.
Total height ≈4.4 m (must fit under 5 m ceiling), crown ≈3 m wide.
### BigCake.fbx, BigCandle.fbx  (agent: llama+tree+cake)
- `BigCake`: big round party cake standing on the grass, ≈1.5 m diameter, ≈0.9 m tall, 2 tiers, glossy glaze drips,
  sprinkles, piped cream border. Empties `CandleSlot_01..12` on the top surface in a ring (01 nearest the -X/front-left
  so candle order reads left→right from the spawn view), `BalloonTie` near the base. Origin floor centre.
- `BigCandle`: striped party candle ≈0.45 m tall, ≈0.06 m dia, origin at base, empty `Flame` at the wick tip.
  Children `Wax` (the stick) and `Wick`.
### Hands.fbx  (agent: characters)
First-person arms. Root `Hands` with `Arm_L`, `Arm_R` (origin at the elbow; forearm + clenched fist extend toward
Blender -Y = forward in Unity, fist ≈0.33 m from the elbow, knuckles facing -Y). Normal human skin (warm peach), short
sleeve cuff (light blue). Each arm has fringe stage children (hidden/shown by Unity): `Fringe1_L/R` (two paper scraps
stuck at the wrist), `Fringe2_L/R` (an even row of fringe around the wrist), `Fringe3_L/R` (fringe up the forearm and
covering the hand). Rainbow order.
### Hero_Sit.fbx, Hero_Mirror.fbx  (agent: characters)
- `Hero_Sit`: the hero (young adult, plain T-shirt/pants, cartoon, faceless-ish simple face) SITTING on a bed edge
  (seat height 0.45 m), origin at the floor under the seat, facing -Y. Fringe overlay children `FringeA`
  (wrists), `FringeB` (forearms+hands), `FringeC` (shoulders/stripes on the torso) — shown progressively by Unity.
- `Hero_Mirror`: the same person standing (≈1.75 m), FULLY covered in horizontal rainbow paper-fringe stripes
  (ref: person in a piñata costume), no readable face. Origin floor centre, facing -Y.
### Mom.fbx  (agent: characters)
Cute-but-off mom: tall (≈1.85 m), soft rounded cartoon proportions, dress + apron, hair bun, BIG fixed smile
(same smile always). Root `Mom` (origin feet), children `Body`, `Head` (origin at neck), `Arm_L`, `Arm_R`
(origin at the shoulder; rest pose = arms hanging down), so Unity can animate waving and holding the cake.
Empty `CakeHold` in front of the chest at ≈1.15 m (where SmallCake sits when she holds it).
### Textures (agent: textures) → `Assets/_Game/Art/Textures/`
- `Mural_Wall.png` 2048×1024: painted mural (kids' playroom): soft rolling green hills in the bottom ~40%, blue sky
  gradient, puffy white cartoon clouds, a couple of painted round trees far away; flat-ish paint with soft gradients,
  slight brush texture. Must tile horizontally (left edge == right edge).
- `Mural_Ceiling.png` 1024×1024 tileable: sky blue with soft cartoon clouds.
- `Turf_Albedo.png` 1024 tileable artificial grass (bright green, short fibres) + `Turf_Normal.png`.
- `Mural_Tree.png` 1024 RGBA: a painted round tree on transparent background (for the wall where the 3D tree will
  appear later), and `Rainbow_Arch` handled later.
