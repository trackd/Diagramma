# Releasing Diagramma

The [NuGet](../../.github/workflows/nuget.yml), [PowerShell Gallery](../../.github/workflows/powershell.yml) and [VS Code](../../.github/workflows/vscode.yml) workflows run independently by manual dispatch. The publish jobs require a public repository and the `main` branch. A successful check alone does not publish an artifact.

## Before dispatch

1. Review the [changelog](../../CHANGELOG.md) and record the commit you intend to ship. Keep `main` at that commit while starting related workflows. Compare the SHA on each run with the recorded SHA.
2. Check [CI](../../.github/workflows/ci.yml) for that commit. Its jobs require the repository variable `CI` set to `on`. The Mermaid comparison runs on schedule or manual dispatch. When refreshing published performance claims, use [bench/Comparison](../../bench/Comparison/README.md).
3. Confirm the GitHub environments and required reviewers are configured before dispatch. The NuGet and Marketplace trusted publishing policies must match the repository and workflow filenames. Check their current status with each registry.

| Destination | Environment | Check without publishing | Publish input |
| --- | --- | --- | --- |
| NuGet | `nuget` | `action=check` tests sign-in only | `action=publish` and the version from [Directory.Build.props](../../Directory.Build.props) |
| PowerShell Gallery | `psgallery` | `action=check` builds, tests and packs the module | `action=publish` and `ModuleVersion` from [Diagramma.psd1](../../src/Diagramma.PowerShell/module/Diagramma.psd1) |
| VS Code Marketplace | `marketplace` | Leave `publish` unchecked to build and test the VSIX | Check `publish` for a pre-release. [Get-NextVersion.ps1](../../src/Diagramma.VSCode/Get-NextVersion.ps1) selects its version. |

The PowerShell Gallery job reads `PSGALLERY_API_KEY` from the `psgallery` environment.

## NuGet and the GitHub release

The release set consists of `Diagramma`, `Diagramma.Editor`, `Diagramma.Markdig`, `Diagramma.EntityFrameworkCore`, `Diagramma.Blazor` and the `Diagramma.Cli` tool. The workflow's pack steps define the set. `Diagramma.AspNetCore` is outside it.

- Each package includes its own `src/<package>/README.md`. The five libraries also ship compiler XML and matching symbol packages. [VerifySourceLink.cs](../../tools/packages/VerifySourceLink.cs) checks the source revision, symbol identity, GitHub mapping and source checksums against the checkout.
- [MakeReference.cs](../../tools/reference/MakeReference.cs) checks the generated API reference. [The package smoke test](../../tools/packages/try.sh) exercises the installed libraries and CLI. The web editor builds separately and supplies the release ZIP.
- After publication, verify all six versions on NuGet. Inspect the draft GitHub release, its target commit, release notes and editor ZIP before publishing the draft. The tag is `v<version>`.
- If publication stops partway through, compare the existing packages' repository commits with the run SHA before retrying. The workflow skips duplicates. Retrying from a different commit can leave a version split across revisions.

## Verify the other channels

Check the Marketplace listing against the version in the run summary. Check the Gallery version and import the released module in a clean PowerShell session. Confirm that each command's online help resolves to its own page under `https://x64.se/Diagramma/cmdlets/`.

The [website handoff](live-editor.md#on-x64se) uses the release commit for the guide, API and editor. PowerShell recordings use the published Gallery package. Confirm that a shared diagram from VS Code opens in the hosted editor and that the documentation version matches the release.
