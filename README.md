# Opponent Memory

[**Русская версия**](README.ru.md)

> [!IMPORTANT]
> **Hearthstone Deck Tracker (HDT) ended official plugin support on November 30, 2026.**
>
> Because HDT 1.61+ no longer loads plugins on its own, this plugin now works together with **[HDT-Plugin-Loader](https://github.com/numbereleven-a/HDT-Plugin-Loader)** (portable launcher for Windows x64, no admin rights required).
>
> [Download HDT-Plugin-Loader](https://github.com/numbereleven-a/HDT-Plugin-Loader/releases/latest) · [Read HearthSim's official announcement](https://help.hearthsim.net/en/articles/18470784-what-s-changing-about-plugins-in-hdt)

Opponent Memory is a plugin for [Hearthstone Deck Tracker](https://github.com/HearthSim/Hearthstone-Deck-Tracker) that shows opponent tavern tiers, highlights your most recent opponent, and tracks completed encounters in Solo Battlegrounds.

See tavern tiers at a glance, quickly find your previous opponent when checking their last known warband, and optionally use encounter counts to help estimate who you might face next.

For the Windows version of HDT. Solo Battlegrounds only.

## Screenshots

### In game

![Tavern tiers displayed beside leaderboard portraits, with the previous opponent highlighted and last combat damage on the opposite side](images/screenshot_tavern_tiers.png)

### General settings

![Opponent Memory general settings](images/screenshot_general.png)

### Opponent info settings

![Tavern tier display styles and size settings](images/screenshot_opponent_info.png)

## Features

* Shows opponent tavern tiers beside leaderboard portraits and pulses a badge when an opponent changes tier
* Offers four tier styles: dice with dots, dice with numbers, shields with stars, and hexagons with numbers
* Highlights the opponent from your most recently completed combat
* Marks the next opponent with a gold badge border when their tier badge is visible
* Shows damage dealt or taken in your latest combat against the most recent opponent, when known
* Optionally colors the previous opponent by combat result using custom win, loss, and draw colors
* Optionally shows how many completed combats you have played against each opponent
* Supports left/right placement, positioning, scale, fonts, text styles, colors, and opacity
* Can hide the overlay when Hearthstone is not in focus
* Includes a manual update checker
* Works locally without telemetry, analytics, or gameplay data uploads

## How it works

### Tavern tiers

By default, purple shields with gold stars show opponent tavern tiers on the left of the portraits. Seven stars or dots represent tier 7. You can choose dice with dots, dice with a number, or a hexagon with a number instead.

Tiers refresh as HDT receives new values, including during shopping. Unknown values stay hidden. The plugin does not predict upgrades or reveal changes before HDT receives them. By default, an opponent's tier badge pulses brightly for 3 seconds when their tier changes (with a subtler pulse option available in settings), finishes its current pulse cycle smoothly back to normal, and stops when combat or a new round starts.

### Previous and next opponents

The most recent opponent uses the selected last-opponent color. Enable **Color last opponent by combat result** to use your win, loss, and draw colors instead. A gold badge border marks the next opponent. If the same player is both your previous and next opponent, the badge keeps the previous-opponent fill and the gold border.

Normal dice are black. Shields and hexagons use the configured tier background color (purple by default). The last-opponent color and next-opponent gold border apply to all four styles.

### Last combat damage

Damage appears only beside the opponent from your most recently completed combat. Its color follows the selected win, loss, and draw colors. A confirmed draw shows `0`; an unknown damage value stays hidden.

### Encounter counts and placement

Encounter counts are hidden by default. With tier badges enabled, hiding counts places the badges where the counters would be and leaves damage on the opposite side.

When counts are enabled, tier badges appear on the opposite side of the portraits, with damage farther out on that side. If no tier badge is available and counts are hidden, a colored dot can still mark the previous opponent.

Counts increase only after a combat is completed, at most once per round. Completed ghost encounters count by default; this can be disabled in settings.

Opponent Memory tracks opponents by temporary in-game Player IDs rather than names. Match data stays in memory and is cleared when the match ends, a new match starts, or the plugin is unloaded. Only plugin settings are saved.

## Configuration

Open `PLUGINS -> Opponent Memory -> Settings` (or `PLUGINS -> Manage Plugins... -> Opponent Memory -> Settings`).

* **General:** encounter counts, last combat damage, highlighting, placement side, ghost encounters, and hiding the overlay when Hearthstone is not in focus
* **Visual:** positioning, per-row alignment, scale, font, text style, and opacity
* **Colors:** normal text, last-opponent, combat-result, and background colors
* **Opponent info:** tavern tier visibility, tier-change pulse toggle, stronger pulse animation toggle, pulse duration, badge style, shield and hexagon background color, size, and spacing before damage

The default layout uses shields on the left, hidden encounter counts, and last combat damage on the right. Existing settings are preserved when upgrading; use **Reset settings**, then **Apply**, to use the new defaults.

Use the `↻` button beside the installed version to check for updates. Checks run only when pressed and do not download or install files automatically.

## Limitations

* Battlegrounds Duos is not supported. The overlay stays hidden and encounter tracking stops outside Solo Battlegrounds.
* Tavern tiers and combat results depend on the information available to HDT. Missing data is not presented as a confirmed value.

## Installation (HDT 1.61+)

Because official plugin support was removed from Hearthstone Deck Tracker on November 30, 2026, install and run this plugin together with **[HDT-Plugin-Loader](https://github.com/numbereleven-a/HDT-Plugin-Loader)**:

1. Download the ZIP from the [latest release](https://github.com/numbereleven-a/HDT-OpponentMemory/releases/latest).
2. Extract `OpponentMemory.dll` into `%appdata%\HearthstoneDeckTracker\Plugins` (create the `Plugins` folder if it does not exist).
3. Download and extract **[HDT-Plugin-Loader](https://github.com/numbereleven-a/HDT-Plugin-Loader/releases/latest)** into any convenient folder.
4. Launch HDT via `HDT-Plugin-Loader.exe` and configure **Opponent Memory** from the **`PLUGINS`** menu in HDT's top bar.

If the plugin does not appear, right-click `OpponentMemory.dll`, open **Properties**, and select **Unblock** if available.

## Download

[![GitHub Latest](https://img.shields.io/github/v/release/numbereleven-a/HDT-OpponentMemory)](https://github.com/numbereleven-a/HDT-OpponentMemory/releases/latest)
[![GitHub Downloads](https://img.shields.io/github/downloads/numbereleven-a/HDT-OpponentMemory/total)](https://github.com/numbereleven-a/HDT-OpponentMemory/releases)

## License

[MIT](LICENSE)

## ☕ Support development

If you find this project useful, you can support its continued development.

- **Boosty** — [boosty.to/numbereleven](https://boosty.to/numbereleven)
- **Telegram Wallet** — USDT on the TON network

![TON wallet QR code](.github/assets/TON.png)

~~~
UQCPR4mSZ_FgQ54Ng-0pHg8ZuBA3OtPQFccw9CKCyFGWBPFU
~~~

Thank you for your support!
