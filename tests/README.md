# Planetsmith tests

`Run-Tests.ps1` generates worlds inside RimWorld 1.7 and compares their statistics with a saved baseline. It builds Planetsmith and the test runner, starts the game with a separate save data folder and no window, and closes it again once the worlds are measured. A run of the baseline job takes about 35 seconds.

```powershell
./tests/Run-Tests.ps1                     # the baseline job
./tests/Run-Tests.ps1 -Job determinism    # the same worlds in two orders, which must match
./tests/Run-Tests.ps1 -Job variety        # extreme world settings and Planetsmith presets
./tests/Run-Tests.ps1 -Job planet-sizes   # smaller and larger planets, which have to keep their climate
./tests/Run-Tests.ps1 -Job rat            # with Realistic Axial Tilt
./tests/Run-Tests.ps1 -Job full           # with the full mod list the hugslib reference logs come from
./tests/Run-Tests.ps1 -Job worldbuilder   # with Worldbuilder, which patches the seasons as well
./tests/Run-Tests.ps1 -Job rat-worldbuilder   # with both, which leave the seasons to each other
./tests/Run-Tests.ps1 -Job alienworlds    # Alien Worlds planet types, opted in and not
./tests/Run-Tests.ps1 -Job alienworlds-worldbuilder   # the same with Worldbuilder, where planet types are presets
./tests/Run-Tests.ps1 -Job gulden         # with Gulden Biome, whose forest only grows in a band of height
./tests/Run-Tests.ps1 -UpdateBaseline     # keep this run as the new baseline
```

Steam has to be running, since Harmony and the helper mods load from the Workshop. The script installs the fresh build of `Mod/` as its own mod, `Mods/planetsmith-test-build` with the package id `aspctt.planetsmith.testbuild`, and runs it wherever a profile names Planetsmith. Under Planetsmith's own id it would clash with the copy installed for playing, which is never touched. The runner installs itself to `Mods/planetsmith-test-runner` and does nothing unless the game is started with `-planetsmithtest`, apart from adding its test planet types and opt-ins where Toxic World is active. Both show up in the game's mod list, switched off. The player's own config, mod list and saves are never touched either. 1.7 writes its log to the player's data folder whatever save data folder it is given, so the script copies the run's log into `output/` and puts the player's own `Player.log` and `Player-prev.log` back afterwards.

## Unit tests

`tests/Unit` holds plain unit tests for the code that runs without the game, the climate math, the Köppen classes, the prevailing wind directions, the storm track, how far water rises in a hollow and how far a distance reaches on planets of other sizes. They take a second and need no game running, though the game has to be installed: they borrow Vector3 and Mathf from its `UnityStubs.dll`, the engine's own copy of the Unity API. The copy in the NuGet reference package has no code behind its declarations, so GitHub's build cannot run them.

```powershell
dotnet test tests/Unit/Planetsmith.UnitTests.csproj
```

Everything that needs a world, which is most of Planetsmith, is covered by the jobs above instead.

## Layout

- `jobs/` holds the jobs. Each names a mod profile and lists the worlds to generate, with the settings the world creation page offers. A world with `saveAndLoad` set is also saved and loaded back, and one with `preset` set uses that Planetsmith preset instead of the defaults. One with `planetType` set is made as that Alien Worlds planet type, or as that Worldbuilder preset where the profile has Worldbuilder, and `shouldStandAside` says Planetsmith has to leave it alone. `withoutFactions` takes factions off the creation page's list and `withFactions` adds some. The runner otherwise passes the list on as it is, along with the page's pollution. One with `sameClimateAs` set has to come out with exactly the climate of the world it names. `techLevel` is the highest there is on the world, for a profile with World Tech Level. `planetSize` makes the planet in another size, as My Little Planet and Worldbuilder do, and `similarClimateTo` names the world whose climate it then has to keep. A job with `checkReversedOrder` set runs a second time in a new game, with its worlds in the opposite order.
- `presets/` holds Planetsmith presets in the mod's own preset format. The script installs them into the test save data folder before every run, so a preset saved from the game can be dropped in as it is.
- `profiles/` holds the mod lists, one package id per line in load order.
- `baselines/` holds the last accepted result of each job. The first run of a job saves one.
- `Unit/` is the unit test project.
- `Runner/` is the source of the runner mod, and `RunnerMod/` the mod folder it builds into. Its `AlienWorlds` folder holds planet types made for the tests, the defs that opt them in and a plain Worldbuilder preset, and only loads in the two Alien Worlds profiles.
- `Harness.psm1` is the part of `Run-Tests.ps1` that installs the builds under test, starts the game on a job and reads its results. The test scripts of mods built on Planetsmith use it too.
- `output/` holds the test save data, the game's logs and every run's results. It is not tracked.

## Testing a mod built on Planetsmith

A mod can run its own jobs on this runner from a checkout next to this one. Its script imports `Harness.psm1`, calls `New-TestHarness` with its own tests folder and installs Planetsmith, the runner and itself from there. To measure what it adds to a world, it brings a mod of its own that references `PlanetsmithTestRunner.dll` and listens to two events: `TestRun.WorldMeasured` for every finished world and `WorldRoundTrip.WorldReloaded` for one that was saved and loaded back. Both hand over the world and its report, which takes further sections through `WorldReport.sections`. `Fingerprint` makes the hashes worlds are compared by.

## Reading the results

Each world gets three fingerprints. The tile fingerprint hashes every tile's final elevation, hilliness, temperature, rainfall, swampiness, biome and rivers. The climate fingerprint hashes the fields Planetsmith works out during generation for the map modes. The season fingerprint hashes how far the game swings each tile's temperature through the year once play begins, which the tiles do not store. Matching fingerprints mean the worlds are identical.

A world that is saved and loaded back is checked tile by tile against the world as generated. The game rounds tile data as it saves it, to whole metres, tenths of a degree, whole millimetres and 255 steps of swampiness, so only a difference beyond that rounding counts. Planetsmith's climate fields are checked too, value by value, allowing for the 16-bit floats they are saved as, and so is every tile's seasonal swing, which is built from them. The costs the game plans caravan routes by are worked out again after loading and have to come out the same, since it works them out while loading and a season that started late would be missing from them. The same save is then loaded again with the climate fields and both seasons marks taken out, as a game saved with Planetsmith 1.2.2 or older, and has to load without errors, leave those map modes unavailable and keep the game's own seasons. It is loaded a third time with only the two seasons marks taken out, as a save from before the seasons followed Planetsmith, and has to keep its climate fields and still the game's own seasons. The last two are without the second seasons mark, which nothing up to 2.1.0 wrote, and the first of them also without the storm track, as a save from 1.3.0, which has to show straight belts of wind and count its distances in its own tiles. Both have to keep their climate fields and the seasons the world was played with: the game's own where Realistic Axial Tilt and Worldbuilder leave them to each other, and the same as before anywhere else.

A planet made in another size has to stay close to the ordinary one, down to three steps smaller: within 1.5% of its rain, 0.2 degrees of its seasonal swing and 1 point of every biome's and climate class's share of the land. A world with few tiles can ask for a wider margin with `similarityMargin`. Sizes 5 and 6 only have to come out without errors. Lakes and rivers are left to the baseline, since wide tiles draw them coarser.

A job that also runs in the opposite order has to give the same worlds both ways. The game and mods can keep something from the first world of a session and use it for every later one, which makes a planet depend on what was generated before it. Repeating a world in one session cannot show that, since every repeat gets the same leftovers, so the script starts the game again.

The worlds table shows whose seasons the game plays on each world, and a world's `seasons` tag in the job says whose they have to be. That is `Planetsmith` unless it says `OtherMod`, or `Unclaimed` where two mods leave them to each other and Planetsmith steps in. Where they are Planetsmith's, every surface tile is checked against them, and a tile where the game used other seasons fails the run: that is what another mod patching the seasons after Planetsmith would look like.

When a world changed, the script lists what moved by more than its tolerance: biome and Köppen climate class shares over the planet and in each 10 degree band, mean rainfall, temperature and seasonal swing, the arid, soaked and waterlogged shares, the land with rivers and the lakes. Errors logged by any mod during generation fail the run, and so does a tile whose biome disagrees with the water: a sea, lake or sea ice biome on land, or a land biome under the sea. So does a dry tile with a biome Planetsmith's probe takes for water, since the probe decides what the biome menu lists. On an Alien Worlds planet type, any tile with a biome the type bans fails it too, and so does a planet Planetsmith built when it should have stood aside, or the other way round.

Planetsmith's own passes are timed as well. When they take more than a quarter longer than in the baseline, and also a larger share of the whole generation, the script warns and names the passes that slowed. A busy computer slows every step alike, so the share keeps it from warning about that, but timings are only worth comparing between runs on an otherwise idle computer. Record a baseline with `-UpdateBaseline` while nothing else is running.
