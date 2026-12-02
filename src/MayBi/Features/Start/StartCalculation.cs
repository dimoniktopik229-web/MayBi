using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MayBi;

internal readonly record struct StartCalculationResult(decimal Value,bool IsDuration)
{
    internal string Display(CultureInfo culture)
    {
        if(!IsDuration)return Value.ToString("0.##########",culture);
        var seconds=decimal.Abs(Value);
        var hours=decimal.Truncate(seconds/3600);
        var minutes=decimal.Truncate(seconds%3600/60);
        return (Value<0?"−":"")+hours.ToString("0",culture)+":"+minutes.ToString("00",culture)
            +":"+(seconds%60).ToString("00.###",culture);
    }
}

internal static partial class StartCalculation
{
    [GeneratedRegex(@"^(?<percent>[+-]?\d+(?:[.,]\d+)?)\s*(?:%|процент(?:а|ов)?)\s*(?:от|of)\s*(?<amount>[+-]?\d+(?:[.,]\d+)?)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex Percentage();
    [GeneratedRegex(@"\G\s*(?<value>\d+(?:[.,]\d+)?)\s*(?<unit>час(?:а|ов)?|минут(?:а|ы)?|секунд(?:а|ы)?|д(?:ень|ня|ней)|hours?|minutes?|seconds?|days?|hrs?|mins?|secs?|мин|сек|[dhmsчсд])\s*",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex DurationTerm();
    [GeneratedRegex(@"\G\s*(?<token>\d+(?:[.,]\d+)?|[-+*/])\s*",RegexOptions.CultureInvariant)]
    private static partial Regex ArithmeticToken();

    internal static StartCalculationResult? Evaluate(string query)
    {
        string text=query.Trim().Replace('−','-').Replace('×','*').Replace('÷','/');
        if(text.Length is <3 or >128)return null;
        try
        {
            var percent=Percentage().Match(text);
            if(percent.Success&&Read(percent.Groups["percent"].Value,out var rate)&&Read(percent.Groups["amount"].Value,out var amount))
                return new(rate/100*amount,false);
            if(TryDuration(text,out var seconds)&&decimal.Abs(seconds)<=365*86400)return new(seconds,true);
            return TryArithmetic(text,out var value)?new(value,false):null;
        }
        catch(ArithmeticException){return null;}
    }

    private static bool TryDuration(string text,out decimal seconds)
    {
        seconds=0;
        int index=0,sign=1;
        if(text[0] is '+' or '-')
        {
            if(text[0]=='-')sign=-1;
            index++;
        }
        bool sawTerm=false,needsTerm=true;
        while(index<text.Length)
        {
            if(!needsTerm&&text[index] is '+' or '-')
            {
                sign=text[index++]=='+'?1:-1;
                needsTerm=true;
                continue;
            }
            var term=DurationTerm().Match(text,index);
            if(!term.Success||!Read(term.Groups["value"].Value,out var value))return false;
            int unit=term.Groups["unit"].Value.ToLowerInvariant()[0] switch{'h' or 'ч'=>3600,'m' or 'м'=>60,'d' or 'д'=>86400,_=>1};
            seconds+=sign*value*unit;
            index+=term.Length;
            needsTerm=false;
            sawTerm=true;
        }
        return sawTerm&&!needsTerm;
    }

    private static bool TryArithmetic(string text,out decimal value)
    {
        value=0;
        var tokens=new List<string>();
        int offset=0;
        while(offset<text.Length&&tokens.Count<48)
        {
            var token=ArithmeticToken().Match(text,offset);
            if(!token.Success)return false;
            tokens.Add(token.Groups["token"].Value);
            offset+=token.Length;
        }
        if(offset!=text.Length||tokens.Count<3)return false;
        int index=0;
        if(!Number(out var term))return false;
        while(index<tokens.Count)
        {
            string operation=tokens[index++];
            if(!Number(out decimal right))return false;
            switch(operation)
            {
                case "*":term*=right;break;
                case "/":term/=right;break;
                case "+":value+=term;term=right;break;
                case "-":value+=term;term=-right;break;
                default:return false;
            }
        }
        value+=term;
        return true;

        bool Number(out decimal number)
        {
            number=0;
            bool negative=index<tokens.Count&&tokens[index]=="-";
            if(index<tokens.Count&&tokens[index] is "+" or "-")index++;
            if(index>=tokens.Count||!Read(tokens[index++],out number))return false;
            if(negative)number=-number;
            return true;
        }
    }

    private static bool Read(string text,out decimal value)
        =>decimal.TryParse(text.Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value);
}
