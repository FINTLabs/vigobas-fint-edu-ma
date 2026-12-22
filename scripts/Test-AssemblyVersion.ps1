param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?\z')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../AssemblyInfo.cs'
$content = [IO.File]::ReadAllText($path)
$fileVersion = ($Version -split '-', 2)[0] + '.0'

foreach ($component in $fileVersion.Split('.')) {
    if ([decimal]$component -gt 65535) {
        throw "File version component exceeds 65535 in $fileVersion"
    }
}

function Assert-AssemblyAttribute([string]$Name, [string]$ValuePattern) {
    $pattern = '(?m)^[ \t]*\[assembly:\s*' + $Name + '\b[^\r\n]*'
    $found = [regex]::Matches($content, $pattern)
    $expected = '^\[assembly: ' + $Name + '\("' + $ValuePattern + '"\)\]$'
    if ($found.Count -ne 1 -or $found[0].Value.Trim() -cnotmatch $expected) {
        throw "Expected exactly one valid $Name attribute for release $Version. Found $($found.Count)."
    }
}

Assert-AssemblyAttribute AssemblyInformationalVersion ([regex]::Escape($Version))
Assert-AssemblyAttribute AssemblyFileVersion ([regex]::Escape($fileVersion))
# Rebuilding a historical tag must preserve its original copyright year.
Assert-AssemblyAttribute AssemblyCopyright 'Copyright [0-9]{4} Novari IKS'
Write-Host "Verified AssemblyInfo.cs for $Version ($fileVersion)"
