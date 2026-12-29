# Synastria Launcher

![Synastria Launcher: patches, addons and mods in one window](docs/images/promo.svg)

An unofficial launcher for Synastria WoW. It improves the game client with patches, keeps your addons up to date,
installs optional mods, and handles Project Reforged and WoW Dungeon Maps, all from one window. It's made by players,
not by Synastria's team.

![The launcher on Addons: the pages in the sidebar, one addon with an update, the installed addons with their descriptions, and the Launch bar](docs/images/addons.png)
## Download

Get `SynastriaLauncher.exe` from the [latest release](https://github.com/iExpulsion/SynastriaLauncher/releases/latest).
It's a single file with nothing to install: put it in a folder of its own and run it. It needs 64-bit Windows 10 or 11.

The first time you run it, Windows may show "Windows protected your PC", because the launcher isn't from a big
publisher. Choose **More info**, then **Run anyway**.

## Getting Started

1. **Find your game.** The launcher looks for your Synastria folder (the one with `WowExt.exe` in it). If it doesn't
   find it, go to **Settings**, then **Game Folder**, and choose it.
2. **Pick your patches.** On **Patches**, press **Recommended Setup**, then **Apply Changes**. Close the game first.
3. **Get some addons.** On **Addons**, install any you like from the list.
4. **Press Launch.**

Everything the launcher changes can be undone, and nothing changes until you press Apply, Install or Update.

A warning icon next to a patch, mod or part means it's heavy on some computers or clashes with something on
Synastria. Hover over it to see why.

## What It Does

### Launch

The Launch button starts the game. The bar beside it shows how many patches and mods are on and whether any addons
have updates, and it warns you about anything that needs attention, such as a mod whose patch is switched off.

### Auto Login

Save your game accounts in Settings, under **Accounts**, and the game logs in by itself, stopping at character select.
**Add Character** on an account saves a character to go straight into the world as. If several of your characters
share a name, add their class, race, faction or level in brackets, like `Expulsion (Hunter)` or `Lich (Horde)`, or
more than one separated by commas, like `Lich (Death Knight, Alliance)`. When the name still fits more than one
character, it stops at character select.

Choose what the Launch button logs in as in **Launch Logs In As**, or with the arrow on the Launch button, which shows
it under **LAUNCH**. **Create Shortcut** on an account or a character makes a desktop shortcut that starts the game
through the launcher (with its usual checks) and logs in as it, so you can keep one per character. Hold Shift while
the game starts to skip logging in. Passwords are encrypted for your Windows user.

If you start `WowExt.exe` yourself, it can log in from its own command line instead:
`WowExt.exe -login AccountName -password YourPassword -character CharacterName` (`-character` is optional and takes
the same details: `-character "Lich (Horde)"`). Your password is then in plain text wherever you keep that command,
such as a shortcut. Auto login needs the DLL Loader patch either way.

#### How Your Password Is Kept

- **Where:** saved accounts live in the launcher's settings file on your PC
  (`%LOCALAPPDATA%\SynastriaLauncher\launcher.json`), and nothing is sent anywhere else. The password is encrypted
  with Windows' own data protection (DPAPI), tied to your Windows user, so the file is no use on another PC or
  Windows account. There the launcher asks you to enter the password again.
- **On the way to the game:** when you press Launch, the launcher decrypts the password and hands it to that one game
  process in its environment, never on a command line or in a file. The launcher's patcher DLL reads it as the game
  starts, clears it, and logs in through the game's own login screen.
- **What it doesn't protect against:** anything running as your Windows user can decrypt it, the same as passwords
  saved in a browser. If your PC or Windows account is compromised, treat saved passwords as exposed.
- **Not saving it:** don't add an account, or remove it in Settings, under Accounts, and the login screen works as it
  always did. The Login and Character Select mod's old Remember Password box, which saved the password in plain text
  in `WTF\Config.wtf`, is gone, and any password it saved is cleared.

### Patches

Improvements to the game client, each with its own switch:

| Patch | What it does |
|---|---|
| No Auto AFK | You're no longer marked AFK or logged out for sitting idle. |
| No Mail Refresh Delay | The mailbox refreshes right away instead of every 60 seconds. |
| Interact Key | One key loots, gathers, opens and talks to whatever's nearest in front of you (see below). |
| Cursor Optimizations | Keeps the frame rate up when you move the mouse. |
| Extended Macro API | Macros can drop ground spells at your cursor, on yourself or on your target, and rotation addons get cleaner macros (see below). |
| Exact Position for Addons | Navigation addons know which floor you're on (see below). |
| Graphics Limits | Higher limits on the video settings sliders: view distance, ground clutter and more. |
| Camera Zoom | Set how far the camera can zoom out, up to 100 yards. |
| Field of View | A wider (or narrower) camera view. Try angles in game with `/console cameraFov 110`. |
| No Zoom Transparency | Your character doesn't turn see-through when the camera is zoomed in close. |
| HD Portraits | Sharper character portraits on unit frames. |
| Short Combat Numbers | Big damage and healing numbers over targets are shortened (12.3K, 1.2M). |
| Damage Number Colors | Big hits show in color. You pick up to 10 tiers, such as gold from 250K and red from 1M. |
| Nameplate Distance | Nameplates show from farther away (you choose how far, up to 100 yards). |
| Nameplate Sorting | Nearer nameplates draw over farther ones, with your target always on top. |
| Nameplate Stacking | Nameplates move apart instead of piling on top of each other. |
| Nameplate Unit Tokens | Nameplate addons can read every nameplate, not just your target's (see below). |
| Interface Edit | Lets the game load modified interface files, which some mods need. |

**Recommended Setup** switches on the everyday patches: No Auto AFK, No Mail Refresh Delay, Short Combat Numbers,
Damage Number Colors and Interface Edit. Pick any others yourself.

![Patches: the Combat Text and Nameplates switches, with Damage Number Colors open on its three color tiers](docs/images/patches-settings.png)

Changes take effect the next time you start the game. Your `WowExt.exe` only gets a small loader; everything else
is applied as the game starts, and the original exe is kept as `WowExt.exe.bak`. To go back to it, use the **…**
menu on Patches and choose **Restore Original Game**.

**Extended Macro API** adds three targets to `/cast` macros, each with a short form for long macros:

| Target | Short form | Where the spell lands |
|---|---|---|
| `@cursor` | `@cur` | the ground under your mouse |
| `@playerlocation` | `@ploc` | where you stand |
| `@targetlocation` | `@tloc` | where your target stands |

For example, `/cast [@cur] Flamestrike` or `/cast [@tloc] Death and Decay`.

It also gives addons macro flags: an addon sets numbered flags with `SetMacroFlag(n, on)` (`ClearMacroFlags()` turns
them all off), and a macro line tests them with `[flag:n]`, `[flag:1/2]` for either, or `[noflag:n]`. Rotation addons
use them to skip lines without clearing your target. In combat with no target, every flag test fails. This patch is
still marked Experimental; if anything acts strange, switch it off.

**Interact Key** adds **Interact With Nearest** to the game's Key Bindings, under **Synastria Launcher**. The key
interacts with the nearest thing in front of you, the same as right-clicking it: it loots and skins corpses, mines
veins, picks herbs, opens chests, doors and mailboxes, and talks to NPCs. Pressing it again moves on to the next
corpse or chest you haven't just opened, and it passes over corpses your skinning, herbalism or mining is too low
for. In macros, use `/interact`, which takes the usual conditions: `/interact [@mouseover]`, or
`/interact [mod:shift] target; nearest`. If you switch the patch off, the game forgets the key you set for it. This
patch is Experimental too.

**Nameplate Unit Tokens** gives nameplate addons the same nameplate API AwesomeWotLK adds on other servers. Each
nameplate's unit gets a name addons can use (`nameplate1`, `nameplate2` and so on), and there's
`C_NamePlate.GetNamePlates()`, `C_NamePlate.GetNamePlateForUnit(unit)` and the `NAME_PLATE_CREATED`,
`NAME_PLATE_UNIT_ADDED` and `NAME_PLATE_UNIT_REMOVED` events. Addons that look for it, such as DragonUI, then show
health, auras, cast bars and quest icons on every nameplate instead of only your target, mouseover and focus. Don't
run it together with AwesomeWotLK. It's Experimental as well.

**Exact Position for Addons** adds a function addons can call, `GetPlayerWorldPosition()`. It returns your `x, y, z`
in the world and the map ID, or nothing on a loading screen. The game on its own only tells addons where you are on a
flat map, so where rooms lie above each other they have to guess your floor. It only helps with addons that use it. This
one is Experimental too.

### Addons

A list of addons, each with a short description: those made by Synastria players, and popular WotLK addons such as
ElvUI, WeakAuras and the damage meters. Install one with a click, and the launcher keeps it up to date. Anything an addon needs, such as a shared library, is installed along with it. The
list itself is kept up to date too, so new addons show up without a launcher update.

![From Synastria Players: addon cards with their authors, descriptions and Install buttons; Scoots Craft also installs Scoots Options Library](docs/images/addons-available.png)

- **Add your own:** press **Add Addon** and type any GitHub addon as `owner/repo`, or paste its link.
- **Update All** updates everything at once. Press **Check for Updates** to look again.
- **Releases first:** an addon whose author publishes releases updates when a new release is out. To try every new
  commit before it's released, choose **Use Latest Commits** in its **…** menu.
- **Your changes are safe:** if you've edited an addon's files, updates keep them. When the new version changes the
  same files, the launcher asks first. The version from before is kept as a `.bak` folder, and **Reinstall** in the
  addon's **…** menu brings back a clean copy. To stay on your own version for good, choose **Hold Updates** there.
- **Hide** addons you'll never want from the list, and fold away any section you don't need. Hide and Remove sit
  beside each installed addon; the rest are in its **…** menu.
- **Reset Settings** in an addon's **…** menu starts it over with its defaults: its saved settings, on every account
  and character, are moved aside to `WTF\_RemovedAddonSettings`.
- **Linked folders are left alone:** an addon folder that's linked to a folder somewhere else (for example, shared
  between two game installs) is listed under **Linked Folders** and never updated, replaced or removed.
- **Removed addons' settings:** the game keeps an addon's saved settings in `WTF` after the addon is gone. When you
  remove one, tick **Also Move Its Saved Settings Aside** to clear them too, or use **Move Aside** under **Backups**
  in Settings to gather every addon's leftovers. They're moved to `WTF\_RemovedAddonSettings`; put a file back to
  restore it.
- **Copy Character Settings** (Settings, under **Addons**) gives other characters one character's game options,
  addon profiles (ElvUI, Skada and others), enabled addons, frame positions and chat windows. Pick any characters on
  any of your accounts, with the game closed. On the same account, addon profiles are shared, so later changes show
  up on all of them; another account gets a copy. Everything replaced is backed up first.
- **Shared Chat Windows** (Settings, under **Addons**): pick characters, and each launch gives them all the chat
  windows of whichever one you changed last (tabs, channels, colors, positions). Replaced copies are backed up.

You don't need a GitHub account.

### Mods

Optional extras that run inside the game:

- **Made for Synastria**, included with the launcher:
  - **Login and Character Select:** a cleaner login screen and a character list you can reorder by dragging.
  - **Short Self Combat Text:** big numbers around your own character shortened, like Short Combat Numbers.
- **Community mods**, downloaded from their authors' own releases:
  - **DXVK:** runs the game's graphics through Vulkan, usually smoother on modern graphics cards. On a
    Radeon RX 400, 500, 5000, 6000 or Vega card, choose its entry under Version for an older DXVK that suits it
    better.
  - **Lexara:** sharper, cleaner text.
  - **Luxvelum:** better-looking fog and water.
  - **wow-optimize:** smoother game performance.

  Lexara and Luxvelum updates show up as soon as their author releases them. The others update once a new version has
  been added to the launcher's list.

![Mods: the two Made for Synastria cards installed, with Uninstall buttons, and DXVK and Lexara under Community Mods](docs/images/mods.png)

Each mod can be switched off without uninstalling it, and some have presets to choose from. If a mod needs a patch
that's off, its card says so and can switch the patch on for you. If the game acts strange after adding a mod,
switch the mod off.

### Project Reforged

Installs and updates [Project Reforged](https://projectreforged.github.io/wotlk/)'s remastered models, world,
interface, effects and sounds, straight from the team's official downloads. Pick the parts you want, or start with
the **Core Set**, then press **Apply**. Every file is checked before it's used, and a stopped download picks up where
it left off.

Some parts need a patch switched on; the page tells you which and can do it for you.

Switching a part off moves its files to `Data\_Disabled`, where the game doesn't load them, so switching it back on
needs no download unless Reforged has updated it since. To free the space for good, use **Clean Up** under
**Backups** in Settings.

If your parts are linked to a shared folder (for example, one copy of Reforged for several game installs), the
launcher works with the links: updates go into the shared folder, switching a part off moves only its link, and a
new part is put in the shared folder and linked. Switching between HD and SD models changes the shared copy, so
every game install using it switches too; the launcher asks first.

Two parts need a fix to work on Synastria. The launcher adds each fix while its part is on and removes it when the
part is switched off, and the page marks both parts with a **Synastria Fix** badge (amber if the fix is missing).
**Interface** gets a fix in `Data\Interface\GlueXML` that makes its character creation screen work. **Spell
Particle Effects** gets `patch-V.mpq` in your Data folder: Reforged's new spell effects and Synastria's own would
otherwise claim the same slots, leaving spells like Thunder Clap and Charge with no effect. The launcher makes this
file from your copy of Reforged's patch and rebuilds it when Reforged updates.

![Project Reforged: 8 of 10 parts installed, each with a switch, its version, size and files, and the HD Models choice for Player Characters and NPCs](docs/images/reforged.png)

### WoW Dungeon Maps

Installs and updates [Trimitor's](https://github.com/Trimitor) map patches for Classic and TBC dungeons, caves and
mines, plus the WDM addon and Trimitor's versions of Mapster, GatherMate and QuestHelper that show them. If Project
Reforged's Maps and Loading Screens part is installed, you already have both map patches, so the page leaves them
out.

![WoW Dungeon Maps: both map patches marked In Project Reforged, and the WDM addon installed](docs/images/wdm.png)

### Game and Launcher Updates

- **WowExt:** when synastria.org has a new WowExt, the launcher offers to install it. Only the files that changed are
  replaced, the old ones are saved in `_WowExtBackups`, and your patches go back on.
- **The launcher** updates itself when a new version is out.

## Questions

**The game is in Program Files and the launcher can't change it.**
Windows protects that folder. The launcher offers to restart as administrator when it needs to.

**My antivirus flagged a mod.**
Some mods that hook into the game get flagged even when they're harmless, but only you can decide whether to trust
one. The launcher never works around an antivirus block. Each mod's **…** menu links to its home page and author.

**How do I undo everything?**
Use **Restore Original Game** on Patches, then uninstall any mods on Mods. Addons stay unless you remove them.

**Where are my launcher settings?**
In `%LOCALAPPDATA%\SynastriaLauncher`. Settings shows the folder. To remove the launcher, restore the original game,
then delete the exe and that folder.

**Who do I ask for help?**
Problems with the launcher go to this project's [issues](https://github.com/iExpulsion/SynastriaLauncher/issues).
Problems with an addon, mod, Project Reforged or WoW Dungeon Maps go to their authors.

## Support

Synastria Launcher is free. If it saves you time, you can [sponsor its development](https://github.com/sponsors/iExpulsion).

## Credits

- The Graphics Limits, No Zoom Transparency and HD Portraits patches are ported from St0ny's AIO WoW EXE Patcher.
- The map patches and their addons are by [Trimitor](https://github.com/Trimitor).
- Project Reforged is by the [Project Reforged team](https://projectreforged.github.io/wotlk/).
- Every addon and mod belongs to its author and keeps its own license.
- The title font is Cinzel, under the SIL Open Font License.

The launcher's own code is under the [MIT License](LICENSE). See [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)
for everything else's licenses.

## Building

Needs the .NET 10 SDK, and Visual Studio with the C++ desktop workload for the native parts.

```bash
pwsh tools/build-patcher.ps1
pwsh tools/build-wow-optimize.ps1
dotnet build SynastriaLauncher.slnx
dotnet test --solution SynastriaLauncher.slnx
dotnet publish src/SynastriaLauncher.App -c Release -o dist
```

The publish step makes one self-contained `SynastriaLauncher.exe`. Tests that patch a real `WowExt.exe` skip unless
`SYNASTRIA_TEST_WOWEXT` points at an unpatched copy; the in-memory patcher's tests also need `build-patcher.ps1`'s
`PatcherHost.exe` and `PatcherTests.exe`. The DLL's sources are in `native/SynastriaLauncher`, one C++ definition
per patch; a test checks they match `PatchCatalog.cs`, so change both together.
