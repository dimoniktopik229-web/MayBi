using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Lucene.Net.Analysis.Cjk;
using Lucene.Net.Analysis.Ja;
using Lucene.Net.Analysis.Ja.TokenAttributes;
using Lucene.Net.Analysis.TokenAttributes;
namespace MayBi;

internal static class LyricsRomaji
{
    internal static bool ContainsJapanese(string text)=>text.Any(c=>c is >= '\u3040' and <= '\u30ff' or >= '\u3400' and <= '\u9fff' or >= '\uff66' and <= '\uff9f');
    // Runs on a pool thread inside MayBi, without starting another process for each song.
    // The dictionary loads with the first Japanese line and only when Romaji is switched on.
    internal static async Task<string[]> Convert(string[] lines,CancellationToken token)
    {
        if(lines.Length>5000 || lines.Sum(s=>s.Length)>512*1024)throw new InvalidDataException("Lyrics are too large for Romaji conversion.");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(25));
        var stop=deadline.Token;
        return await Task.Run(()=>
        {
            var result=new string[lines.Length];
            for(int i=0;i<lines.Length;i++){stop.ThrowIfCancellationRequested();result[i]=RomanizeLine(lines[i]);}
            return result;
        },stop);
    }
    internal static string RomanizeLine(string line)
    {
        if(!ContainsJapanese(line))return line;
        using var reader=new StringReader(line);
        using var tokenizer=new JapaneseTokenizer(reader,null,false,JapaneseTokenizerMode.NORMAL);
        using var width=new CJKWidthFilter(tokenizer);
        using var stream=new JapaneseReadingFormFilter(width,true);
        var term=stream.AddAttribute<ICharTermAttribute>();var offset=stream.AddAttribute<IOffsetAttribute>();var part=stream.AddAttribute<IPartOfSpeechAttribute>();
        var result=new StringBuilder();int previous=0;stream.Reset();
        while(stream.IncrementToken())
        {
            int start=offset.StartOffset,end=offset.EndOffset;if(start<previous || end>line.Length)continue;
            string surface=line[start..end];string word=ContainsJapanese(surface)?term.ToString():surface;
            if((part.GetPartOfSpeech()??"").StartsWith("助詞",StringComparison.Ordinal))word=surface switch{"は"=>"wa","へ"=>"e","を"=>"o",_=>word};
            result.Append(line.AsSpan(previous,start-previous));
            if(start==previous && result.Length>0 && word.Length>0 && char.IsLetterOrDigit(result[^1]) && char.IsLetterOrDigit(word[0]))result.Append(' ');
            result.Append(word);previous=end;
        }
        stream.End();result.Append(line.AsSpan(previous));return result.ToString();
    }
}

internal sealed partial class LyricsService
{
    private string textMode="Original";
    private int textRevision;
    private LyricResult originalResult=LyricResult.Off;
    internal Func<string[],CancellationToken,Task<string[]>> Romanize {get;init;}=LyricsRomaji.Convert;
    internal Task Conversion {get;private set;}=Task.CompletedTask;
    private CancellationTokenSource? romanizing;
    private readonly Dictionary<LyricResult,LyricResult> romanized=new();
    internal void SetTextMode(string mode)
    {
        mode=mode=="Romaji"?"Romaji":"Original";if(textMode==mode)return;
        textMode=mode;Present(originalResult);
    }
    private void Present(LyricResult result)
    {
        int revision=++textRevision;romanizing?.Cancel();romanizing=null;
        if(result.State!=LyricState.Found || textMode!="Romaji" || !result.Lines.Any(l=>LyricsRomaji.ContainsJapanese(l.Text)) && !LyricsRomaji.ContainsJapanese(result.Plain)){Result=result;Changed?.Invoke();return;}
        if(romanized.TryGetValue(result,out var converted)){Result=converted;Changed?.Invoke();return;}
        Result=result with{Status="Preparing Romaji… · "+result.Status};Changed?.Invoke();
        if(disposed || revision!=textRevision)return;
        var operation=new CancellationTokenSource();romanizing=operation;Conversion=ConvertResult(result,revision,operation);
    }
    private async Task ConvertResult(LyricResult original,int revision,CancellationTokenSource operation)
    {
        try
        {
            string[] source=original.Lines.Select(l=>l.Text).Concat(new[]{original.Plain}).ToArray();
            string[] converted=await Romanize(source,operation.Token);
            if(disposed || operation.IsCancellationRequested || revision!=textRevision)return;
            var lines=original.Lines.Select((l,i)=>converted[i]==l.Text?l:new LyricLine(l.At,converted[i])).ToArray();
            var result=original with{Lines=lines,Status="Romaji · "+original.Status,Plain=converted[^1]};
            if(romanized.Count>=4)romanized.Remove(romanized.Keys.First());romanized[original]=result;Result=result;Changed?.Invoke();
        }
        catch(Exception)
        {if(!disposed && !operation.IsCancellationRequested && revision==textRevision){Result=original with{Status="Romaji unavailable · showing original lyrics"};Changed?.Invoke();}}
        finally{if(ReferenceEquals(romanizing,operation))romanizing=null;operation.Dispose();}
    }
}
