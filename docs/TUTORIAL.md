# Echo Portals: step-by-step setup (for first-time uploaders)

This guide takes you from "I have an avatar" to "I'm reaching through portals in VRChat". If you've never added
something to an avatar before, follow it top to bottom and don't skip steps. The [README](../README.md) has the
full details and limits.

Setting it up takes about 15 minutes, plus however long your normal upload takes.

---

## Before you start

You need all of these. If one is missing, fix it first.

- [ ] **Your avatar already uploads fine without Echo Portals.** If it doesn't, sort that out first, because Echo
      Portals can't fix an avatar that won't upload.
- [ ] The avatar's Unity project was made with **VRChat Creator Companion (VCC)** or **ALCOM**. (If you opened Unity
      from one of those, it was.)
- [ ] The avatar uses **Poiyomi** or **lilToon** materials. You can see this by clicking a mesh and looking at the
      shader name at the top of its material in the Inspector. Other shaders won't be cut by the portal.
- [ ] It's a **PC** avatar. Echo Portals doesn't work on Quest / Android.
- [ ] **Make a backup.** Close Unity and copy the whole project folder somewhere safe. If anything goes wrong, you
      can put the copy back.

---

## Step 1: Add the two package listings (one time only)

A "listing" tells VCC or ALCOM where to download packages from. You add each one once, and then every project can use it.

1. Open **VCC** or **ALCOM**.
2. Add the **VRCFury** listing: go to <https://vcc.vrcfury.com> and click its add button, or paste that address
   in as a new repository.
3. Add the **NexRush** listing. Paste this address in as a new repository:

   ```
   https://nexrushvr.github.io/vpm/index.json
   ```

   - In **VCC**: *Settings → Packages → Add Repository*, paste, then *Add* and *I Understand*.
   - In **ALCOM**: open its repository settings, choose *Add Repository*, paste and confirm.

---

## Step 2: Add Echo Portals to your avatar's project

1. In VCC or ALCOM, open your avatar project's **Manage Project** page.
2. Install (or update) **VRCFury**.
3. Install **Echo Portals**.
4. Make sure the shader your avatar uses (Poiyomi or lilToon) is already in the project. It almost always is if your
   avatar already looked right in Unity.
5. Open the project in Unity.

> **Only install it one way.** If you once copied an `EchoPortals` folder into `Assets` by hand, read
> *Switching from a copied folder* in the README before going on. Having both copies breaks things.

**Check:** wait for Unity to finish loading, then look at the top menu bar. You should see
**Tools → Echo Portals**. If it isn't there, go to [Troubleshooting](#tools--echo-portals-isnt-in-the-menu).

---

## Step 3: Put the portals on your avatar

1. Open the scene with your avatar in it.
2. In the **Hierarchy** panel (the list of things in the scene, usually on the left), click your avatar's
   **top object**: the one that has the *VRC Avatar Descriptor* when you look at it in the Inspector.
   - Click it in the **Hierarchy**, **not** in the Project panel at the bottom.
3. In the top menu, choose **Tools → Echo Portals → Install on selected avatar**.
4. Wait. A big avatar can take a minute. A popup should say **"Installed. Menu: Portal."**
   - If the popup also lists WARNING lines, read them. They usually name materials that already used Poiyomi's
     Dissolve effect for something else, because the portal takes that over.
5. Open the **Console** (*Window → General → Console*) to see the full report: which parts go through the portal and
   which can't.

You'll now see a new object called **Portal** under your avatar. That's the portal rig. Leave it alone: don't move
it, switch things on or off in it, or rename it. Everything is controlled from the in-game menu.

---

## Step 4: Test it in Unity (recommended)

1. Press **Play** at the top of Unity and wait for the avatar to load.
2. Click the avatar in the **Hierarchy** again.
3. Choose **Tools → Echo Portals → Check selected avatar (play mode)**.
4. Look in the Console. Every line should say **OK**, and **"POIYOMI OR LILTOON WITHOUT CUT"** should be **0**.
5. Press **Play** again to stop.

If the check complains, go to [Troubleshooting](#a-check-line-isnt-ok).

---

## Step 5: Upload

Upload exactly as you normally do: *VRChat SDK → Show Control Panel → Builder → Build & Publish*.

If the upload stops with a red error starting with **`[Portal]`** or **`[Echo Portals]`**, nothing was uploaded and
your avatar on VRChat didn't change. The error says what's wrong. See [Troubleshooting](#the-upload-stops-with-a-portal-or-echo-portals-error).

> Heads up: the avatar will be **Very Poor** on performance. The portal needs a second copy of your body to come out
> of the orange ring. That's expected.

---

## Step 6: Use it in VRChat

Open your **Action Menu → Portal**.

1. Turn on **Portal On**.
2. Turn on **Place A (right hand)**. The **blue** ring floats just in front of your right palm. Move your hand to
   where you want it (wall, floor, mid-air, any angle), then turn **Place A** **off**. The ring stays there.
3. Do the same with **Place B (left hand)** for the **orange** ring.
4. Reach into the **blue** ring. Your hand comes out of the **orange** one.

Handy extras in the same menu:

| Menu item | What it does |
|---|---|
| **Reach** | Pushes the ring up to 5 m away from your hand while placing it, so you can put it on a far wall or the floor. |
| **Size** | Makes both rings bigger or smaller (15 cm to 1.2 m). |
| **Upright** | Keeps the rings standing straight while you place them. |
| **Swap direction** | Go in through orange and out through blue instead, without placing the rings again. |
| **Arrows** | Shows or hides the in/out arrows on the rings. |
| **Window** | Look into one ring and see out of the other (only you see this). |
| **Clone view** | Put your head through blue to see through the copy's eyes (only you see this). |

**Good habits:**

- **Turn Portal On first, then place both rings where you are.** With the portal on, people more than about 25 m from
  the blue ring can't see you.
- **Turn Portal off before you walk away** from your rings.
- People who join the instance after you placed the rings see them in the wrong spot. Place them again when someone
  joins.

---

## Troubleshooting

### "install-record.json could not be found" (or "Could not find a part of the path ... install-record.json")

This is the **very first file** the installer writes, in `Assets/EchoPortals/Generated/<your avatar's name>/`. The
error means Unity couldn't make that folder, so the install stopped right there. **Your avatar wasn't changed**, so
you can just fix the cause and install again.

Try these in order, and try the install again after each one:

1. **Check the Console for red errors** before you install. If there are red compile errors (often from having
   Echo Portals installed twice, or an old package), fix those first. Unity can't run the installer properly
   while they're there.
2. **Refresh Unity's files**: right-click the **Assets** folder in the Project panel and choose **Refresh**. Then
   install again.
3. **Give the avatar a simple name.** Click the avatar in the Hierarchy and rename it to something short with just
   letters and numbers, like `MyAvatar`. Watch for a space or dot at the very end of the name.
4. **Move the project to a short folder outside OneDrive.** Windows has trouble with very long folder paths, and
   OneDrive or *Controlled folder access* (Windows Security) can block Unity from making new folders. Close Unity,
   move the project to something like `C:\VRC\MyAvatarProject`, re-add it in VCC or ALCOM, and open it again.
5. If there's a half-made folder at `Assets/EchoPortals/Generated/<your avatar's name>`, delete that one folder (not
   the whole `Generated` folder), then install again.

Still stuck? Send the creator a screenshot of the **whole red error** from the Console (click it so the details show
at the bottom) and tell them **where your project folder is** (for example `C:\Users\...\OneDrive\...`).

### Tools → Echo Portals isn't in the menu

- Check the Console for red errors. Unity hides new menus until every script error is fixed.
- Make sure Echo Portals **and VRCFury** are both installed in the project (Step 2).
- Close and reopen the project.

### "Select your avatar first" or nothing happens

You clicked the wrong thing. Click the avatar's **top** object in the **Hierarchy** (the one with the
*VRC Avatar Descriptor*), not a child object and not the file in the Project panel.

### "Echo Portals is already installed on this avatar"

It's already on. To start fresh, use **Tools → Echo Portals → Remove from selected avatar**, then install again.

### "the avatar's humanoid rig needs these bones mapped"

Your avatar's skeleton is missing some bone assignments, usually fingers. Click the avatar's model file in the
Project panel, open the **Rig** tab, click **Configure...**, and make sure Chest, Head and the index, middle and
little finger bones on both hands are filled in.

### "VRCFury isn't installed in this project"

Go back to [Step 2](#step-2-add-echo-portals-to-your-avatars-project) and install VRCFury.

### A check line isn't OK

The line names the material, toggle or clothing that has a problem. The most common causes:

- A part uses a shader other than Poiyomi or lilToon, so it can't be cut. Switch that material to Poiyomi or a
  supported lilToon shader, then **Remove** and **Install** again.
- You added clothing or changed menus after installing. **Remove** and **Install** again.

### The upload stops with a `[Portal]` or `[Echo Portals]` error

Read the error. It says what's wrong. Common ones:

- **d4rk Avatar Optimizer**: it isn't supported yet. Untick *Apply on Upload* on its component for this avatar.
- **Something under Portal was changed by hand**: undo it, or **Remove** and **Install** again.
- **Too many constraints or contacts**: open **Tools → Echo Portals → Planner (what fits, what it costs)** to see what to drop.

When you ask for help, attach the build log. Use **Tools → Echo Portals → Open the last build log**, or find
`Logs/EchoPortals/last-build.txt` in your project folder (next to `Assets`, not inside it).

### Taking it off again

Select the avatar and choose **Tools → Echo Portals → Remove from selected avatar**. Then delete
`Assets/EchoPortals/Generated/<your avatar's name>` if you won't install it again.
