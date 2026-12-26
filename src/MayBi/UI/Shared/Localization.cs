using System;
using System.Globalization;
using System.Collections.Generic;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Linq;
using System.Text.RegularExpressions;

namespace MayBi;

// English source captions are catalog keys. Call only for application-owned UI text.
// Never apply this to transcripts, user labels, filenames, provider IDs or persisted values.
internal static class Localization
{
    private static readonly Lazy<IReadOnlyDictionary<string,string>> russian=new(LoadRussian);
    internal static IReadOnlyDictionary<string,string> Russian=>russian.Value;
    internal static CultureInfo DisplayCulture=>CultureInfo.GetCultureInfo(Language switch{"ru"=>"ru-RU","es"=>"es-ES","id"=>"id-ID",_=>"en-US"});
    // Exact captions and non-Russian UI do not need the regex machinery. Even
    // when a formatted Russian caption is needed, compile only matching prefixes.
    private static readonly Lazy<RussianCaptionPattern[]> russianPatterns=new(()=>Russian.Where(p=>p.Key.IndexOf('{')>=2).Select(p=>new RussianCaptionPattern(p.Key,p.Value)).ToArray());
    internal sealed class RussianCaptionPattern
    {
        private readonly string prefix,translation;
        private readonly Lazy<(Regex Pattern,string[] Tokens)> matcher;
        internal bool MatcherCreated=>matcher.IsValueCreated;
        internal RussianCaptionPattern(string key,string translation)
        {
            this.translation=translation;prefix=key[..key.IndexOf('{')];matcher=new(()=>Build(key));
        }
        private static (Regex,string[]) Build(string key)
        {
            var tokens=Regex.Matches(key,@"\{[^{}]+\}");string pattern="^";int start=0;
            foreach(Match token in tokens){pattern+=Regex.Escape(key[start..token.Index])+"(.*?)";start=token.Index+token.Length;}
            pattern+=Regex.Escape(key[start..])+"$";
            return(new Regex(pattern,RegexOptions.CultureInvariant|RegexOptions.NonBacktracking),tokens.Select(t=>t.Value).ToArray());
        }
        internal string? Translate(string text)
        {
            if(!text.StartsWith(prefix,StringComparison.Ordinal))return null;
            var (pattern,tokens)=matcher.Value;var match=pattern.Match(text);if(!match.Success)return null;
            string result=translation;
            for(int i=0;i<tokens.Length;i++)result=result.Replace(tokens[i],match.Groups[i+1].Value,StringComparison.Ordinal);
            return result;
        }
    }
    private static string RussianText(string text)
    {
        if(Russian.TryGetValue(text,out var exact))return exact;
        if(text.Length>2000)return text;
        foreach(var entry in russianPatterns.Value)
        {
            if(entry.Translate(text) is string result)return result;
        }
        return text;
    }
    private static IReadOnlyDictionary<string,string> LoadRussian()
    {
        using var stream=typeof(Localization).Assembly.GetManifestResourceStream("MayBi.Russian.json")??throw new InvalidOperationException("Russian translation resource missing.");
        return JsonSerializer.Deserialize<Dictionary<string,string>>(stream)??throw new InvalidOperationException("Russian translation resource invalid.");
    }
    private sealed class OptionConverter:IValueConverter
    {
        public object Convert(object value,Type type,object parameter,CultureInfo culture)=>value is string text?Text(text):value;
        public object ConvertBack(object value,Type type,object parameter,CultureInfo culture)=>Binding.DoNothing;
    }
    internal static DataTemplate OptionTemplate
    {
        get{var label=new FrameworkElementFactory(typeof(TextBlock));label.SetBinding(TextBlock.TextProperty,new Binding{Converter=new OptionConverter()});return new DataTemplate{VisualTree=label};}
    }
    internal static string Language { get; private set; } = "en";
    internal static void Configure(Settings settings)
    {
        settings.NormalizeLanguageAccessibility();
        Language = settings.UiLanguage;
        Accessibility.Configure(settings);
        // Deliberately preserve CurrentCulture: numeric editors retain their existing parsing.
    }

    internal static string Text(string english)
    {
        // "Word¦place" is one place's own Russian wording; every other language reads just "Word".
        int place=english.IndexOf('¦');
        if(place>0)
        {
            if(Language=="ru"&&Russian.TryGetValue(english,out var own))return own;
            english=english[..place];
        }
        if(Language=="ru")return RussianText(english);
        if(Language=="en")return english;
        if (!LocalizationCatalog.English.TryGetValue(english, out var entry)) return english;
        return Language switch { "es" when entry.Spanish.Length > 0 => entry.Spanish,
            "id" when entry.Indonesian.Length > 0 => entry.Indonesian, _ => english };
    }

    internal static string Format(string english, params object[] values)
        => string.Format(CultureInfo.CurrentCulture, Text(english), values);
}
