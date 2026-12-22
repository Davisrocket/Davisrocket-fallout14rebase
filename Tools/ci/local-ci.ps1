# #Cythisiax Added - local CI: runs the checks from .github/workflows on this PC instead of GitHub-hosted runners.
# Every process it starts is pinned to logical cores 0-15 at below-normal priority, because a game server
# uses the other cores. Children inherit both settings from this script's process.
#
#   pwsh -NoProfile -File Tools/ci/local-ci.ps1                 # check HEAD in a clean CI worktree
#   pwsh -NoProfile -File Tools/ci/local-ci.ps1 -Ref abc123     # check another commit
#   pwsh -NoProfile -File Tools/ci/local-ci.ps1 -Ref WORKTREE   # check uncommitted work (snapshot, branch untouched)
#   pwsh -NoProfile -File Tools/ci/local-ci.ps1 -Skip integration-tests
#   pwsh -NoProfile -File Tools/ci/local-ci.ps1 -Only build,yaml-linter
#   pwsh -NoProfile -File Tools/ci/local-ci.ps1 -Ref WORKTREE -Only validate-rsis,validate-rgas,validate-mapfiles -Parallel
#       # #Cythisiax Added - -Parallel: the read-only linters run at once, one physical core each (2 threads, inside
#       # cores 0-15, never the game server's 16-31), at most 8. f14port-idempotent writes files, so it stays sequential.
#
# Stages, in order (workflow file in brackets):
#   validate-rsis [validate-rsis.yml], validate-rgas [validate-rgas.yml],
#   (#Cythisiax Removed - check-crlf: Wizden deleted check-crlf.yml and Tools/check_crlf.py in #47271; line endings
#   are now a pre-commit hook, mixed-line-ending)
#   validate-mapfiles [validate_mapfiles.yml], f14port-idempotent (port scripts change nothing on a re-run),
#   build, unit-tests, integration-tests [build-test-debug.yml], yaml-linter [yaml-linter.yml]
[CmdletBinding()]
param(
    [string]$Ref = 'HEAD',
    [string]$Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path,
    [string]$CiRoot = '',
    [string[]]$Only = @(),
    [string[]]$Skip = @(),
    [int]$TestWorkers = 4, # #Cythisiax Added - integration test workers; keep low, a game server shares cores 0-15
    [switch]$Parallel # #Cythisiax Added - run the read-only linters at once, one core each, max 8
)

$ErrorActionPreference = 'Stop'
if (-not $CiRoot) { $CiRoot = Join-Path (Split-Path $Repo -Parent) 'f14-ci' }

# --- Pin to cores 0-15, below normal. Refuse to run unpinned. ---------------------------------------------
$self = [System.Diagnostics.Process]::GetCurrentProcess()
$self.ProcessorAffinity = [IntPtr]0xFFFF
$self.PriorityClass = [System.Diagnostics.ProcessPriorityClass]::BelowNormal
$self.Refresh()
if ([int64]$self.ProcessorAffinity -ne 0xFFFF) { throw "Could not pin to cores 0-15; not running." }

# No long-lived build servers that would outlive the pin or escape it.
$env:MSBUILDDISABLENODEREUSE = '1'
$env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
# #Cythisiax Edited - the compiler server is back (a fresh csc per project was most of the build time), under a
# private id: only this pinned, below-normal process tree can start or use it, so it inherits cores 0-15 and
# never attaches to an unpinned server started by an IDE. It exits after 10 idle minutes.
$env:UseSharedCompilation = 'true'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:PYTHONUTF8 = '1'
$BuildFlags = @('-m:16', '-nodeReuse:false', '-p:UseSharedCompilation=true', '-p:SharedCompilationId=f14ci-pinned-0-15')

$Stages = @('validate-rsis', 'validate-rgas', 'validate-mapfiles', 'f14port-idempotent',
            'build', 'unit-tests', 'integration-tests', 'yaml-linter')
# pwsh -File passes 'a,b' as one string: split it.
$Only = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$Skip = @($Skip | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
foreach ($s in $Only + $Skip) { if ($s -notin $Stages) { throw "Unknown stage '$s'. Stages: $($Stages -join ', ')" } }

# --- Clean checkout of the commit in a dedicated worktree (like actions/checkout) -------------------------
if ($Ref -eq 'WORKTREE') {
    # Check uncommitted work: snapshot the working tree (untracked files included, .gitignore respected) into a
    # commit object on no branch, through a throwaway index, so the real index and branch are untouched.
    $tmpIndex = Join-Path ([IO.Path]::GetTempPath()) ("f14ci-index-" + [guid]::NewGuid())
    try {
        $env:GIT_INDEX_FILE = $tmpIndex
        git -C $Repo read-tree HEAD
        # #Cythisiax Fixed - a failed add (a file being written while it is indexed: "short read") used to be
        # swallowed, and the snapshot silently became plain HEAD; retry a few times, then stop
        $added = $false
        foreach ($try in 1..5) {
            $addOut = git -C $Repo add -A 2>&1
            if ($LASTEXITCODE -eq 0) { $added = $true; break }
            Start-Sleep -Seconds 5
        }
        if (-not $added) {
            $addOut | Where-Object { "$_" -notmatch '^warning: in the working copy' } | Select-Object -First 5 | ForEach-Object { Write-Host "  $_" }
            throw "Could not snapshot the working tree (git add -A failed); not running on a stale tree."
        }
        $tree = (git -C $Repo write-tree).Trim()
    } finally {
        Remove-Item Env:GIT_INDEX_FILE -ErrorAction SilentlyContinue
        Remove-Item $tmpIndex -ErrorAction SilentlyContinue
    }
    $sha = (git -C $Repo commit-tree $tree -p HEAD -m "local CI snapshot of the working tree").Trim()
} else {
    $sha = (git -C $Repo rev-parse --verify "$Ref^{commit}").Trim()
}
if ($LASTEXITCODE -or -not $sha) { throw "Unknown ref $Ref" }
$short = $sha.Substring(0, 10)
$work = Join-Path $CiRoot 'work'
$runDir = Join-Path $CiRoot ("runs\{0}-{1}" -f (Get-Date -Format 'yyyyMMdd-HHmmss'), $short)
New-Item -ItemType Directory -Force $runDir | Out-Null

# LF checkout, as on GitHub's Linux runners: check-crlf reads the files on disk.
# .gitattributes says `* text=auto`, so core.eol=lf is needed as well as autocrlf=false. A worktree made
# before that fix holds CRLF files: rebuild it (the marker says this one was checked out LF).
$marker = Join-Path $work '.git-ci-lf'
if ((Test-Path (Join-Path $work '.git')) -and -not (Test-Path $marker)) {
    git -C $Repo worktree remove --force $work 2>&1 | Out-File -Encoding utf8 (Join-Path $runDir 'checkout.log')
    if (Test-Path $work) { Remove-Item -Recurse -Force $work }
}
# A half-removed CI folder (no .git) is left from an interrupted run: clear it and git's stale record of it.
if ((Test-Path $work) -and -not (Test-Path (Join-Path $work '.git'))) {
    Remove-Item -Recurse -Force $work
    git -C $Repo worktree prune
}
if (-not (Test-Path (Join-Path $work '.git'))) {
    git -C $Repo -c core.autocrlf=false -c core.eol=lf worktree add --detach $work $sha 2>&1 | Out-File -Encoding utf8 (Join-Path $runDir 'checkout.log')
} else {
    git -C $work -c core.autocrlf=false -c core.eol=lf checkout --detach --force $sha 2>&1 | Out-File -Encoding utf8 (Join-Path $runDir 'checkout.log')
    git -C $work clean -fdq -e RobustToolbox -e .git-ci-lf 2>&1 | Out-File -Append -Encoding utf8 (Join-Path $runDir 'checkout.log')
}
if ($LASTEXITCODE) { throw "Checkout failed, see $runDir\checkout.log" }
New-Item -ItemType File -Force $marker | Out-Null
# Submodules (RobustToolbox and its own Lidgren, XamlX...) come from the developer checkout, no network clone.
function Sync-Submodules([string]$dst, [string]$src) {
    $paths = git -C $dst config -f .gitmodules --get-regexp '^submodule\..*\.path$' 2>$null
    foreach ($line in @($paths)) {
        if (-not $line) { continue }
        $key, $path = $line -split ' ', 2
        $name = $key -replace '^submodule\.(.*)\.path$', '$1'
        $from = Join-Path $src $path
        git -C $dst -c protocol.file.allow=always -c "submodule.$name.url=$from" submodule update --init --force -- $path 2>&1 |
            Out-File -Append -Encoding utf8 (Join-Path $runDir 'checkout.log')
        if ($LASTEXITCODE) { throw "Submodule $path checkout failed, see $runDir\checkout.log" }
        Sync-Submodules (Join-Path $dst $path) $from
    }
}
Sync-Submodules $work $Repo

# CI helpers come from the checked commit when it has them, else from this script's folder
# (so a commit made before Tools/ci existed can still be checked).
function Helper([string]$name) {
    $inTree = Join-Path $work "Tools\ci\$name"
    if (Test-Path $inTree) { return $inTree } else { return (Join-Path $PSScriptRoot $name) }
}

# --- Stage runner ------------------------------------------------------------------------------------------
$results = [System.Collections.Generic.List[object]]::new()
$script:log = $null

function Step([string]$exe, [string[]]$argv) {
    "`n>>> $exe $($argv -join ' ')" | Out-File -Append -Encoding utf8 $script:log
    & $exe @argv 2>&1 | Out-File -Append -Encoding utf8 -Width 4096 $script:log
    if ($LASTEXITCODE -ne 0) { throw "$exe exited $LASTEXITCODE" }
}

function Stage([string]$name, [scriptblock]$body) {
    if ($name -in $script:parallelDone) { return } # #Cythisiax Added - already run by -Parallel
    if (($Only.Count -and $name -notin $Only) -or $name -in $Skip) {
        $results.Add([pscustomobject]@{ Stage = $name; Result = 'skipped'; Seconds = 0; Note = '' }); return
    }
    $script:log = Join-Path $runDir "$name.log"
    Write-Host ("[{0}] {1} ..." -f (Get-Date -Format 'HH:mm:ss'), $name)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $result = 'pass'; $note = ''
    Push-Location $work
    try { $n = & $body; if ($n) { $note = "$n" } }
    catch { $result = 'FAIL'; $note = $_.Exception.Message }
    finally { Pop-Location }
    $results.Add([pscustomobject]@{ Stage = $name; Result = $result; Seconds = [int]$sw.Elapsed.TotalSeconds; Note = $note })
    Write-Host ("    {0} in {1}s {2}" -f $result, [int]$sw.Elapsed.TotalSeconds, $note)
}

# #Cythisiax Added - -Parallel: read-only linters at once, each pinned to one physical core (threads 2k,2k+1 of 0-15).
$script:parallelDone = @()
if ($Parallel) {
    $jobs = @(
        @{ Stage = 'validate-rsis'; Args = @('RobustToolbox/Schemas/validate_rsis.py', 'Resources/') },
        @{ Stage = 'validate-rsis'; Args = @('RobustToolbox/Schemas/validate_rsis.py', 'Content.FT14/Resources/') },
        @{ Stage = 'validate-rgas'; Args = @((Helper 'schema_validate.py'), '--schema', 'RobustToolbox/Schemas/rga.yml',
                 '--pattern', '.*attributions.ya?ml$', '--validators', 'RobustToolbox/Schemas/rga_validators.py') },
        @{ Stage = 'validate-mapfiles'; Args = @((Helper 'schema_validate.py'), '--schema', 'RobustToolbox/Schemas/mapfile.yml',
                 '--pattern', '.*Resources/Maps/.*', '--validators', 'RobustToolbox/Schemas/mapfile_validators.py') }
    ) | Where-Object { -not (($Only.Count -and $_.Stage -notin $Only) -or $_.Stage -in $Skip) }
    $masks = 0..7 | ForEach-Object { [int64]3 -shl (2 * $_) }   # one physical core per job, cores 0-7
    $running = @(); $i = 0; $sw = [Diagnostics.Stopwatch]::StartNew()
    Push-Location $work
    try {
        foreach ($j in $jobs) {
            while (@($running | Where-Object { -not $_.P.HasExited }).Count -ge 8) { Start-Sleep -Milliseconds 200 }
            $free = $masks | Where-Object { $m = $_; -not ($running | Where-Object { -not $_.P.HasExited -and $_.Mask -eq $m }) } | Select-Object -First 1
            $log = Join-Path $runDir ("{0}-{1}.log" -f $j.Stage, $i++)
            $p = Start-Process python -ArgumentList $j.Args -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
            $p.ProcessorAffinity = [IntPtr]$free; $p.PriorityClass = [System.Diagnostics.ProcessPriorityClass]::BelowNormal
            $running += [pscustomobject]@{ P = $p; Mask = $free; Stage = $j.Stage; Log = $log }
        }
        $running | ForEach-Object { $_.P.WaitForExit() }
    } finally { Pop-Location }
    foreach ($st in @($running.Stage | Select-Object -Unique)) {
        $mine = @($running | Where-Object Stage -eq $st)
        $bad = @($mine | Where-Object { $_.P.ExitCode -ne 0 })
        $results.Add([pscustomobject]@{ Stage = $st; Result = $(if ($bad) { 'FAIL' } else { 'pass' }); Seconds = [int]$sw.Elapsed.TotalSeconds
                                        Note = $(if ($bad) { "see " + (($bad.Log | Split-Path -Leaf) -join ', ') } else { 'parallel' }) })
        Write-Host ("    {0} {1} (parallel)" -f $st, $(if ($bad) { 'FAIL' } else { 'pass' }))
        $script:parallelDone += $st
    }
}

Stage 'validate-rsis' {
    # Wizden checks Resources/; the port's second resource root gets the same check.
    Step python @('RobustToolbox/Schemas/validate_rsis.py', 'Resources/')
    Step python @('RobustToolbox/Schemas/validate_rsis.py', 'Content.FT14/Resources/')
}

Stage 'validate-rgas' {
    Step python @((Helper 'schema_validate.py'), '--schema', 'RobustToolbox/Schemas/rga.yml',
                  '--pattern', '.*attributions.ya?ml$', '--validators', 'RobustToolbox/Schemas/rga_validators.py')
}

Stage 'validate-mapfiles' {
    Step python @((Helper 'schema_validate.py'), '--schema', 'RobustToolbox/Schemas/mapfile.yml',
                  '--pattern', '.*Resources/Maps/.*', '--validators', 'RobustToolbox/Schemas/mapfile_validators.py')
}

Stage 'f14port-idempotent' {
    # Re-running the port scripts on a committed tree must change nothing but their own logs.
    Step python @('-I', 'Tools/f14port/unify.py')
    Step python @('-I', 'Tools/f14port/nubody.py')
    Step python @('-I', 'Tools/f14port/convert.py', '--root', 'Content.FT14/Resources/Prototypes')
    Step python @('-I', 'Tools/f14port/convert.py')
    Step python @('-I', 'Tools/f14port/migrations.py')  # #Cythisiax Added - generated fork map migrations
    $changed = git -c core.autocrlf=false -c core.eol=lf status --porcelain -- . ':!docs/f14-port/*.md' ':!.git-ci-lf' ':!RobustToolbox'
    git -c core.autocrlf=false -c core.eol=lf checkout --force -- . ; git clean -fdq -e bin -e obj -- Content.FT14 F14Pending Tools docs
    if ($changed) { $changed | Out-File -Append -Encoding utf8 $script:log; throw "$(@($changed).Count) files changed on re-run" }
}

Stage 'build' {
    Step dotnet @('restore', 'Content.IntegrationTests/Content.IntegrationTests.csproj')
    Step dotnet @('restore', 'Content.YAMLLinter/Content.YAMLLinter.csproj')
    Step dotnet (@('build', 'Content.IntegrationTests/Content.IntegrationTests.csproj', '--configuration', 'DebugOpt', '--no-restore') + $BuildFlags)
    Step dotnet (@('build', 'Content.YAMLLinter/Content.YAMLLinter.csproj', '--configuration', 'DebugOpt', '--no-restore') + $BuildFlags)
}

Stage 'unit-tests' {
    Step dotnet @('test', '--no-build', '--configuration', 'DebugOpt', 'Content.Tests/Content.Tests.csproj', '--',
                  'NUnit.ConsoleOut=0', "NUnit.WorkDirectory=$runDir\unit")
}

# #Cythisiax Added - Wizden station-mode tests that assume a NanoTrasen crew. Those modes are turned off
# (Fallout14 is the default preset, Wizden's are out of the vote); the fork's species and factions break the assumption.
$SkippedTests = @(
    'Content.IntegrationTests.Tests.GameRules.NukeOpsTest',
    # #Cythisiax Added - Wizden's content freeze (no new microwave recipes etc.) is a rule for upstream's own repo;
    # the fork's food content alone brings ~200 recipes
    'Content.IntegrationTests.Tests.WizdenContentFreeze',
    # #Cythisiax Added - F14 has no cargo bounty console, so Wizden's bounties cannot be turned in; matching the
    # fork's cheap crates to bounty rewards (BountyBeer 3100) would wreck its prices
    'Content.IntegrationTests.Tests.CargoTest.NoCargoBountyArbitrageTest'
)
$TestFilter = ($SkippedTests | ForEach-Object { "FullyQualifiedName!~$_" }) -join '&'

Stage 'integration-tests' {
    Step dotnet @('test', '--no-build', '--configuration', 'DebugOpt', 'Content.IntegrationTests/Content.IntegrationTests.csproj', '--filter', $TestFilter,
                  # #Cythisiax Added - full results file: the console log drops some failure messages (the save and cargo
                  # tests showed only "dirty-disposed" there while the real assertions were in the results).
                  '--logger', "trx;LogFileName=$runDir\integration.trx", '--',
                  'NUnit.ConsoleOut=0', 'NUnit.MapWarningTo=Failed', "NUnit.WorkDirectory=$runDir\integration",
                  # #Cythisiax Edited - workers come from -TestWorkers (default 4); 14 lagged the game server sharing this PC
                  "NUnit.NumberOfTestWorkers=$TestWorkers")
}

Stage 'yaml-linter' {
    # Wizden's workflow builds Release for this; DebugOpt reuses the build stage's output with the same result.
    # The port starts with known errors (fork ids still in quarantine): only errors not in the known list fail.
    $raw = Join-Path $runDir 'yaml-linter.raw.log'
    & dotnet run --project Content.YAMLLinter/Content.YAMLLinter.csproj --configuration DebugOpt --no-build *> $raw
    Step python @((Helper 'lint_gate.py'), $raw, (Helper 'yaml-lint-known.txt'))
}

# --- Summary -----------------------------------------------------------------------------------------------
$failed = @($results | Where-Object Result -eq 'FAIL').Count
$md = @("# Local CI: $short", '', "Ref: ``$Ref`` = ``$sha``  ", "Run: $(Get-Date -Format 's')  ", "Logs: ``$runDir``", '',
        '| Stage | Result | Seconds | Note |', '|---|---|---|---|')
$md += $results | ForEach-Object { "| $($_.Stage) | $($_.Result) | $($_.Seconds) | $($_.Note -replace '\|', '/') |" }
$md += '', ($(if ($failed) { "**$failed stage(s) failed.**" } else { '**All run stages passed.**' }))
$md | Out-File -Encoding utf8 (Join-Path $runDir 'summary.md')
$md | Out-File -Encoding utf8 (Join-Path $CiRoot 'latest.md')
$results | Format-Table -AutoSize | Out-String | Write-Host
Write-Host "Summary: $(Join-Path $runDir 'summary.md')"
exit $(if ($failed) { 1 } else { 0 })
