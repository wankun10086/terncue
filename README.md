# TernCue

[See the sample and 41-second demo](https://wankun10086.github.io/ai-tools-global/tools/terncue/#demo) · [SRT guide](https://wankun10086.github.io/ai-tools-global/guides/translate-srt/) · [Give feedback](https://github.com/wankun10086/terncue/issues/new/choose)

[简体中文](README.zh-CN.md) · Windows x64 · v0.1.0 · MIT

Translate one UTF-8 SubRip file at a time with your own model provider. Review the source beside editable translations, then save a bilingual or translated copy. TernCue runs locally. Model translation uses your chosen service.

## Start

1. Download [TernCue-win-x64.zip and its SHA-256 file](https://github.com/wankun10086/terncue/releases/latest). Compare the checksum with `Get-FileHash .\TernCue-win-x64.zip -Algorithm SHA256`. Extract the **entire** archive and open `TernCue.exe`. The .NET runtime is included. The executable is unsigned and Windows may show a publisher warning.
2. The three-line train sample opens offline. Edit the right column and try **Save SRT as…** without a key. Switch interface language in the top bar.
3. Drop a UTF-8 `.srt` file or press **Ctrl+O**. Pick a target language and a provider. Check the full destination shown in the sidebar before entering your API key.
4. Select **Translate**. Cancel or retry at any time. Completed batches and edited text stay in memory. Clear a translation to have the next run fill it again. Switching target languages asks before discarding existing work.
5. When all cues are ready, save **Bilingual** (source first) or **Translation only** to another file. Save before closing. There is no project history or autosave.

## Providers and privacy

- [DeepSeek](https://api-docs.deepseek.com/guides/thinking_mode/) uses `deepseek-flash` with thinking disabled. The compatible option uses an OpenAI-style Chat Completions endpoint. Enter a base such as `https://api.openai.com/v1` or a full URL ending in `/chat/completions`, plus a model ID. The model must follow the JSON instructions. HTTP and an empty key are allowed only for loopback services such as `http://127.0.0.1:1234/v1`.
- Only the source text and sequential IDs from your file are sent, with translation instructions, language and model settings. No file paths or SRT timing lines are sent. Text may contain sensitive material. Your provider's data retention policy and charges apply. Only translate material you are allowed to share.
- The key is held in memory for this session, sent in the Authorization header and cleared when changing provider or endpoint. The app writes no logs, saves no credentials, sends no analytics and does not follow HTTP redirects. Cancelling cannot retract requests already sent.
- Each batch contains up to 16 cues, normally up to 4,000 characters. TernCue checks the count, order, IDs and nonempty output before accepting any part of a response. Retry is manual. A valid response can still contain translation mistakes.

## Format and limits

UTF-8 SRT with or without BOM, up to 8 MiB, 50,000 cues and 8,000 UTF-16 units per source cue. Use numeric indexes, positive durations, comma milliseconds and blank separators. Numbers and timing lines are preserved verbatim. Export uses UTF-8 without BOM and Windows line endings. Empty lines inside translations are rejected. Review inline tags after translation. No OCR, video extraction, batch folders or local model downloads.

## Build and test

For maintainer updates, check the [bug log](BUG_LOG.md), review and stage the intended changes, then use `pwsh -File scripts/Build.ps1 -Message "Describe the change"`. The script runs the Release build and offline tests, records each successful [checkpoint](BUILD_LOG.md) locally and pushes every second success. Use `-Status` to check progress and `-RetryPush` to retry a failed push. Follow the [project rules](AGENTS.md) to complete failure reports. The commands below leave Git untouched.

On Windows with the .NET 10 SDK and PowerShell 7, run these commands from the repository root.

```powershell
dotnet run --project tests/TernCue.Tests -c Release
dotnet run --project src/TernCue
pwsh -File scripts/package.ps1
```

Tests cover parser and export behavior, a mocked model API, retries, cancellation and WPF startup. They require no live API key. The package and checksum are written to `artifacts/`. The app source is [MIT licensed](LICENSE). The bundled runtime has separate notices.
