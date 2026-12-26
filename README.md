# Echo Portals

> **AI-assisted:** built with help from AI coding tools.

**Two portals for your VRChat avatar that you place with your own hands. Reach into the blue one and you come out of the orange one.** Free and open source (MIT).

## New in v0.2.17

If you see the inside of your muzzle in **Clone view**, you can now [move the camera up and forward](#adjust-the-clone-view-camera)
in the Planner. Start with **5 cm up, 10 cm forward** and fine-tune it for your avatar. The camera stays at the eyes
until you change it. Existing Clone view installs can use this as soon as you update.

## New in v0.2.16

For outfits attached with VRCFury's Armature Link. Tested in Unity, not in VRChat yet.

- Two outfits with the same extra bone name (such as `Skirt_1`), or an outfit bone named like another bone of your avatar: the copy
  now shows them in the right place and size.
- Outfits whose armature is scaled 100 times larger or smaller than yours have the right size on the copy.

Avatars with the problem need Remove, then Install once. The others build as before.

## New in v0.2.15

Tested in Unity, not in VRChat yet.

- **Avatar Optimizer (AAO)** no longer stops the upload with *Trace And Optimize* on its default settings.
- Clothes also go through with an SPS toy on the same outfit when the outfit's bones have extra text in their names
  (`Hips_Jacket`, VRCFury Armature Link). Avatars with the problem need Remove, then Install once.
- Ctrl+Z after Install no longer breaks the portal. Hands without a little finger can be used.
- Remove keeps other materials you put on later (installed with v0.2.11 or newer), but not edits to Echo's own copies.
- The play-mode check no longer lists most SPS toys as missing portal copies.

## New in v0.2.14

Clothes now go through the portal when an SPS toy hangs on the same outfit's own hips, or on another main bone such as the chest.
Before, those clothes counted as part of the toy and stayed behind. This covers outfits attached with Modular Avatar or VRCFury's
Armature Link. Avatars with the problem need Remove, then Install once. Tested in Unity, not in VRChat yet.

## New in v0.2.13

Fixes for combinations we went looking for ourselves. Tested in Unity, not in VRChat yet.

**On your next build**

- Outfits you leave out of the upload (tagged EditorOnly, or with VRCFury's Delete During Upload) no longer stay on the copy.
- The upload no longer stops when the first animated VRCFury toggle on your avatar is set to Quest only.
- Toggles that resize a bone of a Modular Avatar outfit also work on the copy, and wings, ears or tails with their own Animator
  move there too. This takes extra constraints. Close to VRChat's limit, or with rigid parts ticked in the Planner, Echo leaves
  these parts as they were and warns you.
- Installed with v0.2.11 or newer: a deleted outfit no longer stays on the copy while an Echo Easy clone still wears it.

**When you install or add something**

- Full portaling added while an outfit is hidden: the outfit no longer goes missing on you when you show it again. If you already
  have this, turn full portaling off and on again once in the Planner (Apply each time). If you installed Echo Portals with v0.2.10
  or older, use Remove, then Install once instead, and then turn full portaling on.
- The portals no longer start at half size when the avatar's first animated toggle was made with an old VRCFury version. If yours
  do, move the Size slider, or remove and install again.

## New in v0.2.12

One fix for avatars with SPS and Echo Easy clones on VRCFury 1.1542 or older. It affects you if you added the clones after
Echo Portals, or if you installed Echo Portals with v0.2.9 or older. The upload no longer stops, and a clone's toy no longer
shows up a second time at the orange exit. Build and upload again; you don't need to reinstall.
Tested in Unity, not in VRChat yet.

Did you add clones after Echo Portals and then turn on full portaling with v0.2.11 or older? Turn it off and on again once in
the Planner (Apply each time). This removes unused copies of the clones.

## New in v0.2.11

Twelve fixes for avatars you change after installing Echo Portals. Tested in Unity, not in VRChat yet.

**On your next build**

- Modular Avatar Material Swap can use a part's original material again. Echo leaves a slot alone if a Material Setter also controls it, a target is missing or the match is unclear. Unlock the Poiyomi materials you swap to.
- If you move an outfit folder, Size and Full portaling can follow the part. Its old path must be gone and its name must still identify just one part.
- On new installs the copy follows clothes you switch on or off in Unity, including their parent folders. Animations and changes you made on the copy still take priority.
- Deleted a jacket? On new installs Echo hides its old copy at build time when it can tell the jacket is gone. It warns you about uncertain matches. On older installs it warns you and keeps the copy.

**In the Unity Editor**

- Edited a portal material on your avatar? Use **Tools > Echo Portals > Refresh portal copies**. Pick the slots and click **Refresh**. This makes new exit materials, including the clone's exit. Undo puts the old assignments back. The new files stay.
- You can change the exits, clone or full portaling on a duplicate without rewriting the other avatar's clips or swap controllers. A change to a base prefab still affects its instances.
- Remove checks for a portal rig and tells you about missing originals before you continue. See [Remove](#remove) for recovery.
- Planner estimates how many synced bits the avatar and Echo use. It says **at least** when it can't count everything.

**When you install**

- Two avatars with the same name get separate install records. You can rename either avatar later.
- Echo makes fresh copies of VRCFury Full Controllers with material swaps. Changes to the original animations carry over when you install again.
- Each install gets its own swap materials, even if another avatar uses the same originals.
- A shirt can go through the portal even when an SPS plug shares its folder. Echo checks which meshes and bones belong to the plug.

### Changed your outfit?

Open **Tools > Echo Portals > Planner (what fits, what it costs)** and click **Check outfit changes**.
It lists added and missing parts and changed meshes. For these changes, clothes skipped beside an SPS plug,
or edits to the original materials or menu swaps, follow [Remove + Install](#remove--install).
Refresh only copies the materials currently on the wearer. It doesn't rebuild meshes or menu animations.
Older installs need Remove + Install to get an install ID and to remember which clothes were on at install.

### Earlier versions

**New in v0.2.10**: four fixes for avatars that also have Echo Easy clones ([known limits](#known-limits)). **New in v0.2.9**: with SPS 3 (VRCFury 1.1543 and newer) avatars build again when the plug is part of a Poiyomi body, and the plug bends at the orange exit too. Outfits with both a Modular Avatar Mesh Cutter and a Bone Proxy no longer stretch on the copy. When Echo stops an upload, a window now says why and what to do. Several SPS problems with toys and sockets are fixed ([known limits](#known-limits)), and the portal copy has the right size when your avatar's *Armature* object is scaled. Tested in Unity, not in VRChat yet. **New in v0.2.8**: helmets, weapons and other parts outside your avatar's main skeleton follow on the portal copy, you can send rigid parts such as glasses, horns or a rifle magazine through the portal, and skinned parts without bones no longer disappear from you (with rare exceptions that the build log names). All of this was tested in Unity, not in VRChat yet. **New in v0.2.6**: Poiyomi gets Echo's own portal cut instead of Poiyomi's Dissolve, so your own Dissolve effects keep working and Echo no longer changes your materials' render mode or draw order; the portal copy also follows skeleton changes made by build tools such as Marshmallow PB, and outfits attached by Modular Avatar with renamed, extra or fitted bones. It also fixes the blue portal not cutting your own body and the portal not switching off on some avatars with SPS. Works with Poiyomi and lilToon (with a cyan edge glow on the cut), including avatars that mix both, outfits, hair and ears attached by Modular Avatar, and SPS. See [Which version should I use?](#which-version-should-i-use) and [what has been tested](https://github.com/NexRushVr/echo-portals/blob/main/STATUS.md). Coming from v0.2.4 or older? Read [Updating from 0.2.5 or older](#updating-from-025-or-older) first.
This is still an early prototype. Back up your project before you install.

![The two rings with their in/out arrows and level gauges](https://raw.githubusercontent.com/NexRushVr/echo-portals/main/docs/rings.png)

**Going back to an older version?** [Remove Echo Portals with v0.2.11 or newer first](#going-back-to-an-older-version). Older versions may miss the install record or restore another avatar's materials.

## What it does

- **Place the rings with your hands.** Turn on *Place A* and the blue ring rides just in front of your right palm; turn it
  off and the ring stays where it is in the world. *Place B* does the same for the orange ring with your left hand.
  Walls, floor, ceiling, any angle. The *Reach* slider pushes the ring up to 5 m out from your hand while you place it.
- **Reach through.** Whatever goes into the blue ring comes out of the orange one. Only what's inside the ring is cut,
  so your other arm right next to it stays normal.
- **Your whole outfit comes along.** Clothing that's switched off by default is set up too, so it still works
  when you switch it on later.
- **Your face comes through.** Face tracking, talking and blinking carry over to the side that comes out, and menu
  changes (like hair colour) follow along.
- **Swap direction** turns blue and orange around, so you can go through the other way without placing them again.
- **See-through window** (only you see it): look into one ring and you see out of the other.
- **Clone view** (only you see it, off by default): put your head through the blue ring and you see through the
  eyes of the copy that comes out of the orange one. It's a flat picture in front of your eyes (no 3D depth in VR).
  If you see the inside of your muzzle, [adjust the Clone view camera](#adjust-the-clone-view-camera).
- **Setup helpers:** an arrow in each ring shows the way in and the way out, and a level gauge on each ring turns green
  when it's straight.
- **Size** sets the ring radius from 15 cm to 1.2 m at scale 1 (default 30 cm). The rings and cut scale with your avatar.
- **SPS through the portal** (if your avatar has VRCFury SPS sockets or plugs): once a socket, or the base of a plug, goes into the
  blue ring, it moves over to the copy as a whole, so other people's toys (and your own, through the portal) work with
  it there. With SPS 2 (VRCFury before 1.1543) the copy counts as a separate SPS player, like a second avatar.
  A plug that is part of your body mesh is cut at the ring instead, like the rest of you.
- **More orange exits** (*Tools > Echo Portals > Add another orange exit*, up to 4): whatever goes into blue comes out
  of every orange ring. Each extra exit has its own *Exit* toggle (off by default) and *Place* toggle.
- **A clone with its own portals** (*Tools > Echo Portals > Add a clone with its own portals*): a copy of you that
  stands where you put it and does what you do, with its own blue and orange ring.
- **Full portaling, the way back too** (*Tools > Echo Portals > Add full portaling (the way back too)*): with the
  *Full portaling* toggle on, push a hand, your head or your whole body into the orange ring and it comes out of the
  blue one. One ring works at a time: while you're in the orange ring, it wins. Only on you, not on the clone.
- **Planner** (*Tools > Echo Portals > Planner (what fits, what it costs)*) shows your exits, clone and full portaling.
  It estimates constraints, contacts, body copies and synced bits. Above 256 bits VRCFury can compress the settings
  with a small sync delay. If compression is off or the settings still don't fit, the upload stops.
  Check the cost before you click **Apply**. Echo asks before removing parts. Layout changes can't be undone, so save the scene first.
  You can also check outfit changes and refresh portal copies here. On an inherited prefab, edit the layout on the base prefab.
- **Menu:** Portal On, Place A, Place B, Reach, Size, Swap direction, Upright (keep the rings standing straight), Window,
  Arrows (show or hide the in/out arrows), Clone view; Exit 2..4 and Place B2..B4 if added; Clone 1 (Clone on, Place
  clone, Place its blue, Place its orange) if added; Full portaling if added.

## Which version should I use?

Find your setup. "Works" means it passed our tests in Unity. In VRChat itself, only the Marshmallow PB fix has been tested
so far.

| Your avatar | v0.2.4 | v0.2.6 and newer |
|---|---|---|
| Outfit attached with Modular Avatar whose bones are renamed (prefix or suffix) | broken: the outfit stretches on the copy | works |
| Outfit attached with Modular Avatar that has extra bones of its own | can sit far off on the copy, mostly when an extra bone shares a name with one of your avatar's bones | works (if an extra bone shares a name with one of your avatar's bones: after Remove + Install) |
| Outfit attached with Modular Avatar whose bones were moved or scaled to fit | slightly off (about 2 cm) on the copy | works after Remove + Install |
| Marshmallow PB | broken: the copy's breasts fold into its chest | works |
| SPS, with write defaults on | broken: Echo's menu toggles, and sometimes your own, don't turn off | works |
| Write defaults mixed on and off | broken: Echo's menu toggles don't turn off | works in the setups we tested; if Echo warns about toggles it can't cover, follow the warning |
| Poiyomi with your own Dissolve animations (fades, wipes) | broken: they stop working | works |
| Blue ring cutting your own body after Portal Off and On | broken on some avatars | works |
| Avatar scaled in Unity (height changes in VRChat are probably affected too, not confirmed) | the cut can miss the ring | v0.2.6: the cut can miss the ring. **v0.2.7 and newer: works in our Unity tests** |
| Helmets, weapons and other parts outside the avatar's main skeleton | can show up at the ring instead of on the copy | v0.2.6 and v0.2.7: same problem. **v0.2.8: works in our Unity tests** |
| Skinned parts without bones (rare) | disappear from you | v0.2.6 and v0.2.7: same problem. **v0.2.8: they stay on you** (rare exceptions are named in the build log) |
| Outfit with both a Modular Avatar Mesh Cutter and a Bone Proxy | can stretch from the ring to the copy | v0.2.6 to v0.2.8: same problem. **v0.2.9: works in our Unity tests** |
| Modular Avatar Scale Adjuster | the copy can be a few cm off there | v0.2.6 to v0.2.8: same problem. **v0.2.9: works in our Unity tests** |
| Avatar whose *Armature* object has a scale other than 1 (fixed, the same on all axes) | the copy comes out in the wrong size | v0.2.6 to v0.2.8: same problem. **v0.2.9: works in our Unity tests** |

We repeated some of these tests on v0.2.7 and v0.2.8;
[STATUS.md](https://github.com/NexRushVr/echo-portals/blob/main/STATUS.md) has the details.

### Remove + Install

1. Back up your project. Note the exits, placement, menu defaults and rigid parts you use. Save your edits to generated
   materials, controllers and clips separately. Move anything you added under *Portal* out of it before Remove.
2. Only for installs made before v0.2.11, give the avatar its original name so Remove can find the record.
3. Select the avatar and choose *Tools > Echo Portals > Remove from selected avatar*. Check the restored settings.
   Put back any changes you want to keep on your meshes, materials and original Full Controllers.
4. Choose *Install on selected avatar*. Add your extra exits, clone and full portaling again. Tick your rigid parts again.
   Redo placement and menu changes. Test the outfit in Play Mode.

On fitted outfits this can add many constraints: one shirt in our test added about 230 per body copy. An avatar with
extra exits or the clone could go over VRChat's limit of 2,000. The build then stops and says so; remove an extra exit
or the clone.

The Modular Avatar rows were tested with Modular Avatar 1.18.7 (Mesh Cutter and Scale Adjuster with 1.20.1) on Poiyomi and lilToon avatars, with and without
Marshmallow PB (simulated on lilToon). Outfit still stretched after a new build? Do Remove + Install.
See [STATUS.md](https://github.com/NexRushVr/echo-portals/blob/main/STATUS.md) for what was tested where.

Your setup isn't listed or doesn't work? Open an issue with the
Console lines that start with `[Portal]` or `[Echo Portals]`, with private names and folder paths taken out.

## Requirements

- A PC avatar in the Unity 2022.3 version VRChat uses, with the **VRChat Avatars SDK** (tested with 3.10.5 and 3.10.6).
- [VRCFury](https://vrcfury.com) (free, tested with 1.1437.0; SPS also with 1.1563.0). The portal menu, toggles and face links are VRCFury
  components. Much newer VRCFury versions may need an Echo Portals update.
- Use [Poiyomi](https://www.poiyomi.com) or [lilToon](https://lilxyzw.github.io/lilToon/) on the parts that
  should go through the portal. You can mix them, even on the same mesh. Tested with free Poiyomi Toon 10.0.29,
  Toon 9.3, Pro 10 and 11, and the [supported lilToon shaders](#about-liltoon).
- A humanoid rig with Chest, Head and the index, middle and little (or ring) finger bones mapped on both hands.
- Poiyomi's own *Dissolve* effect keeps working with the portal (since 0.2.6 the cut is Echo's own code, not
  Poiyomi's Dissolve). A dissolve animation also plays on the part coming out of the other ring.
- **Modular Avatar** outfits: its *Mesh Settings* (bounds set on an outfit) move the outfit's meshes off the portal's
  frame during the build; Echo Portals puts them back right after Modular Avatar runs and says so in the build log.
  Tested in Unity play mode and the upload build on one avatar with Modular Avatar 1.18.7, not yet in VRChat.
- **d4rk Avatar Optimizer isn't supported yet.** It runs before Echo Portals at upload, merges meshes the portal has
  to keep apart and rebuilds the animator. If it's set to optimize the avatar, the build stops and says so: untick
  *Apply on Upload* on its component for that avatar (with no component, turn off d4rk's *Always Optimize on Upload*
  setting).
- **Avatar Optimizer (AAO):** works with *Trace And Optimize*. Echo Portals turns off its *Remove unused Objects* for the build,
  because it would remove a part of the blue portal. The setting on your avatar isn't changed. Tested in Unity with 1.9; other
  avatar optimizers haven't been tested. (Up to v0.2.14, untick *Remove unused Objects Automatically* yourself.)
- **PC only.** VRChat doesn't allow these avatar shaders or avatar cameras on Android / Quest.

## Install with ALCOM / VCC

Back up your project first. Use only one installation method per project.

**Switching from a copied folder?** Before installing the package, delete everything in `Assets/EchoPortals`
in Unity except the `Generated` folder (that is `Editor`, `Shaders` and, if you have it, `LICENSE.txt`).
**Keep `Assets/EchoPortals/Generated`** because it holds your avatar installs.
If you already installed both copies, delete those same files, then remove and reinstall Echo Portals in
ALCOM or VRChat Creator Companion (VCC).

1. Add the [VRCFury listing](https://vcc.vrcfury.com) first.
2. Add the NexRush listing at <https://nexrushvr.github.io/vpm/index.json>.
3. Install **Echo Portals** in your project's package manager in ALCOM or VCC. Update it there too.
4. Install the shaders your avatar uses separately (Poiyomi, lilToon or both).

## Install with the .unitypackage

1. Add [VRCFury](https://vrcfury.com) to your project, and the shaders your avatar uses (Poiyomi, lilToon or both).
2. Download `EchoPortals_v<version>.unitypackage` from the [latest release](https://github.com/NexRushVr/echo-portals/releases/latest).
3. Drag it into Unity's Project window and import everything. To update, import the newer one the same way.
   Your avatar installs in `Assets/EchoPortals/Generated` stay as they are.

Installed through VCC or ALCOM? Update it there and don't import the `.unitypackage`.

## Install by copying the folder

1. Back up your project (or commit it, if it's in git).
2. Copy the `EchoPortals` folder from this repo into your project's `Assets` folder, so you have
   `Assets/EchoPortals/Editor` and `Assets/EchoPortals/Shaders`.

To update a copied install, replace those two folders (and `LICENSE.txt`). **Keep `Assets/EchoPortals/Generated`**.
An install from 0.1 keeps working after the update. To get the Size slider, Arrows and Clone view on it,
remove Echo Portals from the avatar and install it again.

## Install on your avatar

1. In the scene, select your avatar (the object with the VRC Avatar Descriptor).
2. Choose **Tools > Echo Portals > Install on selected avatar**.
3. Read the report in the Console. It lists the parts that go through the portal ("(off)" means clothing that's
   off by default, also covered), any part that can't be cut, and the menu that was added. If no part can be cut
   (for example if every material uses lilToon Lite), the installer stops, adds nothing to the avatar and lists the
   shaders it found.

Each new install gets a folder under `Assets/EchoPortals/Generated/EP-<GUID>`. The letters and numbers identify
the install. Keep its `install-record.json` and the original materials and controllers. Older installs use
`Generated/<avatar name>`. A duplicate still shares the original install until you remove and install again.

## Adjust the Clone view camera

If your snoot, hair or visor blocks **Portal > Clone view**, you can move that camera on this avatar.
You don't need the separate *Clone with its own portals* option. The usual viewpoint, portal windows and
the point where Clone view switches on stay the same.

1. Select the installed avatar in Unity, outside play mode. Open **Tools > Echo Portals > Planner**.
2. Expand **Clone view camera (snoot clearance)**. Look at the avatar at rest from the side in Scene view.
   The orange dot shows where the camera sits relative to the face.
3. Try **5 cm up, 10 cm forward**. Adjust **Up** and **Forward** until the dot just clears the muzzle.
   A long muzzle or a large avatar may need more **Forward**. Keep the shift small so nearby objects still line up as closely as possible.
4. Changes take effect immediately in the scene. Save it and test the avatar with Clone view on.
   Use Undo or **Reset to eyes** to go back. Removing and reinstalling the rig also resets these settings.

## Check before uploading

1. Enter play mode with the avatar in the scene.
2. Select it and choose **Tools > Echo Portals > Check selected avatar (play mode)**.
3. Every check line should say OK, and "POIYOMI OR LILTOON WITHOUT CUT" should be 0. The check looks for:
   - menu toggles that don't reach the side that comes out;
   - materials a menu can show on a portal part without the cut;
   - your own Poiyomi Dissolve animations on portal parts (an INFO line: they play on the copy too);
   - install files from 0.2.5 or older that still need the upgrade (a LEGACY line, see [Updating](#updating-from-025-or-older));
   - clothing a menu can show that isn't set up for the portal;
   - which rigid parts and parts without bones go through or stay whole (see [Rigid parts](#rigid-parts));
   - toggles that would fight over the copy.

## Upload

Upload as usual from the VRChat SDK panel. If Echo detects one of the following errors, the build stops with an error that
starts with `[Portal]` or `[Echo Portals]` and nothing is uploaded. That happens when:

- d4rk Avatar Optimizer is set to optimize the avatar (see Requirements);
- none of the avatar's meshes is a portal part (nothing could be cut at install, or a prefab revert / re-imported
  avatar undid it): remove Echo Portals from the avatar and install it again;
- a portal part was changed by hand in the scene in a way Echo can't safely reset, such as a portal frame left at its Portal On position: put it
  back, or remove Echo Portals and install it again. Parts that are only on or off (a ring left switched on, *Freeze To
  World* unticked) are reset on the build copy, with a warning;
- your Poiyomi version's shader code isn't recognised (the build log names the program it couldn't cut);
- a portal material from 0.2.5 or older reached the shader step without the upgrade (another tool added it late):
  use **Tools > Echo Portals > Upgrade materials (installs from 0.2.5 or older)**;
- a supported material fails to convert on a portal part or in a menu animation. Check the named slot and
  use a supported Poiyomi or lilToon material there.
- one of your own animations couldn't be pointed at the build copy;
- a material couldn't be locked, or the patched shader doesn't compile;
- the avatar would go over VRChat's constraint or contact limit (the Planner shows what to drop);
- full portaling is added but a portal material is missing its hide switch (install again);
- one of the portal build steps (material swaps, mirror, shader patch, SPS, full portaling) fails; the build log
  says why.

Echo converts material swaps in VRCFury Full Controllers when you install it. At build time, it also
checks the resting materials and swaps from VRCFury toggles, your FX layer and other tools. If a menu
changes your hair colour, the part coming out changes too. Supported Poiyomi and lilToon materials
get the cut on both sides without a reinstall. On an SPS plug, a plain Poiyomi material swapped in by a menu can remain
uncut without a warning. Reinstalling alone may not fix this. Check every swap in play mode before uploading.

Your own clips, controllers and materials are never edited at build time. The build works on copies in
`Assets/_PortalPatched`, a cache you can delete while Unity is closed. The one exception is Echo's own install
materials from 0.2.5 or older, which the first build upgrades (see "Updating from 0.2.5 or older").
The patched shaders are saved next to Poiyomi's own locked shaders.

## If play mode or the upload fails

Every play-mode or upload build of an avatar with Echo Portals writes a log to `Logs/EchoPortals/last-build.txt`
in your project folder (next to `Assets`, not inside it). It lists your Unity, VRChat SDK, VRCFury, NDMF and
Poiyomi versions, plus the lilToon version on avatars that use it. It records the portal setup, which shaders
each body uses, which ones it can't cut, every Echo Portals step and every error during the build with its
full stack trace, including errors from other tools. **Tools > Echo Portals > Open the last build log** shows the file. When you ask for help, attach that
file: it has your project's object and file names and the folder your project is in (which can include your Windows
user name). Echo adds nothing from your accounts, but errors from other tools are copied word for word. Read it through
and take private details out before you post it in public.

## Remove

Choose **Tools > Echo Portals > Remove from selected avatar**. Echo restores the recorded renderer settings,
materials and VRCFury Full Controllers, then removes the portal rig. Installs made before v0.2.11 use the
avatar's original name to find the record. If you renamed the avatar, name it back first. New installs have
their own ID. Keep the files in `Assets/EchoPortals/Generated` because other avatars may still use them.

Remove keeps any replacement Full Controller you assigned after installation. If you installed with v0.2.11 or newer, it also
keeps other materials you put on your avatar since then. Edits to Echo's own copies, or to a duplicate of one, aren't kept. Note
those changes first and redo them on your own material after Remove.
If *Portal* is missing, Remove finds the record by the avatar's name, or by the Echo materials and controllers it still uses.
In the second case it lists the slots it would restore and asks first.

To install again, remove it first: **Install on selected avatar** refuses an avatar that already has Echo Portals.
Remove deletes everything under *Portal*. You can't undo it. A replacement mesh with no Echo material is left
alone when Echo can tell the mesh changed. Check the Console for its name.

If Echo can't read the record, cancel and restore the files from a backup. **Remove rig only** is a last resort.
It removes the rig without restoring your materials or controllers. Check Root Bone, Probe Anchor and bounds
on each affected mesh. Put your originals back before installing again. See [Remove + Install](#remove--install).

### Going back to an older version

1. Back up the project and save any edits to generated materials separately. Keep the locked shaders and the `Generated` folder.
2. With v0.2.11 or newer still installed, select each avatar and choose **Tools > Echo Portals > Remove from selected avatar**.
   For installs made before v0.2.11, use the avatar's original name. Check the restored materials and controllers, then save the scenes and prefabs.
3. Switch the package to the older version before entering Play Mode or building. Install Echo Portals again on each avatar.
   This also applies to 0.2.5 and earlier. To recover an entire old setup instead, open a separate project backup from before the upgrade.

## About Poiyomi

This repo contains no Poiyomi files. When you upload (or enter play mode), a build step adds Echo's ring cut to the
locked copies of your shaders that Poiyomi's own optimizer makes: the same cut as on lilToon, at the start of every
pass (lit, pixel lights, outline and shadows), with a thin cyan glow at the ring. Your Poiyomi install itself never
changes, and Echo no longer changes your Poiyomi materials' Dissolve, render mode or render queue. Tested with locked
Poiyomi Toon 9.3 and 10, and Pro 10 and 11. Echo Portals is not affiliated with Poiyomi.

In edit mode the Poiyomi parts aren't cut (nothing is locked yet); enter play mode to see the cut.

Poiyomi features in local space (local UVs, a dissolve in local space, an emission scroll) stay on your body as
before installing: for each portal mesh whose Poiyomi materials use local space, the build adds its rest position (the
pose in the scene) as an extra UV channel (UV4). That position is fixed, so blendshapes and vertex offsets don't move
it. These keep the portal's space instead, and the check lists them (LOCAL-SPACE): a mesh that already uses UV4, an
SPS plug (VRCFury's SPS patch), tessellated and Lil Fur shaders, and a mesh whose original root bone an optimizer
removed (the build log warns).

### Updating from 0.2.5 or older

Installs from 0.2.5 or older cut Poiyomi with Poiyomi's own Dissolve, so Echo's copies of your materials had their
Dissolve, render mode and render queue changed. The first build, including play mode, backs up those install files
in a dated `EchoPortalsBackup-...` folder beside `Assets`, then restores their values from your originals before
VRCFury records defaults. **The files stay upgraded even if the build fails later.** All avatars sharing those
files see the change. If you changed Dissolve, render mode or render queue on one of these install materials yourself, the
upgrade replaces that with your original material's setting. The backup keeps your version.

Some files are left as they were, for example materials already patched for SPS, locked materials with renamed animated
properties, and Echo materials you took from another avatar's install (shared hair, for example). Echo
upgrades copies of these materials during the build. It warns ("may still fade out") if an animation may still use a value
from the old portal cut. It can't see every case. If a part fades out, or is named there,
select the avatar in edit mode and run **Tools > Echo Portals > Upgrade materials (installs from 0.2.5 or older)** once. If that doesn't help, install
Echo Portals again on this avatar.

**Check those materials on your avatar in play mode** (the build log names them). For its own copy, the build uses the
original it finds, or turns off Dissolve if it finds none. In rare cases (shared materials, parts replaced since the
install) it finds the wrong original, and the part shows that one's Dissolve, render mode and queue.

Echo can't always tell which original a file came from: several originals can have the same name, or names that differ
only in their number (`Hair`, `Hair 1`). It then upgrades the file only on the avatar it was installed on, with the name
it had then and no material slots added or removed since. Anywhere else the file is skipped and the log names it: run the
command on that first avatar, or install Echo Portals again.
If you swapped two such materials between parts yourself, check them after the upgrade; the backup has the old files.

If an original is missing, the build turns off Dissolve only on the build copy. The menu command turns it off in the
install files, keeps the other settings and lists the affected materials. Menu swap copies made from a material without
its own file (their names end in `mem`) stay as they are in the install; the build turns off Dissolve on its copies.

Poiyomi extras that Thry can't lock (Fake Shadow, StencilInvis, MasterScanner) stay
uncut, as in older versions: you keep them, the copy shows nothing there (the build log and the check name them). A Poiyomi body
that Thry can't lock but that 0.2.5 and older cut with its Dissolve (for example Poiyomi 7.3 Patreon shaders) stops the install and
the build ("Thry can't lock ..."): switch it to Poiyomi Toon 9.3 or newer, or Pro 10 or newer.

## About lilToon

Install lilToon in the Unity project before you set up Echo Portals. Echo uses lilToon's installed shader
blocks to draw the avatar. The cut works with **Opaque, Cutout, Transparent, One Pass Transparent,
Two Pass Transparent and Multi**, each with or without Outline. We tested **lilToon 2.3.4** on a mixed
avatar in Unity play mode and through the upload build steps. For **1.10.3**, we tested the shaders only.
In-game tests so far used Poiyomi. We haven't tested lilToon in VRChat yet.

The portal cut leaves lilToon's own Dissolve settings and animations intact. A dissolve on your sleeve
also plays on the part coming out of the other ring. A thin cyan glow marks the cut on both the wearer and the copy.

Changing Rendering Mode in the inspector can switch a portal material back to a stock shader. If you
choose a supported mode, Echo reapplies the cut to a build copy in play mode and on upload.

Lite, Fur, Gem, Refraction, Tessellation, Overlay, FakeShadow, Outline Only and other specialized variants
can't be cut yet. This includes the specialized Multi shaders for Fur, Gem and Refraction.

## Cost

It's heavy. A second copy of your body is what comes out of the orange ring, so on the test avatar it roughly doubles
polygons, skinned meshes and material slots (VRChat rank: Very Poor). The see-through window draws the scene two more
times while it's on. Clone view draws it once more while your head is through.

Every extra orange exit is one more full body copy, and the clone is two. Each copy needs one constraint per bone
that can move (about 330 on the test avatar). VRChat allows 2,000 constraints per avatar, so the installer allows
5 body copies in all (the first orange ring and each extra exit are one, the clone is two, full portaling is one),
for example 3 orange rings and the clone: 1,821 on the test avatar. The Planner shows these numbers for your own
avatar before you add anything. A Modular Avatar outfit whose bones were moved or scaled to fit needs one more
constraint for each of those bones, per copy. If a build would still go over VRChat's constraint or contact limit, it stops with
an error that says why. Extra exits, the clone and full portaling cost little at runtime while they're switched off,
but they still count toward the performance rank.

## Rigid parts

Glasses, horns, a back plate or a rifle magazine are often rigid: a plain *Mesh Renderer*, or a *Skinned Mesh Renderer* without
bones. They stay whole unless you choose them. (Skinned parts without bones that are your avatar's only portal parts go through anyway.) On some older installs Echo can't restore a skinned part without bones; the build log then
names it and says why.

To send parts through:

1. Open **Tools > Echo Portals > Planner (what fits, what it costs)** and click **Show rigid parts**.
2. Tick the parts you want to send through. The Planner shows what each one costs, and says why a part can't be ticked.
3. Click **Apply**, then build. Echo converts the parts on the build copy. Your scene only remembers which parts you ticked.

- Every material on the part, including the ones your menus swap in, has to be a supported Poiyomi or lilToon material.
- They work with ordinary orange exits. With Echo Portals' own clone or full portaling on the avatar, they stay whole.
- SPS toys, static batches, mirrored or sheared parts and parts whose mesh is swapped by an animation can't be converted.
- Parts that would take the avatar over VRChat's limit of 2,000 constraints stay whole.
- The shading on a ticked part can look slightly different on you, even with the portal off.
- With the portal off, a ticked part that you dropped more than about 5 m away can vanish while your head is at one certain
  angle. Move your head and it's back.

## Known limits

- **SPS 3 (VRCFury 1.1543 and newer):** once the base of the plug is through, the plug at the first orange exit bends toward sockets there
  and yours rests. While it's only partly through, the two halves may not line up at the ring. At extra orange exits, on the clone
  and on the copies full portaling adds for the way back, the plug stays straight. If its extra contacts would take the avatar over VRChat's limit of
  256, it stays straight at the first exit too, and Echo warns you. Tested in Unity with VRCFury 1.1563.0, not in VRChat yet. If the
  build stops, VRCFury 1.1437.0 (SPS 2) works: try it in a copy of your project.
- **Modular Avatar Mesh Cutter and Shape Changer (Delete):** the portal copy can still show parts that are cut away on you. Parts a menu
  cuts away aren't supported, and Echo warns you about them. To fix a permanent cut: remove Echo Portals, right-click the avatar >
  *Modular Avatar > Manual Bake Avatar*, then install Echo Portals on the baked copy.
- **Changed an outfit's Merge Armature settings after installing Echo?** Remove Echo Portals and install it again, or the outfit can
  sit in the wrong place on the copy. Echo doesn't notice this.
- **Clothing attached to an SPS toy's own bone**, or to an extra outfit bone the toy hangs on, counts as part of the toy and isn't
  cut. Clothing that only shares a main bone with the toy (hips, chest) goes through if the outfit is attached with Modular Avatar
  or VRCFury's Armature Link and you installed with v0.2.14 or newer (v0.2.15 if an Armature Link outfit's bones have extra text
  in their names, like `Hips_Jacket`). Toys saved by a very old VRCFury version still keep these clothes with them.
- **Two outfits attached with VRCFury's Armature Link that both have an extra bone of the same name** (such as `Skirt_1`), or an
  outfit whose armature is scaled 100 times larger or smaller than yours: installed with v0.2.15 or older, they can be in the wrong
  place or size on the copy. Remove, then Install once with v0.2.16 or newer. Same-named moving bones need extra constraints. Close
  to VRChat's limit, some of them stand still on the copy, and Echo warns you.
- **A prop or doll with a full skeleton of its own** that isn't linked to your avatar takes your pose on the copy.
- **Several SPS plugs on one avatar** go through the portal together, when the first one does.
- **Echo Easy on the same avatar:** use [Echo Easy 0.2.5](https://github.com/NexRushVr/echo-easy/releases/tag/v0.2.5)
  or newer; then the order doesn't matter. (Up to v0.2.11, the upload could stop with SPS on VRCFury 1.1542 or older if the
  clones came after Echo Portals, or if Echo Portals was installed with v0.2.9 or older. v0.2.12 fixes it with the next build.)
  With older versions of Echo Easy, add the clones first and install Echo Portals after them, and with SPS also untick "can swap" for the loop clones in *Tools > Echo Easy* (then *Update clones*), or the build usually stops.
  Up to v0.2.9, a portal copy could stay visible after you swapped places with a clone, with full portaling the clones could
  disappear while you were in the orange ring, and a clone that walked more than about 3 m could be hidden too early. In v0.2.8 and
  v0.2.9 the upload could also stop when you had ticked a rigid part of yours in the Planner and could swap places with a clone.
  v0.2.10 fixes all four; build and upload again. If the build log says that a copy's "original owner is unclear", remove Echo Portals and install it again.
- **Parts outside your avatar's main skeleton** (some helmets and weapons) now follow on the copy without any setting. They
  add constraints. If the avatar would go over VRChat's limit of 2,000, Echo leaves them as before and warns you.
- **Keep the *Portal* object at scale 1.** Echo builds a scaled one at scale 1 and warns you.
- Use the same positive scale on all three axes of the avatar and its parents. Uneven scaling can put the cut outside the ring.
  Modular Avatar 1.18.7 can shrink an avatar in play mode when it sits under a scaled object: move it out of that object first.
- If Echo warns that the cut can't follow height changes, it will still work at the uploaded height. If the warning names
  `ScaleFactor`, change that FX parameter to Float.
- Unsupported materials, including [specialized lilToon variants](#about-liltoon), stay visible on the
  wearer and disappear from portal copies. Check the install report for the shader names.
- **Rigid parts and skinned parts without bones stay whole until you tick them.** Whole means: they stay on you and are missing
  from the copy. Skinned parts without bones that are your avatar's only portal parts go through anyway. See [Rigid parts](#rigid-parts).
- One way at a time: in through blue, out through orange (*Swap direction* turns them around). With full portaling
  added, the orange ring also takes you back out of the blue one, but only one ring works at a time.
- Extra orange exits don't follow *Swap direction*.
- **Switch the portal off before walking away.** While it's on, you can disappear for others beyond 25 m
  from the blue ring at scale 1. Place the ring near you again or switch the portal off to come back into view.
  Each copy, clone and twin has the same limit around its own ring. VRChat uses a box around each ring
  (50 m across at scale 1) to decide when others see you. With the portal off, the box follows your head.
- Poiyomi SDF face shading (Lighting mode SDF) follows your head while the portal is off (before installing it followed
  the mesh's own root bone; both match in the pose you installed in): the installer turns its forward / left directions
  into the portal's space (installed before 0.2.4: install again). While the portal is on, and
  on the copies, clone and twin, face shadows turn with the ring instead. Menu material swaps to another SDF material
  aren't turned. lilToon's SDF shadow mask uses fixed mesh axes, so it is right while the portal is off only if the
  mesh's root bone was turned like the avatar root (most avatars).
- People who join after you placed the rings see them in the wrong spot until you place them again. VRChat has no way
  to tell a late joiner where something was placed.
- People who block your shaders see a fallback that can't cut: the copy is hidden for them, and the part of you
  inside the blue ring stays visible.
- The window is one flat picture per ring (no 3D depth in VR) and can show things that sit just behind the far ring.
- SPS pieces aren't cut in half at the ring: the whole piece moves over once the socket, or the base of the plug, is through. SPS only
  goes through the first orange ring (the contact limit doesn't allow more).
- A plug that is part of a lilToon portal mesh (the plug component points at a body mesh) is cut at the ring like the
  rest of you. With SPS 2, its copy bends toward sockets once the plug's base is through blue; while it is only partly through, the
  part that comes out of orange stays straight. The mesh must wear Echo's lilToon (EchoPortals/lilToon...): set up the
  plug before installing, or install again after; a material that a VRCFury Toggle swaps onto it must be switched to
  EchoPortals/lilToon by hand. Otherwise the build stops and says so. On a Poiyomi plug mesh like this, the copy's plug
  stays straight with SPS 2 (the build warns) and bends with SPS 3.
- Two meshes with the same name under different parents both go through (for example two hair prefabs that both have
  a mesh named `Back`). The second one's copy gets its parent path added, the parts joined with ` - ` (for example
  `Back (Hair B)`). Two meshes with the same name and the same parent path can't be told apart: the second is left out
  and named in the report. If you rename one of their parents after installing, Echo still pairs each with its own copy
  (by mesh, then by order in the hierarchy, so two copies of one prefab, like a pair of earrings, stay paired too, as
  long as you don't also swap their order).
- Copies follow your face and blendshapes through a VRCFury face link, which finds meshes by name and takes the one
  with the shortest path (meshes tagged EditorOnly or under VRCFury's Delete During Upload don't count). When that
  would be another mesh of that name, or the copy itself, the copy gets no link. The copy itself wins when the mesh's
  parent path is longer than Echo's shortest copy folder, as in many outfit folders: 17 characters with full
  portaling (`Portal/Twin/Copy/`), 19 with a clone, 20 with the orange exit alone; at equal length the order in the
  hierarchy decides. Echo copies that mesh's blendshape animations to it at build instead (and, if a blendshape
  optimizer such as VRCFury's removed blendshapes from the copy that its mesh still has, gives the copy its mesh's
  optimized version, as long as bones and UVs still match; in play mode, UVs of meshes without Read/Write are not compared), but visemes, eyelids and face tracking don't reach it.
  The install report names these meshes. Each build checks the links once, before VRCFury runs, so a rename or move
  since installing is caught, and a link from an older install that would find the wrong mesh is left out of the
  build (installing again removes it). Renames and moves made later in the build, by VRCFury itself (Armature Link,
  or making same-named siblings unique), aren't seen: in that rare case a copy can get neither.
- Installing again keeps the whole previous install folder. Other scenes and prefabs may still need it.
  Layout changes and Refresh can also leave earlier clips, controllers and materials in the project.
- Something far behind the blue ring along its axis counts as "through" even if it never went through the ring: the
  cut can't know how a part got there. Don't aim the blue ring at yourself from across the room.
- On the clone, eyes, lashes and mouth parts can still float in place when the clone's head goes through its own blue
  ring. This can happen with special eye shaders. A fix is planned for the next release.

## Coming next

- The clone's face going through its blue ring cleanly.
- Throwing portals instead of placing them.
- Lighter on performance.

## License

[MIT](https://github.com/NexRushVr/echo-portals/blob/main/LICENSE). Uses [VRCFury](https://vrcfury.com) and works with
[Poiyomi](https://www.poiyomi.com) and [lilToon](https://lilxyzw.github.io/lilToon/) shaders. Each project belongs to its respective authors. The lilToon
shader files in `EchoPortals/Shaders/lilToon` build on lilToon's installed shader blocks; lilToon's MIT notice is in
`lilToon-LICENSE.txt` next to them.
