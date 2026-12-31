# Changelog

## 1.0.24

### Settings

- **Select All:** In Copy Character Settings and Shared Chat Windows, Select All now selects every character in one
  press instead of adding one more each time.

## 1.0.23

### Addons

- **Updates Keep Your Changes:** If you've edited an addon's files, updating it no longer replaces them. Files you
  changed, added or deleted stay your way, the rest updates as usual, and the launcher tells you which ones it kept.
- **Same File Changed:** When the new version may also change a file you edited, the launcher names it and asks before
  replacing your copy. Skip This Update leaves the addon as it is.
- **Previous Version:** Updating an addon you've changed always keeps the old version as a .bak folder. For a clean
  copy without your changes, choose Reinstall in the addon's … menu.

## 1.0.22

### Mods

- **Luxvelum Presets:** Luxvelum's settings dropdown has two new choices. Stock Lighting keeps its fog and water with
  the game's own colors and contrast, so dark places and the character screen aren't as dark. Water Only keeps just
  the modern water, with the game's own fog, lighting and view distance. Both follow Luxvelum's latest settings file
  like Mod Defaults does.

## 1.0.21

### Mods

- **Luxvelum Settings:** Luxvelum's card now has a settings dropdown like DXVK's: Mod Defaults is the settings file
  from Luxvelum's latest release, and Custom means you've changed yours. If you installed Luxvelum a while ago, your
  settings file is from an older release and shows as Custom: pick Mod Defaults to get the current one (your old
  file is kept as a backup). Updating Luxvelum now brings the new release's settings too, unless you've changed
  yours.

## 1.0.20

### Project Reforged

- **What's New:** A part's patch notes now also show on its Will Update and Will Update Shared Copy labels, which
  take the place of Update Available once the update is waiting to be applied. Before, they showed nothing.

### Launcher

- **Tooltips:** The hints on the update count badges in the menu and on the status labels are readable again. They
  took the label's colors, so the badges' hints came out dark on dark.

## 1.0.19

### Patches

- **Extended Macro API:** Ground Target Macros has a new name, since it now does more. Rotation addons can skip macro
  lines with `[flag:n]` instead of clearing your target, so presses no longer flicker your target or restart your
  auto attack. Your ground target macros work as before, and the patch stays on if you had it on.
- **Patch Details:** Hover anywhere on a patch to see what it does, with examples where they help, such as macros for
  Interact Key and the Extended Macro API. Every description is shorter and easier to scan.
- **Nameplate Unit Tokens:** Now shows a warning not to use it together with AwesomeWotLK.

### Addons

- **Addon Folder:** A new button at the top of Addons opens your `Interface\AddOns` folder.
- **What's New:** Hover an addon's Update button to see the release notes for everything the update brings. Its …
  menu also has Release Notes, which opens all of them on GitHub.

### Project Reforged

- **What's New:** Hover a part's Update Available label to see its patch notes from Project Reforged. A new Patch Notes
  button beside Website opens their full changelog.

### Launcher

- **What's New:** Hover the launcher's update button to see what the new version brings before you update.
- **Tooltips:** Every hint in the launcher now shows on a clearer card.

## 1.0.18

### Patches

- **Exact Position for Addons:** A new Experimental patch in the Quality of Life group that tells navigation addons
  exactly where you are, including how high up. Addons that use it know which floor you're on where rooms lie above
  each other, instead of guessing from a flat map. It's off until you turn it on.

## 1.0.17

### Mods

- **Lexara and Luxvelum:** The launcher now offers their author's latest release right away. Installing Luxvelum no
  longer fails when its author replaces an old release with a new one.

### Settings

- **Copy Character Settings:** The window now says what it can't copy: which extra action bars are on, and the
  position of a chat window you've never moved.

## 1.0.16

### Mods

- **DXVK Versions:** DXVK's card has a new Version dropdown with older versions for some Radeon cards. Recommended is
  still the one for everyone else. Your choice is kept, so the launcher won't offer a newer version as an update.
- **Radeon RX 5000 and 6000 (v2.7.1):** DXVK's developers recommend version 2 for these cards on Windows, since
  version 3 can run much slower there.
- **Radeon RX 400, 500 and Vega (v2.6.2):** Newer DXVK versions need driver features that AMD's Windows drivers for
  these cards may not have. Try this one if DXVK didn't work for you.

## 1.0.15

### Addons

- **Modified:** The badge on an addon you've changed since the launcher installed it now reads Modified instead of
  Your Changes.
- **Fewer False Alarms:** Copying the same files back over an addon, such as restoring a backup, no longer marks it
  Modified; only files whose contents really changed count. This works for addons installed or updated from this
  version on.

## 1.0.14

### Addons

- **Row Buttons:** Each installed addon now has Hide from the List and Remove from AddOns buttons beside its
  version, plus Update Anyway when you're holding an update. Hold Updates, Reinstall and Open on GitHub stay in its
  **…** menu.
- **Reset Settings:** A new option in an addon's **…** menu moves its saved settings aside for every account and
  character, so it starts fresh with its defaults. Put a file back to restore it.
- **One Line per Addon:** Long descriptions are cut short with "…" so every row stays on one line. Point at a
  description to read it in full.

## 1.0.13

### Patches

- **Nameplate Unit Tokens:** A new Experimental patch in the Nameplates group that lets nameplate addons read every
  nameplate, not just your target's. Addons that look for it, such as DragonUI, then show health, auras, cast bars
  and quest icons on every nameplate instead of only your target, mouseover and focus. Don't use it together with
  AwesomeWotLK.
