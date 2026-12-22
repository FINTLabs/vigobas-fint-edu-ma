## Preparing a release

Start on a clean branch with up-to-date tags. From the repository root, run
the following in PowerShell with the intended version.

```powershell
git fetch --tags
./scripts/New-Release.ps1 -Version 2.1.0-RC2
git show 2.1.0-RC2
```

The script updates and validates AssemblyInfo.cs, commits any changes and
creates a local annotated tag. If the metadata already matches, it tags HEAD.
To check the current files without modifying them, run
`./scripts/Test-AssemblyVersion.ps1 -Version 2.1.0-RC2`.

After review, push the branch and the specific tag. Pushing the tag triggers publication.

```powershell
git push origin HEAD
git push origin refs/tags/2.1.0-RC2
```