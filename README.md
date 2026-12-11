# TUI Firefox

<img src="newtab/icon-96.png" alt="TUI Firefox icon" width="96">

[![Release](https://img.shields.io/github/v/release/dukez7/cyan-mono-tui-new-tab)](https://github.com/dukez7/cyan-mono-tui-new-tab/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/dukez7/cyan-mono-tui-new-tab/total)](https://github.com/dukez7/cyan-mono-tui-new-tab/releases)
[![Firefox](https://img.shields.io/badge/Firefox-162-FF7139?logo=firefoxbrowser&logoColor=white)](https://www.mozilla.org/firefox/)
[![License](https://img.shields.io/github/license/dukez7/cyan-mono-tui-new-tab)](LICENSE)

A text-based user interface for Firefox. Square corners, 2px panel borders with `┌ label` titles, a monospace font,
neutral greys and a cyan accent. The look comes from a customised config of
[system24](https://github.com/refact0r/system24), refact0r's TUI-style Discord theme.

![Browser UI](screenshots/browser.png)

It has three parts. You can install any of them on its own.

| Part | What it changes | File |
|---|---|---|
| Browser UI | Tabs, toolbars, URL bar, menus, popups, sidebar, Library window | `chrome/userChrome.css` |
| Internal pages | Settings, Add-ons, Firefox View, `about:config`, Downloads, Passwords, Profiles, error and crashed-tab pages, and most other `about:` pages | `chrome/userContent.css` |
| New tab page | Replaces the new tab page and the home page with search, top sites and bookmarks | `newtab/` (signed `.xpi` in Releases) |

![New tab](screenshots/newtab.png)

Tested on Firefox 162 on Windows 11. Other versions and platforms may look slightly off: Firefox renames parts of its
UI between releases, and the window buttons fix is Windows-only.

## Install

### Windows installer

1. Download `TUI-Firefox-Setup.exe` from the [latest release](../../releases/latest).
2. Run it. The file is not code-signed, so Windows may show "Windows protected your PC". Click **More info**, then
   **Run anyway**. The installer does not need admin rights.
3. Click **install**. If Firefox is open, the installer asks you to close it first. Each step shows up in the log:

   ![Installer after a successful install](screenshots/installer-done.png)

   When it finishes, a dialog lists what is left to do in Firefox:

   ![Installer dialog after a successful install](screenshots/installer-installed.png)

4. Firefox opens and asks whether to add **TUI new tab**. Click **Add**.

   ![Firefox asking to add TUI new tab](screenshots/addon-prompt.png)

5. Firefox then asks twice whether to keep the new tab page and the home page the add-on set. Click **Keep Changes**
   both times.

   ![Firefox asking whether to keep the new tab change](screenshots/keep-changes.png)

The installer works on your default Firefox profile. It installs IBM Plex Mono for your Windows account, copies
`userChrome.css` and `userContent.css` into the profile, adds two prefs to `user.js` and downloads the add-on from the
latest release. If the profile already has a `userChrome.css` or `userContent.css` of your own, it saves a `.bak` copy
before replacing it.

To build the installer yourself, run `installer/build.ps1`. It uses the C# compiler that comes with Windows and writes
`dist/TUI-Firefox-Setup.exe`.

### Manual install

Use this on macOS or Linux, or to install only some of the parts.

#### 1. Font

Install [IBM Plex Mono](https://fonts.google.com/specimen/IBM+Plex+Mono) (Light, Regular, Medium and Bold). It also
covers Vietnamese. Without it, Firefox falls back to your default monospace font.

#### 2. Browser UI and internal pages

1. Open `about:support` in Firefox. Next to **Profile Folder**, click **Open Folder**.
2. Close Firefox completely.
3. Copy the `chrome` folder from this repo into the profile folder. If the profile already has a `chrome` folder with
   your own `userChrome.css` or `userContent.css`, back them up first, because these files replace them.
4. Copy `user.js` into the profile folder. If the profile already has a `user.js`, add these lines to it instead:

   ```js
   user_pref("toolkit.legacyUserProfileCustomizations.stylesheets", true);
   user_pref("browser.theme.dark-private-windows", false);
   ```

   The second line turns off Firefox's purple theme for private windows, so they use the same colours.

5. Start Firefox.

Firefox reads these files only at startup, so restart it after every change to them.

#### 3. New tab page

1. Download the `.xpi` file from the [latest release](../../releases/latest).
2. Drag it into a Firefox window and click **Add**.
3. Firefox asks whether to keep the new tab page and the home page it changed. Click **Keep Changes** both times.

The add-on is signed by Mozilla, so it installs on regular Firefox. It does not update itself; download the new `.xpi`
when there is a new release.

## Uninstall

On Windows, close Firefox, run `TUI-Firefox-Setup.exe` and click **uninstall**. It removes the CSS files and puts back
your own ones if it saved a backup. It also removes the two prefs and the add-on. The font stays installed; remove it
in Windows Settings > Fonts if you want.

![Installer dialog after uninstalling](screenshots/installer-removed.png)

By hand, on any system:

- Delete `userChrome.css` and `userContent.css` from the profile's `chrome` folder (or restore your backup), then
  restart Firefox.
- Remove the add-on in `about:addons`.

## Colours

All colours are OKLCH. The greys have zero (or near-zero) chroma, which keeps them free of the usual blue tint.

| Token | Value | Used for |
|---|---|---|
| bg-4 | `oklch(17.764% 0.00002 271.152)` | Main background |
| bg-3 / bg-2 / bg-1 | `oklch(19% 0 0)` / `23%` / `27%` | Raised areas, table headers, borders |
| text-1 to text-5 | `95%` / `85%` / `75%` / `60%` / `42%` | Text, from brightest to most muted |
| cyan | `oklch(75% 0.12 200)` | Accent, hover borders, selection marker |
| red / green / yellow / blue | hue 25 / 150 / 85 / 250 | Status only (errors, success, warnings, info) |

To change the accent, edit the `--s24-cyan-*` values at the top of both CSS files and the `--cyan-*` values in
`newtab/newtab.css`.

## Credits

The palette and the panel style come from [system24](https://github.com/refact0r/system24) by refact0r (MIT).
This project is not affiliated with it.

## License

MIT, see [LICENSE](LICENSE).
