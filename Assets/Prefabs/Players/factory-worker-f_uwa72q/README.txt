Poly Molly — Factory worker (woman) (recipe factory-worker-f · Poly Molly core 0.2.1)
hash sha256:6afa0c68afeeca1f04fb01a06963320865f3a491e3e45ec8c445a9567d155014
size 1.3517 x 1.7405 x 0.4158 m (W x H x D) · 3192 triangles
units: 1 unit = 1 metre · +Y up · front +Z · pivot on the ground (y = 0)
receipt: factory-worker-f_uwa72q.pm.json records the recipe, settings, seed and a hash of them
license: Poly Molly Free License — free for commercial use, no credit required; do not resell the files or use them to train AI. https://polymolly.dev/license

Unity 6 (the exporter is tested with 6000.4, Built-in and URP)
  1. Unzip into your project's Assets/ folder (keeps PolyMolly/Editor and PolyMolly/factory-worker-f_uwa72q together).
  2. Unity imports factory-worker-f_uwa72q.fbx; PolyMolly/Editor/PolyMollyPostprocessor.cs then builds factory-worker-f_uwa72q.prefab next to it:
     the palette material (point filter, no mipmaps), 1 collider(s), 0 socket transform(s), 1 unit = 1 m.
  3. If the prefab is missing (scripts compiled after the model), use the menu Tools › Poly Molly › Rebuild prefabs.
  Rig: 25 bones, names Mixamo (prefix "mixamorig:"), T-pose bind. The postprocessor sets Rig › Animation Type = Humanoid with an avatar
     mapped from factory-worker-f_uwa72q.pm.json (25 of Unity's human bones) and imports the test clips (tpose, relaxed, idle, wave, walk, run, sit, carry, chop, drink, eat, sit_drink, sit_eat, sit_desk, drive_low, sit_low, idle_alt, crouch, hold_torch, hold_lantern, arms_folded, lean_rail, call_from_rail, walk_alt, walk_formal, jog, sprint, crouch_walk, jump_start, jump_air, jump_land, roll, climb_up, slide_start, slide, slide_exit, leap_start, leap_air, leap_land, swim, tread_water, sit_down, sit_alt, sit_talk, stand_up, get_up, talk, phone_call, yes, no, hold_out, dance, interact, pick_up, push, open_chest, fix, drive, carry_alt, chop_tree, harvest, plant, water, punch_jab, punch_cross, hook, hook_recover, hit_chest, hit_head, knockback, death, throw, sword_idle, sword_attack, sword_block, sword_dash, sword_a, sword_a_recover, sword_b, sword_b_recover, sword_c, sword_combo, sword_heavy_combo, shield_idle, shield_break, shield_dash, shield_bash, pistol_idle, pistol_shoot, pistol_reload, spell_start, spell_hold, spell_cast, spell_end, zombie_idle, zombie_walk, zombie_scratch). Humanoid clips (for example
     Mixamo "FBX for Unity, without skin") then play on it with no manual mapping.
