# Art source notes — Happy Birthday Again

All 28 assets are built, exported and rendered.

## Pipeline
- Blender 5.3.1, headless: `blender.exe --background --factory-startup --python ArtSource/blender/<script>.py [-- names]`
- `common.py`: palette materials, geometry helpers, crepe fringe, Voronoi-style piece cutting, damage overlays, export, renders.
- Scripts (each one rebuilds its assets from an empty scene):
  `pinata_star.py`, `pinata_donkey.py`, `pinata_fish.py`, `pinata_cactus.py`, `pinata_cakemonster.py`,
  `bats.py` (`-- stick baseball chicken`), `cake.py`, `candies.py` (`-- wrapped lollipop round stick`), `guest.py`,
  `furniture.py` (`-- table chair shelf lamp sofa`), `decor.py` (`-- card garland balloon balloondeflated pictureframe giftbox partyhorn candybag partyhat`).
- `verify_fbx.py -- <Name> ...` re-imports FBX files and prints the hierarchy, bounds, materials and any non-triangle polygons.
- Outputs: `.blend` in `ArtSource/blend/`, contact-sheet renders in `ArtSource/renders/<Asset>.png`, stats in `ArtSource/stats/<Asset>.txt`, FBX in `Assets/_Game/Art/Models/`.
- Materials: only the 7 palette materials (M_Main, M_Yellow, M_Teal, M_Cream, M_Kraft, M_Cardboard, M_Ink). Principled BSDF, roughness 0.85.

## Conventions
- Metres, Z-up in Blender. Exported with the requested FBX settings (bake_space_transform, -Z forward, Y up), so the root has no rotation in Unity.
- **Front = Blender -Y = Unity +Z (transform.forward).**
  - Donkey and Fish: the side profile faces front. The head/mouth points along Blender +X, which becomes Unity local -X. Seen from the front, the head is on the viewer's right, the same as in the renders.
  - Card: the clean front panel faces -Y. Guest: faces -Y; the character's right arm (ArmR) is at -X.
- All meshes are fully triangulated at export, and degenerate faces are removed (Unity was discarding self-intersecting quads on piece rims).
- Exporter fix: Blender's FBX exporter with `bake_space_transform=True` writes wrong local transforms for grandchildren (Pieces/Piece_XX, Candle_N/Flame_N, Head/Hat, ArmR/Wand). `common._patch_fbx_bake_space_transform()` patches this while the script runs. The Blender install itself is not changed. Checked by re-importing the FBX files.

## Piñatas (origin = rope point; all geometry has Z < 0)
Hierarchy: `Pinata_<ID>` > `Whole`, `Dmg1` (crumpled patches), `Dmg2` (torn holes with cardboard edges + candies), `Dmg3` (torn flaps / dangling part + torn fringe tufts), `Pieces` > `Piece_01..NN` (shells: outer colours, M_Cardboard inside and on the rims, origin at each piece's centre, fringe split between pieces), `CandyPoint`.

| Asset | Size X×Y×Z (m) | Whole tris | Total tris | Pieces | Notes |
|---|---|---|---|---|---|
| Pinata_Star | 0.49×0.31×0.65 | 2.6k | 8.0k | 10 | puffy 5-point star, 0.45 across; streamers hang from the lower tips (included in height) |
| Pinata_Donkey | 0.93×0.44×0.81 | 6.4k | 16.4k | 12 | body ~0.82 long + tail streamers; twine harness up to the rope point |
| Pinata_Fish | 0.98×0.80×0.84 | 9.4k | 24.1k | 14 | puffer with paper spikes, yellow lips, teal fan tail |
| Pinata_Cactus | 0.86×0.65×0.93 | 9.8k | 24.1k | 12 | saguaro with both arms up, sombrero (0.64 brim) with pompoms, pot |
| Pinata_CakeMonster | 1.70×1.66×1.38 | 16.6k | 39.0k | 15 | 3 tiers (1.44 body width, ~1.52 with frosting), giant candles; width includes drips and Dmg tufts |

## Other assets (origin; size X×Y×Z m; tris)
- Bat_Stick: origin at the grip, extends +Z; 0.12×0.07×0.76; 710
- Bat_Baseball: origin at the grip, extends +Z; 0.09×0.07×0.81; 838 (marker doodles on the -Y side)
- Bat_Chicken: origin at the grip (legs), body extends +Z; 0.16×0.16×0.67; 1036
- Cake: origin at the bottom centre; 0.38×0.37×0.27 (with candles); 3.8k; children `Candle_1..5` (origin at the candle base) > `Flame_1..5` (empty at the wick tip)
- Candy_Wrapped 0.071×0.031×0.030 / Candy_Lollipop 0.048×0.015×0.074 / Candy_Round 0.05 dia / Candy_Stick 0.02×0.02×0.064; origin at the centre; 280–670 tris
- Guest: root empty at the feet; 0.55×0.43×1.34 (1.14 without hat); 2.1k; `Body` (origin at the feet), `Head` (origin at the neck) > `Hat`, `ArmR` (origin at the shoulder) > `Wand` (origin at the grip)
- Table: origin floor centre; 1.20×0.70×0.75; 602; leg (+X,+Y) is 2.4 cm short with a folded-cardboard shim
- Chair: 0.45×0.42×0.92; 504
- Shelf: origin floor centre; 1.04×0.30×1.13; 522; `Slot_1,2` on shelf 1 (z 0.42), `Slot_3,4` on shelf 2 (z 0.77), `Slot_5` on top (z 1.13)
- Lamp: origin base centre; 0.20×0.42×0.45; 716; shade opens downward and toward -Y; `LightPoint` inside the shade under the bulb
- Sofa: 1.83×0.83×0.88; 2.8k
- Card: origin bottom centre; 0.20×0.10×0.14 tent; 74; front panel plain cream with a thin pink border (text area), doodles on the back
- Garland: origin at the left end, runs +X 3.0 m, sags 0.16 m (right end 3 cm higher); 394
- Balloon: root empty at the string's bottom end; `BalloonBody` (origin at the body centre, knot at z 0.58, top at 0.91) + `String` (origin at the knot); 994
- BalloonDeflated: origin on the floor; 0.45×0.26×0.09; 434; lying flat with a sad marker face
- PictureFrame: origin at the back centre (wall side), front -Y; 0.41×0.03×0.51; 380; child `Portrait` (drawing on the paper, origin on the paper plane)
- GiftBox: origin bottom centre; 0.26×0.25×0.26; 856
- PartyHorn: origin at the mouthpiece, horn extends -Y 0.28; 404
- CandyBag: origin bottom centre; bag 0.17×0.12×0.20, 0.30 with the lollipop; 2.7k
- PartyHat: origin base centre; cone 0.19 tall (0.22 with pompom), elastic hangs 0.10 below; 376

## Known issues / notes
- Damage overlays sit on top of the intact Whole (they don't cut it). For Dmg3, the "dangling limb" is a torn chunk hanging beside the limb (Fish tail lobe, Cactus arm tip); on Star, Donkey and CakeMonster it is torn flaps.
- Pieces are surface shells about 1.2–1.6 cm thick. Rims are open along the cut lines of overlapping body parts (e.g. the donkey's leg/body junction), so they are "closed-ish".
- The Fringe is single-sided (facing outward). Streamers, tufts and flags are double-sided geometry.
- Total tris per piñata counts Whole + Dmg + Pieces. CakeMonster is ~39k in total (Whole 16.6k).
- The renders use Workbench flat studio lighting, so colours look dustier than in Unity.
