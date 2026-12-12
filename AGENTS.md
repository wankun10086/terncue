# Working on TernCue

TernCue is a Windows WPF app. Keep SRT parsing, export and HTTP logic in TernCue.Core. Keep every user-facing message available in English and Simplified Chinese.

- Use the .NET 10 SDK on Windows. Run `dotnet run --project tests/TernCue.Tests -c Release` from the repository root. Tests use an in-memory HTTP handler and do not need a key.
- Keep the offline sample offline. Send only cue text and sequential IDs with the translation instructions, target and model configuration. Never log credentials, subtitle bodies or provider responses. Do not follow redirects.
- Preserve number and timing lines exactly. Validate a whole batch before applying it. Keep corrected cues when retrying and protect the input file when saving.
- Before a release, run `pwsh -File scripts/package.ps1` and verify the checksum. Keep build products, personal subtitles and secrets out of Git.

## Keep the website and each tool in separate repositories

- Maintain TernCue's source, tests, documentation, build scripts and releases here. Keep the website and every other tool in their own local directories and GitHub repositories. Do not embed their projects or require their checkouts to build, test or release TernCue.
- Publish TernCue packages through this repository's Releases. The website may link to those releases. Manage website content and deployment in `wankun10086/ai-tools-global`. Never publish the website or its build output to a tool repository. The legacy Pages URLs serve only as redirects.
- For work spanning repositories, review, commit, push and verify each repository independently.

## Record each build and push every two successes

After changes to the build workflow, run `pwsh -File scripts/Test-Build.ps1` to check failure handling, counting and retries against a temporary local remote. This test does not push to GitHub.

- Count successful maintainer builds per repository and branch across sessions. Check [BUG_LOG.md](BUG_LOG.md) for related incidents first. Run `pwsh -File scripts/Build.ps1 -Status` to check the count.
- Review the working tree, index and pending commits. Stage only relevant paths and inspect `git diff --cached`. Exclude credentials, environment files, private samples, build output and unrelated work.
- For each update use `pwsh -File scripts/Build.ps1 -Message "Describe the change or validation"`. Count one success when the Release build and offline tests pass. Failures keep the prior count. Do not count individual steps, standalone tests, packaging, deployments or CI separately.
- Each success appends to [BUILD_LOG.md](BUILD_LOG.md) and creates a local commit, even when only the log changes. Keep the first commit local. On the second success push both commits to the same branch on `origin` and verify the remote hash. Do not ask again, pad the count, squash checkpoints or force-push. Keep local commits on failure, report the problem and retry with `pwsh -File scripts/Build.ps1 -RetryPush` without rebuilding.
- Append every bug and recurrence to `BUG_LOG.md` when found, including build failures, failed tests and user reports. Include date, ID, revision, symptoms, impact, reproduction, cause, fix, regression check and status. Complete automatic failure entries, mark unknowns as pending, link repeats and preserve history. Verify the fix before closing. Add regression tests where possible or give manual steps. Never log secrets, subtitle bodies, provider responses or raw diagnostics.
