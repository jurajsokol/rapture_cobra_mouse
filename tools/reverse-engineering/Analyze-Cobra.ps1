param(
    [string]$GhidraDirectory = 'C:\ghidra_12.2_PUBLIC',
    [string]$JdkDirectory = 'C:\Program Files\Eclipse Adoptium\jdk-25.0.5.10002-hotspot',
    [string]$ApplicationDirectory = 'C:\Program Files (x86)\Rapture\Rapture COBRA',
    [switch]$ExportExisting
)

$ErrorActionPreference = 'Stop'
$repositoryDirectory = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$analysisDirectory = Join-Path $repositoryDirectory 'local-analysis'
$projectDirectory = Join-Path $analysisDirectory 'projects'
$outputDirectory = Join-Path $analysisDirectory 'exports'
foreach ($directory in @($analysisDirectory, $projectDirectory, $outputDirectory)) {
    New-Item -ItemType Directory -Force -Path $directory | Out-Null
}
$javaExecutable = Join-Path $JdkDirectory 'bin\java.exe'
$utilityJar = Join-Path $GhidraDirectory 'Ghidra\Framework\Utility\lib\Utility.jar'
foreach ($requiredFile in @($javaExecutable, $utilityJar)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Required file missing: $requiredFile"
    }
}
$projectFile = Join-Path $projectDirectory 'Cobra.gpr'
if ($ExportExisting) {
    if (-not (Test-Path -LiteralPath $projectFile -PathType Leaf)) {
        throw 'No existing Cobra project. Run without -ExportExisting first.'
    }
    # Omitted file name means all project programs, without Windows wildcard expansion.
    $operationArguments = @('-process', '-noanalysis', '-readOnly')
} else {
    if (Test-Path -LiteralPath $projectFile) {
        throw 'Cobra project already exists. Use -ExportExisting to preserve and export its analysis.'
    }
    $operationArguments = @(
        '-import', (Join-Path $ApplicationDirectory 'hiddriver_1.dll'),
        '-import', (Join-Path $ApplicationDirectory 'Config.exe')
    )
}

# Launch directly so settings/cache stay local and no global Java configuration is changed.
$launchArguments = @(Get-Content -LiteralPath (Join-Path $GhidraDirectory 'support\launch.properties') |
    Where-Object { $_ -match '^VMARGS(?:_WINDOWS)?=' } |
    ForEach-Object { $_ -replace '^[^=]+=', '' })
$javaArguments = $launchArguments + @(
    '-Xmx2G', '-XX:ParallelGCThreads=2', '-XX:CICompilerCount=2',
    '--enable-native-access=ALL-UNNAMED', '--sun-misc-unsafe-memory-access=allow',
    "-Dapplication.settingsdir=$analysisDirectory\settings",
    "-Dapplication.cachedir=$analysisDirectory\cache",
    "-Dapplication.tempdir=$analysisDirectory\temp",
    '-cp', $utilityJar, 'ghidra.Ghidra', 'ghidra.app.util.headless.AnalyzeHeadless',
    $projectDirectory, 'Cobra'
) + $operationArguments + @(
    '-scriptPath', $PSScriptRoot,
    '-postScript', 'ExportCobraAnalysis.java', $outputDirectory,
    '-analysisTimeoutPerFile', '300', '-max-cpu', '2',
    '-log', (Join-Path $analysisDirectory 'analysis.log'),
    '-scriptlog', (Join-Path $analysisDirectory 'scripts.log')
)
& $javaExecutable @javaArguments
if ($LASTEXITCODE -ne 0) { throw "Ghidra exited with code $LASTEXITCODE" }
foreach ($programName in @('Config.exe', 'hiddriver_1.dll')) {
    foreach ($exportName in @('decompiled.c', 'functions.tsv', 'strings.tsv', 'symbols.tsv')) {
        $exportPath = Join-Path (Join-Path $outputDirectory $programName) $exportName
        if (-not (Test-Path -LiteralPath $exportPath -PathType Leaf)) {
            throw "Expected export missing; inspect analysis.log and scripts.log: $exportPath"
        }
    }
}
