using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal enum SelectedTextTranslationStatus
{
    Ready,
    // May Ai is off or has no model that can translate.
    NoModel,
    TooLong,
    // The selection is gone or another translation started. Nothing to show.
    Canceled,
    Failed
}

// From and To are English language names, shown with SelectedTextLanguage.Caption; From is empty when the language
// is not known. Error is an English caption for Localization.Text.
internal sealed record SelectedTextTranslation(SelectedTextTranslationStatus Status, string Text = "", string From = "", string To = "",
    string Model = "", bool OnThisPc = false, string Error = "");

internal static class SelectedTextTranslator
{
    internal const int MaximumText = 16000;

    // Only the connection chosen in May Ai: the text never goes to a service the person did not choose for chatting.
    internal static AssistantProvider? Model(AssistantOptions options) =>
        options.Enabled && options.Providers.FirstOrDefault(p => p.Id == options.SelectedProvider) is { } provider
        && provider.Backend != "Hermes" && !string.IsNullOrWhiteSpace(provider.Model) && Uri.TryCreate(provider.BaseUrl, UriKind.Absolute, out _) ? provider : null;

    internal static async Task<SelectedTextTranslation> Translate(string text, AssistantOptions options, Func<string, string?> key, string interfaceLanguage,
        IAssistantTransport transport, CancellationToken token)
    {
        if (Model(options) is not { } provider) return new(SelectedTextTranslationStatus.NoModel);
        string model = provider.Model;
        bool here = Uri.TryCreate(provider.BaseUrl, UriKind.Absolute, out var address) && address.IsLoopback;
        if (text.Length > MaximumText) return new(SelectedTextTranslationStatus.TooLong, Model: model, OnThisPc: here);
        string from = "", to = "";
        try
        {
            // The language profile is read on the first use.
            from = await Task.Run(() => SelectedTextLanguage.Detect(text), token);
            to = SelectedTextLanguage.Target(from, interfaceLanguage);
            string reply = (await CaptureTranslationService.Translate(provider, key(provider.Id), text, to, transport, token)).Trim();
            token.ThrowIfCancellationRequested();
            return reply.Length == 0
                ? new(SelectedTextTranslationStatus.Failed, "", from, to, model, here, "The model returned no translation.")
                : new(SelectedTextTranslationStatus.Ready, reply, from, to, model, here);
        }
        catch (Exception) when (token.IsCancellationRequested) { return new(SelectedTextTranslationStatus.Canceled); }
        catch (Exception error) { return new(SelectedTextTranslationStatus.Failed, "", from, to, model, here, error.Message); }
    }
}

internal static class SelectedTextLanguage
{
    internal static string Interface(string code) => code switch { "ru" => "Russian", "es" => "Spanish", "id" => "Indonesian", _ => "English" };

    // The shared Russian catalog keeps "English" as it is and writes some languages in lower case.
    internal static string Caption(string name) => Localization.Language != "ru" ? Localization.Text(name) : name switch
    {
        "English" => "Английский", "Russian" => "Русский", "Spanish" => "Испанский", "Indonesian" => "Индонезийский", "German" => "Немецкий",
        "French" => "Французский", "Italian" => "Итальянский", "Portuguese" => "Португальский", "Dutch" => "Нидерландский", "Danish" => "Датский",
        "Norwegian" => "Норвежский", "Swedish" => "Шведский", "Japanese" => "Японский", "Korean" => "Корейский", "Chinese" => "Китайский",
        "Tajik" => "Таджикский", "Ukrainian" => "Украинский", _ => name
    };

    // Foreign text comes to the language of MayBi; text already in that language goes to English.
    internal static string Target(string from, string interfaceLanguage)
    {
        string own = Interface(interfaceLanguage);
        return from != own ? own : own == "English" ? "Russian" : "English";
    }

    internal static string Detect(string text)
    {
        if (text.Length > 4000) text = text[..4000];
        int letters = text.Count(char.IsLetter), cyrillic = text.Count(c => c is >= '\u0400' and <= '\u04FF');
        if (letters == 0) return "";
        if (cyrillic * 2 > letters)
        {
            bool Has(string set) => text.Any(c => set.Contains(char.ToLowerInvariant(c)));
            if (Has("ғӣқӯҳҷ")) return "Tajik";
            if (Has("іїєґ")) return "Ukrainian";
            return Has("ўәөүұһңђћџљњј") ? "" : "Russian";
        }
        // A few Latin words are too little for the profile, which would call "Hello" Danish or Dutch.
        if (letters < 20 && text.Where(char.IsLetter).All(char.IsAscii)) return "English";
        return LyricsLanguage.Identify(text) switch
        {
            "eng" => "English", "rus" => "Russian", "spa" => "Spanish", "deu" => "German", "fra" => "French", "ita" => "Italian", "por" => "Portuguese",
            "nld" => "Dutch", "dan" => "Danish", "nor" => "Norwegian", "swe" => "Swedish", "jpn" => "Japanese", "kor" => "Korean", "zho" => "Chinese", _ => ""
        };
    }
}
