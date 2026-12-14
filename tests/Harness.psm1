#Requires -Version 7
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (C) 2026 aspctt

<#
.SYNOPSIS
	What every test script on Planetsmith's runner shares: installing the builds under test,
	writing a mod list, running a job inside RimWorld and reading its results.

.DESCRIPTION
	Planetsmith's own Run-Tests.ps1 uses this, and so do the test scripts of mods built on
	Planetsmith, from a checkout next to theirs. Start with New-TestHarness, which says whose
	tests folder is in use, and pass what it returns to everything else. What a world has to
	look like is left to each script.
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

#### Constants

# This folder, which is where Planetsmith and its runner are built from whoever asks.
$PLANETSMITH_TESTS = $PSScriptRoot
$PLANETSMITH_ROOT = Split-Path $PSScriptRoot -Parent

# The build under test is installed as its own mod under its own package id. Under
# Planetsmith's id it would clash with the player's installed copy, and the game turns
# away the second of two local mods sharing an id, which could be the player's own.
# Profiles name Planetsmith by its real id, and runs use this one in its place.
$PLANETSMITH_ID = "aspctt.planetsmith"
$PLANETSMITH_TEST_ID = "aspctt.planetsmith.testbuild"

$GAME_PROCESS = "RimWorld"

# 1.7 always writes its log to the player's own data folder, whatever -savedatafolder
# says, and moves the one before it to Player-prev.log. Both are put back after a run.
$PLAYER_LOGS = Join-Path ([Environment]::GetFolderPath("LocalApplicationData") + "Low") "Ludeon Studios\RimWorld by Ludeon Studios\Logs"
$PLAYER_LOG_NAMES = "Player.log", "Player-prev.log"

# The folder in the game's Data each expansion lives in, to tell which are installed
$EXPANSIONS = @{
	"ludeon.rimworld.royalty" = "Royalty"
	"ludeon.rimworld.ideology" = "Ideology"
	"ludeon.rimworld.biotech" = "Biotech"
	"ludeon.rimworld.anomaly" = "Anomaly"
	"ludeon.rimworld.odyssey" = "Odyssey"
}

#### Private Functions

# Mirrors a folder into the game's Mods, so nothing stale is left behind.
function Install-Mod([string]$Source, [string]$Destination) {
	robocopy $Source $Destination /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
	if ($LASTEXITCODE -ge 8) {
		throw "Installing $Destination failed (robocopy exit code $LASTEXITCODE)."
	}
}

#### Public Functions

<#
.SYNOPSIS
	Describes a test run: whose tests, against which game, and where its output goes.
#>
function New-TestHarness([string]$TestsRoot, [string]$GameDir, [int]$TimeoutMinutes) {
	# The game splits its arguments on '=' and ignores one with two of them. It would then run on
	# the player's own save data.
	$saveData = Join-Path $TestsRoot "output\savedata"
	if ($saveData.Contains("=")) {
		throw "The game cannot be pointed at a folder with '=' in its path: $saveData"
	}
	return [pscustomobject]@{
		TestsRoot = $TestsRoot
		GameDir = $GameDir
		TimeoutMinutes = $TimeoutMinutes
		OutputRoot = Join-Path $TestsRoot "output"
		SaveData = $saveData
		
		# Where the runner looks for its job and leaves its results
		TestFolder = Join-Path $saveData "PlanetsmithTest"
		
		# The ids profiles use, and the ids the builds under test are installed under
		TestIds = @{}
	}
}

function Write-Step([string]$Text) {
	Write-Host "== $Text" -ForegroundColor Cyan
}

function Format-Share([double]$Value) {
	return "{0:P1}" -f $Value
}

# Stops a run that could not work, before anything is built or installed
function Assert-CanRun {
	if (-not (Get-Process steam -ErrorAction SilentlyContinue)) {
		throw "Steam is not running. Harmony and the helper mods load from the Workshop, so start Steam first."
	}
	if (Get-Process $GAME_PROCESS -ErrorAction SilentlyContinue) {
		throw "RimWorld is already running. Close it first."
	}
}

function Read-Job($Harness, [string]$Name) {
	$path = Join-Path $Harness.TestsRoot "jobs\$Name.xml"
	if (-not (Test-Path $path)) {
		throw "No job named '$Name' in tests/jobs."
	}
	return [xml](Get-Content $path -Raw)
}

# Builds a project, with any further arguments for the build behind it
function Invoke-Build([string]$Project, [string[]]$Arguments = @()) {
	$buildOutput = dotnet build -c Release $Project --nologo -v quiet @Arguments 2>&1
	if ($LASTEXITCODE -ne 0) {
		$buildOutput | Out-Host
		throw "Building $Project failed."
	}
}

<#
.SYNOPSIS
	Installs a mod folder in the game as a mod of its own, under an id of its own.

.DESCRIPTION
	The player's installed copy of the mod is never touched. From here on, profiles that name
	the mod by its real id get this build.
#>
function Install-TestBuild($Harness, [string]$ModFolder, [string]$InstallName, [string]$PackageId, [string]$TestId) {
	# The Workshop id file is left out, so the game never takes the copy for the
	# published item.
	$destination = Join-Path $Harness.GameDir "Mods\$InstallName"
	Install-Mod $ModFolder $destination
	Remove-Item (Join-Path $destination "About\PublishedFileId.txt") -ErrorAction SilentlyContinue
	
	# Give it its own id, and a name that tells it from the real one in the mod list
	# Only the first name is the mod's own. Its dependencies carry names too.
	$aboutPath = Join-Path $destination "About\About.xml"
	$about = (Get-Content $aboutPath -Raw).Replace("<packageId>$PackageId</packageId>", "<packageId>$TestId</packageId>")
	$about = [regex]::new("</name>").Replace($about, " (test build)</name>", 1)
	if (-not $about.Contains("<packageId>$TestId</packageId>")) {
		throw "Could not give the test build its own package id in $aboutPath."
	}
	Set-Content -Path $aboutPath -Value $about -NoNewline -Encoding utf8NoBOM
	$Harness.TestIds[$PackageId] = $TestId
}

# Installs a mod that exists only for the tests, under the id it already has
function Install-TestMod($Harness, [string]$ModFolder, [string]$InstallName) {
	Install-Mod $ModFolder (Join-Path $Harness.GameDir "Mods\$InstallName")
}

<#
.SYNOPSIS
	Builds and installs Planetsmith and the test runner.

.DESCRIPTION
	The runner's project builds Planetsmith first, since it references it. The runner only does
	anything when the game is started with -planetsmithtest, apart from adding its test planet
	types and opt-ins where Toxic World is active.
#>
function Install-Planetsmith($Harness) {
	Invoke-Build (Join-Path $PLANETSMITH_TESTS "Runner\PlanetsmithTestRunner.csproj")
	Install-TestBuild $Harness (Join-Path $PLANETSMITH_ROOT "Mod") "planetsmith-test-build" $PLANETSMITH_ID $PLANETSMITH_TEST_ID
	Install-TestMod $Harness (Join-Path $PLANETSMITH_TESTS "RunnerMod") "planetsmith-test-runner"
}

# Installs the tests' presets where Planetsmith keeps presets, replacing any from an earlier run
function Install-Presets($Harness) {
	$presetFolder = Join-Path $Harness.SaveData "Planetsmith\Presets"
	New-Item -ItemType Directory -Force $presetFolder | Out-Null
	Remove-Item (Join-Path $presetFolder "*.xml") -ErrorAction SilentlyContinue
	Copy-Item (Join-Path $Harness.TestsRoot "presets\*.xml") $presetFolder
}

# Reads a profile's package ids, leaving out comments and expansions that are not installed.
function Read-Profile($Harness, [string]$Name) {
	$path = Join-Path $Harness.TestsRoot "profiles\$Name.txt"
	if (-not (Test-Path $path)) {
		throw "No profile named '$Name' in tests/profiles."
	}
	
	$installed = Get-ChildItem (Join-Path $Harness.GameDir "Data") -Directory | ForEach-Object Name
	$ids = foreach ($line in Get-Content $path) {
		$id = $line.Trim().ToLowerInvariant()
		if ($id -eq "" -or $id.StartsWith("#")) {
			continue
		}
		if ($EXPANSIONS.ContainsKey($id) -and $installed -notcontains $EXPANSIONS[$id]) {
			continue
		}
		$Harness.TestIds[$id] ?? $id
	}
	return $ids
}

function Write-ModsConfig($Harness, [string[]]$Ids) {
	# Same layout as the game's own ModsConfig.xml. knownExpansions stops the game from
	# announcing each expansion as newly installed on the first start.
	$version = (Get-Content (Join-Path $Harness.GameDir "Version.txt") -Raw).Trim()
	$lines = @('<?xml version="1.0" encoding="utf-8"?>', "<ModsConfigData>", "`t<version>$version</version>", "`t<activeMods>")
	$lines += $Ids | ForEach-Object { "`t`t<li>$_</li>" }
	$lines += @("`t</activeMods>", "`t<knownExpansions>")
	$lines += $Ids | Where-Object { $_.StartsWith("ludeon.rimworld.") } | ForEach-Object { "`t`t<li>$_</li>" }
	$lines += @("`t</knownExpansions>", "</ModsConfigData>")
	
	$config = Join-Path $Harness.SaveData "Config"
	New-Item -ItemType Directory -Force $config | Out-Null
	Set-Content -Path (Join-Path $config "ModsConfig.xml") -Value $lines -Encoding utf8NoBOM
}

# Starts the game on a job, waits for the runner to finish it and returns the results
# The log of the run is kept in the output folder under the name given.
function Invoke-Job($Harness, [xml]$JobDocument, [string]$LogName) {
	# Hand the job over
	$resultsPath = Join-Path $Harness.TestFolder "results.json"
	$donePath = Join-Path $Harness.TestFolder "done"
	New-Item -ItemType Directory -Force $Harness.TestFolder | Out-Null
	Remove-Item $resultsPath, $donePath -ErrorAction SilentlyContinue
	$JobDocument.Save((Join-Path $Harness.TestFolder "job.xml"))
	
	# Set the player's own logs aside
	# The game would otherwise replace them with this run's.
	$logPath = Join-Path $Harness.OutputRoot $LogName
	$logBackup = Join-Path $Harness.OutputRoot "player-logs"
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
	$arguments = "-savedatafolder=`"$($Harness.SaveData)`" -planetsmithtest -NoWindow -NoCrashDialog"
	$started = Get-Date
	try {
		$game = Start-Process (Join-Path $Harness.GameDir "$GAME_PROCESS.exe") -ArgumentList $arguments -WorkingDirectory $Harness.GameDir -PassThru
		
		# Wait for the runner to finish, or the game to close on its own after a failure
		# Once the runner is done the game is closed here: its own quit has taken over three
		# minutes after a finished run, and nothing in this save data folder needs saving.
		$deadline = $started.AddMinutes($Harness.TimeoutMinutes)
		while (-not $game.HasExited -and -not (Test-Path $donePath)) {
			if ((Get-Date) -gt $deadline) {
				Stop-Process -Id $game.Id -Force
				$game.WaitForExit()
				throw "RimWorld did not finish within $($Harness.TimeoutMinutes) minutes and was closed. See $logPath."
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

# Keeps the results of the last run under a name of their own and returns where
function Save-Results($Harness, [string]$Name) {
	$copy = Join-Path $Harness.OutputRoot "results\$Name.json"
	New-Item -ItemType Directory -Force (Split-Path $copy) | Out-Null
	Copy-Item (Join-Path $Harness.TestFolder "results.json") $copy
	return $copy
}

# A copy of a job with its worlds in the opposite order, each generated once
function Get-ReversedJob([xml]$JobDocument) {
	$reversed = [xml]$JobDocument.OuterXml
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

# Reports a run that stopped early and the errors any mod logged, and returns whether there were none
function Test-Run($Results) {
	$isSound = $true
	if (-not $Results.isComplete) {
		Write-Host "The run did not finish: $($Results.failure)" -ForegroundColor Red
		$isSound = $false
	}
	foreach ($world in $Results.worlds | Where-Object errorCount -gt 0) {
		Write-Host "Errors in $($world.name) #$($world.repeat):" -ForegroundColor Red
		$world.errors | ForEach-Object { Write-Host "  $($_.Split("`n")[0])" }
		$isSound = $false
	}
	return $isSound
}

Export-ModuleMember -Function @(
	"New-TestHarness"
	"Write-Step"
	"Format-Share"
	"Assert-CanRun"
	"Read-Job"
	"Invoke-Build"
	"Install-TestBuild"
	"Install-TestMod"
	"Install-Planetsmith"
	"Install-Presets"
	"Read-Profile"
	"Write-ModsConfig"
	"Invoke-Job"
	"Save-Results"
	"Get-ReversedJob"
	"Test-Run"
)
