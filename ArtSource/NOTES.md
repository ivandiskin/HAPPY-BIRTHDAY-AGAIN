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

## Yard assets: llama, tree, big cake, candle (2026-12-21, see BRIEF_yard.md)
Scripts: `pinata_llama.py` (Pinata_Llama + Pinata_Llama_Scraps), `tree.py`, `bigcake.py` (BigCake + BigCandle). Blender 4.5.
Axis reminder: in Unity a child at Blender (x, y, z) sits at local (-x, z, -y). If the object is yawed 180° in the scene (front toward the spawn), that becomes (x, z, y).
New materials (via `C.mat_hex`): rainbow `M_FringePink/Orange/Yellow/Green/Blue/Purple` (brief hexes, rough 0.85); `M_TreeBrown` 9A5A32, `M_TreeGreen` 3CCB4E, `M_TreeGreenLight` 9BE642;
`M_CakePlate` FFF4E8 (0.35), `M_CakePink` FF9CC2 (0.7), `M_CakeMint` 8EE6CB (0.7), `M_GlazeWhite` FFF7EC (0.25), `M_GlazePink` FF5DAE (0.25), `M_Whip` FFF1DA (0.55), `M_CandleStripe` FF4FA3 (0.45), `M_CandleWhite` FFF6EC (0.45).
Tree, BigCake and the candle Wax are smooth shaded (sharp edges above 50–60°). The piñata and scraps stay flat shaded like the other piñatas.

| Asset | Origin | Size X×Y×Z (m) | Children | Tris |
|---|---|---|---|---|
| Pinata_Llama | rope point (all Z<0), head points +X, profile faces -Y | 0.81×0.43×0.87 (belly at z -0.56, hooves -0.87, ear tips -0.01) | Whole, Dmg1-3, Pieces/Piece_01..12, CandyPoint (-0.03, 0, -0.44) | Whole 6.7k, total 17.0k |
| Pinata_Llama_Scraps | floor centre | 1.69×1.43×0.19 | single mesh: torn body shell (fringe outside, cardboard inside), head+neck on its side, 2 legs, ~130 loose strips, crumples, shards | 6.0k |
| Tree | trunk foot centre on the floor | 3.07×2.19×4.42 | HangPoint (-1.5, 0, 2.35): under the tip of the -X branch | 12.3k |
| BigCake | floor centre | 1.51×1.51×0.90 | CandleSlot_01..12 (ring r 0.31, z 0.882; 01 at front-left (-0.299,-0.080), counter-clockwise seen from above: 01-06 across the front, 07-12 back across the rear), BalloonTie (-0.619, 0.357, 0.05) | 14.0k |
| BigCandle | base centre (root empty) | 0.064×0.064×0.455 | Wax (origin at the base, twisted pink/white spiral), Wick (origin 0.422), Flame (0.006, 0.001, 0.458) | 0.84k |

- Llama fringe rows sit on one global 2.6 cm height grid, so the rainbow stripes (pink→purple, top→bottom, repeating) continue across body, neck, head and legs. The muzzle is cream fringe, the ears pink with a cream inner patch, and the eyes are googly eyes with 4 ink lashes. The Dmg2 candies use the old palette materials (M_Main/M_Teal/M_Yellow).
- To make the candle red, swap `M_CandleStripe` to red on the Wax renderer.
- The preview of the cake with all 12 candles placed is `renders/BigCake_WithCandles.png` (render only, not exported).

## Characters: Hands, Hero_Sit, Hero_Mirror, Mom (2026-12-21, see BRIEF_yard.md)
Scripts: `hands.py`, `hero.py` (`-- sit mirror`), `mom.py`, shared helpers in `charkit.py` (character colours, smooth shading, ring fringe, paper scraps, perspective renders). Blender 4.5.
No armatures. Animated parts are separate child objects; rotate them around their origins. Unity local = (-x, z, -y) of the Blender coords below.
Character materials (via `C.mat_hex`, shared by all four): `M_Skin` F7CDAE (0.7), `M_SkinShade` E8A585, `M_Shirt` BFE0F5 (hero T-shirt and the FP sleeve cuff), `M_Pants` 4467B8, `M_Sock` F7F4EE, `M_HairHero` 5A3B2A,
`M_Dress` B9A5E8, `M_Apron` FFF4F7, `M_ApronFrill` FFB3CF, `M_HairMom` 9A5B3A, `M_Blush` FF8FA6, `M_EyeWhite` FFFFFF (0.35), `M_Mouth` 8E2238, `M_Teeth` FFFDF5 (0.4), `M_Lips` E9576F (0.5), `M_Shoe` 6B3A4A. The fringe uses the brief's rainbow `M_Fringe*`.
Skin, clothes and heads are smooth shaded (sharp edges above 55–70°). Fringe strips are flat shaded.

| Asset | Origin | Size X×Y×Z (m) | Children (Blender origin → Unity local) | Tris |
|---|---|---|---|---|
| Hands | midway between the elbows | 0.46×0.49×0.20 | `Arm_L` (0.17,0,0) → (-0.17,0,0), `Arm_R` (-0.17,0,0) → (0.17,0,0); origin = elbow. Each arm has `Fringe1_*`, `Fringe2_*`, `Fringe3_*` with the origin at the same elbow (local 0) | 6.7k (arm 2.1k, F1 34, F2 144, F3 1.1k per arm) |
| Hero_Sit | floor under the seat (seat top 0.45), faces -Y | 0.59×0.75×1.41 | `Body`, `FringeA` (wrist rings), `FringeB` (forearms + hands), `FringeC` (shoulder / upper-torso stripes), all with origin = root | 10.5k (Body 6.9k) |
| Hero_Mirror | floor centre, faces -Y | 0.71×0.33×1.77 | `Body` (M_Kraft base), `Fringe` (origin = root) | 12.3k |
| Mom | feet centre, faces -Y | 0.69×0.52×1.89 (bun top; head top 1.82) | `Body`; `Head` origin neck base (0,0,1.50) → (0,1.50,0); `Arm_L` shoulder (0.225,0,1.45) → (-0.225,1.45,0); `Arm_R` (-0.225,0,1.45) → (0.225,1.45,0); empty `CakeHold` (0,-0.32,1.15) → (0,1.15,0.32) | 17.5k (Head 8.3k, Body 6.0k, arms 1.6k each) |

- Hands: the forearm points along -Y, pitched 13° up, yawed 7° inward, palm rolled 22° inward. The fist reaches y -0.39 (≈0.37 from the elbow), with the knuckles facing -Y. The fringe stages are cumulative: F1 is two torn scraps (pink on top, yellow on the outer side), F2 is a two-row rainbow ring at the wrist, and F3 covers the forearm and hand in rainbow rows from the elbow to the fist. Arm_R is an exact mirror of Arm_L. The FP preview camera (`renders/Hands_FP_*.png`) sits at (0, +0.16, +0.27) from the root and looks forward, pitched 15° down, vFOV 60°.
- Hero_Sit: the hips are at z 0.535, the knees at (±0.10, -0.42, 0.535), the hands rest on the knees, the head centre is (0, 0, 1.258) and the feet reach y -0.61. The face has dot eyes with highlights, a button nose and a soft blush, with no mouth. The FringeC stripes are banded by height, so they read as horizontal stripes.
- Hero_Mirror: same body as the sitting hero (standing, A-pose about 10°, no shirt sleeves). Every part is fringed in height bands of 7.5 cm, pink→purple from the top of the head down, repeating. The head is fully fringed, so there is no face. Strips that would go below the floor are clamped to z 0.002.
- Mom: the arms hang straight down with a slight forward bend at the elbow. Hands are mittens, palms facing the thighs, wrists at about z 0.89. The face has oversized eyes with lashes, high arched brows, half-embedded round rosy cheeks, and a wide crescent smile with lip outline, an upper teeth row and ink tooth lines. The dress is pastel lavender with puff sleeves. The apron has a bib, a pink ruffle frill on the hem, sides and bib top, a pocket, and a bow at the back.

## House + bedroom props: House, Bed, Mirror, SmallCake (2026-12-21, see BRIEF_yard.md)
Scripts: `house.py` (House; `-- dressed` also renders a preview with Bed/Mirror/Mom/Hero_Sit/SmallCake FBX placed at the spots) and `bedroom.py` (`-- bed mirror smallcake`). `bedroom.py` imports the toolkit from `house.py`: bevel-modifier geo, `finalize()` (triangulate, smooth shading with sharp edges above 40°, area-weighted custom normals so flat faces stay flat and bevels read round), and perspective/EEVEE preview renders.
These four FBX files carry custom normals. Export goes through `house.patch_export()`, which turns `common.apply_transforms` into a no-op, because it would clear the rotation of the facing empties. Nothing in these assets is rotated except the empties.
Unity local = (-x, z, -y) of the Blender coords. Empty yaw: Unity Y rotation = -(Blender Z rotation). An empty's Blender -Y axis = its Unity forward.

| Asset | Origin | Size X×Y×Z (m) | Children (Blender → Unity local) | Tris |
|---|---|---|---|---|
| House | floor, centre of the door threshold (middle of the 15 cm front wall), front -Y | 5.93×4.97×4.25 (walls 4.9×3.9, roof overhang 0.36 side / 0.42 front; doormat reaches y -0.76) | `Shell`, `Door` hinge (-0.525,0,0) → (0.525,0,0); empties below | 31.5k (Shell 29.4k, Door 2.2k) |
| Bed | floor centre, foot toward -Y (headboard +Y) | 1.07×2.04×1.20 (mattress top 0.45, quilt top ≈0.51) | single mesh | 5.9k |
| Mirror | bottom centre (root empty), faces -Y | 1.07×0.28×2.18 (feet reach y -0.22, back y +0.06) | `Frame`; `Glass` origin at the glass centre (0,-0.012,1.04) → (0,1.04,0.012), 0.8×1.6 quad, UVMap 0..1 (u left→right seen from the front, v bottom→top) | 6.2k |
| SmallCake | plate bottom centre | 0.37×0.37×0.26 | `Candle_Red` base (0,0,0.140) → (0,0.140,0) > empty `Flame` (0,0,0.268) | 5.7k |

House empties (Blender loc, yaw → Unity loc, yaw):
- `DoorLightPoint` (0, 0.42, 2.2) → (0, 2.2, -0.42)
- `MirrorSpot` (-2.16, 2.95, 0.012), yaw 90 → (2.16, 0.012, -2.95), yaw -90 (on the left wall when you enter, faces into the room)
- `BedSpot` (1.72, 2.625, 0.012), yaw 0 → (-1.72, 0.012, -2.625), yaw 0 (bed against the right wall, headboard against the back wall)
- `MomSpot` (0.05, 2.45, 0.012), yaw 0 → (-0.05, 0.012, -2.45), faces the door
- `SitSpot` (1.32, 2.45, 0.012), yaw -90 → (-1.32, 0.012, -2.45), yaw +90 (room-side edge of the bed, faces the mirror)
- `SideCamSpot` (0.72, 0.30, 1.25), looking at (0.68, 2.45, 1.0) → (-0.72, 1.25, -0.30), Unity euler ≈ (6.6, 178.9, 0). Frames mom (with cake), the sitting hero and the mirror edge (`renders/House_Dressed_SideCam.png`, vFOV 60)
- `CeilingLightPoint` (0, 1.875, 2.3) → (0, 2.3, -1.875), under the glowing ceiling dome

- Interior: 4.6 (x) × 3.6 (y) clear, flat ceiling at 2.5. The floor surface is at z 0.012, 1.2 cm above the Unity turf plane to avoid z-fighting, so the spots sit at 0.012. The threshold board top is at 1.6 cm. The door opening is 1.09 × 2.17 (arched), and the leaf is 1.05 × 2.13 (z 0.02–2.15) × 0.06.
- The door opens inward with Unity yaw -90…-100 and outward with +90…+100. When it opens inward, the open leaf hides the mirror from the threshold, so the dressed preview opens it outward.
- Materials (via `C.mat_hex`): exterior `M_WallCream` FBE8C6, `M_Brick` EDAA80, `M_BaseBrick` C9785A, `M_Wood` A9663B, `M_DoorWood` CF8A4E, `M_KnobGold` F5C445 (0.3), `M_Main` (roof slabs + ridge), `M_RoofTile` EF586B (pillow shingles), `M_WindowGlass` A9DDF6 (0.2), `M_TrimWhite` FFF7EA, `M_Teal` (flower box). Interior: `M_Wallpaper` F7CDD7 + `M_WallStripe` FDE7ED, `M_Wainscot` BDE6D3, `M_FloorA/B/C` DDA267/CB8E55/E6B57F, `M_Ceiling` FFF6EA, `M_LampGlow` FFF1C4 (emission FFE7A0), `M_RugPink` F6A3C2, `M_RugYellow` FCE08E, plus `M_Cream`, `M_Ink`, and `M_FringePink/Orange/Yellow/Green` for the heart, flowers and doormat.
- Bed: `M_BedFrame` 94CDEB, `M_Mattress` FDFBF5, `M_Pillow` FFFAF0, `M_QuiltBase` F28FB8, `M_QuiltPink/Lilac/Mint/Yellow`, `M_Cream`, and `M_FringeYellow` (finials, star) / `M_FringePink` (heart). Mirror: `M_Cream` frame, `M_BeadPink/Yellow/Blue/Mint`, `M_FringePink` heart crest, `M_MirrorGlass` CFE6F0 (0.1, to be replaced by the render texture). SmallCake: `M_Plate` FFFDF8 (0.35), `M_CakeCream` FFE6EE, `M_GlazePink` FF7EB0 (0.25), `M_CandleRed` E8313A (0.35), `M_Cream` piping, `M_Fringe*` sprinkles, `M_Ink` wick.
- Renders: `House.png` (ortho), `House_Front/ThreeQuarter/Back/SpawnView/Doorway/InsideToDoor/InsideLeft.png` (Workbench), `House_Eevee*.png` (EEVEE look preview), `House_Dressed_*.png`, `Bed.png`, `Mirror.png`, `SmallCake.png`.
- `verify_fbx.py` still has the old hard-coded `G:/Projects/...` ROOT. For this check I ran a copy with the repo path.
