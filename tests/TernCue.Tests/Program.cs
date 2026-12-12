using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TernCue.Core;

namespace TernCue.Tests;

internal static class Program
{
    private static int passed;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
        passed++;
    }

    private static void Expect(Problem expected, Action test, string name)
    {
        try { test(); }
        catch (CueException e) when (e.Problem == expected) { Check(true, name); return; }
        throw new InvalidOperationException(name);
    }

    [STAThread]
    public static void Main(string[] args)
    {
        TestFile();
        TestService().GetAwaiter().GetResult();
        TestWindow(args);
        Console.WriteLine($"{passed} checks passed.");
    }

    private const string Example = "0007\n00:00:12,345  -->  00:00:17,000\nHello\nthere!\n\n" +
        "7\n00:00:18,001 --> 00:00:21,100\nGoodbye\n";

    private static void TestFile()
    {
        var cues = Subtitles.Decode(Encoding.UTF8.GetBytes("\uFEFF" + Example));
        Check(cues.Count == 2 && cues[0].Source == "Hello\r\nthere!" && cues[1].Id == 2, "UTF-8 BOM, LF, multiline, repeated numbers");
        Expect(Problem.Encoding, () => Subtitles.Decode([0xfd, 0xfc]), "strict UTF-8");
        Expect(Problem.Format, () => Subtitles.Parse(""), "empty file rejected");
        Expect(Problem.Format, () => Subtitles.Parse(Example.Replace("12,345", "19,345")), "negative duration");
        Expect(Problem.Format, () => Subtitles.Parse(Example.Replace("\n\n", "\n")), "missing separator");
        Expect(Problem.InvalidReply, () => Subtitles.Render(cues, false), "incomplete export rejected");
        cues[0].Translation = "你好\n朋友";
        cues[1].Translation = "再见";
        var dual = Subtitles.Parse(Subtitles.Render(cues, true));
        var translated = Subtitles.Parse(Subtitles.Render(cues, false));
        Check(dual[0].Source == "Hello\r\nthere!\r\n你好\r\n朋友" && translated[1].Source == "再见", "dual and target-only export");
        Check(dual[0].Number == "0007" && translated[0].Timing == "00:00:12,345  -->  00:00:17,000", "exact numbering and timing");
        var temp = Directory.CreateTempSubdirectory("terncue-");
        string source = Path.Combine(temp.FullName, "source.srt");
        string target = Path.Combine(temp.FullName, "translated.srt");
        try
        {
            File.WriteAllText(source, Example);
            Expect(Problem.Source, () => Subtitles.Save(source, source.ToUpperInvariant(), cues, true), "source protected even with case changes");
            Subtitles.Save(source, target, cues, true);
            Check(File.ReadAllText(source) == Example && Subtitles.Read(target)[1].Source == "Goodbye\r\n再见", "save and reopen");
            cues[0].Translation = "two\n\nlines";
            Expect(Problem.InvalidReply, () => Subtitles.Save(source, target, cues, true), "invalid edit rejected");
            Check(Subtitles.Read(target).Count == 2, "failed export leaves existing file intact");
        }
        finally
        {
            File.Delete(target);
            File.Delete(source);
            temp.Delete();
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            => send(request, token);
    }

    private static HttpResponseMessage Reply(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content } } } }))
    };

    private static async Task TestService()
    {
        foreach (var address in new[] { "http://example.org", "https://user@example.org", "https://example.org?token=a",
            "https://example.org#x", "http://localhost.example.org", "file:///C:/wrong" })
            Expect(Problem.Endpoint, () => ModelSettings.Resolve(address), "unsafe destination rejected " + address);
        Check(ModelSettings.Resolve("http://127.0.0.1:9000/v1/").AbsolutePath == "/v1/chat/completions", "loopback base URL");

        var settings = new ModelSettings(ModelSettings.DefaultEndpoint, ModelSettings.DefaultModel, "example", true);
        var cues = Subtitles.Parse(Example.Replace("there!", "你好！"));
        using var good = new Translator(new Handler(async (request, token) =>
        {
            Check(request.RequestUri?.AbsoluteUri == ModelSettings.DefaultEndpoint &&
                  request.Headers.Authorization?.Parameter == "example", "destination and authorization");
            using var doc = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            var root = doc.RootElement;
            Check(root.GetProperty("thinking").GetProperty("type").GetString() == "disabled" &&
                root.GetProperty("model").GetString() == "deepseek-flash", "DeepSeek settings");
            string payload = root.GetProperty("messages")[1].GetProperty("content").GetString()!;
            Check(!payload.Contains("00:00:") && !payload.Contains("example") && !payload.Contains("0007") &&
                payload.Contains("Hello") && payload.Contains("你好"), "only subtitle text and sequence IDs alongside target");
            return Reply("""{"lines":[{"id":1,"text":"你好"},{"id":2,"text":"再见"}]}""");
        }));
        await good.FillAsync(settings, "Chinese", cues, (_, _) => { }, default);
        Check(cues[0].Translation == "你好" && cues[1].Translation == "再见", "successful fill");

        foreach (var broken in new[]
        {
            """{"lines":[{"id":2,"id":1,"text":"a"},{"id":2,"text":"b"}]}""",
            "not JSON", """{"lines":[]}""", """{"lines":[{"id":1,"text":"a"},{"id":1,"text":"b"}]}""",
            """{"lines":[{"id":2,"text":"b"},{"id":1,"text":"a"}]}""",
            """{"lines":[{"id":1,"text":"a"},{"id":2,"text":" "}]}""",
            """{"lines":[{"id":1,"text":"a"},{"id":3,"text":"b"}]}"""
        })
        {
            cues = Subtitles.Parse(Example);
            using var invalid = new Translator(new Handler((_, _) => Task.FromResult(Reply(broken))));
            try { await invalid.FillAsync(settings, "Chinese", cues, (_, _) => { }, default); }
            catch (CueException ex) when (ex.Problem == Problem.InvalidReply)
            {
                Check(cues.All(x => x.Translation == ""), "bad model result discarded atomically");
                continue;
            }
            throw new Exception("Malformed output accepted");
        }

        using (var redirect = new Translator(new Handler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri("https://redirect.example.com/");
            response.Content = new StringContent("private provider message");
            return Task.FromResult(response);
        })))
        {
            try
            {
                await redirect.FillAsync(settings, "Chinese", cues, (_, _) => { }, default);
                throw new Exception("Redirect accepted");
            }
            catch (CueException ex)
            {
                Check(ex.Problem == Problem.Failure && !ex.Message.Contains("private"), "redirect rejected and response not exposed");
            }
        }

        cues = Enumerable.Range(1, 18).Select(id => new Cue(id, id.ToString(), "", $"line {id}")).ToList();
        cues[0].Translation = "Human edit";
        int calls = 0;
        using var flaky = new Translator(new Handler(async (request, token) =>
        {
            using var doc = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            Check(!doc.RootElement.TryGetProperty("thinking", out _), "portable request without DeepSeek extensions");
            using var input = JsonDocument.Parse(doc.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!);
            var lines = input.RootElement.GetProperty("lines").EnumerateArray()
                .Select(x => new { id = x.GetProperty("id").GetInt32(), text = "done" }).ToArray();
            calls++;
            if (calls == 2) return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            if (calls == 3) Check(lines.Length == 1 && lines[0].id == 18, "retry sends missing cues only");
            return Reply(JsonSerializer.Serialize(new { lines }));
        }));
        var custom = new ModelSettings("http://localhost:8080/v1", "test-model", "", false);
        try { await flaky.FillAsync(custom, "Chinese", cues, (_, _) => { }, default); }
        catch (CueException ex) when (ex.Problem == Problem.Quota) { }
        Check(cues[16].Translation == "done" && cues[17].Translation == "", "previous batch retained");
        await flaky.FillAsync(custom, "Chinese", cues, (_, _) => { }, default);
        Check(cues[0].Translation == "Human edit" && cues[17].Translation == "done", "preserve edits and complete retry");

        cues = Subtitles.Parse(Example);
        using var stop = new CancellationTokenSource();
        using var slow = new Translator(new Handler((_, token) =>
        {
            stop.Cancel();
            return Task.FromCanceled<HttpResponseMessage>(token);
        }));
        try { await slow.FillAsync(settings, "Chinese", cues, (_, _) => { }, stop.Token); }
        catch (OperationCanceledException) { Check(cues.All(c => c.Translation == ""), "cancel in-flight request"); return; }
        throw new Exception("Cancellation ignored");
    }

    private static void TestWindow(string[] args)
    {
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var window = new MainWindow();
        var rows = (ListBox)window.FindName("Rows");
        Check(rows.Items.Count == 3 && ((Cue)rows.Items[1]).Timing == "00:01:24,000 --> 00:01:27,000", "offline sample startup");
        var locale = (Button)window.FindName("Locale");
        var initial = locale.Content;
        locale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(!Equals(locale.Content, initial), "bilingual interface");
        locale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (args is ["--preview", var directory])
        {
            Capture(window, Path.Combine(directory, "sample.png"));
            window.Import(Path.Combine(directory, "last-train.srt"));
            Check(((TextBlock)window.FindName("Filename")).Text == "last-train.srt", "import sample file");
            Capture(window, Path.Combine(directory, "import.png"));
        }
        var password = (PasswordBox)window.FindName("Key");
        password.Password = "mock";
        ((ComboBox)window.FindName("Provider")).SelectedIndex = 1;
        Check(password.Password.Length == 0, "provider change clears key");
        password.Password = "mock";
        ((TextBox)window.FindName("Endpoint")).Text = "http://localhost:1234/v1";
        Check(password.Password.Length == 0, "endpoint change clears key");
        window.Close();
        app.Shutdown();
    }

    private static void Capture(MainWindow window, string filename)
    {
        var content = (FrameworkElement)window.Content;
        content.Measure(new Size(1120, 716));
        content.Arrange(new Rect(0, 0, 1120, 716));
        content.UpdateLayout();
        var image = new RenderTargetBitmap(2240, 1432, 192, 192, PixelFormats.Pbgra32);
        var backdrop = new DrawingVisual();
        using (var drawing = backdrop.RenderOpen())
            drawing.DrawRectangle(window.Background, null, new Rect(0, 0, 1120, 716));
        image.Render(backdrop);
        image.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(filename);
        encoder.Save(file);
    }
}
