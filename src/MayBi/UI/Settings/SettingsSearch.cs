using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace MayBi;
internal sealed record SettingsSearchItem(string Title,string Category,string Section,string Control,string Keywords);
public sealed partial class SettingsWindow
{
    private TextBox? settingsSearch;
    private Border? settingsSearchHeader;
    private Border? searchResultsHost;
    private readonly StackPanel settingsResults=new();
    private SettingsSearchItem[] settingsSearchIndex=Array.Empty<SettingsSearchItem>();
    private static string[] CategorySections(string id)=>Category(id).Sections??(id switch
    {
        "ActivityCapsules"=>new[]{"Activity capsules"},"SmartWarnings"=>new[]{"Smart warnings"},"CaptureTools"=>new[]{"Screen recording","Text from screen"},"DesktopTools"=>new[]{"Microphone ducking","File to phone"},
        "MayFinder"=>new[]{"MayFinder appearance","Left capsule","Traffic counting by app","Capsule sizes","Edge monitoring","Monitoring placement","Refresh frequency"},
        "FrameGlow"=>new[]{"Glow view","Glow colors","What glows","Light","When to step aside"},
        "Wallpapers"=>new[]{"Library","Selected wallpaper","Performance and pause","Wallpaper Engine and Workshop"},
        "Performance"=>new[]{"Interface effects","Advanced rendering","Game mode","Lighter Windows","Background work"},
        "Layout"=>LayoutGroups.Select(group=>group.Section).ToArray(),
        "Content"=>new[]{"Enabled widgets & order","Quick access tiles","Function icons","Hover pages","Individual tools","Focus sessions","Focus dimming","Stopwatch","Feature usage"},
        "Controls"=>new[]{"Notch gestures","Hover & swipe","Global hotkey","Panel navigation","Drag to Island","Detachable previews","Closed cover gestures"},
        "Audio"=>MusicTabs.SelectMany(tab=>tab.Sections).ToArray(),
        "System"=>new[]{"Clock","Monitor details"},"Launch"=>new[]{"Launch display","Shortcuts"},"AI"=>new[]{"AI companion"},"Weather"=>new[]{"Weather","Weather places","Weather today"},
        "Application"=>GeneralGroups.Select(group=>group.Section).Append("Experiments").ToArray(),
        WindowsIntegrationCategory=>WindowsIntegrationGroups.Select(group=>group.Section).ToArray(),
        _=>Array.Empty<string>()
    });
    internal static SettingsSearchItem[] BuildSettingsSearchIndex()
    {
        var items=new List<SettingsSearchItem>();
        foreach(var category in SettingsCategories)
        {
            string group=catalogueColumns.SelectMany(column=>column).FirstOrDefault(entry=>entry.Key==category.Group).Label;
            string groupTerms=group==null?"":group+" "+Localization.Text(group);
            items.Add(new(category.Title,category.Id,"","",category.Terms+" "+category.Description+" "+groupTerms+" "+SidebarGroupTerms(category.Id)));
            foreach(string section in CategorySections(category.Id))
            {
                items.Add(new(FriendlySection(section),category.Id,section,"",section+" "+category.Title));
            }
        }
        void Add(string title,string category,string section,string control,string terms)=>items.Add(new(title,category,section,control,terms));
        foreach(var (title,terms) in new[]{("How the clock looks¦lock","lock screen clock часы блокировка вид"),("Next to the clock¦lock","lock date weather music event дата погода музыка событие часы"),("Key hint¦lock","press any key hint подсказка клавиша блокировка")})
            Add(title,"Wallpapers","Selected wallpaper",title,terms);
        Add("Show Status tab","Content","Enabled widgets & order","Show Status tab","status tab clock battery вкладка статус часы батарея скрыть");
        foreach(string id in new[]{"system","day","focus","network","power"})
            Add(WidgetTemplates.Single(template=>template.Id==id).Name,"WidgetBuilder","Desktop widget starters","desktop-widget-starter:"+id,"desktop widgets шаблон виджет рабочий стол");
        foreach(var item in new[]{("cpu","Pin CPU"),("ram","Pin RAM"),("gpu","Pin GPU"),("network","Pin network"),("disk-activity","Pin disk activity")})
            Add(item.Item2,"WidgetBuilder","Desktop monitoring widgets","desktop-monitor:"+item.Item1,"desktop monitoring виджет мониторинг рабочий стол");
        Add("Monitoring appearance and intervals","WidgetBuilder","Desktop monitoring widgets","desktop-monitor-settings","desktop widgets appearance intervals положение виджеты интервалы оформление");
        Add("Show floating notes","WidgetBuilder","Floating notes","Show floating notes","заметки на рабочем столе note");
        Add("Create widget","WidgetBuilder","Desktop widget starters","widget-builder-create","template шаблон создать");
        Add("Arrange on screens","WidgetBuilder","Arrange on screens","widget-builder-placement-monitor","placement monitor координаты монитор экран");
        foreach(string title in new[]{"Widget name","Widget width","Widget tint","Meter style","Widget header icon","Show widget labels","Show metric fill",
            "Animate metric fill","Compact widget","Show widget","Automatically hide widget","Widget visibility","Widget click action"})
            Add(title,"WidgetBuilder","Widget editor","widget-builder-field:"+title,"widget desktop виджеты");
        foreach(var group in AppearanceGroups)
            foreach(var option in group.Options)
            {
                string target=option.Id is "collapsedColor" or "collapsedOpacity" or "useTheme"
                    ?"appearance-row:same":"appearance-row:"+option.Id;
                Add(option.Title,group.Section switch{"Settings material"=>SettingsWindowAppearanceCategory,"Pet appearance"=>IslandPetCategory,_=>"Appearance"},group.Section,target,option.Help);
            }
        Add(AppearanceReset.Title,"Appearance","","appearance-row:resetPage","сброс reset defaults");
        Add("Adaptive contrast","Appearance","Color & material","appearance-row:contrast","контраст auto strong manual");
        Add("Pet editor",IslandPetCategory,"Pet appearance","appearance-row:petColor","питомец корпус шляпа настроение редактор");
        Add("Closed dock clock position","Layout","Closed island","layout-row:clock","center clock position jam tengah notch clock auto left right часы центр положение слева справа");
        Add("Notch width","Layout","Closed island","layout-row:width","notch width resize notch notch size notch bar ширина вырез размер");
        Add("Follow playing media","Audio","Media sources","Switch to the app that starts playing","media sources automatic switch playback источник музыка автоматически");
        Add("Exclude browser media","Audio","Media sources","Exclude browser media sessions","browser chrome edge firefox media exclude браузер исключить");
        Add("MayFinder appearance","MayFinder","MayFinder appearance","MayFinder appearance","glass dark light appearance finder strip line wings plates transparency внешний вид стекло светлая темная стиль строка полоса крылья сборная прозрачность");
        foreach(var stream in new[]{"CPU","RAM","GPU","network"})Add("Pin "+stream,"MayFinder","Edge monitoring","Pin "+stream,"edge pin мониторинг закрепить "+stream);
        Add("Left capsule","MayFinder","Left capsule","Left capsule content","network focus timer media reminder downloads clipboard quiet battery weather quick actions hidden слева сеть капсула фокус таймер погода буфер заряд");
        foreach(var widget in new[]{"CPU","RAM","GPU","network","disk activity"})Add("Show "+widget+" widget","StartMenu","Start monitoring","Show "+widget+" widget","start monitoring пуск мониторинг "+widget);
        Add("Edge monitoring","MayFinder","Edge monitoring","Pin CPU","pins edge мониторинг закрепить край диск сеть");
        Add("Hot corners","MayDock","Hot corners","Run actions in screen corners","screen corners edges mouse горячие углы угол края мышь действие");
        Add("Notification counts on icons","MayDock","MayDock","Notification counts on icons","badge unread dock уведомления значки счётчик");
        Add("Bounce when an app needs attention","MayDock","MayDock","Bounce when an app needs attention","bounce flash dock подпрыгивание внимание");
        Add("Highlight pinned windows","MayStage","Always on top","Highlight pinned windows","pin topmost поверх остальных закрепление рамка");
        Add("Use MayBi accent","MayStage","Always on top","Use MayBi accent","pin color цвет рамки закреплённых окон");
        Add("Global interval","MayFinder","Refresh frequency","Global interval","monitoring interval refresh polling CPU RAM GPU network disk частота интервал обновления процессор память сеть диск");
        foreach(var (category,groups) in new[]{("Performance",PerformanceGroups)})
        {
            foreach(var group in groups)
            {
                if(group.Title!=group.Section)Add(group.Title,category,group.Section,"",group.Description);
                foreach(var option in group.Options)
                {
                    string terms=option.Id switch
                    {
                        "eco"=>" economy eco blur animation экономный размытие анимация",
                        "render"=>" compatibility rendering CPU GPU отрисовка совместимость процессор видеокарта",
                        _=>""
                    };
                    Add(option.Title,category,group.Section,IllustratedControlId(option.Id),option.Description+terms);
                }
            }
            Add("Reset this category",category,"",IllustratedControlId("resetPage"),"reset defaults сброс настройки");
        }
        foreach(var (title,section,terms) in new[]
        {
            ("Light color source","Ambient color","цвет обложка акцент свой"),("Album colors","Ambient color","один два цвета обложка"),
            ("Custom light color","Ambient color","свой цвет"),("Second light color","Ambient color","второй цвет"),
            ("Light brightness","Ambient geometry","яркость strength"),("Light softness","Ambient geometry","мягкость"),("Light spread","Ambient geometry","ширина width"),
            ("Light movement","Ambient geometry","движение дышит плывёт breathe drift"),("Light coverage","Ambient coverage","вкладки tabs widgets"),
            ("Ambient light","Ambient music","включить выключить on off"),("Light on the compact island","Ambient music","закрытый остров closed"),
            ("Light direction","Ambient music","сторона снизу сверху side"),("Light reach","Ambient music","высота height"),("Two-color balance","Ambient music","баланс цветов"),
            ("React to music","Ambient music","музыка реакция"),("Light sensitivity","Ambient music","чувствительность музыка")
        })Add(title,"Ambience",section,title,terms+" ambient glow light свет подсветка свечение эмбиент");
        foreach(var group in LayoutGroups)
            foreach(var option in group.Options)
                Add(option.Title,"Layout",group.Section,"layout-row:"+option.Id,option.Help);
        foreach(var (title,section,terms) in new[]
        {
            ("Animation duration","Motion","speed pace slow fast animation темп скорость раскрытие анимация быстро медленно"),
            ("Opening speed","Motion","open island speed открытие остров скорость"),("Closing speed","Motion","close island speed закрытие остров скорость"),
            ("Interaction feedback","Motion","press click button response нажатие отклик кнопка"),("Live activity","Motion","waveform live icons волна живые значки"),
            ("Reduce motion","Motion","less motion calm меньше движений"),("Performance profile","Animation performance","fps frames battery smooth кадры плавность заряд"),
            (MotionStatsName,"Motion","render statistics fps кадры статистика")
        })Add(title,"Motion",section,title,terms);
        Add("Where Start opens","StartMenu","Start position","Where Start opens","corner dock center угол док центр пуск");
        Add("Long names","StartMenu","Start sections","Long names","two lines captions подписи ярлыков две строки");
        Add("How to show the time","System","Clock","system-clock:time","clock seconds 12 24 часы секунды время дата");
        Add("Sensors in the island","System","Monitor details","sensor-set:cpu","processor memory network disk battery датчики процессор память сеть диск батарея");
        Add("Zones while dragging","MayStage","Stage look","Zones while dragging","window zones snap shift зоны для окон прилипание");
        Add("How to split the screen","MayStage","Stage look","window-zones:Main","window zones layout columns halves зоны разметка колонки половины");
        Add("Disk activity","StartMenu","Start monitoring","Show disk activity widget","disk activity read write load storage диск нагрузка чтение запись активность");
        Add("Open disk activity","StartMenu","Start monitoring","Open disk activity","disk monitor read write диск нагрузка мониторинг");
        foreach(var side in new[]{"Left","Right"})foreach(var dimension in new[]{"width","height"})Add(side+" capsule "+dimension,"MayFinder","Capsule sizes",side+" capsule "+dimension,"capsule size width height resize left right капсула размер ширина высота слева справа");
        Add("Monitoring placement","MayFinder","Monitoring placement","Move monitoring pins","drag move snap grid monitoring position перемещение перетаскивание сетка позиция виджеты мониторинг");
        Add("Mini-widget direction","MayFinder","Monitoring placement","Mini-widget direction","horizontal row vertical column мини виджеты горизонтально строка вертикально колонка");
        Add("Shared glass background","MayFinder","Monitoring placement","Shared glass background","glass joined common rail mini widgets общее стекло фон полоса мини виджеты");
        Add("Pin disk activity","MayFinder","Edge monitoring","Pin disk activity","pin disk activity edge закрепить диск нагрузка");
        Add("Floating widget visibility","Visibility","Floating widget visibility","Automatically hide monitoring pins","autohide finder start monitors скрытие автоскрытие виджеты мониторинг пуск");
        foreach(var option in new[]{("Ready-made styles","StartStyle.Glass"),("Choose image…","StartBackgroundChooseImage"),("Saturation (%)",nameof(Settings.StartBackgroundSaturation)),("Dim background (%)",nameof(Settings.StartBackgroundDim)),("Background opacity (%)",nameof(Settings.StartBackgroundOpacity)),("Image blur",nameof(Settings.StartBackgroundBlur)),("Start glass blur",nameof(Settings.StartBackdropBlur)),("Image fit",nameof(Settings.StartBackgroundFit)),("Restore default background","StartBackgroundReset")})
            Add(option.Item1,StartMenuAppearanceCategory,"Start background",option.Item2,"start background appearance transparency opacity blur photo image saturation пуск фон внешний вид прозрачность размытие насыщенность");
        Add("Preview Start animations",StartPetCategory,"Start mascot","Preview Start animations","spark hover blink character анимации питомец спарк");
        Add("Search phrases","StartMenu","Search phrases","Search phrase","aliases dictionary custom commands фразы словарь синонимы команды");
        Add("Live lyrics on closed dock","Audio","Closed media display","Closed media content","lyrics lirik youtube apple song title none waveform");
        Add("Feature usage","Content","Feature usage","Connect to music apps","resource ram essentials background disable features music download");
        Add("Dock screen edge","Layout","Dock placement","layout-row:edge","position posisi dock pindah kanan kiri atas bawah floating");
        Add("Precise dock position & center","Layout","Move & resize","layout-row:placement","center tengah pixel piksel presisi precise drag drop position posisi alignment");
        Add("Cursor size","Cursors","","CursorSize","размер курсора указатель большой");Add("Show a trail behind the pointer","Cursors","","CursorTrailEnabled","шлейф след хвост курсор");Add("Use my cursors","Cursors","","Use my cursors","свой курсор файл cur ani png");Add("Trail smoothness","Cursors","","CursorTrailFrameRate","плавность следа курсор");
        Add("Smooth monitor follow","Layout","Display","layout-row:slide","monitor screen layar follow cursor kursor smooth animation slide");
        Add("Quick access tiles","Content","Quick access tiles","","quick access tools tiles recording ocr workspaces notes phone ducking быстрый доступ плитки запись текст рабочие пространства заметка телефон");
        Add("Drag & reorder widgets","Content","Enabled widgets & order","","drag drop urutan widget reorder susun");
        Add("Hover shows active widgets","Content","Hover pages","Show all active widgets in hover","hover semua widget aktif active preview swipe slide");
        Add("Dock size","Layout","Closed island","layout-row:width","width height ukuran lebar tinggi compact");
        Add("Panel size","Layout","Open panel","layout-row:panelWidth","resize size ukuran besar panel");
        foreach(string lens in new[]{"Lens effect on MayDock","Lens effect on the island","Lens effect on capsules","Lens effect on panels and widgets"})
            Add(lens,"Appearance","Glass lens","illustrated-control:lensPlaces","lens линза стекло");
        Add("Island shape","Layout","Closed island","layout-control:shape","shape notch capsule pill drop форма капля вырез таблетка");
        Add("Automatic hide & tuck","Visibility","Automatic tucking","","tuck hide fullscreen fullscreen otomatis sembunyi dock");
        Add("Content places","Visibility","Content places","","island capsule nowhere content weather battery music download timer остров капсула нигде содержимое где показывать");
        Add("YouTube previews","Visibility","Automatic activity","Automatic browser media previews","youtube browser hover popup preview chrome ganggu");
        Add("Keyboard shortcut","Controls","Global hotkey","","keyboard hotkey shortcut tombol pintasan buka dock");
        Add("Lyrics","Audio","Lyrics","","lyrics lirik spotify karaoke lagu");
        Add("Player background¦music","Audio","Open player","music-player:cover","фон плеера обложка цвета чёрный cover colors background");Add("Sound profiles¦music","Audio","Audio behavior","Audio profiles","профили звука громкость программ audio profiles");
        Add("Audio waveform","Audio","Visualizer","","waveform visualizer spectrum gelombang audio reaktif");
        Add("Speaker & volume","Audio","Volume mixer","","speaker volume suara mixer microphone output device spotify");
        Add("Volume indicator style","Audio","Live feedback","Volume indicator style","volume hud seam glass ring vertical wave громкость индикатор поверх окон шов стекло кольцо вертикаль волна");
        Add("Volume indicator above windows","Audio","Live feedback","Volume indicator above windows","volume hud popup громкость индикатор поверх окон");
        Add("Clear the whole history¦history","OrganizationTools","History size","Clear all history","clear history space очистить историю место сколько занимает");
        Add("What was downloaded¦history","OrganizationTools","Recent downloads","","downloads browser steam phone последние загрузки скачано");
        Add("Remember actions in MayBi¦history","OrganizationTools","Local activity history","Keep local activity history","activity journal помнить действия журнал");
        Add("Count the time in programs¦history","OrganizationTools","Local activity history","Keep local app usage totals","usage time programs время в программах");
        Add("Keep the actions¦history","OrganizationTools","Local activity history","Activity history retention","retention days хранить действия дней");
        Add("Remember notifications¦history","OrganizationTools","Saved notification history","Save notification history on this PC","notification history помнить уведомления");
        Add("Keep the notifications¦history","OrganizationTools","Saved notification history","Notification history retention","retention days хранить уведомления дней");
        Add("In these programs too¦frameglow","FrameGlow","When to step aside","Add a program the light hides in","glow excluded programs подсветка программы исключения");
        Add("Make the music quieter when you speak¦tools","DesktopTools","Microphone ducking","Enable microphone ducking","ducking microphone приглушение музыка тише разговор микрофон");
        Add("Music volume meanwhile¦tools","DesktopTools","Microphone ducking","Music volume during speech","ducking volume громкость при разговоре");
        Add("Smooth transition¦tools","DesktopTools","Microphone ducking","Smooth transition","ducking fade плавный переход");
        Add("What gets quieter¦tools","DesktopTools","Microphone ducking","Add a program that gets quieter","ducking programs кого приглушать программы");
        Add("Choose a file¦tools","DesktopTools","File to phone","Choose a file for the phone","phone file qr send файл на телефон передать код");
        Add("The link lives¦tools","DesktopTools","File to phone","Receiver link lifetime","phone link expiry ссылка время жизни");
        Add("What the recording is for¦capture","CaptureTools","Recording sets","","record preset set game call запись набор игра звонок");
        Add("What to record¦capture","CaptureTools","Screen recording","Recording source","screen window area экран окно область");
        Add("Resolution¦capture","CaptureTools","Screen recording","Recording resolution","1080p 720p 1440p разрешение записи");
        Add("Frames per second¦capture","CaptureTools","Screen recording","Recording frame rate","fps кадры записи");
        Add("Record into¦capture","CaptureTools","Screen recording","Recording format","gif mp4 формат гифка видео");
        Add("Compression¦capture","CaptureTools","Screen recording","Recording compression","h264 h265 hevc кодек сжатие");
        Add("Start and stop keys¦capture","CaptureTools","Screen recording","Recording shortcut key","hotkey shortcut клавиши записи");
        Add("Microphone volume¦capture","CaptureTools","Recording sound","Microphone volume mode","microphone volume level громкость микрофона уровень");
        Add("Which microphone¦capture","CaptureTools","Recording sound","Recording microphone","microphone device микрофон записи");
        Add("Recording folder¦capture","CaptureTools","Recording files","Choose recording folder…","folder папка записей видео");
        Add("Keep free on the disk¦capture","CaptureTools","Recording files","Recording space reserve","disk space место диск запас");
        Add("Work with administrator windows too","Effects","","Work with administrator windows too","administrator admin rights uac права администратора окна");
        Add("Recognize the selected text¦capture","CaptureTools","Text from screen","Select text on the screen","ocr распознать текст");
        Add("Buttons over the selected text","CaptureTools","Text from screen","Buttons over the selected text","translate copy перевод выделенный текст копировать");
        Add("How much to remember¦clipboard","Clipboard","Clipboard history","How many clipboard items to keep","clipboard limit count сколько записей буфер помнить");
        Add("Clear the history¦clipboard","Clipboard","Clipboard history","Clear clipboard history","clear erase очистить стереть историю буфера");
        Add("Always at hand¦clipboard","Clipboard","Pinned clipboard items","","pinned clips закреплённые записи буфер");
        Add("Passwords¦clipboard","Clipboard","Clipboard exclusions","Skip copied passwords","password exclude пароли программы исключения буфер");
        Add("Clipboard capture","Clipboard","Clipboard history","Save text & image history locally","clipboard history salin copy paste riwayat gambar capture");
        Add("Weather city","Weather","","Weather city search","cuaca kota city location lokasi weather");
        foreach(var (title,section,terms) in new[]
        {
            ("Light up the top edge","Glow view","включить подсветку рамки on off"),("Glow view","Glow view","вид свечения сияние шёлк рассвет огни aura silk dawn lights"),
            ("Styles","Glow colors","готовые сочетания аврора неон закат радуга"),("Glow colors","Glow colors","цвет подсветки свой акцент обложка"),
            ("What glows","What glows","край экрана остров капсулы активности"),
            ("Glow brightness","Light","яркость"),("Glow size","Light","размер"),("Bright line at the edge","Light","линия"),("Edge length","Light","длина"),("Glow speed","Light","скорость"),
            ("Breathe with the music","Light","дышать под музыку"),("Glow smoothness","Light","плавность кадры 30 60"),
            ("Hide in full-screen apps","When to step aside","полный экран"),("Hide during games and in Gaming mode","When to step aside","игры"),
            ("Stand still on battery power","When to step aside","батарея"),("Hide the glow from screenshots and screen sharing","When to step aside","снимки запись показ экрана")
        })Add(title,"FrameGlow",section,title,terms+" frame glow подсветка рамки свечение");
        Add("Where weather shows","Weather","Weather places","Where weather shows","погода на закрытом острове панель дождь предупреждение closed island rain warning");
        Add("Refresh weather","Weather","Weather today","Refresh weather","погода обновить прогноз по часам forecast hourly");
        Add("Weather temperature units","Weather","","Weather temperature units","suhu temperature celsius fahrenheit derajat");
        Add("Conversation history","AI","AI companion","Search in conversations","history chat keep delete clear история разговоров хранить очистить");
        Add("Change MayBi settings","AI","AI companion","Change MayBi settings","may ai change settings настройки менять разрешить");
        Add("AI connection & API key","AI","AI companion","Chat provider","may ai hermes gemini provider api key endpoint model voice chat");
        Add("Choose a chat model","AI","AI companion","Chat model","discover models paste manual ai model");
        Add("Voice setup & local models","AI","AI companion","Speech connection","asr tts microphone voice speech local hardware install model");
        Add("Wake word · hands-free voice","AI","AI companion","Wake word settings","wake word hands free hey may ai microphone paused resume listening");
        Add("Uninstall ASR & TTS models","AI","AI companion","Installed speech models","uninstall remove model free space storage delete tts asr download cache");
        foreach(var group in GeneralGroups)
        {
            if(group.Title!=group.Section) Add(group.Title,"Application",group.Section,"",group.Description);
            foreach(var option in group.Options)
            {
                string target=GeneralControlId(option.Id);
                string terms=option.Id switch
                {
                    "autostart"=>" startup autostart windows mulai otomatis login автозапуск запуск при входе",
                    "uninstall"=>" uninstall remove application delete all data models cleanup fresh install hapus aplikasi",
                    _=>""
                };
                Add(option.Title,"Application",group.Section,target,option.Description+terms);
            }
        }
        Add("Switch all of this off¦app","Application","Experiments","experiments-off","experiments эксперименты бета beta");
        foreach(var group in WindowsIntegrationGroups)
            foreach(var option in group.Options)
            {
                string terms=option.Id switch
                {
                    "explorerReplacement" or "explorerReplacementRestore"=>" File Explorer explorer.exe Win+E проводник открыть папку вернуть заменить",
                    "windowsTaskbars" or "windowsTaskbarRestore" or "windowsTaskbarToggle"=>" hide windows taskbars windows tray notification area скрыть панели задач трей вернуть",
                    "windowsTaskbarModifiers" or "windowsTaskbarKey"=>" taskbar recovery shortcut hotkey сочетание клавиш восстановление",
                    "winStart"=>" Win Ctrl+Win Windows Start пуск клавиша",
                    "desktopContextMenu"=>" right click shell desktop контекстное меню рабочий стол",
                    "volumeKeys"=>" volume mute keyboard Windows HUD клавиши громкость отключить звук индикатор Windows",
                    "mediaDefaults" or "mediaRegistration"=>" default apps files media association photo video audio программы по умолчанию ассоциации фото видео аудио",
                    _=>""
                };
                Add(option.Title,WindowsIntegrationCategory,group.Section,GeneralControlId(option.Id),option.Description+terms);
            }
        Add("Which window to open",WindowsIntegrationCategory,"Windows appearance mods","run-kind:MayBi","run dialog win r выполнить окно запуска команды");
        Add("Beauty or speed","Performance","Interface effects","Beauty or speed","beauty speed performance красота скорость производительность");
        Add("Image input & support test","AI","AI companion","Image input","image input vision send pictures photo support test");
        Add("Test microphone and speech","AI","AI companion","Speech checks","microphone not working test transcription asr tts play sample speaker voice");
        Add("Timer & focus duration","Content","Focus sessions","","focus timer pomodoro menit durasi break istirahat");
        Add("Dim the rest of the screen¦content","Content","Focus sessions","Dim automatically during focus sessions","dim dimming spotlight shade darken focus mode active window затемнение затемнить фокус режим фокуса активное окно тень");
        Add("Notification sounds","Notifications","Completion sound","Completion tone","notifikasi notif suara sound bunyi timer fokus звук перезвон колокольчик");
        foreach(var (title,section,control,terms) in new[]
        {
            ("What a notification looks like¦notices","Notification presentation","notice-look:Glow","banner look glow calm line вид свет цвет строка"),
            ("Several at once¦notices","Notification presentation","notice-queue:Stack","stack queue стопка очередь несколько"),
            ("Notification animation","Notification presentation","notice-motion:Lift","motion lift fade scale движение"),
            ("Notification display time","Notification presentation",nameof(Settings.NotificationSeconds),"seconds lifetime сколько висит секунд"),
            ("Notification center","Notification presentation","Open notification center","list history inbox список"),
            ("Test notification","Notification presentation","Send test notification","trial проба тест"),
            ("Where to show¦notices","Notifications","notice-place:message","place island card nowhere остров карточка нигде"),
            ("Timer finished","Notifications","notice-place:timer","timer countdown таймер"),("Focus finished","Notifications","notice-place:focus","focus фокус"),
            ("Event soon¦notices","Notifications","notice-place:event","calendar календарь встреча"),("Downloads ready","Notifications","notice-place:download","download загрузка"),
            ("Update available","Notifications","notice-place:update","update обновление"),("Important app failures","Notifications","notice-place:error","error failure ошибка"),
            ("Rain soon¦notices","Notifications","notice-place:rain","weather rain дождь зонт"),
            ("Notification delivery","Notifications","Notification delivery","windows island both off delivery куда приходят"),
            ("Completion volume","Completion sound",nameof(Settings.CountdownSoundVolume),"volume громкость"),("Custom WAV file","Completion sound","Custom WAV file","wav свой звук"),
            ("Listen to completion sound","Completion sound","Listen to completion sound","прослушать"),
            ("Notifications from other apps","Other apps","Notifications from other apps","claude chatgpt telegram whatsapp discord windows toast notif aplikasi lain other apps уведомления других приложений"),
            ("Windows notification access","Other apps","Windows notification access","permission access доступ разрешение"),
            ("Message text in the banner","Other apps","Message text in the banner","privacy text hide скрыть текст"),
            ("Every program has its place¦notices","Other apps","","apps mute block rules программы правила выключить"),
            ("Merge identical external alerts","Other apps","Merge identical external alerts","merge склеивать одинаковые"),
            ("Quiet hours","Quiet hours and snooze","Scheduled quiet hours","quiet hours mute silent senyap diam jadwal malam тихие часы"),
            ("Quiet hours start","Quiet hours and snooze","quiet-start","начало"),("Quiet hours end","Quiet hours and snooze","quiet-end","конец"),
            ("External alerts during quiet hours","Quiet hours and snooze","External alerts during quiet hours","другие программы молчат"),
            ("Pause notifications","Quiet hours and snooze","Pause notifications","snooze do not disturb не беспокоить пауза"),
            ("Steam downloads and updates","Progress on the island","Steam downloads and updates","steam progress"),("Browser downloads","Progress on the island","Browser downloads","browser progress"),
            ("Copying and moving in Explorer","Progress on the island","Copying and moving in Explorer","copy progress")
        })Add(title,"Notifications",section,control,"notifications notif alert уведомления "+terms);
        Add("Reset this category","Notifications","","category-reset","reset defaults сброс настройки");
        foreach(var (title,control,terms) in new[]
        {
            ("Low space¦warnings","notice-place:disk","disk space диск место"),("Memory is low¦warnings","notice-place:memory","ram memory память"),("A program hung¦warnings","notice-place:hung","hung frozen зависла не отвечает"),
            ("Free on the disk¦warnings",nameof(Settings.SmartDiskFreeGb),"disk gb гб"),("Memory in use¦warnings",nameof(Settings.SmartRamPercent),"ram percent память"),
            ("Does not respond¦warnings",nameof(Settings.SmartHungSeconds),"hung seconds секунды"),("Repeat no more often than¦warnings",nameof(Settings.SmartWarningCooldownMinutes),"cooldown repeat повтор"),
            ("Stay silent in quiet hours¦warnings","Stay silent in quiet hours¦warnings","quiet hours тихие часы")
        })Add(title,"SmartWarnings","Smart warnings",control,"warnings предупреждения "+terms);
        foreach(var (title,section,control,terms) in new[]
        {
            ("Update MayBi automatically","MayBi updates","updates-automatic","auto update автообновление"),
            ("Which versions to get¦updates","MayBi updates","Which versions to get¦updates","beta trial channel пробные версии канал бета"),
            ("Go back if the new one is not to your liking","MayBi updates","updates-go-back","rollback previous version откат прошлая версия вернуть")
        })Add(title,"Updates",section,control,"update обновление "+terms);
        // Each tool leads to its settings; a tool without any opens itself.
        foreach(var item in MayBiTools.Entries)
        {
            var (category,section,control)=item.Id switch
            {
                "tools-warnings"=>("SmartWarnings","",""),
                "tools-activities"=>("ActivityCapsules","",""),
                "tools-record"=>("CaptureTools","Screen recording",""),
                "tools-ocr"=>("CaptureTools","Text from screen",""),
                "tools-note"=>("WidgetBuilder","Floating notes","Show floating notes"),
                "tools-phone"=>("DesktopTools","File to phone","Choose a file for the phone"),
                "tools-ducking"=>("DesktopTools","Microphone ducking","Enable microphone ducking"),
                "tools-history"=>("OrganizationTools","Local activity history",""),
                "tools-video"=>("Visibility","Cinema mode",""),
                "tools-contrast"=>("Appearance","Color & material","appearance-row:contrast"),
                "tools-pet-editor"=>(IslandPetCategory,"",""),
                "tools-profiles" or "tools-context" or "tools-audio-profiles" or "tools-rules"=>("ModeFeatures","Profiles and local rules",""),
                _=>("DesktopTools","",OpenToolPrefix+item.Id)
            };
            Add(item.Title,category,section,control,"tools workspace record screen OCR note event phone ducking капсулы запись распознавание заметка событие телефон приглушение");
        }
        foreach(var option in PanelSettingPreviews.All)
            if(option.Key!=nameof(Settings.StartMenuWinKey)&&
                !items.Any(item=>item.Category==option.Category&&item.Title==option.Control&&item.Control==option.Control))
                Add(option.Control,option.Category,option.Section,option.Control,option.Key+" "+Category(option.Category).Title);
        return items.ToArray();
    }
    private void InitializeSettingsSearch(Border fieldHost)
    {
        settingsSearchIndex=BuildSettingsSearchIndex();settingsSearch=UI.Input("Search settings","");settingsSearch.Background=Brushes.Transparent;settingsSearch.BorderThickness=new(0);settingsSearch.Margin=new(0);settingsSearch.Padding=new(0,6,0,6);settingsSearch.MinHeight=34;
        var row=new DockPanel();var glyph=Icons.Create("search",15,UI.Muted);glyph.Margin=new(0,0,10,0);DockPanel.SetDock(glyph,Dock.Left);row.Children.Add(glyph);
        var clear=Icons.Button("x","Clear settings search",()=>settingsSearch.Clear(),false,28);clear.Background=Brushes.Transparent;clear.Margin=new(5,0,0,0);clear.Visibility=Visibility.Collapsed;DockPanel.SetDock(clear,Dock.Right);row.Children.Add(clear);
        // Mockup v3: the shortcut is a small outlined key chip, not loose monospace text.
        var keys=UI.Text("Ctrl K",11,SettingsTheme.Quiet);keys.VerticalAlignment=VerticalAlignment.Center;
        var shortcut=new Border{Child=keys,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(6),Padding=new(6,1,6,2),
            Margin=new(7,0,2,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        DockPanel.SetDock(shortcut,Dock.Right);row.Children.Add(shortcut);
        var inputHost=new Grid();inputHost.Children.Add(settingsSearch);
        var hint=UI.Caption("Find a setting",12,SettingsTheme.Quiet);
        hint.IsHitTestVisible=false;hint.TextWrapping=TextWrapping.NoWrap;hint.TextTrimming=TextTrimming.CharacterEllipsis;
        inputHost.Children.Add(hint);row.Children.Add(inputHost);
        var field=new Border{Child=row,Background=SettingsTheme.Card,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(10),Padding=new(10,0,6,0)};
        settingsSearchHeader=field;fieldHost.Child=field;
        var resultsScroll=UI.Scroll(settingsResults);resultsScroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        resultsScroll.MaxHeight=520;
        searchResultsHost=new Border{Child=resultsScroll,Background=SettingsTheme.FloatingSurface,Visibility=Visibility.Collapsed};
        UI.LocalizedName(searchResultsHost,"Settings search results");MayFinderAppearance.Preserve(searchResultsHost);
        KeyboardNavigation.SetDirectionalNavigation(settingsResults,KeyboardNavigationMode.Contained);
        void UpdateSearchHint()
        {
            bool empty=string.IsNullOrWhiteSpace(settingsSearch.Text);
            hint.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
            clear.Visibility=empty?Visibility.Collapsed:Visibility.Visible;
            shortcut.Visibility=empty&&field.ActualWidth>=220?Visibility.Visible:Visibility.Collapsed;
        }
        field.SizeChanged+=(_,_)=>UpdateSearchHint();
        settingsSearch.TextChanged+=(_,_)=>{UpdateSearchHint();ShowSettingsSearch();};
        settingsSearch.GotKeyboardFocus+=(_,_)=>{if(!string.IsNullOrWhiteSpace(settingsSearch.Text))ShowSettingsSearch();};
        settingsSearch.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key==Key.Escape){settingsSearch.Clear();e.Handled=true;}
            else if(e.Key is Key.Down or Key.Enter && settingsResults.Children.OfType<Button>().FirstOrDefault() is {} first){if(e.Key==Key.Down)first.Focus();else first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}
        };
        PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is Key.F or Key.K && Keyboard.Modifiers==ModifierKeys.Control)
            {
                settingsSearch.Focus();settingsSearch.SelectAll();e.Handled=true;
            }
            else if(e.Key is >=Key.D1 and <=Key.D9 or >=Key.NumPad1 and <=Key.NumPad9 && Keyboard.Modifiers==ModifierKeys.Control && pageTabsHost.Content is SettingsTabStrip strip)
            {
                e.Handled=strip.Open(e.Key>=Key.NumPad1?e.Key-Key.NumPad0:e.Key-Key.D0);
            }
            else if(e.Key==Key.Escape && IsCatalogueOpen)
            {
                CloseSettingsNavigationOverlay();catalogueButton.Focus();e.Handled=true;
            }
            else if(e.Key==Key.Escape && searchResultsHost.IsVisible)
            {
                settingsSearch.Clear();settingsSearch.Focus();e.Handled=true;
            }
        };
    }
    internal void FocusSearch()
    {
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>{settingsSearch?.Focus();settingsSearch?.SelectAll();});
    }
    private static bool Inside(DependencyObject source,DependencyObject ancestor)
    {for(var node=source;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))if(node==ancestor)return true;return false;}
    private void ShowSettingsSearch()
    {
        if(settingsSearch==null || searchResultsHost==null)return;searchResultsHost.Background=SettingsTheme.FloatingSurface;settingsResults.Children.Clear();string query=settingsSearch.Text.Trim();
        if(query.Length==0){CloseSettingsNavigationOverlay();return;}
        var tokens=query.Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(t=>t is not ("settings" or "setting" or "pengaturan" or "ubah" or "change" or "cara")).ToArray();if(tokens.Length==0)tokens=new[]{query};
        var matches=settingsSearchIndex.Where(item=>Draft.MayDockIndependentDisplays||!IsMayDockDisplayClearance(item))
            .Select(item=>(Item:item,Title:Localization.Text(item.Title)))
            .Where(entry=>tokens.All(token=>(entry.Title+" "+entry.Item.Title+" "+entry.Item.Keywords).Contains(token,StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(entry=>entry.Title.Equals(query,StringComparison.OrdinalIgnoreCase)||entry.Item.Title.Equals(query,StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(entry=>entry.Title.StartsWith(query,StringComparison.OrdinalIgnoreCase)||entry.Item.Title.StartsWith(query,StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(entry=>entry.Title.Contains(query,StringComparison.OrdinalIgnoreCase)||entry.Item.Title.Contains(query,StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(entry=>entry.Item.Control.Length>0)
            .Select(entry=>entry.Item)
            .DistinctBy(item=>(item.Category,item.Section,item.Title,item.Category is "Notifications" or "Performance"?"":item.Control))
            .Take(12).ToArray();
        if(matches.Length==0){var empty=UI.Caption("No settings found. Try color, dock, lyrics, weather or notifications.",12,SettingsTheme.Quiet);empty.Margin=new(12);settingsResults.Children.Add(empty);}
        foreach(var item in matches)
        {
            var result=item;var button=UI.Button(Localization.Text("Open ")+Localization.Text(result.Title),()=>OpenSettingsSearchResult(result));button.Background=Brushes.Transparent;button.BorderThickness=new(0);button.Padding=new(12,9,12,9);button.Margin=new(0,1,0,1);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            var labels=new StackPanel();labels.Children.Add(UI.Caption(result.Title,12,SettingsTheme.Bone));var path=UI.Text(CategoryTitle(result.Category)+(result.Section.Length>0?"  /  "+Localization.Text(FriendlySection(result.Section)):""),10,SettingsTheme.Quiet);path.Margin=new(0,3,0,0);labels.Children.Add(path);button.Content=labels;settingsResults.Children.Add(button);
        }
        ShowSettingsSearchOverlay();
    }
    // The row the last search result landed on; the controls audit checks it for every result.
    internal FrameworkElement? SearchTarget {get;private set;}

    // A setting that exists only for some choices: search lands on the choice that brings it up.
    private static readonly Dictionary<string,string> SearchFallbacks=new(StringComparer.Ordinal)
    {
        ["appearance-row:petColor"]="appearance-row:character",["appearance-row:hat"]="appearance-row:character",["appearance-row:sparkAccessory"]="appearance-row:sparkWardrobe",
        ["Custom light color"]="Light color source",["Second light color"]="Light color source",
        ["layout-row:top"]="layout-row:placement",["layout-row:floatingTop"]="layout-row:edge",["layout-row:privacyMic"]="layout-row:privacy",
        ["Left capsule height"]="Right capsule height",["Default left capsule size"]="Right capsule height",["Default right capsule size"]="Right capsule height",
        ["Configure automatic hiding"]="Reset monitoring positions",["Automatically hide the left capsule"]="Automatically hide MayFinder controls",
        ["Display to configure"]="Independent panels on every display",["Show titles on hover"]="Show window titles in stage",
        ["Chat model"]="Chat provider",["Image input"]="Chat provider",["Speech connection"]="Installed speech models",["Custom WAV file"]="Completion tone",
        ["general-control:backupScope"]="general-control:exportAll",["general-control:exportPart"]="general-control:exportAll",
        ["general-control:report"]="general-control:refresh",["general-control:about"]="general-control:compatibility",
        // Nothing to press while no program has a rule of its own: the card itself is the place.
        ["Reset all MayStage app rules"]=""
    };
    private const string OpenToolPrefix="open-tool:";

    internal void OpenSettingsSearchResult(SettingsSearchItem item)
    {
        SearchTarget=null;
        // A tool without settings of its own opens itself.
        if(item.Control.StartsWith(OpenToolPrefix,StringComparison.Ordinal))
        {
            settingsSearch?.Clear();
            if(!app.DiagnosticMode)app.Tools.OpenPage(item.Control[OpenToolPrefix.Length..]);
            return;
        }
        item=ResolveWindowsIntegrationRoute(item);
        // Sections that the new pages lay out under other names.
        if(item.Control.Length==0)item=(item.Category,item.Section) switch
        {
            (IslandPetCategory,"Pet appearance")=>item with{Control="appearance-row:character"},
            ("Content","Individual tools")=>item with{Section="Enabled widgets & order"},
            ("ActivityCapsules","Activity capsules")=>item with{Section="General"},
            ("MayStage","Independent displays")=>item with{Control="Independent panels on every display"},
            _=>item
        };
        if(item.Category=="MayDock")item=item with {Control=item.Control switch
        {
            "Separate running applications" or "Show running applications" or "MayDockSeparateRunning" or "MayDockShowRunning"=>"Running applications",
            "Application labels on hover" or "Show application names in library" or "MayDockLibraryShowNames" or "MayDockLibraryLabelMode"=>"Application labels",
            _=>item.Control
        }};
        if(item.Category=="Appearance"&&(item.Section=="Settings material"||item.Control is "appearance-row:material" or "Settings material" or nameof(Settings.SettingsMaterial)))
            item=item with {Category=SettingsWindowAppearanceCategory,Section="Settings material",Control="appearance-row:material"};
        if(item.Category=="Appearance"&&item.Section=="Pet appearance")item=item with {Category=IslandPetCategory};
        // The saturation of the glass is the second dial of a pair, and the lens places are tiles under a caption.
        // Named here and not as a fallback: a second pass would build this heavy page once more.
        item=item with{Control=item.Control switch{"appearance-row:tintStrength"=>"Saturation¦glass","illustrated-control:lensPlaces"=>"Where the lens shows",_=>item.Control}};
        if(item.Category=="StartMenu"&&item.Control is "Start icon" or "Little surprises")
            item=item with {Category=StartPetCategory,Section="Start mascot"};
        if(item.Category=="StartMenu"&&item.Control=="Show files in menu content")item=item with {Control="Show apps in menu content"};
        settingsSearch?.Clear();revealAllNext=!Draft.SettingsShowAll && (!EssentialSetting(item.Category,item.Section)||UsesContextRail(item.Category));if(revealAllNext && item.Category==current)revealAllSettings=false;Navigate(item.Category);
        categoryHeading.Focus();
        int revision=navigationRevision;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>
        {
            if(revision!=navigationRevision||current!=item.Category)return;
            // "Simple / All" stands in the header, not on a page.
            if(item.Section=="Settings detail level"&&detailSwitch!=null)
            {
                SearchTarget=detailSwitch;detailSwitch.Focus();SetSaveFeedback(Localization.Text("Opened · ")+Localization.Text(item.Title));return;
            }
            // A page's own on/off switch stands beside its title; the row it mirrors is hidden.
            if(featureSwitchHost.Content is CheckBox master&&AutomationProperties.GetName(master)==Localization.Text(item.Control))
            {
                SearchTarget=master;master.Focus();SetSaveFeedback(Localization.Text("Opened · ")+Localization.Text(item.Title));return;
            }
            if(item.Category=="WidgetBuilder")revealWidgetBuilderTarget?.Invoke(item.Control);
            var section=SettingTree(page).OfType<Border>().FirstOrDefault(b=>b.Tag as string==item.Section);
            if(current=="MayDock")RevealDockTab(item.Section,null);
            if(current=="Wallpapers")RevealWallpaperTab(item.Section,null);
            if(current=="DesktopTools")RevealToolsTab(item.Section);
            if(current=="Audio")RevealMusicTab(item.Section);
            if(current=="Application")RevealApplicationTab(item.Section);
            if(current==WindowsIntegrationCategory)RevealWindowsTab(item.Section,item.Control);
            if(current=="Performance")RevealPerformanceTab(item.Section);
            if(current=="Notifications")RevealNoticeTab(item.Section);
            if(current=="ActivityCapsules")RevealCapsuleTab(item.Section);
            if(section!=null)ExpandSettingSection(item.Section);
            var inputs=SettingTree((DependencyObject?)section??page).OfType<Control>();
            var target=inputs.FirstOrDefault(c=>item.Control.Length>0 && UI.Identity(c)==item.Control);
            // Two cards may share one section name, so the rest of the page is looked through as well.
            if(target==null&&item.Control.Length>0)target=SettingTree(page).OfType<Control>().FirstOrDefault(c=>UI.Identity(c)==item.Control);
            // Rebuilt pages give some rows a short identity; their accessible name is still the setting's name.
            if(target==null && item.Control.Length>0)
                target=inputs.FirstOrDefault(c=>AutomationProperties.GetName(c)==Localization.Text(item.Control))
                    ??SettingTree(page).OfType<Control>().FirstOrDefault(c=>AutomationProperties.GetName(c)==Localization.Text(item.Control));
            // A group of picture tiles or a plain named row has no control of that name: its title is shown instead.
            if(target==null&&item.Control.Length>0&&FindNamedSetting(item) is {} shown)
            {
                if(section!=null)ExpandSettingSection(item.Section);
                if(current=="Wallpapers")RevealWallpaperTab(item.Section,shown);
                if(item.Category=="AI")aiSettings?.RevealSetupTarget(shown);
                ExpandAround(shown);
                UpdateLayout();
                SearchTarget=shown;
                (SettingTree(shown).OfType<Control>().FirstOrDefault(c=>c.Focusable&&c.IsEnabled))?.Focus();
                shown.BringIntoView();
                SetSaveFeedback(Localization.Text("Opened · ")+Localization.Text(item.Title));
            }
            else if(target!=null)
            {
                if(current=="MayDock")RevealDockTab(item.Section,target);
                if(current=="Wallpapers")RevealWallpaperTab(item.Section,target);
                if(current=="Cursors")cursorReveal?.Invoke(target);
                if(item.Category=="AI")aiSettings?.RevealSetupTarget(target);
                if(item.Category is "Appearance" or IslandPetCategory or SettingsWindowAppearanceCategory && item.Control.StartsWith("appearance-row:",StringComparison.Ordinal))SelectAppearanceRow(item.Control["appearance-row:".Length..]);
                ExpandAround(target);
                SearchTarget=target;
                string previewPrefix=item.Category.ToLowerInvariant()+"-row:";
                if(UsesGeometryPage(item.Category)&&item.Control.StartsWith(previewPrefix,StringComparison.Ordinal))
                    illustratedPreview?.Invoke(item.Control[previewPrefix.Length..],true);
                UpdateLayout();
                if(item.Control.StartsWith("illustrated-control:",StringComparison.Ordinal)&&(!target.IsEnabled||!target.Focusable))
                    ShowIllustratedPreview(item.Control["illustrated-control:".Length..]);
                else {target.Focus();target.BringIntoView();}
                if(item.Category==WindowsIntegrationCategory&&WindowsIntegrationOptionId(item.Control) is string windowsOption)
                    ShowIllustratedPreview(windowsOption);
                SetSaveFeedback(Localization.Text("Opened · ")+Localization.Text(item.Title));
                const string generalPreviewPrefix="general-preview:";
                if(item.Category=="Application" && target is Button button && item.Control.StartsWith(generalPreviewPrefix,StringComparison.Ordinal)
                    && illustratedPreviewId!=item.Control[generalPreviewPrefix.Length..])
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            else if(section!=null){foreach(var parent in SettingTree(page).OfType<Expander>().Where(e=>SettingTree(e).Contains(section)))parent.IsExpanded=true;page.UpdateLayout();section.BringIntoView();ConfigurePreviewForSection(item.Section);RefreshPreview();if(item.Control.Length==0)SearchTarget=section;}
            UpdateLayout();
            if(SearchTarget?.IsVisible==true||item.Control.Length==0)return;
            // The control is kept hidden behind picture tiles or plain rows: what carries its name is shown.
            if(FindNamedSetting(item) is {IsVisible:true} named){ExpandAround(named);SearchTarget=named;named.BringIntoView();}
            else if(SearchFallbacks.TryGetValue(item.Control,out var instead))
            {
                if(instead.Length>0)OpenSettingsSearchResult(item with{Control=instead});
                else if(section!=null){SearchTarget=section;section.BringIntoView();}
            }
        });
    }

    // Collapsed Expander content is logical before it is realized visually.
    private void ExpandAround(DependencyObject target)
    {
        for(DependencyObject? node=target;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node)??LogicalTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))if(node is Expander expander)expander.IsExpanded=true;
        foreach(var expander in SettingTree(page).OfType<Expander>().Where(x=>SettingTree(x).Contains(target)))expander.IsExpanded=true;
    }

    private FrameworkElement? FindNamedSetting(SettingsSearchItem item)
    {
        string name=Localization.Text(item.Control),title=Localization.Text(item.Title);
        var all=SettingTree(page).OfType<FrameworkElement>().Where(e=>e.Visibility==Visibility.Visible).ToArray();
        // One that is on screen wins over a namesake waiting on another tab.
        all=all.OrderByDescending(e=>e.IsVisible).ToArray();
        return all.FirstOrDefault(e=>AutomationProperties.GetName(e)==name||AutomationProperties.GetName(e)==title)
            ??all.OfType<TextBlock>().FirstOrDefault(t=>t.Text==name||t.Text==title);
    }

    private static string? WindowsIntegrationOptionId(string control)
    {
        const string input="general-control:";
        const string preview="general-preview:";
        if(control.StartsWith(input,StringComparison.Ordinal))return control[input.Length..];
        if(control.StartsWith(preview,StringComparison.Ordinal))return control[preview.Length..];
        return null;
    }

    private static bool IsMayDockDisplayClearance(SettingsSearchItem item)=>
        item.Category=="MayDock"&&item.Section is "MayDock" or ""&&
        item.Control is "Keep clear of Windows taskbar" or nameof(Settings.MayDockRespectTaskbar);

    private SettingsSearchItem ResolveWindowsIntegrationRoute(SettingsSearchItem item)
    {
        if(Draft.MayDockIndependentDisplays&&IsMayDockDisplayClearance(item))
            return item with {Section="MayDock",Control="Keep clear of Windows taskbar"};
        if(item.Category=="Application"&&item.Section=="Windows integration")
        {
            var destination=WindowsIntegrationTarget(WindowsIntegrationOptionId(item.Control)??item.Control);
            return item.Control.StartsWith("general-preview:",StringComparison.Ordinal)&&destination.Control.Length>0
                ?destination with {Control=item.Control}:destination;
        }
        string? option=(item.Category,item.Section,item.Control) switch
        {
            ("MayDock",WindowsTaskbarSection,"Windows taskbar shortcut modifiers" or "WindowsTaskbarHotkeyModifiers")=>"windowsTaskbarModifiers",
            ("MayDock",WindowsTaskbarSection,"Windows taskbar shortcut key" or "WindowsTaskbarHotkeyKey")=>"windowsTaskbarKey",
            ("MayDock",WindowsTaskbarSection,"Hide / show Windows taskbars")=>"windowsTaskbarToggle",
            ("MayDock",WindowsTaskbarSection,"Restore Windows taskbars")=>"windowsTaskbarRestore",
            ("MayDock",WindowsTaskbarSection,_)=>"windowsTaskbars",
            ("MayDock",_,"Keep clear of Windows taskbar" or "MayDockRespectTaskbar")=>"dockTaskbar",
            ("StartMenu",_,"Win opens MayBi Start" or "StartMenuWinKey")=>"winStart",
            ("Audio",_,"Use MayBi for standard volume keys" or "ReplaceSystemVolumeKeys")=>"volumeKeys",
            _=>null
        };
        return option!=null?WindowsIntegrationTarget(option):item;
    }
}
