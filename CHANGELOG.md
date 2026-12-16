# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- The guide names three more parts of the storm track that other mods can rely on: its belt latitude, its constructor and its North and South arrays

## [2.3.1] - 2026-12-16

### Fixed

- Biomes that only grow at certain heights, such as Gulden Biome's forest, are listed in the biome menu and follow Worldbuilder's biome settings, where Planetsmith took them for sea

## [2.3.0] - 2026-12-16

### Added

- Mods built on Planetsmith can keep settings of their own with each planet, in presets and saves included, behind a button in the Planetsmith window, and add map modes to the list; the guide explains how
- The guide names five more parts of the climate model that other mods can rely on, from the dials a world was made with to its prevailing wind

### Fixed

- Going back from the landing site page keeps the planet's Planetsmith settings, as the game keeps its own, where they used to go back to the defaults

## [2.2.1] - 2026-12-14

### Fixed

- A planet made smaller or larger with My Little Planet or Worldbuilder keeps the climate its seed has at the normal size; smaller ones came out too wet, with mild interiors and few deserts, and the normal size is unchanged
- Caravan routes follow the planet's own seasons as soon as a save is loaded, where they used the game's until the next day

## [2.2.0] - 2026-12-13

### Changed

- A seed makes a slightly different world than it did in 2.1.0, mostly through its lakes, and a clearly drier or wetter one when its rainfall is not Normal; worlds already generated stay as they are
- The shores of inland lakes are marshy where the climate is wet enough

### Fixed

- Inland lakes hold water at any height; nearly every hollow more than 30 m above the sea was left as dry, flat ground, so most worlds now have several times as many lakes
- Lakes stop at the rim of their hollow, where they used to spill over it and run down the next valley, sometimes all the way to the coast
- Monsoons bring less rain to a dry world and more to a wet one; they brought the same to both, which left the tropics of a dry world wetter than its equator
- The seasons follow the tilt with Realistic Axial Tilt and Worldbuilder both installed, where every new world used to get the seasons of an ordinary tilt
- Realistic Axial Tilt's Axial effect slider counts toward the seasons biomes are chosen for, which were too harsh on steeply tilted worlds
- Land biomes of other mods that score well on water no longer leave dry tiles in lakes or take the polar sea, as Alpha Biomes' propane lakes did on cold planets

## [2.1.0] - 2026-12-13

### Added

- Alien Worlds planet types can now be opted in, by their own mod or any other; Planetsmith then builds the planet around the type's own temperatures, seasons, rainfall and biomes ([how to](https://aspctt.github.io/planetsmith/#planet-types))

### Fixed

- Planetsmith no longer skips every Worldbuilder preset when Alien Worlds is installed as well
- The biome menu no longer hides biomes an Alien Worlds planet type bans after switching back to the ordinary planet
- Biomes that only grow on flat land, such as Alpha Biomes' tar pits, are no longer taken for sea and missing from the biome menu
- Coastal influence at its highest could leave some desert coasts with rainfall below zero

## [2.0.1] - 2026-12-13

### Fixed

- Lava fields, scarlands and glacial plains now follow the seed; they used to keep the patches of the first world generated since the game started, so the same seed could give a different planet

## [2.0.0] - 2026-12-12

### Added

- A storm track that wanders toward the poles and back on its way round the planet, bent by mountains, and takes the belts of wind and rain with it, so biomes no longer sit in straight stripes
- A Storm track meander dial, from straight belts to far wilder swings
- A Prevailing wind map mode, with arrows showing where the wind blows
- A Biomes map mode in bright, contrasting colours, with each biome's share of the land
- Legends for every map mode
- The Terrain tab lists what shaped a tile: its climate zone, effective moisture, distance from the sea, prevailing wind and more
- A Last world column in the biome menu, showing how much of the land each biome took

### Changed

- The 1.7 version is now built for 1.7 itself, on .NET 10, while 1.6 keeps the 1.3.0 build without the additions above
- A seed makes a different world than it did in 1.3.0; worlds already generated stay as they are
- World generation uses every processor core, which halves the time Planetsmith adds to a default world
- On 1.7, textures ship as plain image files, which the game loads and caches on its own; 1.6 keeps the asset bundle

### Fixed

- Cold Extreme Desert mountains on 1.7 no longer miss their snowy textures

## [1.3.0] - 2026-12-05

### Added

- Simplified Chinese translation, by ylc395
- A button in the mod settings that saves the world being played as a preset
- Tooltips on the biome menu's Frequency and Score offset columns, explaining why frequency cannot help a biome that scores zero or below
- A Köppen climate zones map mode, with a legend of the classes on the planet

### Changed

- Seasons in play now follow the planet's axial tilt, the Season intensity dial and distance from the sea, on newly generated worlds; games already under way keep their seasons
- Seasons swing at most 40 degrees either way, which keeps steeply tilted worlds livable
- Worldbuilder's axial tilt no longer changes the seasons on worlds Planetsmith builds, since Planetsmith's own tilt sets them
- Map modes a world has no data for now read "not in this world", with a tooltip saying why

### Fixed

- Map modes worked out during generation are now kept in the save and come back after loading; games saved with 1.2.2 or older still show them greyed out
- Prevailing winds blew the wrong way round, so rain shadows and wet coasts sat on the opposite side of land from where RimWorld's east and west put them
- With sea level control set for more land, some of the exposed sea floor kept the Ocean biome on dry land

## [1.2.2] - 2026-10-17

### Added

- RimWorld 1.7 support, running the same build as 1.6
- Translation support: every menu, tooltip and message now reads its text from a language file
- A biome menu switch that keeps raised offsets to ground the biome would accept, so raised Scarlands stay with their ruins
- The log lists the most common biomes and how much ground is waterlogged in each band of latitude

### Changed

- Equatorial interiors stay wet far from the sea, so rainforest takes more of the equator from temperate forest
- Swamps and bogs form wherever the climate leaves water standing, not only under heavy rain, so cool lowlands get their wetlands and the tropics fewer
- Odyssey's grasslands hold back from the humid tropics, leaving the wettest equatorial ground to rainforest

### Fixed

- The map mode button showing on maps in orbit, where the planet is only a backdrop

## [1.2.1] - 2026-08-04

### Changed

- Narrower subtropical dry belt: on the same world the 30 to 40 degree band went from 80% arid to 57%, while the true deserts either side of the tropics are untouched
- Realistic Axial Tilt sets the tilt whenever it is installed, including alongside Worldbuilder
- The climate Planetsmith builds is reported to the log, band by band

### Fixed

- Worldbuilder's biome frequency and offset sliders doing nothing with Planetsmith installed
- A biome turned down in Planetsmith's menu surviving on ground no biome really suits
- A crash with biome mods that ship placeholder biomes without a worker, which left the world with the game's own biomes
- Backing out of world generation reporting errors

## [1.2.0] - 2026-08-04

### Added

- Realistic Axial Tilt support: it owns the planet's tilt and Planetsmith builds the climate around it, except alongside Worldbuilder, where Planetsmith's own tilt slider stays

### Changed

- Textures ship in an asset bundle, for faster loading and lower memory use

### Fixed

- Steeply tilted worlds getting polar ice caps when Realistic Axial Tilt set the tilt

## [1.1.0] - 2026-08-02

### Added

- Rain shadow map mode, showing where the air has been dried out

### Changed

- Rain shadows carry twenty or thirty tiles downwind instead of stopping at the foot of a range, and end at open sea
- Two ranges in a row dry the air further than one
- Slopes are judged against the rises a planet actually has, so a range's two flanks get different weather

## [1.0.1] - 2026-08-01

### Changed

- Stronger rain on the windward side of mountain ranges

### Fixed

- Unbroken desert bands, missing rivers and tuning dials that seemed to do nothing, all caused by the subtropical high driving rainfall to zero
- Tiles drowned by a higher sea level keeping their land biomes, which left forests on the sea floor and cost the world its rivers
- Moving the sea level dragging the sea floor thousands of metres deeper than anything the game makes
- The biome list crashing on the world creation page with some mod lists

## [1.0.0] - 2026-07-29

First release.

[Unreleased]: https://github.com/aspctt/planetsmith/compare/2.3.1...HEAD
[2.3.1]: https://github.com/aspctt/planetsmith/compare/2.3.0...2.3.1
[2.3.0]: https://github.com/aspctt/planetsmith/compare/2.2.1...2.3.0
[2.2.1]: https://github.com/aspctt/planetsmith/compare/2.2.0...2.2.1
[2.2.0]: https://github.com/aspctt/planetsmith/compare/2.1.0...2.2.0
[2.1.0]: https://github.com/aspctt/planetsmith/compare/2.0.1...2.1.0
[2.0.1]: https://github.com/aspctt/planetsmith/compare/2.0.0...2.0.1
[2.0.0]: https://github.com/aspctt/planetsmith/compare/1.3.0...2.0.0
[1.3.0]: https://github.com/aspctt/planetsmith/compare/1.2.2...1.3.0
[1.2.2]: https://github.com/aspctt/planetsmith/compare/1.2.1...1.2.2
[1.2.1]: https://github.com/aspctt/planetsmith/compare/1.2.0...1.2.1
[1.2.0]: https://github.com/aspctt/planetsmith/compare/1.1.0...1.2.0
[1.1.0]: https://github.com/aspctt/planetsmith/compare/1.0.1...1.1.0
[1.0.1]: https://github.com/aspctt/planetsmith/compare/1.0.0...1.0.1
[1.0.0]: https://github.com/aspctt/planetsmith/releases/tag/1.0.0
