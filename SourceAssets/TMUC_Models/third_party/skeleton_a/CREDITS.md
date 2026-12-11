# Skeleton model

- Asset: "LowPoly Rigged Skeleton (With IK) (.blend)"
- Source: https://opengameart.org/content/lowpoly-rigged-skeleton-with-ik-blend
- Uploaded by: zisongbr (OpenGameArt), 2018-07-07
- Copyright / attribution notice on the page: AstroDev; Fernando Ferreira
- License: CC0 1.0 (public domain dedication), no attribution required. Credited here anyway.
- Downloaded: 2026-10-29, `download/Skeleton_a.zip` (229,794 bytes), extracted to `extracted/`.

Used by `tools/build_pool_hall.py` (level 3, chair 2): the mesh and armature are read through Blender's
library loader (no scripts in the file are run; the file contains none), posed seated, scaled to a
child (about 1.3 m), and baked to a static mesh. Eye and nose sockets are added by the build script.
