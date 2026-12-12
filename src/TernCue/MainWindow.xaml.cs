using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using Microsoft.Win32;
using TernCue.Core;

namespace TernCue;

public partial class MainWindow : Window
{
    private static readonly (string En, string Zh, string Code)[] Languages =
    [
        ("Simplified Chinese", "简体中文", "zh-Hans"), ("English", "英语", "en"),
        ("Traditional Chinese", "繁体中文", "zh-Hant"), ("Japanese", "日语", "ja"),
        ("Korean", "韩语", "ko"), ("French", "法语", "fr"), ("Spanish", "西班牙语", "es"),
        ("German", "德语", "de"), ("Italian", "意大利语", "it"), ("Portuguese", "葡萄牙语", "pt"),
        ("Russian", "俄语", "ru"), ("Arabic", "阿拉伯语", "ar"), ("Hindi", "印地语", "hi"),
        ("Thai", "泰语", "th"), ("Vietnamese", "越南语", "vi"), ("Indonesian", "印度尼西亚语", "id")
    ];

    public static readonly DependencyProperty IsBusyProperty = DependencyProperty.Register(
        nameof(IsBusy), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));
    public bool IsBusy
    {
        get => (bool)GetValue(IsBusyProperty);
        private set => SetValue(IsBusyProperty, value);
    }

    private readonly Translator translator = new();
    private readonly HashSet<int> finished = [];
    private List<Cue> cues = [];
    private string? sourcePath;
    private bool zh = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
    private bool dirty;
    private bool refreshing;
    private bool interrupted;
    private int targetIndex;
    private CancellationTokenSource? cancellation;

    public MainWindow()
    {
        InitializeComponent();
        Provider.SelectedIndex = 0;
        ApplyLanguage();
        SetDocument(Subtitles.Demo(), null);
        InputBindings.Add(new KeyBinding(ApplicationCommands.Open, System.Windows.Input.Key.O, ModifierKeys.Control));
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Open, (_, _) => OpenFile(this, new())));
    }

    private string T(string en, string cn) => zh ? cn : en;
    private bool Demo => sourcePath == null;

    private void ApplyLanguage()
    {
        refreshing = true;
        Locale.Content = T("中文", "English");
        Sample.Content = T("Try sample", "体验示例");
        Open.Content = T("Open SRT", "打开 SRT");
        Original.Text = T("Original", "原文");
        Translated.Text = T("Translation  ·  click to edit", "译文  ·  点击校对");
        SettingsTitle.Text = T("Translation settings", "翻译设置");
        TargetLabel.Text = T("Translate into", "目标语言");
        Target.ItemsSource = Languages.Select(x => T(x.En, x.Zh)).ToArray();
        Target.SelectedIndex = targetIndex;
        ProviderLabel.Text = T("Provider", "模型服务");
        CustomProvider.Content = T("OpenAI compatible", "OpenAI 兼容接口");
        EndpointLabel.Text = T("API base or completion URL", "API 基础地址或完整接口");
        ModelLabel.Text = T("Model", "模型名称");
        KeyLabel.Text = T("API key  ·  session only", "API 密钥  ·  仅本次会话");
        Clear.Content = T("Clear", "清除");
        Privacy.Text = T("Only cue text and sequence IDs are sent. Your provider may charge for translation.",
            "仅发送字幕正文和顺序编号。服务商可能按用量收费。");
        DestinationLabel.Text = T("Requests go to", "实际请求地址");
        Only.Content = T("Translation only", "仅译文");
        Both.Content = T("Bilingual", "双语字幕");
        ExportMode.SetValue(AutomationProperties.NameProperty, T("Export format", "导出格式"));
        Save.Content = T("Save SRT as…", "另存为 SRT…");
        refreshing = false;
        ShowDestination();
        Refresh();
        DefaultStatus();
    }

    private void SwitchLanguage(object sender, RoutedEventArgs e)
    {
        zh = !zh;
        ApplyLanguage();
    }

    private void ProviderChanged(object sender, SelectionChangedEventArgs e)
    {
        bool preset = Provider.SelectedIndex == 0;
        Key.Clear();
        Endpoint.IsReadOnly = Model.IsReadOnly = preset;
        Endpoint.Text = preset ? ModelSettings.DefaultEndpoint : "https://api.openai.com/v1";
        Model.Text = preset ? ModelSettings.DefaultModel : "";
        Endpoint.ToolTip = Endpoint.Text;
        ShowDestination();
    }

    private void EndpointChanged(object sender, TextChangedEventArgs e)
    {
        // A key entered for one service must not silently follow a changed URL.
        Key.Clear();
        Endpoint.ToolTip = null;
        ShowDestination();
    }

    private void ShowDestination()
    {
        try { Destination.Text = ModelSettings.Resolve(Endpoint.Text).AbsoluteUri; }
        catch (CueException) { Destination.Text = T("Enter a valid HTTPS URL.", "请填写有效的 HTTPS 地址。"); }
    }

    private void ClearKey(object sender, RoutedEventArgs e) => Key.Clear();

    private void TargetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (refreshing || Target.SelectedIndex < 0 || Target.SelectedIndex == targetIndex) return;
        if (cues.Any(c => c.Translation.Length > 0))
        {
            if (!Confirm(T("Changing the target language clears all translations and edits. Continue?",
                    "切换目标语言会清空现有译文和校对内容。继续吗？")))
            {
                Target.SelectedIndex = targetIndex;
                return;
            }
            foreach (var cue in cues) cue.Translation = "";
            dirty = false;
            interrupted = false;
        }
        targetIndex = Target.SelectedIndex;
        DefaultStatus();
        Refresh();
    }

    private bool Confirm(string message) => MessageBox.Show(this, message, "TernCue",
        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private bool CanReplace() => !dirty || Confirm(T("Discard unsaved translations and edits?",
        "放弃尚未保存的译文和校对内容吗？"));

    private void OpenFile(object sender, RoutedEventArgs e)
    {
        if (IsBusy) return;
        var dialog = new OpenFileDialog { Filter = "SubRip (*.srt)|*.srt", Multiselect = false, CheckFileExists = true };
        if (dialog.ShowDialog(this) == true) Import(dialog.FileName);
    }

    private void DragFile(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effects = !IsBusy && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths &&
            Path.GetExtension(paths[0]).Equals(".srt", StringComparison.OrdinalIgnoreCase)
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void DropFile(object sender, DragEventArgs e)
    {
        if (IsBusy || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths) Import(paths[0]);
        else Status.Text = T("Drop one UTF-8 SRT at a time.", "请每次拖入一个 UTF-8 编码的 SRT 文件。");
    }

    public void Import(string path)
    {
        try
        {
            var loaded = Subtitles.Read(path);
            if (CanReplace()) SetDocument(loaded, path);
        }
        catch (CueException ex) { ShowError(ex); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Status.Text = T("Cannot read this file. Check its path and permissions.", "无法读取文件，请检查路径和读取权限。");
        }
    }

    private void LoadSample(object sender, RoutedEventArgs e)
    {
        if (!CanReplace()) return;
        targetIndex = 0;
        Target.SelectedIndex = 0;
        SetDocument(Subtitles.Demo(), null);
    }

    private void SetDocument(List<Cue> loaded, string? path)
    {
        foreach (var row in cues) row.PropertyChanged -= TranslationEdited;
        sourcePath = path;
        cues = loaded;
        finished.Clear();
        foreach (var row in cues)
        {
            if (Subtitles.ValidText(row.Translation)) finished.Add(row.Id);
            row.PropertyChanged += TranslationEdited;
        }
        Rows.ItemsSource = cues;
        Rows.ScrollIntoView(cues[0]);
        interrupted = dirty = false;
        DefaultStatus();
        Refresh();
    }

    private void TranslationEdited(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not Cue row) return;
        dirty = true;
        if (Subtitles.ValidText(row.Translation)) finished.Add(row.Id);
        else finished.Remove(row.Id);
        if (!IsBusy)
        {
            if (!finished.Contains(row.Id) && !string.IsNullOrWhiteSpace(row.Translation))
                Status.Text = T("Remove blank lines or timecodes from the translation.", "请移除译文中的空白行或时间码。");
            else DefaultStatus();
            Refresh();
        }
    }

    private void DefaultStatus()
    {
        Status.Text = Demo ? T("Offline sample  ·  Try editing a translation, then save a copy.",
            "离线示例  ·  可直接校对译文，另存一份字幕。") :
            T("Translation fills empty cues only. Existing edits are kept.", "翻译仅填写空白字幕，已校对的内容会保留。");
    }

    private void Refresh()
    {
        bool complete = finished.Count == cues.Count;
        Filename.Text = Demo ? T("The last train  ·  Sample", "末班车  ·  示例") : Path.GetFileName(sourcePath);
        FileHint.Text = T("Drop one UTF-8 .srt file here or press Ctrl+O.", "拖入一个 UTF-8 编码的 .srt 文件，或按 Ctrl+O 打开。");
        Count.Text = T($"{finished.Count} / {cues.Count} ready", $"已完成 {finished.Count} / {cues.Count} 条");
        Progress.Maximum = Math.Max(1, cues.Count);
        Progress.Value = finished.Count;
        SettingsPanel.IsEnabled = Open.IsEnabled = Sample.IsEnabled = Locale.IsEnabled = !IsBusy;
        Target.IsEnabled = !Demo;
        Run.Content = IsBusy ? T("Cancel", "取消翻译") :
            complete ? T("Complete", "已完成") :
            interrupted ? T("Retry missing", "重试未完成项") : T("Translate", "开始翻译");
        Run.IsEnabled = IsBusy || (!complete && !Demo);
        Save.IsEnabled = complete && !IsBusy;
    }

    private async void StartOrCancel(object sender, RoutedEventArgs e)
    {
        if (IsBusy)
        {
            cancellation?.Cancel();
            return;
        }
        if (Demo) return;
        using var stop = new CancellationTokenSource();
        cancellation = stop;
        try
        {
            var settings = new ModelSettings(Endpoint.Text, Model.Text, Key.Password, Provider.SelectedIndex == 0);
            settings.Validate();
            IsBusy = true;
            Refresh();
            await translator.FillAsync(settings, Languages[targetIndex].En, cues, (done, total) =>
            {
                Refresh();
                Status.Text = T($"Translating…  {done} of {total} complete.", $"翻译中…  已完成 {done} / {total} 条。");
            }, stop.Token);
            interrupted = false;
            Status.Text = finished.Count == cues.Count
                ? T("Translation complete. Review the text before saving.", "翻译完成，建议校对后再另存。")
                : T("Check edited cues for blank lines or timecodes.", "请检查已校对的译文是否有空白行或时间码。");
        }
        catch (OperationCanceledException)
        {
            interrupted = true;
            Status.Text = T("Cancelled. Completed translations have been kept.", "已取消，完成的译文已保留。");
        }
        catch (CueException ex)
        {
            interrupted = IsBusy;
            ShowError(ex);
        }
        catch (Exception)
        {
            interrupted = true;
            Status.Text = T("Translation stopped. Check the service and retry.", "翻译中断，请检查服务并重试。");
        }
        finally
        {
            cancellation = null;
            IsBusy = false;
            Refresh();
        }
    }

    private void ShowError(CueException ex)
    {
        Status.Text = ex.Problem switch
        {
            Problem.Format => T("Invalid SRT. Check cue numbers, timecodes and separators.", "SRT 格式无效，请检查编号、时间码和段落空行。"),
            Problem.Encoding => T("Convert the file to UTF-8 first.", "请先将字幕转为 UTF-8 编码。"),
            Problem.Size => T("Limit: 8 MiB, 50,000 cues and 8,000 characters per cue.", "上限为 8 MiB、5 万条字幕，每条 8,000 字符。"),
            Problem.Source => T("Choose a new name to protect the original.", "不能覆盖原文件，请另选文件名。"),
            Problem.Endpoint => T("Use HTTPS or a local loopback URL, without credentials or query parameters.", "请用 HTTPS 或本机回环地址，勿含凭据、查询参数。"),
            Problem.Model => T("Enter the model name.", "请填写模型名称。"),
            Problem.Key => T("Enter a valid API key.", "请填写有效的 API 密钥。"),
            Problem.Unauthorized => T("Access denied. Check your API key.", "授权失败，请检查 API 密钥。"),
            Problem.Quota => T("Check your provider's balance or rate limit before retrying.", "请检查服务商余额或请求频率限制后重试。"),
            Problem.Network => T("Could not connect. Check your network and endpoint.", "连接失败，请检查网络与接口地址。"),
            Problem.Timeout => T("Request timed out. Retry the unfinished cues.", "请求超时，请重试未完成项。"),
            Problem.InvalidReply => T("Invalid translation or cue IDs. No part of the failed batch was applied.", "译文或编号异常，本批次未写入，请重试。"),
            _ => T("Request failed. Check the endpoint and model.", "请求失败，请检查接口地址和模型名称。")
        };
        if (ex.Cue > 0) Status.Text += T($"  Cue {ex.Cue}.", $"  第 {ex.Cue} 条。");
    }

    private void Export(object sender, RoutedEventArgs e)
    {
        bool bilingual = ExportMode.SelectedIndex == 0;
        string stem = Demo ? "last-train" : Path.GetFileNameWithoutExtension(sourcePath)!;
        var dialog = new SaveFileDialog
        {
            FileName = $"{stem}.{Languages[targetIndex].Code}{(bilingual ? ".dual" : "")}.srt",
            InitialDirectory = Demo ? "" : Path.GetDirectoryName(sourcePath)!,
            DefaultExt = ".srt", Filter = "SubRip (*.srt)|*.srt", AddExtension = true, OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            Subtitles.Save(sourcePath, dialog.FileName, cues, bilingual);
            dirty = false;
            Status.Text = T("Saved  ·  ", "已另存  ·  ") + Path.GetFileName(dialog.FileName);
        }
        catch (CueException ex) { ShowError(ex); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Status.Text = T("Could not save. Choose another name or folder.", "无法保存，请更换文件名或保存位置。");
        }
    }

    private void BeforeClose(object? sender, CancelEventArgs e)
    {
        if (IsBusy)
        {
            if (!Confirm(T("Cancel translation and close without saving?", "取消翻译并放弃未保存的内容吗？"))) e.Cancel = true;
            else cancellation?.Cancel();
        }
        else e.Cancel = !CanReplace();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        Key.Clear();
        translator.Dispose();
    }
}
