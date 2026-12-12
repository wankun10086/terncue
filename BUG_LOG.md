# TernCue bug and regression history

Add an entry for each occurrence, including repeats. Include the date, ID, revision, impact, reproduction, cause, fix, verification and status. Complete automatic OPEN entries after triage. Use synthetic data only.

### 2026-12-12 | TC-001 | Fixed | Ambiguous provider responses

- Reproduction and impact: return a mock translation containing a duplicate JSON property. The parser could silently use one ID and accept an ambiguous result.
- Cause and fix: default JSON parsing allowed duplicate keys. Commit `b1eafe7` rejects duplicates in the response envelope and translated content.
- Regression: the malformed response cases in `tests/TernCue.Tests/Program.cs` must reject the entire batch and preserve existing edits.

### 2026-12-12 | TC-002 | Fixed | Escaped Unicode in model input

- Reproduction and impact: inspect the inner message for a synthetic non-Latin cue. The default serializer escaped Unicode in the nested prompt, reducing readability.
- Fix and regression: `b1eafe7` sets an explicit Unicode encoder. The mock handler checks readable text and the absence of timestamps and original indices in the prompt.

### 2026-12-12 | BUILD-001 | Fixed | First build history lookup

- The initial maintainer script failed on a branch without a build log. PowerShell consumed the unquoted Git path separator in the wrapper function. First reproduced on the website, then corrected in all three scripts.
- Quote the literal `'--'` passed to Git. Verified that `pwsh -File scripts/Build.ps1 -Status` reports 0/2 before the first recorded build.

### 2026-12-12 | BUILD-002 | Fixed | Line endings in the Windows test checkout

- The first isolated workflow test used CRLF input with Git normalization disabled. The staged whitespace check stopped the fixture before its first checkpoint. No application build was affected.
- Set `core.autocrlf=input` in the temporary repository only. Run `pwsh -File scripts/Test-Build.ps1` to check clean startup, branch isolation, failed builds, offline retry and a second pair.
