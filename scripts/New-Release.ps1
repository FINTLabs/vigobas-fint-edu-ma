param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?\z')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'

function Invoke-ReleaseGit {
    $output = git @args
    if ($LASTEXITCODE -ne 0) {
        throw "Git failed running git $args"
    }
    $output
}

Push-Location (Join-Path $PSScriptRoot '..')
try {
    if (Invoke-ReleaseGit status --porcelain --untracked-files=all) {
        throw 'Commit or stash local changes before preparing a release.'
    }
    if (Invoke-ReleaseGit tag --list $Version) {
        throw "Local tag $Version already exists."
    }
    Invoke-ReleaseGit symbolic-ref --quiet HEAD | Out-Null

    $path = (Resolve-Path ./AssemblyInfo.cs).Path
    $original = [IO.File]::ReadAllText($path)
    $content = $original
    $attributes = [ordered]@{
        AssemblyInformationalVersion = $Version
        AssemblyFileVersion = ($Version -split '-', 2)[0] + '.0'
        AssemblyCopyright = "Copyright $(Get-Date -Format yyyy) Novari IKS"
    }

    foreach ($name in $attributes.Keys) {
        $pattern = '(?m)^\[assembly: ' + $name + '\("[^"\r\n]*"\)\](?=[ \t]*\r?$)'
        if ([regex]::Matches($content, $pattern).Count -ne 1) {
            throw "Expected exactly one $name attribute."
        }
        $replacement = '[assembly: {0}("{1}")]' -f $name, $attributes[$name]
        $content = [regex]::Replace($content, $pattern, $replacement)
    }

    $encoding = [Text.UTF8Encoding]::new($false)
    try {
        [IO.File]::WriteAllText($path, $content, $encoding)
        & "$PSScriptRoot/Test-AssemblyVersion.ps1" -Version $Version
    }
    catch {
        [IO.File]::WriteAllText($path, $original, $encoding)
        throw
    }

    if ($content -cne $original) {
        Invoke-ReleaseGit commit -m "Release $Version" -- AssemblyInfo.cs
    }
    Invoke-ReleaseGit tag -a $Version -m "Release $Version"
    Write-Host "Prepared local tag $Version. Review it before pushing."
}
finally {
    Pop-Location
}
