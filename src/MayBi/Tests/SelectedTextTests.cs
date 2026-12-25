using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Rect = System.Windows.Rect;

namespace MayBi;

// Rules only: no hook, no clipboard and no window. The real programs are checked by tools/SelectedTextTests in CI.
internal static class SelectedTextTests
{
    private sealed class Transport(string reply, Action? during = null) : IAssistantTransport
    {
        internal AssistantProvider? Provider;
        internal IReadOnlyList<AssistantMessage> Messages = [];
        public Task<AssistantReply> Complete(AssistantProvider provider, string? apiKey, IReadOnlyList<AssistantMessage> messages, IReadOnlyList<AssistantTool> tools, CancellationToken token)
        {
            Provider = provider; Messages = messages; during?.Invoke();
            return Task.FromResult(new AssistantReply(reply, []));
        }
    }

    internal static void Run(Action<string, Action> test)
    {
        static void Assert(bool value, string reason) { if (!value) throw new Exception(reason); }
        test("Selected text: the buttons stand over the text, the translation under it, both on the same display", () =>
        {
            var screen = new Rectangle(-1920, 0, 1920, 1080); var bar = new Size(480, 46); var card = new Size(560, 130);
            var first = new Rectangle(-1200, 400, 300, 20); var last = new Rectangle(-1400, 430, 80, 20);
            var above = SelectedTextBar.Place(first, last, bar, false, screen, 12); var below = SelectedTextBar.Place(first, last, card, true, screen, 18);
            Assert(above.Y + bar.Height == first.Top - 12 && above.X == first.Left + (first.Width - bar.Width) / 2, "The buttons are not over the first line.");
            Assert(below.Y == last.Bottom + 18, "The translation is not under the last line.");
            var top = new Rectangle(-1900, 10, 40, 20); var bottom = new Rectangle(-60, 1050, 50, 20);
            Assert(SelectedTextBar.Place(top, top, bar, false, screen, 12).Y == top.Bottom + 12, "At the top of the display the buttons do not go under the text.");
            Assert(SelectedTextBar.Place(bottom, bottom, card, true, screen, 18).Y == bottom.Top - 18 - card.Height, "At the bottom the translation does not go over the text.");
            foreach (var line in new[] { first, top, bottom }) foreach (var size in new[] { bar, card }) foreach (bool under in new[] { false, true })
                Assert(screen.Contains(new Rectangle(SelectedTextBar.Place(line, line, size, under, screen, 12), size)), "A pane left the display.");
        });
        test("Selected text: off by default, resettable, and unknown to older backups", () =>
        {
            Assert(!new Settings().SelectedTextEnabled && !FactoryDefaults.Create().SelectedTextEnabled, "It reads other programs before the person turned it on.");
            Assert(PreferenceReset.Categories["Controls"].Contains(nameof(Settings.SelectedTextEnabled)), "It cannot be reset.");
        });
        test("Selected text: drags, double clicks and Shift clicks select, single clicks do not", () =>
        {
            var gesture = new SelectionGesture(500);
            Rectangle? Click(int x, int y, long at, int toX, int toY, bool shift = false) { gesture.Down(new(x, y), at, shift); return gesture.Up(new(toX, toY), at + 50); }
            Assert(gesture.Up(new(5, 5), 0) == null, "A release without a press counted.");
            Assert(Click(100, 100, 1000, 101, 101) == null, "A single click counted.");
            Assert(Click(100, 100, 1200, 100, 100) != null, "A double click was missed.");
            Assert(Click(100, 100, 1400, 100, 100) != null, "A triple click was missed.");
            Assert(Click(100, 100, 5000, 100, 100) == null, "Two slow clicks counted as a double click.");
            Assert(Click(300, 200, 9000, 100, 180) == new Rectangle(100, 180, 201, 21), "A drag to the left lost its area.");
            Assert(Click(700, 700, 12000, 700, 700, shift: true) != null, "A click with Shift was missed.");
            gesture.Down(new(0, 0), 20000, false); gesture.Cancel();
            Assert(gesture.Up(new(90, 90), 20100) == null, "A canceled press counted.");
        });
        test("Selected text: dragging a window or a scroll bar far from the text does not bring the buttons back", () =>
        {
            var text = new Rectangle(-1500, 300, 400, 20);
            Assert(SelectionGesture.Touches(new(-1400, 305, 100, 5), text), "A drag over the text was refused.");
            Assert(SelectionGesture.Touches(new(-1000, 330, 80, 1), text) == false, "A drag beside the text was accepted.");
            Assert(!SelectionGesture.Touches(new(-1300, 10, 300, 40), text), "A title bar drag was accepted.");
            Assert(SelectionGesture.Touches(new(0, 0, 1, 1), Rectangle.Empty), "A program without coordinates was refused.");
        });
        test("Selected text: lines come from any pieces, on any monitor", () =>
        {
            var (bounds, first, last) = SelectedTextReader.Lines([new(-900, 50, 200, 20), new(-690, 46, 90, 28), new(-1200, 80, 100, 20), Rect.Empty, new(0, 0, 0, 10)]);
            Assert(bounds == Rectangle.FromLTRB(-1200, 46, -600, 100), "Wrong bounds: " + bounds);
            Assert(first == Rectangle.FromLTRB(-900, 46, -600, 74), "Wrong first line: " + first);
            Assert(last == Rectangle.FromLTRB(-1200, 80, -1100, 100), "Wrong last line: " + last);
            Assert(SelectedTextReader.Lines([]).Bounds.IsEmpty, "No place became a place.");
        });
        test("Selected text: replacing keeps the spaces around the selection", () =>
        {
            Assert(SelectedTextReplacement.KeepEdges("  слово \r\n", "word\n") == "  word \r\n", "Edges were lost.");
            Assert(SelectedTextReplacement.KeepEdges("слово", " ") == "слово", "An empty translation erased the text.");
            Assert(ClipboardLoan.WindowsLines("a\nb\r\nc\rd") == "a\r\nb\r\nc\r\nd", "Lines were doubled or lost.");
        });
        test("Selected text: a clipboard that cannot be given back is never taken", () =>
        {
            Assert(ClipboardLoan.CanKeep([], [], 0), "An empty clipboard was refused.");
            Assert(ClipboardLoan.CanKeep([13, 1], ["", ""], 2) && ClipboardLoan.CanKeep([15, 49300], ["", "FileGroupDescriptorW"], 2), "Text or files were refused.");
            Assert(!ClipboardLoan.CanKeep([49300, 49301], ["FileGroupDescriptorW", "FileContents"], 1), "Files inside another program would be lost.");
            Assert(!ClipboardLoan.CanKeep([14], [""], 0), "A drawing would be lost.");
            Assert(ClipboardLoan.PlainMemory(8, "") && !ClipboardLoan.PlainMemory(2, "") && !ClipboardLoan.PlainMemory(49161, "Ole Private Data"), "Wrong formats are copied.");
        });
        test("Selected text: languages and the direction of the translation", () =>
        {
            foreach (var (text, language) in new[]
                     {
                         ("The water is so still at dawn that the mountain seems to stand twice.", "English"), ("Hello", "English"),
                         ("Поедем в субботу к озеру? Я возьму палатку и камеру.", "Russian"), ("Поїдемо в суботу до озера?", "Ukrainian"),
                         ("Мо рӯзи шанбе ба кӯл меравем", "Tajik"), ("Wir fahren am Samstag an den See und ich nehme das Zelt und die Kamera mit.", "German"), ("12:45", "")
                     })
                Assert(SelectedTextLanguage.Detect(text) == language, $"{language} became {SelectedTextLanguage.Detect(text)}.");
            Assert(SelectedTextLanguage.Target("English", "ru") == "Russian" && SelectedTextLanguage.Target("Russian", "ru") == "English", "Wrong direction in Russian.");
            Assert(SelectedTextLanguage.Target("", "es") == "Spanish" && SelectedTextLanguage.Target("English", "en") == "Russian", "Wrong direction in another language.");
        });
        test("Selected text: only the model chosen in May Ai gets exactly the selected text", () =>
        {
            var cloud = new AssistantProvider { Name = "Cloud", Model = "cloud-model" };
            var local = new AssistantProvider { Name = "Ollama", Model = "llama3.2", BaseUrl = "http://localhost:11434/v1", Tools = true };
            var options = new AssistantOptions { Enabled = true, Providers = [cloud, local], SelectedProvider = local.Id };
            SelectedTextTranslation Ask(Transport transport, string text = "Поедем к озеру?", CancellationToken token = default) =>
                Task.Run(() => SelectedTextTranslator.Translate(text, options, _ => null, "ru", transport, token)).GetAwaiter().GetResult();
            var sent = new Transport(" Shall we go to the lake? \n");
            var done = Ask(sent);
            Assert(done == new SelectedTextTranslation(SelectedTextTranslationStatus.Ready, "Shall we go to the lake?", "Russian", "English", "llama3.2", true), "Wrong result: " + done.Status);
            Assert(sent.Provider is { Name: "Ollama", Tools: false } && sent.Messages.Count == 2 && sent.Messages[1].Text == "Поедем к озеру?", "Something else was sent.");
            Assert(Ask(new("")).Status == SelectedTextTranslationStatus.Failed, "An empty reply counted as a translation.");
            Assert(Ask(sent, new string('я', 16001)).Status == SelectedTextTranslationStatus.TooLong, "A long text was sent.");
            var stopped = new CancellationTokenSource();
            Assert(Ask(new("late", stopped.Cancel), token: stopped.Token).Status == SelectedTextTranslationStatus.Canceled, "A canceled translation came back.");
            var silent = new Transport("no");
            foreach (var change in new Action[] { () => options.Enabled = false, () => { options.Enabled = true; local.Backend = "Hermes"; }, () => { local.Backend = ""; local.Model = " "; }, () => options.SelectedProvider = "" })
            { change(); Assert(Ask(silent).Status == SelectedTextTranslationStatus.NoModel, "A missing model was not reported."); }
            Assert(silent.Provider == null, "Text was sent without a chosen model.");
        });
        test("Selected text: the search takes one line of a sensible length", () =>
        {
            Assert(SelectedTextService.SearchQuery("  two\r\n lines\t here ") == "two lines here", "Lines reached the search.");
            Assert(SelectedTextService.SearchQuery(new string('a', 299) + "😀" + "b") == new string('a', 299), "Half of an emoji reached the address.");
        });
    }
}
