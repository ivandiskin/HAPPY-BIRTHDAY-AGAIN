# Art source notes

Work in progress. Pinata_Star done; the other assets follow.

- Scripts: `ArtSource/blender/` (`common.py` = palette, fringe, pieces, damage, export, render helpers; one script per asset).
- Run: `blender.exe --background --factory-startup --python ArtSource/blender/<script>.py`
- Front of every asset faces Blender -Y = Unity +Z (forward).
- FBX export patches a Blender exporter bug at runtime (bake_space_transform mis-converts grandchildren such as Pieces/Piece_01). See `_patch_fbx_bake_space_transform` in `common.py`.
