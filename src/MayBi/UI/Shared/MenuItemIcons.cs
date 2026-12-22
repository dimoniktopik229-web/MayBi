using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Menus written without icons get a line icon picked from the item's own words, so every MayBi
// menu reads like the desktop menu. One menu never shows the same icon twice; an item with no
// match keeps the empty icon column so captions stay aligned.
internal static class MenuItemIcons
{
    private const string AutoTag="maybi-auto-icon";
    // First match wins: specific words before general ones. English keys match the source text,
    // Russian ones the localized header.
    private static readonly (string[] Words,string Icon)[] Rules=
    [
        (["unpin","открепить"],"widget-eye-off"),
        (["pin","закреп","keep in","оставить в"],"settings-pin"),
        (["remove","delete","удал","убрать"],"trash"),
        (["rename","переимен"],"file-text"),
        (["new ","create","add","добав","созда","новая","новый","новое","новую"],"plus"),
        (["close","закрыть"],"x"),
        (["end application","stop","заверш","останов"],"stop"),
        (["minimize","свернуть"],"minus"),
        (["fullscreen","full screen","полноэкран","во весь"],"fit-frame"),
        (["move earlier","раньше","выше"],"widget-up"),
        (["move later","позже","ниже"],"widget-down"),
        (["move","position","edge","перемест","положени","край"],"dock-rail"),
        (["reset","return","сброс","вернуть"],"reset"),
        (["copy","копир"],"copy"),
        (["crop","обрез"],"crop"),
        (["save","сохран"],"save-file"),
        (["subtitle","субтитр"],"file-text"),
        (["equalizer","эквалайз"],"mixer"),
        (["volume mixer","микшер"],"mixer"),
        (["mute","без звука","выключить звук"],"muted"),
        (["volume","громк"],"volume"),
        (["playlist","queue","плейлист","очеред"],"music"),
        (["play","воспроизв"],"play"),
        (["speed","скорост"],"timer"),
        (["seek","перемотк"],"next"),
        (["cast","трансл"],"screen"),
        (["video","видео"],"settings-film"),
        (["photo","image","фото","изображ"],"image"),
        (["media","медиа"],"nav-media"),
        (["folder","папк"],"folder"),
        (["group","групп"],"stage-stack"),
        (["stage","постанов"],"stage-stack"),
        (["dock"],"dock-rail"),
        (["window","окн"],"screen"),
        (["widget","виджет"],"widget-builder"),
        (["shortcut","launch","ярлык","запуск"],"link"),
        (["icon","значк"],"sparkles"),
        (["label","подпис"],"file-text"),
        (["shadow","shape","material","color","fill","appearance","background","тень","форма","материал","цвет","вид","фон"],"widget-tint"),
        (["monitor","мониторинг"],"widget-meter"),
        (["setting","параметр","настро"],"settings"),
        (["detail","propert","свойств","подробн"],"eye"),
        (["open","открыть"],"external-link"),
        (["message","сообщ"],"chat"),
        (["category","sort","категор","сортир"],"sort-category"),
        (["usage","использ"],"activity"),
        (["suggestion","подсказ"],"sparkles"),
        (["automatic","авто"],"sparkles"),
    ];

    internal static void Fill(ItemsControl menu,Brush ink)
    {
        if(Accessibility.HighContrast)return;
        var used=new HashSet<string>(StringComparer.Ordinal);
        foreach(var entry in menu.Items)
        {
            if(entry is not MenuItem item||item.Icon!=null&&!(item.Icon is FrameworkElement {Tag:AutoTag}))continue;
            item.Icon=null;
            if(item.Tag is "MayBiExplorerMenuItem")continue;
            string text=(item.Header as string??(item.Header as TextBlock)?.Text??"").ToLowerInvariant();
            if(text.Length==0)continue;
            foreach(var (words,icon) in Rules)
            {
                bool hit=false;foreach(var word in words)if(text.Contains(word,StringComparison.Ordinal)){hit=true;break;}
                if(!hit)continue;
                if(used.Add(icon))
                {
                    var glyph=Icons.Create(icon,15,ink);glyph.Tag=AutoTag;glyph.Opacity=.85;
                    item.Icon=glyph;
                }
                break;
            }
        }
    }
}
