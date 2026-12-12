# Working on TernCue

TernCue is a Windows WPF app. Keep SRT parsing, export and HTTP logic in TernCue.Core. Keep every user-facing message available in English and Simplified Chinese.

- Use the .NET 10 SDK on Windows. Run `dotnet run --project tests/TernCue.Tests -c Release` from the repository root. Tests use an in-memory HTTP handler and do not need a key.
- Keep the offline sample offline. Send only cue text and sequential IDs with the translation instructions, target and model configuration. Never log credentials, subtitle bodies or provider responses. Do not follow redirects.
- Preserve number and timing lines exactly. Validate a whole batch before applying it. Keep corrected cues when retrying and protect the input file when saving.
- Before a release, run `pwsh -File scripts/package.ps1` and verify the checksum. Keep build products, personal subtitles and secrets out of Git.

## After each build

Review the files changed for the task. Immediately commit only relevant source, tests, configuration and documentation, then push the current branch to the same branch on origin. Do this after every build, without waiting for another build or approval. Keep secrets, build output and unrelated work out of Git. When there are no new changes, push any pending commits without an empty commit. Check that the remote branch matches HEAD. Retain local commits on failure and report the error. Never force-push.
