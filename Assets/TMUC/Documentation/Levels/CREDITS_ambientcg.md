# PBR textures (ambientCG)

All from https://ambientcg.com, licensed **CC0 1.0** (public domain). Downloaded 2026-11-01 as 1K-JPG zips
into `<id>/download/`, extracted to `<id>/extracted/`. Only the JPG maps (Color, NormalGL, Roughness,
Metalness) are used by `tools/build_pool_hall.py`; the .blend / .usdc / .mtlx files in the zips are not opened.

| Asset | Page | Used for | Scale in the scene |
|---|---|---|---|
| Tiles133A | https://ambientcg.com/view?id=Tiles133A | pool basin mosaic, tinted blue | 12.5 cm tiles (1.25 m per repeat) |
| Tiles107 | https://ambientcg.com/view?id=Tiles107 | wall tiles (white and blue bands), deck floor, coping | 15 cm wall / 30 cm floor tiles |
| PaintedPlaster017 | https://ambientcg.com/view?id=PaintedPlaster017 | upper walls and ceiling, brightened | 2.5 m per repeat |
| Metal012 | https://ambientcg.com/view?id=Metal012 | ladders, rails, frames, duct fittings | 0.5 m per repeat |
| Tiles069 | https://ambientcg.com/view?id=Tiles069 | downloaded, **not used** (hexagon pattern too busy) | — |

Added 2026-11-12 (user approved), same license and layout. For the first four, `tools/make_pbr_detail.py`
writes a grey `<id>_1K-JPG_ColorN.jpg` (average 0.92) that `build_pool_hall.mat()` multiplies by each
material's colour; their .blend/.tres files were skipped when unzipping.

| Asset | Page | Used for | Scale in the scene |
|---|---|---|---|
| Plastic018B | https://ambientcg.com/view?id=Plastic018B | worn plastic: chairs, lifeguard chair, crates, dark/white plastic parts, corridor bucket | 0.6 m per repeat |
| Plastic010 | https://ambientcg.com/view?id=Plastic010 | newer plastic: kickboards, swim ring, lane-rope floats, duck, goggles, bottles | 0.5 m per repeat |
| Metal016 | https://ambientcg.com/view?id=Metal016 | painted steel: equipment cabinet, doors, window frames, corridor lockers | 0.8 m per repeat |
| Fabric019 | https://ambientcg.com/view?id=Fabric019 | towels, mop head | 0.3 m per repeat |
| Wood026 | https://ambientcg.com/view?id=Wood026 | corridor bench (its own colour, not tinted) | 1 m per repeat |
