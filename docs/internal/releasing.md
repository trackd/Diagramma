# Releasing Diagramma

Run [Release](../../.github/workflows/release.yml) from **Actions → Release → Run workflow** on `main`. Leave **Publish** off for a rehearsal. This builds and tests the complete set and lists the proposed commit and files in the job summary. The commit stays inside the run. A publishing run checks the registries again and creates its own candidate.

The first public release uses **0.1.0** for every package, the module, the VS Code extension and the web editor. The increment selection takes effect from the second release.

| Increment | Result after 0.1.0 |
| --- | --- |
| Auto | Advance the minor version. |
| Minor | Advance the minor component and reset the patch to zero. |
| Build | Advance the patch component for a bugfix. |

[Version selection](../../.github/release/Get-ReleaseVersion.ps1) compares the checked-in version, stable Git tags, all six NuGet IDs, PowerShell Gallery and the highest Marketplace version, including Marketplace pre-releases. The three checked-in versions must agree. Update the Unreleased section in [CHANGELOG.md](../../CHANGELOG.md) before starting. The release commit dates that section and opens a new one. It promotes pending API declarations into `PublicAPI.Shipped.txt` for the five published libraries and resets their `PublicAPI.Unshipped.txt` files.

## One-time setup

- Publication requires a public repository, GitHub Actions permission to push the release commit to `main`, create a `vX.Y.Z` tag and manage releases. The workflow commits as `github-actions[bot]` without a personal signing key. Branch rules requiring signed commits must account for this.
- Create the `nuget`, `psgallery` and `marketplace` GitHub environments in advance. Configure reviewers and restrict deployments to `main`. Reviewers approve each channel separately.
- For NuGet user `trackd` and VS Code publisher `trackd`, configure trusted publishing for `trackd/Diagramma`, workflows **nuget.yml** and **vscode.yml** respectively. Only their publication jobs request credentials. The orchestrator dispatches them after staging the draft and waits for both results.
- Store the Gallery key as `PSGALLERY_API_KEY` in `psgallery` or as a repository secret. Scope it to the module `Diagramma`.

## What runs

The [NuGet and editor](../../.github/workflows/build-nuget.yml), [PowerShell](../../.github/workflows/powershell.yml) and [VS Code](../../.github/workflows/build-vscode.yml) workflows can still run individually as build checks. The combined run sends them the same candidate commit in a Git bundle. Each checkout verifies the commit and parent. Source Link is checked against the candidate, including the compiler checksums and matching symbols.

With **Publish** selected, the workflow checks the full set of 14 files, pushes the commit and tag together, then creates a draft GitHub release with generated notes. The three publishers use the tested files in parallel. GitHub publishes the draft after all three succeed.

| GitHub assets | Destination |
| --- | --- |
| Six `.nupkg` files for Diagramma, Editor, Markdig, EntityFrameworkCore, Blazor and Cli, plus five library `.snupkg` files | NuGet |
| `Diagramma.PowerShell.<version>.nupkg` | PowerShell Gallery under the ID `Diagramma`. Only the local filename changes for upload. |
| `diagramma-<version>.vsix` | VS Code Marketplace pre-release |
| `diagramma-editor-<version>.zip` | Self-hosted editor on the GitHub release |

The Git bundle is internal to Actions. `Diagramma.AspNetCore` is not packable.

## Recovery and verification

- If validation fails or `main` moves before the push, fix the problem and start again from current `main`.
- After the push, use **Re-run failed jobs** on the original run. Check the draft, tag and registries first. Registries publish independently and a successful upload cannot be rolled back by the other jobs. Never rebuild a published version from another commit. If a registry accepted an upload before reporting an error, verify the published version and contents before completing any remaining steps manually.
- Check all six NuGet IDs, the Gallery module and the Marketplace listing. Verify that online help opens the individual command pages under `https://x64.se/Diagramma/cmdlets/`. Follow the [website handoff](live-editor.md#on-x64se) using the release tag for the guide, API and editor. Test a shared diagram from VS Code.
