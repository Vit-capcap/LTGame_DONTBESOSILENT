Poly Molly — Count (recipe count · Poly Molly core 0.2.1)
hash sha256:4b6a4658b37dacb3395c8f23ea5ebb9e7cdb72d9ede88de98ddc5c703d791a47
size 1.5687 x 1.8232 x 0.5023 m (W x H x D) · 3352 triangles
units: 1 unit = 1 metre · +Y up · front +Z · pivot on the ground (y = 0)
receipt: count_mfngbx.pm.json records the recipe, settings, seed and a hash of them
license: Poly Molly Free License — free for commercial use, no credit required; do not resell the files or use them to train AI. https://polymolly.dev/license

Unity 6 (the exporter is tested with 6000.4, Built-in and URP)
  1. Unzip into your project's Assets/ folder (keeps PolyMolly/Editor and PolyMolly/count_mfngbx together).
  2. Unity imports count_mfngbx.fbx; PolyMolly/Editor/PolyMollyPostprocessor.cs then builds count_mfngbx.prefab next to it:
     the palette material (point filter, no mipmaps), 1 collider(s), 0 socket transform(s), 1 unit = 1 m.
  3. If the prefab is missing (scripts compiled after the model), use the menu Tools › Poly Molly › Rebuild prefabs.
  Rig: 25 bones, names Mixamo (prefix "mixamorig:"), T-pose bind. The postprocessor sets Rig › Animation Type = Humanoid with an avatar
     mapped from count_mfngbx.pm.json (25 of Unity's human bones) and imports the test clips (tpose, relaxed, idle, wave, walk, run, sit, carry, chop, drink, eat, sit_drink, sit_eat, sit_desk, drive_low, sit_low, idle_alt, hold_torch, hold_lantern, arms_folded, lean_rail, call_from_rail, tread_water, sit_alt, sit_talk, talk, phone_call, yes, no, hold_out, dance, interact, open_chest, drive, water, hit_chest, hit_head, pistol_idle, pistol_shoot, spell_start, spell_hold, spell_cast, spell_end). Humanoid clips (for example
     Mixamo "FBX for Unity, without skin") then play on it with no manual mapping.
