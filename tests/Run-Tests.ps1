#Requires -Version 7
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (C) 2026 aspctt

<#
.SYNOPSIS
	Generates the worlds in a test job inside RimWorld and compares them with a baseline.

.DESCRIPTION
	Builds Planetsmith and the test runner, installs both, writes a separate save data
	folder with the job's mod list, then starts RimWorld with -planetsmithtest. The
	runner generates each world, writes its statistics and closes the game. This script
	then reports what changed against tests/baselines/<job>.json.
	
	Steam has to be running, since Harmony and the other helper mods come from the
	Workshop. The player's own config, mod list, saves and installed copy of Planetsmith
	are never touched: the build under test is installed as a mod of its own.

.EXAMPLE
	./Run-Tests.ps1
	./Run-Tests.ps1 -Job determinism
	./Run-Tests.ps1 -UpdateBaseline
#>

param(
	# A file in tests/jobs, without the extension.
	[string]$Job = "baseline",
	[string]$GameDir = "S:\SteamLibrary\steamapps\common\RimWorld",
	# Save this run as the job's new baseline.
	[switch]$UpdateBaseline,
	[int]$TimeoutMinutes = 20
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

#### Constants

$REPO_ROOT = Split-Path $PSScriptRoot -Parent
$TESTS_ROOT = $PSScriptRoot
$OUTPUT_ROOT = Join-Path $TESTS_ROOT "output"
$SAVE_DATA = Join-Path $OUTPUT_ROOT "savedata"
$TEST_FOLDER = Join-Path $SAVE_DATA "PlanetsmithTest"
$RUNNER_INSTALL = Join-Path $GameDir "Mods\planetsmith-test-runner"

# The build under test is installed as its own mod under its own package id. Under
# Planetsmith's id it would clash with the player's installed copy, and the game turns
# away the second of two local mods sharing an id, which could be the player's own.
# Profiles name Planetsmith by its real id, and runs use this one in its place.
$PLANETSMITH_ID = "aspctt.planetsmith"
$TEST_BUILD_ID = "aspctt.planetsmith.testbuild"
$TEST_BUILD_INSTALL = Join-Path $GameDir "Mods\planetsmith-test-build"
$GAME_EXE = Join-Path $GameDir "RimWorld.exe"
$GAME_PROCESS = "RimWorld"

# 1.7 always writes its log to the player's own data folder, whatever -savedatafolder
# says, and moves the one before it to Player-prev.log. Both are put back after a run.
$PLAYER_LOGS = Join-Path ([Environment]::GetFolderPath("LocalApplicationData") + "Low") "Ludeon Studios\RimWorld by Ludeon Studios\Logs"
$PLAYER_LOG_NAMES = "Player.log", "Player-prev.log"

# Differences smaller than these are reported as unchanged. Shares are fractions of
# land, so 0.005 is half a percentage point.
$SHARE_TOLERANCE = 0.005
$RAINFALL_TOLERANCE = 0.03
$TEMPERATURE_TOLERANCE = 0.2
$SWING_TOLERANCE = 0.2
$LAKE_TOLERANCE = 0.05

# How far the climate of one planet made in two sizes may differ, as a fraction of its rain,
# in degrees of seasonal swing and in shares of the land. Coasts and mountains are drawn
# coarser by wider tiles, so some difference is expected. These sit just above the worst of
# it, since a single pass counting in plain tiles again only moves them by a little more. A
# world can ask for a wider margin.
$SIZE_RAINFALL_TOLERANCE = 0.015
$SIZE_SWING_TOLERANCE = 0.2
$SIZE_SHARE_TOLERANCE = 0.01

# How much slower Planetsmith's passes may get before a run says so, as a fraction, and
# the least time that counts. Timings vary a lot with whatever else the computer is
# doing, so this only warns, and only when Planetsmith's share of the whole generation
# grew as well: a busy computer slows every step alike and leaves the share unchanged.
$SPEED_TOLERANCE = 0.25
$SPEED_MINIMUM_MS = 50

#### Private Functions

function Write-Step([string]$Text) {
	Write-Host "== $Text" -ForegroundColor Cyan
}

# Mirrors a folder into the game's Mods, so nothing stale is left behind.
function Install-Mod([string]$Source, [string]$Destination) {
	robocopy $Source $Destination /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
	if ($LASTEXITCODE -ge 8) {
		throw "Installing $Destination failed (robocopy exit code $LASTEXITCODE)."
	}
}

# Reads a profile's package ids, leaving out comments and expansions that are not installed.
function Read-Profile([string]$Name) {
	$path = Join-Path $TESTS_ROOT "profiles\$Name.txt"
	if (-not (Test-Path $path)) {
		throw "No profile named '$Name' in tests/profiles."
	}
	
	$installed = Get-ChildItem (Join-Path $GameDir "Data") -Directory | ForEach-Object Name
	$expansions = @{
		"ludeon.rimworld.royalty" = "Royalty"
		"ludeon.rimworld.ideology" = "Ideology"
		"ludeon.rimworld.biotech" = "Biotech"
		"ludeon.rimworld.anomaly" = "Anomaly"
		"ludeon.rimworld.odyssey" = "Odyssey"
	}
	$ids = foreach ($line in Get-Content $path) {
		$id = $line.Trim()
		if ($id -eq "" -or $id.StartsWith("#")) {
			continue
		}
		if ($expansions.ContainsKey($id) -and $installed -notcontains $expansions[$id]) {
			continue
		}
		$id = $id.ToLowerInvariant()
		if ($id -eq $PLANETSMITH_ID) {
			$id = $TEST_BUILD_ID
		}
		$id
	}
	return $ids
}

function Write-ModsConfig([string[]]$Ids) {
	# Same layout as the game's own ModsConfig.xml. knownExpansions stops the game from
	# announcing each expansion as newly installed on the first start.
	$version = (Get-Content (Join-Path $GameDir "Version.txt") -Raw).Trim()
	$lines = @('<?xml version="1.0" encoding="utf-8"?>', "<ModsConfigData>", "`t<version>$version</version>", "`t<activeMods>")
	$lines += $Ids | ForEach-Object { "`t`t<li>$_</li>" }
	$lines += @("`t</activeMods>", "`t<knownExpansions>")
	$lines += $Ids | Where-Object { $_.StartsWith("ludeon.rimworld.") } | ForEach-Object { "`t`t<li>$_</li>" }
	$lines += @("`t</knownExpansions>", "</ModsConfigData>")
	
	$config = Join-Path $SAVE_DATA "Config"
	New-Item -ItemType Directory -Force $config | Out-Null
	Set-Content -Path (Join-Path $config "ModsConfig.xml") -Value $lines -Encoding utf8NoBOM
}

function Format-Share([double]$Value) {
	return "{0:P1}" -f $Value
}

# Lists what moved between a baseline world and a new one, biggest changes first.
function Compare-World($Old, $New) {
	$changes = [System.Collections.Generic.List[object]]::new()
	
	function Add-Change([string]$Where, [string]$What, [string]$Before, [string]$After, [double]$Size) {
		$changes.Add([pscustomobject]@{ Where = $Where; What = $What; Before = $Before; After = $After; Size = $Size })
	}
	
	# Compare two lists of biome shares, including biomes only one side has
	function Compare-Biomes([string]$Where, $OldBiomes, $NewBiomes) {
		$before = @{}
		$after = @{}
		foreach ($entry in @($OldBiomes)) { $before[$entry.biome] = [double]$entry.share }
		foreach ($entry in @($NewBiomes)) { $after[$entry.biome] = [double]$entry.share }
		foreach ($biome in @($before.Keys) + @($after.Keys) | Sort-Object -Unique) {
			$oldShare = $before[$biome] ?? 0.0
			$newShare = $after[$biome] ?? 0.0
			if ([math]::Abs($newShare - $oldShare) -ge $SHARE_TOLERANCE) {
				Add-Change $Where $biome (Format-Share $oldShare) (Format-Share $newShare) ([math]::Abs($newShare - $oldShare))
			}
		}
	}
	
	# The planet as a whole
	if ([math]::Abs($New.meanRainfall - $Old.meanRainfall) -ge $Old.meanRainfall * $RAINFALL_TOLERANCE) {
		Add-Change "planet" "mean rainfall" ("{0:F0}mm" -f $Old.meanRainfall) ("{0:F0}mm" -f $New.meanRainfall) 1
	}
	if ([math]::Abs($New.meanTemperature - $Old.meanTemperature) -ge $TEMPERATURE_TOLERANCE) {
		Add-Change "planet" "mean temperature" ("{0:F1}C" -f $Old.meanTemperature) ("{0:F1}C" -f $New.meanTemperature) 1
	}
	if ([math]::Abs($New.riverShare - $Old.riverShare) -ge $SHARE_TOLERANCE) {
		Add-Change "planet" "land with rivers" (Format-Share $Old.riverShare) (Format-Share $New.riverShare) 1
	}
	if ($Old.PSObject.Properties.Name -contains "lakeTiles" -and [math]::Abs($New.lakeTiles - $Old.lakeTiles) -gt $Old.lakeTiles * $LAKE_TOLERANCE) {
		Add-Change "planet" "lakes" "$($Old.lakes) over $($Old.lakeTiles) tiles" "$($New.lakes) over $($New.lakeTiles) tiles" 1
	}
	Compare-Biomes "planet" $Old.biomes $New.biomes
	
	# Köppen classes and seasonal swings came later than the first baselines, so an older
	# one has none to compare
	$hasKoppen = $Old.PSObject.Properties.Name -contains "koppen"
	if ($hasKoppen) {
		Compare-Biomes "planet" $Old.koppen $New.koppen
	}
	$hasSwing = $Old.PSObject.Properties.Name -contains "meanSeasonalSwing"
	if ($hasSwing -and [math]::Abs($New.meanSeasonalSwing - $Old.meanSeasonalSwing) -ge $SWING_TOLERANCE) {
		Add-Change "planet" "seasonal swing" ("{0:F1}C" -f $Old.meanSeasonalSwing) ("{0:F1}C" -f $New.meanSeasonalSwing) 1
	}
	
	# Each band of latitude
	for ($index = 0; $index -lt $New.bands.Count; $index++) {
		$oldBand = $Old.bands[$index]
		$newBand = $New.bands[$index]
		if ($oldBand.landTiles -eq 0 -or $newBand.landTiles -eq 0) {
			continue
		}
		
		$where = $newBand.band
		if ([math]::Abs($newBand.meanRainfall - $oldBand.meanRainfall) -ge $oldBand.meanRainfall * $RAINFALL_TOLERANCE) {
			Add-Change $where "mean rainfall" ("{0:F0}mm" -f $oldBand.meanRainfall) ("{0:F0}mm" -f $newBand.meanRainfall) 0.5
		}
		if ($hasSwing -and [math]::Abs($newBand.meanSeasonalSwing - $oldBand.meanSeasonalSwing) -ge $SWING_TOLERANCE) {
			Add-Change $where "seasonal swing" ("{0:F1}C" -f $oldBand.meanSeasonalSwing) ("{0:F1}C" -f $newBand.meanSeasonalSwing) 0.5
		}
		foreach ($field in "aridShare", "soakedShare", "waterloggedShare") {
			$difference = [math]::Abs($newBand.$field - $oldBand.$field)
			if ($difference -ge $SHARE_TOLERANCE * 2) {
				Add-Change $where ($field -replace "Share$", "") (Format-Share $oldBand.$field) (Format-Share $newBand.$field) $difference
			}
		}
		Compare-Biomes $where $oldBand.biomes $newBand.biomes
		if ($hasKoppen) {
			Compare-Biomes $where $oldBand.koppen $newBand.koppen
		}
	}
	
	return $changes
}

# Lists what differs too much between one planet made in two sizes.
function Compare-PlanetSizes($Ordinary, $Resized) {
	$margin = $Resized.similarityMargin
	if ([math]::Abs($Resized.meanRainfall / $Ordinary.meanRainfall - 1) -gt $SIZE_RAINFALL_TOLERANCE * $margin) {
		"mean rainfall {0:F0}mm against {1:F0}mm" -f $Resized.meanRainfall, $Ordinary.meanRainfall
	}
	if ([math]::Abs($Resized.meanSeasonalSwing - $Ordinary.meanSeasonalSwing) -gt $SIZE_SWING_TOLERANCE * $margin) {
		"seasonal swing {0:F1}C against {1:F1}C" -f $Resized.meanSeasonalSwing, $Ordinary.meanSeasonalSwing
	}
	
	# Compare the shares of the biomes and climate classes, including any only one size has
	foreach ($list in "biomes", "koppen") {
		$ordinaryShares = @{}
		$resizedShares = @{}
		foreach ($entry in @($Ordinary.$list)) { $ordinaryShares[$entry.biome] = [double]$entry.share }
		foreach ($entry in @($Resized.$list)) { $resizedShares[$entry.biome] = [double]$entry.share }
		foreach ($name in @($ordinaryShares.Keys) + @($resizedShares.Keys) | Sort-Object -Unique) {
			$ordinaryShare = $ordinaryShares[$name] ?? 0.0
			$resizedShare = $resizedShares[$name] ?? 0.0
			if ([math]::Abs($resizedShare - $ordinaryShare) -gt $SIZE_SHARE_TOLERANCE * $margin) {
				"$name $(Format-Share $resizedShare) against $(Format-Share $ordinaryShare)"
			}
		}
	}
}

# Warns when Planetsmith's passes got slower than in the baseline, naming the passes that did.
function Compare-Speed($Old, $New) {
	# Baselines from before pass timings were recorded have none to compare
	if (-not $Old.PSObject.Properties["planetsmithMilliseconds"] -or $Old.planetsmithMilliseconds -le 0 -or $Old.seconds -le 0 -or $New.seconds -le 0) {
		return
	}
	
	# Compare the total and Planetsmith's share of the whole generation
	$added = $New.planetsmithMilliseconds - $Old.planetsmithMilliseconds
	$growth = $New.planetsmithMilliseconds / $Old.planetsmithMilliseconds - 1
	$shareGrowth = ($New.planetsmithMilliseconds / $New.seconds) / ($Old.planetsmithMilliseconds / $Old.seconds) - 1
	if ($added -lt $SPEED_MINIMUM_MS -or $growth -lt $SPEED_TOLERANCE -or $shareGrowth -lt $SPEED_TOLERANCE) {
		return
	}
	Write-Host ("{0}: Planetsmith's passes took {1}ms against the baseline's {2}ms (+{3:P0}), a larger share of the whole generation." -f $New.name, $New.planetsmithMilliseconds, $Old.planetsmithMilliseconds, $growth) -ForegroundColor Yellow
	
	# Name the passes that slowed
	foreach ($pass in $New.passes) {
		$oldPass = $Old.passes | Where-Object pass -eq $pass.pass | Select-Object -First 1
		if (-not $oldPass -or $oldPass.milliseconds -le 0) {
			continue
		}
		$passAdded = $pass.milliseconds - $oldPass.milliseconds
		if ($passAdded -ge $SPEED_MINIMUM_MS / 2 -and $pass.milliseconds / $oldPass.milliseconds - 1 -ge $SPEED_TOLERANCE) {
			Write-Host ("  {0}: {1}ms against {2}ms" -f $pass.pass, $pass.milliseconds, $oldPass.milliseconds) -ForegroundColor Yellow
		}
	}
}

# Starts the game on a job, waits for the runner to finish it and returns the results
# The log of the run is kept in the output folder under the name given.
function Invoke-Job([xml]$jobDocument, [string]$logName) {
	# Hand the job over
	$resultsPath = Join-Path $TEST_FOLDER "results.json"
	$donePath = Join-Path $TEST_FOLDER "done"
	Remove-Item $resultsPath, $donePath -ErrorAction SilentlyContinue
	$jobDocument.Save((Join-Path $TEST_FOLDER "job.xml"))
	
	# Set the player's own logs aside
	# The game would otherwise replace them with this run's.
	$logPath = Join-Path $OUTPUT_ROOT $logName
	$logBackup = Join-Path $OUTPUT_ROOT "player-logs"
	Remove-Item $logBackup -Recurse -ErrorAction SilentlyContinue
	New-Item -ItemType Directory -Force $logBackup | Out-Null
	foreach ($name in $PLAYER_LOG_NAMES) {
		$playerLog = Join-Path $PLAYER_LOGS $name
		if (Test-Path $playerLog) {
			Copy-Item $playerLog $logBackup
		}
	}
	
	# Run the game
	# -NoWindow renders as usual with no window on screen, since nobody needs to watch it, and
	# -NoCrashDialog keeps a crash from waiting on a dialog nobody will click.
	$arguments = "-savedatafolder=$SAVE_DATA -planetsmithtest -NoWindow -NoCrashDialog"
	$started = Get-Date
	try {
		$game = Start-Process $GAME_EXE -ArgumentList $arguments -WorkingDirectory $GameDir -PassThru
		
		# Wait for the runner to finish, or the game to close on its own after a failure
		# Once the runner is done the game is closed here: its own quit has taken over three
		# minutes after a finished run, and nothing in this save data folder needs saving.
		$deadline = $started.AddMinutes($TimeoutMinutes)
		while (-not $game.HasExited -and -not (Test-Path $donePath)) {
			if ((Get-Date) -gt $deadline) {
				Stop-Process -Id $game.Id -Force
				$game.WaitForExit()
				throw "RimWorld did not finish within $TimeoutMinutes minutes and was closed. See $logPath."
			}
			Start-Sleep -Seconds 1
		}
		Write-Host ("Finished in {0:F0}s." -f ((Get-Date) - $started).TotalSeconds)
		if (-not $game.WaitForExit(10000)) {
			# The game may still close by itself at this very moment, which is as good
			Stop-Process -Id $game.Id -Force -ErrorAction SilentlyContinue
			$game.WaitForExit()
		}
	}
	finally {
		# Keep this run's log with the results and put the player's own back
		$runLog = Join-Path $PLAYER_LOGS "Player.log"
		if (Test-Path $runLog) {
			Copy-Item $runLog $logPath -Force
		}
		foreach ($name in $PLAYER_LOG_NAMES) {
			$saved = Join-Path $logBackup $name
			$playerLog = Join-Path $PLAYER_LOGS $name
			if (Test-Path $saved) {
				Copy-Item $saved $playerLog -Force
			}
			else {
				Remove-Item $playerLog -ErrorAction SilentlyContinue
			}
		}
		Remove-Item $logBackup -Recurse -ErrorAction SilentlyContinue
	}
	
	# Read the results
	if (-not (Test-Path $resultsPath)) {
		throw "The runner wrote no results. See $logPath."
	}
	return Get-Content $resultsPath -Raw | ConvertFrom-Json
}

# A copy of a job with its worlds in the opposite order, each generated once
function Get-ReversedJob([xml]$jobDocument) {
	$reversed = [xml]$jobDocument.OuterXml
	$list = $reversed.SelectSingleNode("/TestJob/worlds")
	foreach ($world in @($list.SelectNodes("li"))) {
		# Moving each world to the front in turn leaves the last one first
		$list.PrependChild($list.RemoveChild($world)) | Out-Null
		foreach ($tag in "repeats", "saveAndLoad") {
			$node = $world.SelectSingleNode($tag)
			if ($node) {
				$world.RemoveChild($node) | Out-Null
			}
		}
	}
	return $reversed
}

# What a world came out as, in one line two runs can be compared by
function Get-Fingerprint($world) {
	return "$($world.tileFingerprint)/$($world.climateFingerprint)/$($world.seasonFingerprint)"
}

# Reports what is wrong with any of a run's worlds on its own, and returns whether all are sound
function Test-Worlds($worlds) {
	$isSound = $true
	
	# Look for errors logged by any mod
	foreach ($world in $worlds | Where-Object errorCount -gt 0) {
		Write-Host "Errors in $($world.name) #$($world.repeat):" -ForegroundColor Red
		$world.errors | ForEach-Object { Write-Host "  $($_.Split("`n")[0])" }
		$isSound = $false
	}
	
	# Check that every biome agrees with the water
	foreach ($world in $worlds | Where-Object { $_.landWithWaterBiome -gt 0 -or $_.waterWithLandBiome -gt 0 }) {
		Write-Host "$($world.name) #$($world.repeat): $($world.landWithWaterBiome) land tiles have a water biome and $($world.waterWithLandBiome) water tiles have a land biome." -ForegroundColor Red
		$isSound = $false
	}
	
	# Check that Planetsmith built the worlds it should have, and only those
	foreach ($world in $worlds | Where-Object { $_.isPlanetsmithWorld -eq $_.shouldStandAside }) {
		Write-Host "$($world.name) #$($world.repeat): Planetsmith $($world.isPlanetsmithWorld ? "built this planet, and should have left it alone" : "left this planet alone, and should have built it")." -ForegroundColor Red
		$isSound = $false
	}
	
	# Check that every world plays the seasons of whoever the job says owns them
	foreach ($world in $worlds | Where-Object { $_.seasonsFollowPlanetsmith -ne ($_.seasons -ne "OtherMod" -and -not $_.shouldStandAside) }) {
		Write-Host "$($world.name) #$($world.repeat): the game plays $($world.seasonsFollowPlanetsmith ? "Planetsmith's seasons, and should have been left to another mod's" : "other seasons, and should have had Planetsmith's")." -ForegroundColor Red
		$isSound = $false
	}
	
	# Check that worlds whose settings should make no difference have the same climate
	foreach ($world in $worlds | Where-Object sameClimateAs) {
		$other = $worlds | Where-Object name -eq $world.sameClimateAs | Select-Object -First 1
		if (-not $other -or $other.climateFingerprint -ne $world.climateFingerprint) {
			Write-Host "$($world.name) #$($world.repeat): its climate should be the same as that of $($world.sameClimateAs), and is not." -ForegroundColor Red
			$isSound = $false
		}
	}
	
	# Check that a planet keeps its climate when it is made in another size
	foreach ($world in $worlds | Where-Object similarClimateTo) {
		$other = $worlds | Where-Object name -eq $world.similarClimateTo | Select-Object -First 1
		if (-not $other) {
			Write-Host "$($world.name) #$($world.repeat): there is no world named $($world.similarClimateTo) to compare its climate with." -ForegroundColor Red
			$isSound = $false
			continue
		}
		
		$differences = @(Compare-PlanetSizes $other $world)
		if ($differences.Count -gt 0) {
			Write-Host "$($world.name) #$($world.repeat): its climate should resemble that of $($other.name), and does not: $($differences -join ", ")." -ForegroundColor Red
			$isSound = $false
		}
		else {
			Write-Host "$($world.name) #$($world.repeat): keeps the climate of $($other.name)." -ForegroundColor Green
		}
	}
	
	# Check that no planet type got a biome it bans
	foreach ($world in $worlds | Where-Object bannedBiomeTiles -gt 0) {
		Write-Host "$($world.name) #$($world.repeat): $($world.bannedBiomeTiles) tiles have a biome the planet type does not allow." -ForegroundColor Red
		$isSound = $false
	}
	
	# Check that the game plays Planetsmith's seasons wherever Planetsmith expects it to
	foreach ($world in $worlds | Where-Object seasonMismatches -gt 0) {
		Write-Host "$($world.name) #$($world.repeat): the game used other seasons than Planetsmith's on $($world.seasonMismatches) tiles." -ForegroundColor Red
		$isSound = $false
	}
	return $isSound
}

#### Run

# Check the job and the machine
$jobPath = Join-Path $TESTS_ROOT "jobs\$Job.xml"
if (-not (Test-Path $jobPath)) {
	throw "No job named '$Job' in tests/jobs."
}
$jobDocument = [xml](Get-Content $jobPath -Raw)
$jobProfile = $jobDocument.TestJob.profile
if (-not (Get-Process steam -ErrorAction SilentlyContinue)) {
	throw "Steam is not running. Harmony and the helper mods load from the Workshop, so start Steam first."
}
if (Get-Process $GAME_PROCESS -ErrorAction SilentlyContinue) {
	throw "RimWorld is already running. Close it first."
}

# Build Planetsmith and the runner
# The runner's project builds Planetsmith first, since it references it.
Write-Step "Building"
$buildOutput = dotnet build -c Release (Join-Path $TESTS_ROOT "Runner\PlanetsmithTestRunner.csproj") --nologo -v quiet 2>&1
if ($LASTEXITCODE -ne 0) {
	$buildOutput | Out-Host
	throw "Build failed."
}

# Install the build under test under its own id
# The Workshop id file is left out, so the game never takes the copy for the
# published item.
Install-Mod (Join-Path $REPO_ROOT "Mod") $TEST_BUILD_INSTALL
Remove-Item (Join-Path $TEST_BUILD_INSTALL "About\PublishedFileId.txt") -ErrorAction SilentlyContinue
$aboutPath = Join-Path $TEST_BUILD_INSTALL "About\About.xml"
$about = (Get-Content $aboutPath -Raw).Replace("<packageId>$PLANETSMITH_ID</packageId>", "<packageId>$TEST_BUILD_ID</packageId>").Replace("<name>Planetsmith</name>", "<name>Planetsmith (test build)</name>")
if (-not $about.Contains("<packageId>$TEST_BUILD_ID</packageId>")) {
	throw "Could not give the test build its own package id in $aboutPath."
}
Set-Content -Path $aboutPath -Value $about -NoNewline -Encoding utf8NoBOM

# Install the runner
# It only does anything when the game is started with -planetsmithtest, apart from adding its
# test planet types and opt-ins where Toxic World is active.
Install-Mod (Join-Path $TESTS_ROOT "RunnerMod") $RUNNER_INSTALL

# Prepare the save data folder
Write-Step "Preparing job '$Job' with profile '$jobProfile'"
Write-ModsConfig (Read-Profile $jobProfile)
New-Item -ItemType Directory -Force $TEST_FOLDER | Out-Null

# Install the test presets where Planetsmith keeps presets, replacing any from an earlier run
$presetFolder = Join-Path $SAVE_DATA "Planetsmith\Presets"
New-Item -ItemType Directory -Force $presetFolder | Out-Null
Remove-Item (Join-Path $presetFolder "*.xml") -ErrorAction SilentlyContinue
Copy-Item (Join-Path $TESTS_ROOT "presets\*.xml") $presetFolder

# Run the job
Write-Step "Starting RimWorld"
$started = Get-Date
$results = Invoke-Job $jobDocument "Player.log"
$resultsCopy = Join-Path $OUTPUT_ROOT ("results\{0}-{1:yyyyMMdd-HHmmss}.json" -f $Job, $started)
New-Item -ItemType Directory -Force (Split-Path $resultsCopy) | Out-Null
Copy-Item (Join-Path $TEST_FOLDER "results.json") $resultsCopy
$isFailed = $false
if (-not $results.isComplete) {
	Write-Host "The run did not finish: $($results.failure)" -ForegroundColor Red
	$isFailed = $true
}

# Summarize each world
Write-Step "Worlds"
$results.worlds | Format-Table -AutoSize @(
	@{ Label = "World"; Expression = { "$($_.name) #$($_.repeat)" } },
	@{ Label = "Seconds"; Expression = { "{0:F1}" -f $_.seconds } },
	@{ Label = "Passes"; Expression = { "$($_.planetsmithMilliseconds)ms" } },
	@{ Label = "Land"; Expression = { $_.landTiles } },
	@{ Label = "Lakes"; Expression = { $_.lakes } },
	@{ Label = "Rain"; Expression = { "{0:F0}mm" -f $_.meanRainfall } },
	@{ Label = "Temp"; Expression = { "{0:F1}C" -f $_.meanTemperature } },
	@{ Label = "Seasons"; Expression = { $_.seasonsFollowPlanetsmith ? "Planetsmith" : "game" } },
	@{ Label = "Errors"; Expression = { $_.errorCount } },
	@{ Label = "Tiles"; Expression = { $_.tileFingerprint } },
	@{ Label = "Climate"; Expression = { $_.climateFingerprint } }
) | Out-Host
if (-not (Test-Worlds $results.worlds)) {
	$isFailed = $true
}

# Check that repeats of a world came out identical
foreach ($group in $results.worlds | Group-Object name | Where-Object Count -gt 1) {
	$fingerprints = $group.Group | ForEach-Object { Get-Fingerprint $_ } | Sort-Object -Unique
	if (@($fingerprints).Count -eq 1) {
		Write-Host "$($group.Name): all $($group.Count) repeats identical." -ForegroundColor Green
	}
	else {
		Write-Host "$($group.Name): repeats differ, so this seed is not deterministic." -ForegroundColor Red
		$isFailed = $true
	}
}

# Check that a world does not depend on the ones generated before it
# The game starts again for this. Code that keeps something from the first world of a
# session gives every later world of it the same thing, so repeats within one session
# match however wrong they are.
if ($jobDocument.SelectSingleNode("/TestJob/checkReversedOrder")?.InnerText -eq "true") {
	Write-Step "Starting RimWorld again, with the worlds in the opposite order"
	$reversedResults = Invoke-Job (Get-ReversedJob $jobDocument) "Player-reversed.log"
	Copy-Item (Join-Path $TEST_FOLDER "results.json") ($resultsCopy -replace "\.json$", "-reversed.json")
	if (-not $reversedResults.isComplete) {
		Write-Host "The run did not finish: $($reversedResults.failure)" -ForegroundColor Red
		$isFailed = $true
	}
	if (-not (Test-Worlds $reversedResults.worlds)) {
		$isFailed = $true
	}
	foreach ($world in $results.worlds | Where-Object repeat -eq 1) {
		$other = $reversedResults.worlds | Where-Object name -eq $world.name | Select-Object -First 1
		if (-not $other) {
			Write-Host "$($world.name): missing from the run in the opposite order." -ForegroundColor Red
			$isFailed = $true
		}
		elseif ((Get-Fingerprint $other) -eq (Get-Fingerprint $world)) {
			Write-Host "$($world.name): the same whatever was generated before it." -ForegroundColor Green
		}
		else {
			Write-Host "$($world.name): depends on the worlds generated before it. Tiles/climate/seasons came out $(Get-Fingerprint $world), and $(Get-Fingerprint $other) in the opposite order." -ForegroundColor Red
			$isFailed = $true
		}
	}
}

# Check what survived saving and loading
foreach ($world in $results.worlds | Where-Object { $_.roundTrip.isChecked }) {
	$trip = $world.roundTrip
	$label = "$($world.name) #$($world.repeat) save and load"
	if ($trip.tilesChanged -eq 0) {
		Write-Host ("{0}: all {1} tiles came back as generated ({2:F1}s)." -f $label, $trip.tilesChecked, $trip.seconds) -ForegroundColor Green
	}
	else {
		$fields = "elevation", "hilliness", "temperature", "rainfall", "swampiness", "biome", "rivers" | Where-Object { $trip.$_ -gt 0 } | ForEach-Object { "$_ $($trip.$_)" }
		Write-Host "${label}: $($trip.tilesChanged) of $($trip.tilesChecked) tiles changed ($($fields -join ', '))." -ForegroundColor Red
		$isFailed = $true
	}
	
	# Planetsmith's climate fields have to come back within their 16-bit storage
	if (-not $trip.climateRestored) {
		Write-Host "${label}: Planetsmith's climate fields, or the width of the tiles their distances count in, did not come back." -ForegroundColor Red
		$isFailed = $true
	}
	elseif ($trip.climateValuesChanged -gt 0) {
		Write-Host "${label}: $($trip.climateValuesChanged) climate field values came back further off than their storage allows." -ForegroundColor Red
		$isFailed = $true
	}
	else {
		Write-Host "${label}: Planetsmith's climate fields came back as generated." -ForegroundColor Green
	}
	
	# The costs caravans plan their routes by have to be worked out in the seasons the world
	# plays, so those have to start before the game gets to them
	if ($trip.routeCostsOutdated -gt 0) {
		Write-Host "${label}: $($trip.routeCostsOutdated) land tiles have route costs from other seasons than the world plays." -ForegroundColor Red
		$isFailed = $true
	}
	else {
		Write-Host "${label}: the route costs match the seasons." -ForegroundColor Green
	}
	
	# The seasons have to come back as generated, within the storage of the fields they
	# are built from
	if (-not $trip.seasonsRestored) {
		Write-Host ("{0}: the world {1} Planetsmith's seasons before saving but not after loading." -f $label, ($world.seasonsFollowPlanetsmith ? "followed" : "did not follow")) -ForegroundColor Red
		$isFailed = $true
	}
	elseif ($trip.seasonSwingsChanged -gt 0) {
		Write-Host "${label}: $($trip.seasonSwingsChanged) tiles came back with a different seasonal swing." -ForegroundColor Red
		$isFailed = $true
	}
	else {
		Write-Host "${label}: the seasons came back as generated." -ForegroundColor Green
	}
	
	# A save from 1.2.2 or older has to load, leave the fields empty and keep the game's seasons
	if ($trip.oldSaveChecked -and $trip.oldSaveHasNoClimate -and -not $trip.oldSaveSeasonsFollowPlanetsmith) {
		Write-Host "${label}: a save without the climate fields still loads, with those map modes unavailable and the game's own seasons." -ForegroundColor Green
	}
	elseif ($trip.oldSaveChecked) {
		Write-Host ("{0}: a save without the climate fields loaded with climate fields {1} and {2} seasons." -f $label, ($trip.oldSaveHasNoClimate ? "missing" : "anyway"), ($trip.oldSaveSeasonsFollowPlanetsmith ? "Planetsmith's" : "the game's")) -ForegroundColor Red
		$isFailed = $true
	}
	
	# A save with the fields but no seasons mark has to keep the game's seasons
	if ($trip.unmarkedSaveChecked -and $trip.unmarkedSaveHasClimate -and -not $trip.unmarkedSaveSeasonsFollowPlanetsmith) {
		Write-Host "${label}: a save from before the seasons followed Planetsmith keeps its climate fields and the game's own seasons." -ForegroundColor Green
	}
	elseif ($trip.unmarkedSaveChecked) {
		Write-Host ("{0}: a save from before the seasons followed Planetsmith loaded with climate fields {1} and {2} seasons." -f $label, ($trip.unmarkedSaveHasClimate ? "restored" : "missing"), ($trip.unmarkedSaveSeasonsFollowPlanetsmith ? "Planetsmith's" : "the game's")) -ForegroundColor Red
		$isFailed = $true
	}
	
	# A save with no storm track has to show straight belts, and keep its climate fields and
	# the seasons it was played with
	if ($trip.tracklessSaveChecked -and $trip.tracklessSaveHasClimate -and $trip.tracklessSaveHasStraightBelts) {
		Write-Host "${label}: a save from before the storm track wandered keeps its climate fields and the seasons it was played with, with straight belts of wind." -ForegroundColor Green
	}
	elseif ($trip.tracklessSaveChecked) {
		Write-Host ("{0}: a save from before the storm track wandered loaded with climate fields and seasons {1} and {2} belts of wind." -f $label, ($trip.tracklessSaveHasClimate ? "restored" : "changed"), ($trip.tracklessSaveHasStraightBelts ? "straight" : "another world's")) -ForegroundColor Red
		$isFailed = $true
	}
	
	# A save from 2.1.0 or older has to keep the seasons it was played with
	if ($trip.unclaimedSaveChecked -and $trip.unclaimedSaveKeepsItsSeasons) {
		Write-Host "${label}: a save from 2.1.0 or older keeps the seasons it was played with." -ForegroundColor Green
	}
	elseif ($trip.unclaimedSaveChecked) {
		Write-Host "${label}: a save from 2.1.0 or older loaded without its climate fields or with other seasons than it was played with." -ForegroundColor Red
		$isFailed = $true
	}
}

# Compare with the baseline
$baselinePath = Join-Path $TESTS_ROOT "baselines\$Job.json"
if (Test-Path $baselinePath) {
	$baseline = Get-Content $baselinePath -Raw | ConvertFrom-Json
	Write-Step "Against the baseline"
	if ($baseline.gameVersion -ne $results.gameVersion) {
		Write-Host "Baseline came from game $($baseline.gameVersion), this run from $($results.gameVersion)." -ForegroundColor Yellow
	}
	if (($baseline.mods -join ",") -ne ($results.mods -join ",")) {
		Write-Host "Baseline used a different mod list, so differences may come from that." -ForegroundColor Yellow
	}
	foreach ($world in $results.worlds | Where-Object repeat -eq 1) {
		$old = $baseline.worlds | Where-Object { $_.name -eq $world.name -and $_.repeat -eq 1 } | Select-Object -First 1
		if (-not $old) {
			Write-Host "$($world.name): not in the baseline." -ForegroundColor Yellow
			continue
		}
		Compare-Speed $old $world
		
		# The seasons are hashed apart from the tiles, and baselines older than that hash
		# have nothing to match it against
		$isSeasonSame = -not ($old.PSObject.Properties.Name -contains "seasonFingerprint") -or $old.seasonFingerprint -eq $world.seasonFingerprint
		if ($old.tileFingerprint -eq $world.tileFingerprint -and $old.climateFingerprint -eq $world.climateFingerprint -and $isSeasonSame) {
			Write-Host "$($world.name): identical." -ForegroundColor Green
			continue
		}
		
		# @() keeps a single change a list, which PowerShell would otherwise unroll to the item
		$changes = @(Compare-World $old $world)
		if ($changes.Count -eq 0) {
			Write-Host "$($world.name): changed, but everything stayed within tolerance." -ForegroundColor Yellow
			continue
		}
		Write-Host "$($world.name): changed." -ForegroundColor Yellow
		$changes | Sort-Object Size -Descending | Format-Table -AutoSize Where, What, Before, After | Out-Host
	}
}
else {
	Write-Host "No baseline for '$Job' yet." -ForegroundColor Yellow
}

# Keep this run as the baseline when asked, or when there is none yet
if ($results.isComplete -and ($UpdateBaseline -or -not (Test-Path $baselinePath))) {
	Copy-Item $resultsCopy $baselinePath -Force
	Write-Host "Saved as the baseline for '$Job'."
}
Write-Host "Results: $resultsCopy"
# robocopy leaves a nonzero exit code even when it succeeds, so the result is set here
exit ($isFailed ? 1 : 0)
