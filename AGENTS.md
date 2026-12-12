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

## After each build

Review the files changed for the task. Immediately commit only relevant source, tests, configuration and documentation, then push the current branch to the same branch on origin. Do this after every build, without waiting for another build or approval. Keep secrets, build output and unrelated work out of Git. When there are no new changes, push any pending commits without an empty commit. Check that the remote branch matches HEAD. Retain local commits on failure and report the error. Never force-push.
