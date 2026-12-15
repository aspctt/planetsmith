# <p align=center style="text-align: center;"> Planetsmith </p>

<p align="center" style="text-align: center;">
	<img alt="Version" src="https://img.shields.io/badge/Version-2.3.0-orange">
	<img alt="Available for" src="https://img.shields.io/badge/Available_for-1.6_|_1.7-blue">
	<img alt="License" src="https://img.shields.io/badge/License-GPL--3.0--or--later-red">
</p>

<p align="center" style="text-align: center;">
	<a alt="Buy Me a Coffee" href="https://buymeacoffee.com/aspctt"><img alt="Buy Me a Coffee" height="40" src="https://cdn.jsdelivr.net/npm/@intergrav/devins-badges@3/assets/compact/donate/buymeacoffee-singular_vector.svg"></a>
</p>

<p align="center" style="text-align: center;">
	<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3773634615"><img src="https://cdn.jsdelivr.net/npm/@intergrav/devins-badges@3/assets/compact-minimal/available/steam_vector.svg" alt="Available on the Steam Workshop"></a>
	<a href="https://github.com/aspctt/planetsmith"><img src="https://cdn.jsdelivr.net/npm/@intergrav/devins-badges@3/assets/compact-minimal/available/github_vector.svg" alt="Available on GitHub"></a>
</p>

<p align="center" style="text-align: center;">
	<img alt="One Planetsmith world three ways: the normal planet view, the prevailing wind map mode and the rainfall map mode" src="docs/img/readme.webp">
</p>

## Description

Planetsmith is a world generation mod for RimWorld. It works out a planet's climate first, with prevailing winds, rain shadows, ocean currents, seasons and rivers, and then lets every biome compete for the ground that suits it. Deserts end up behind mountain ranges and along cold coasts, continental interiors dry out, and monsoon coasts stay green. Rivers, roads, factions and landmarks still generate as normal, unless the [Settlements Addon](https://github.com/aspctt/planetsmith-addon-settlements) takes over the settlements and roads.

Planetsmith is an original, independent, clean-room implementation. It is **not** derived from, affiliated with, or endorsed by any other mod, and it shares no code with any other mod (see [NOTICE](./NOTICE)). Its *feature set* was inspired by the now-abandoned mod Realistic Planets 2; its *code* is entirely new.

**[Read the guide](https://aspctt.github.io/planetsmith/)** for every control, every map mode and how the climate is worked out.

## Features

* **A climate simulation**: temperature, rainfall belts that follow a wandering storm track, rain shadows, moisture carried inland, ocean currents, seasons, monsoons, drainage, lakes and wetlands, each stage building on the last.
* **Biomes that compete for ground**, including biomes from other mods, with no patches needed.
* **Seasons in play** that follow the planet's axial tilt and its distance from the sea.
* **Per-planet controls**: sea level, axial tilt, nine climate dials, and a switch, frequency and score offset for every biome. Any of it can be saved as a preset.
* **Thirteen map modes**, each with a legend, from prevailing wind and rain shadow to Köppen climate zones.
* **A tile's climate explained** in the game's own Terrain tab, so you can see why a place got its biome.

## Compatibility

On RimWorld 1.6 the mod stays at version 1.3.0, and everything newer is for 1.7.

Biome mods work out of the box. Planetsmith also works alongside Geological Landforms, Worldbuilder, My Little Planet, Borders of the Rim, Realistic Axial Tilt and Earth-like planet. Alien Worlds planet types are left alone unless a mod [opts them in](https://aspctt.github.io/planetsmith/#planet-types). It is not compatible with Realistic Planets or Tilt the Planet. The [guide](https://aspctt.github.io/planetsmith/#compat) has the details.

## Installation

Subscribe on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3773634615), or place the `planetsmith` folder from the release zip inside your RimWorld `Mods` folder (e.g. `.../steamapps/common/RimWorld/Mods/planetsmith`), then enable it in the in-game mod list below its dependencies.

**REMOVE ANY OLD VERSIONS BEFORE INSTALLING.**

## Dependencies

* [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) (`brrainz.harmony`): must load before Planetsmith.

## Licensing

This work is licensed as follows:

* [GNU General Public License, version 3 or (at your option) any later version](https://www.gnu.org/licenses/gpl-3.0.en.html) (GPLv3-or-later). See [LICENSE](./LICENSE).
	+ You are free to:
		- Use : run the program for any purpose.
		- Study & modify : access the source code and change it to suit your needs.
		- Share : redistribute copies, with or without changes.
	+ Under the following terms:
		- Copyleft : any distributed derivative work must also be licensed under the GPLv3, and its complete corresponding source code must be made available.
		- License and copyright notice : you must retain this license, the copyright notice, and a statement of any changes made.
		- No additional restrictions : you may not impose further legal terms or technological measures that restrict the freedoms this license grants.

Please note the copyrights and trademarks in [NOTICE](./NOTICE).

## Credits

### Core Team

* aspctt: design, programming, project lead

### Dependencies and tools

* Andreas Pardeike (brrainz): Harmony runtime patching library: [github](https://github.com/pardeike/Harmony)

### Translations

* ylc395: Simplified Chinese: [github](https://github.com/ylc395)

### Acknowledgements

* koth-87: author of Realistic Planets 2, whose feature set inspired Planetsmith's design. Planetsmith is a clean-room reimplementation and contains none of its code.
* Ludeon Studios: for RimWorld and its modding support.
