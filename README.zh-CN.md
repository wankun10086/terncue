# TernCue

[观看 41 秒演示](https://wankun10086.github.io/ai-tools-global/zh/tools/terncue/#demo) · [字幕翻译教程](https://wankun10086.github.io/ai-tools-global/zh/guides/translate-srt/) · [反馈建议](https://github.com/wankun10086/terncue/issues/new/choose)

[English](README.md) · Windows x64 · v0.1.0 · MIT

用自己的模型服务翻译单个 UTF-8 SRT 文件。原文和可编辑译文并排显示，校对后可另存双语字幕或纯译文。桌面应用在本机运行，模型翻译会请求你选择的服务。

## 快速开始

1. 从 [GitHub Releases](https://github.com/wankun10086/terncue/releases/latest) 下载 `TernCue-win-x64.zip` 和对应的校验文件。用 `Get-FileHash .\TernCue-win-x64.zip -Algorithm SHA256` 比对校验值。完整解压后双击 `TernCue.exe`，无需另装运行时。程序未签名，Windows 可能提示发布者未知。
2. 启动后显示三条火车片段示例，完全离线，免密钥。可尝试在右侧校对并另存为 SRT。顶部可切换中英文界面。
3. 拖入一个 UTF-8 编码的 `.srt` 文件，或按 **Ctrl+O** 打开。选择目标语言和模型服务，核对侧栏显示的实际请求地址，再填写密钥。
4. 点击「开始翻译」。可以取消、重试，已完成的批次和人工校对都会保留。若要重译某一条，清空对应译文后再次翻译。切换目标语言前会询问是否清空现有译文。
5. 全部完成后，选择「双语字幕」（原文在上）或「仅译文」，另存到其他文件。应用没有自动存档和项目历史，关闭前请先保存。

## 服务与隐私

- [DeepSeek 预设](https://api-docs.deepseek.com/zh-cn/guides/thinking_mode/) 使用 `deepseek-flash`，关闭思考模式。兼容接口支持 OpenAI Chat Completions，填写基础地址（如 `https://api.openai.com/v1`）或以 `/chat/completions` 结尾的完整地址，并填写模型名称。模型须能按提示输出 JSON。仅本机回环服务（如 `http://127.0.0.1:1234/v1`）允许 HTTP 或空密钥。
- 字幕文件中仅正文与按顺序生成的编号会发送给服务商，另附翻译指令、目标语言和模型参数。文件路径和 SRT 时间码行留在本机。正文可能含敏感信息，请仅处理有权分享的内容。服务商可能按用量收费，并按其隐私政策处理数据。
- 密钥仅在本次会话的内存中使用，通过 Authorization 请求头发送。切换服务商或修改地址后自动清空。应用不写日志、不保存密钥、不采集使用统计、不跟随重定向。取消无法撤回已发出的请求。
- 每批最多 16 条，通常不超过 4,000 字符。应用校验数量、顺序、编号和译文是否为空，异常批次整批舍弃，可手动重试。通过格式校验的译文仍需人工核对。

## 格式与限制

支持带或不带 BOM 的 UTF-8 SRT，最大 8 MiB、5 万条字幕，每条原文最多 8,000 个 UTF-16 代码单元。使用数字编号、正时长、逗号分隔毫秒，段间留空行。导出保留编号和时间码的原始内容，统一为无 BOM 的 UTF-8 和 Windows 换行。译文内不能有空白行，翻译后请检查行内标签。暂不支持 OCR、从视频提取字幕、批量文件夹或下载本地模型。

## 构建与测试

维护更新先查看 [Bug 日志](BUG_LOG.md)，按[项目规则](AGENTS.md)审核并暂存相关改动，执行 `pwsh -File scripts/Build.ps1 -Message "本次更新说明"`。脚本运行 Release 构建和离线测试，每次成功写入[构建记录](BUILD_LOG.md)并本地提交，每两次成功推送并核对一次。使用 `-Status` 查看进度，`-RetryPush` 重试同步。失败时补全问题原因、修复和回归检查。下方普通开发命令不修改 Git。

Windows 上安装 .NET 10 SDK 和 PowerShell 7 后，在仓库根目录执行下列命令。

```powershell
dotnet run --project tests/TernCue.Tests -c Release
dotnet run --project src/TernCue
pwsh -File scripts/package.ps1
```

测试包含字幕解析、导出、模拟模型请求、重试、取消及 WPF 启动，无需真实密钥。压缩包与校验文件放在 `artifacts/`。源代码采用 [MIT 许可证](LICENSE)，随附运行时另有许可证说明。
