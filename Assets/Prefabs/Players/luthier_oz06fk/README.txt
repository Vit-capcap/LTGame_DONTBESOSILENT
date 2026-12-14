Poly Molly — Luthier (recipe luthier · Poly Molly core 0.2.1)
hash sha256:3ff5d263a460af9b6aa3f18a54a7a7faa85c09e360e2df6c3fb7c0444e922f74
size 1.4927 x 1.7142 x 0.2954 m (W x H x D) · 3280 triangles
units: 1 unit = 1 metre · +Y up · front +Z · pivot on the ground (y = 0)
receipt: luthier_oz06fk.pm.json records the recipe, settings, seed and a hash of them
license: Poly Molly Free License — free for commercial use, no credit required; do not resell the files or use them to train AI. https://polymolly.dev/license

Unity 6 (the exporter is tested with 6000.4, Built-in and URP)
  1. Unzip into your project's Assets/ folder (keeps PolyMolly/Editor and PolyMolly/luthier_oz06fk together).
  2. Unity imports luthier_oz06fk.fbx; PolyMolly/Editor/PolyMollyPostprocessor.cs then builds luthier_oz06fk.prefab next to it:
     the palette material (point filter, no mipmaps), 1 collider(s), 0 socket transform(s), 1 unit = 1 m.
  3. If the prefab is missing (scripts compiled after the model), use the menu Tools › Poly Molly › Rebuild prefabs.
  Rig: 25 bones, names Mixamo (prefix "mixamorig:"), T-pose bind. The postprocessor sets Rig › Animation Type = Humanoid with an avatar
     mapped from luthier_oz06fk.pm.json (25 of Unity's human bones) and imports the test clips (tpose, relaxed, idle, wave, walk, run, sit, carry, chop, drink, eat, sit_drink, sit_eat, sit_desk, drive_low, sit_low, idle_alt, hold_torch, hold_lantern, arms_folded, lean_rail, call_from_rail, walk_alt, walk_formal, jump_air, swim, tread_water, sit_alt, sit_talk, talk, phone_call, yes, no, hold_out, interact, pick_up, drive, carry_alt, chop_tree, water, punch_jab, hit_chest, hit_head, sword_idle, shield_idle, shield_break, shield_bash, pistol_idle, pistol_shoot, spell_start, spell_hold, spell_cast, spell_end, zombie_idle). Humanoid clips (for example
     Mixamo "FBX for Unity, without skin") then play on it with no manual mapping.
