using System;
namespace MayBi;

internal static class AssistantChatPresentation
{
    internal static string Language(string configured,string windowsUiCulture)=>
        configured=="en" && (windowsUiCulture.Equals("uk",StringComparison.OrdinalIgnoreCase)||windowsUiCulture.StartsWith("uk-",StringComparison.OrdinalIgnoreCase))?"uk":configured;
    internal static string Name(string language)=>language switch { "ru"=>"Мейби", "uk"=>"Мейбі", _=>"MayBi" };
    // A text reply is acknowledged once, only when this view is still showing
    // the same turn. Voice replies have their own speaking state.
    internal static bool ReactToReply(bool success,bool voice,bool sameTurn,bool visible,bool reduceMotion)
        =>success&&!voice&&sameTurn&&visible&&!reduceMotion;
}
