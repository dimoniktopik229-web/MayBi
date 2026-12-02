using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Search only the static tool catalog, never a note, notification, file name
// or other user content. The authored aliases are bilingual and local.
internal static class ToolSearchPolicy
{
    private static readonly Dictionary<string,string> Aliases=new(StringComparer.Ordinal)
    {
        ["tools-workspaces"]="windows workspace layout monitor restore окна рабочие пространства раскладка расположение восстановить монитор",
        ["tools-record"]="video capture screen recording запись видео экран съёмка захват",
        ["tools-ocr"]="ocr recognize translation text screenshot распознать текст перевод картинка изображение",
        ["tools-note"]="note memo reminder заметка записка напоминание",
        ["tools-event"]="timer countdown date event таймер отсчёт дата событие",
        ["tools-phone"]="file send receive upload download smartphone файл телефон обмен передача отправить получить qr",
        ["tools-ducking"]="microphone voice ducking volume приглушение микрофон голос музыка громкость речь",
        ["tools-warnings"]="warning memory disk stalled alert предупреждение память диск зависание уведомление",
        ["tools-activities"]="capsule activity carousel капсула активность карусель",
        ["tools-pin"]="crop snapshot pin screenshot область снимок скриншот закрепить",
        ["tools-mini-player"]="video player playback mini плеер видео воспроизведение фильм",
        ["tools-downloads"]="download progress file url загрузка скачивание файл ссылка скорость",
        ["tools-history"]="activity app usage statistics journal история статистика журнал приложения",
        ["tools-pc-health"]="system diagnostics monitoring cpu gpu ram disk компьютер состояние диагностика мониторинг процессор видеокарта память диск",
        ["tools-contrast"]="contrast glass appearance readability контраст стекло оформление читаемость текст",
        ["tools-profiles"]="profile work game rest focus профиль работа игры отдых фокус",
        ["tools-context"]="context suggestions quick access подсказки контекст быстрый доступ",
        ["tools-audio-profiles"]="audio sound output volume profile звук аудио громкость устройство профиль",
        ["tools-video"]="cinema quiet fullscreen movie кино фильм полноэкранный тихий режим",
        ["tools-rules"]="automation conditions triggers rule автоматизация правило условия действие",
        ["tools-pet-editor"]="pet character appearance hat color питомец персонаж внешний вид цвет шапка",
        ["tools-widget-builder"]="widget card builder layout monitoring виджет карточка конструктор мониторинг создать"
    };
    private static string Normalize(string text)=>new(text.Select(character=>
    {
        char lower=char.ToLowerInvariant(character);
        return lower=='ё'?'е':char.IsLetterOrDigit(lower)?lower:' ';
    }).ToArray());
    internal static string Corpus(string id,string title,string localized)=>Normalize(title+" "+localized+" "+Aliases.GetValueOrDefault(id,""));
    internal static string[] Terms(string text)=>Normalize(text).Split(' ',StringSplitOptions.RemoveEmptyEntries);
    internal static bool Matches(string corpus,IEnumerable<string> terms)=>terms.All(term=>corpus.Contains(term,StringComparison.Ordinal));
}
