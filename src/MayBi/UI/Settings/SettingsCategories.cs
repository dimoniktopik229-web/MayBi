using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;

internal sealed record SettingsCategory(string Id,string Title,string Group,string Description,string Terms,string[]? Sections=null);
public sealed partial class SettingsWindow
{
    private static readonly SettingsCategory[] SettingsCategories=
    {
        new("Home","Start here","App","Make MayBi work the way you want.","home start setup help beginner начните здесь"),
        new("Updates","Updates","App","Check for MayBi updates and read release notes.","update download release notes version обновления скачать изменения версия",["MayBi updates","What’s new"]),
        new("Application","Application","App","MayBi language, accessibility, startup and local data.","general общие startup update version install storage data reset backup mulai windows"),
        new(WindowsIntegrationCategory,"Windows integration","App","File Explorer, taskbars, Start, volume keys and default media apps.","windows integration explorer win+e start keyboard shell context taskbar tray volume media defaults интеграция замена проводник пуск контекстное меню панель задач трей громкость по умолчанию"),
        new(SettingsWindowAppearanceCategory,"Settings window","App","Customize the Settings window and compare its native material before applying.","settings window material mica acrylic appearance окно настроек оформление материал стекло",new[]{"Settings material"}),
        new("Notifications","Notifications","App","Events, delivery, sounds and quiet hours.","notifications notif pemberitahuan alert sound bunyi quiet hours downloads other apps claude telegram windows",new[]{"Notifications","Notification presentation","Quiet hours and snooze","Completion sound","Other apps","Progress on the island"}),
        new("Performance","Performance","App","MayBi effects and rendering compatibility.","performance rendering economy eco CPU GPU blur производительность экономный отрисовка"),
        new("Appearance","Look & colors","Island","Customize the island and MayBi glass.","appearance theme warna tampilan font shape glass contrast контраст жидкое стекло линза преломление lens refraction",new[]{"Theme","Glass lens","Shape","Island style","Color & material","Surface","Controls & outlines","Context menus","Typography","Text and navigation","Appearance packs"}),
        new(IslandPetCategory,"Island pet","Island","Choose a pet, adjust its reactions and preview its animations.","pet mascot character spark companion reaction animation питомец персонаж спарк реакции анимации",["Pet appearance"]),
        new("Ambience","Ambience","Island","Adjust the island glow and how it reacts to music.","ambient ambience light glow подсветка островка свет",new[]{"Ambient coverage","Ambient color","Ambient geometry","Ambient music"}),
        new("Motion","Motion & speed","Island","Adjust animation and choose a balance between smoothness and power.","animation animasi motion fps speed performance ram cpu hemat reduce",new[]{"Motion","Animation performance"}),
        new("Layout","Position & size","Island","Place the dock on a screen edge or move it freely.","position posisi pindah atas bawah kanan kiri monitor size resize ukuran"),
        new("Visibility","Show & hide","Island","Choose when the island, Start, MayFinder capsules and monitoring pins hide.","hide show tuck sembunyi tutup youtube fullscreen maximized hover preview cinema mode режим кино",new[]{"Automatic tucking","Cinema mode","Manual tuck shortcut","Hide or show the island","Automatic activity","Floating widget visibility"}),
        new("Controls","Controls","Island","Set mouse gestures, hover behavior and keyboard shortcuts.","mouse keyboard shortcut hotkey swipe scroll gesture klik tombol"),
        new("Content","Widgets & tools","Island","Turn widgets on or off, reorder them and configure focus sessions.","widget tools urutan notes task timer focus stopwatch pomodoro dim затемнение quick access context suggestions быстрый доступ контекст подсказки"),
        new("ModeFeatures","Profiles and local rules","Island","Configure profiles and local automation rules.","profiles rules automation work game rest профили правила автоматизация работа игры отдых",new[]{"Profiles and local rules"}),
        new("Audio","Music & sound","Island","Customize music controls, lyrics and the audio visualizer.","music spotify volume musik suara waveform spectrum lirik lyrics audio microphone audio profiles звуковые профили"),
        new("Clipboard","Clipboard","Island","Control whether copied text and images are saved on this device.","clipboard salin copy paste capture history riwayat gambar",new[]{"Clipboard history"}),
        new("Weather","Weather","Island","Choose your city and see the weather in Celsius or Fahrenheit.","weather cuaca kota city temperature suhu rain hujan"),
        new("System","Clock & system","Island","Choose the clock format and computer information shown in widgets.","clock jam tanggal date battery cpu ram network storage system"),
        new("StartMenu","MayBi Start","MayBi Start","Choose a corner, a screen and the character of your little launcher.","start menu corner drop launcher monitoring CPU RAM GPU network disk пуск капля угол мониторинг процессор память сеть диск",new[]{"MayBi Start","Start sections","Start position","Start search","Start monitoring","Search phrases"}),
        new(StartMenuAppearanceCategory,"Start appearance","MayBi Start","Customize the Start background, transparency and blur before applying.","start appearance background photo image opacity transparency saturation dim blur пуск внешний вид фон картинка изображение прозрачность насыщенность затемнение размытие",new[]{"Start background"}),
        new(StartPetCategory,"Start pet","MayBi Start","Choose the corner character and try its animations.","start pet mascot character spark wink animation пуск питомец персонаж подмигивание анимации",["Start mascot"]),
        new("Launch","Shortcuts","MayBi Start","Choose your favorite apps, folders and websites.","apps launch aplikasi shortcuts explorer"),
        new("MayDock","MayDock","Desktop","Manage your dock, pinned apps, and running apps.","maydock dock taskbar running pinned apps панель док приложения",new[]{"MayDock","Utility icons","Pinned items","Application library","Independent displays","Original Windows taskbars"}),
        new("MayStage","MayStage (Stage Manager)","Desktop","Choose window previews, grouping, visibility and privacy.","maystage stage manager preview windows grouping privacy постановщик группировка окна миниатюры конфиденциальность расстановка стиль карточек arrange",new[]{"Stage placement and visibility","Stage thumbnails","Always on top","Stage look","Window arranging","Stage groups","Independent displays","MayStage app rules"}),
        new("WidgetBuilder","Widgets","Desktop","Create, enable and arrange desktop widgets independently from the island.","custom widget builder desktop cpu ram gpu network clock виджеты рабочего стола конструктор мониторинг устройства",new[]{"Desktop widget starters","Desktop monitoring widgets","My widgets","Widget editor","Arrange on screens"}),
        new("MayFinder","MayFinder","Desktop","Configure the left capsule, edge pins, monitoring intervals and floating controls.","mayfinder glass dark light network CPU RAM GPU pins edge slot капсула слева закрепить край"),
        new("ActivityCapsules","Activity capsules","Desktop","Configure left capsule content and gestures, and choose which activities appear on the right.","activity carousel left right content click wheel record timer download transfer капсула слева справа карусель запись таймер загрузка передача"),
        new("CaptureTools","Screen and text","Desktop","Record the screen and recognize selected text.","record screen OCR запись экран текст распознавание"),
        new("DesktopTools","Desktop tools","Desktop","Manage workspaces, floating notes, audio ducking and phone transfers.","workspace note ducking phone рабочие пространства заметка телефон звук приглушение"),
        new("OrganizationTools","History and downloads","Desktop","Manage local activity, notifications and downloads.","history downloads notifications pc health activity история загрузки уведомления диагностика",new[]{"Local activity history","Saved notification history","Downloads and PC status"}),
        new("SmartWarnings","Smart warnings","Desktop","Choose thresholds for memory, free space and unresponsive apps.","warnings disk ram hung предупреждения диск память зависание"),
        new("Wallpapers","Wallpapers","Desktop","Manage your wallpaper library and playback preferences.","wallpaper background image video Steam Workshop engine desktop обои фон изображения видео рабочий стол"),
        new("Colors","Colors","Desktop","One palette for all of MayBi. Any part can still have its own colour.","color colors colour palette theme accent цвета цвет палитра тема акцент music song album cover track музыка песня обложка трек"),
        new("Effects","Effects","Desktop","Snow, rain or sakura petals over the wallpaper, under every window.","effects snow rain sakura petals particles weather soft windows wobbly jelly spring throw magnet drag эффекты снег дождь сакура лепестки частицы мягкие окна желе пружина бросок магнит перетаскивание"),
        new("Cursors","Cursors","Desktop","Mouse cursors in MayBi styles, applied as your Windows cursor scheme.","cursor cursors mouse pointer arrow trail neon click курсор курсоры мышь указатель стрелка шлейф хвост след неон щелчок"),
        new("FrameGlow","Frame glow","Desktop","A soft light along the top edge of the screen that flows around the island and the capsules.","frame glow edge top border ambient light ambilight neon outline island capsule aurora подсветка рамки рамка верхний край свечение эмбиент амбилайт неон обводка островок капсулы сияние"),
        new("Sounds","Sounds","Desktop","Short sounds for clicks, switches, notifications and the dock. Each one can be turned off.","sound sounds audio click tap switch toggle notification dock volume pack interface feedback звук звуки щелчок клик нажатие переключатель уведомление док громкость набор интерфейс"),
        new("Sandbox","Sandbox","Desktop","Make your own wallpapers from gradients, photos and shapes, with an effect on top.","sandbox playground create wallpaper gradient shapes песочница создать свои обои градиент фигуры"),
        new("AI","May Ai","Assistant","Connect an AI provider and manage companion preferences.","ai may ai naby hermes gemini live voice provider api key chat model token ии-помощник наби")
    };
    internal static SettingsCategory[] AuditCategories=>SettingsCategories;
    internal static string[] AuditSections(string id)=>CategorySections(id);
    internal static SettingsSearchItem[] AuditSearchIndex()=>BuildSettingsSearchIndex();
    private static SettingsCategory Category(string id)=>SettingsCategories.FirstOrDefault(c=>c.Id==id)??SettingsCategories[0];
    private static string CategoryTitle(string id)=>Localization.Text(Category(id).Title);
    private static string SettingsRoot(string id)=>id switch{"Visibility"=>"Controls","Clipboard"=>"Content",_=>id};
    private static string FriendlySection(string title)=>title switch
    {
        "Ambient coverage"=>"Where the light appears","Ambient color"=>"Light color","Ambient geometry"=>"How the light spreads","Ambient music"=>"Music and motion",
        "Shape"=>"Dock shape","Color & material"=>"Colors","Settings material"=>"Settings window","Surface"=>"Glass appearance","Controls & outlines"=>"Buttons & input fields","Typography"=>"Text weight","Text and navigation"=>"Panel dots","Animation performance"=>"Smoothness & power","Display"=>"Screen","Closed island"=>"Compact dock","Open panel"=>"Expanded dock","Enabled widgets & order"=>"Your widgets","Notch gestures"=>"Mouse actions","Global hotkey"=>"Open dock shortcut","Automatic activity"=>"Automatic previews","Clipboard history"=>"Clipboard capture","Completion sound"=>"Timer & focus sound",_=>title
    };
    private void FilterSettingsCategory(string id)
    {
        var definition=Category(id);
        var excluded=id switch{"Content"=>ShowAllSettings?new[]{"Clipboard history"}:Array.Empty<string>(),"Application"=>Category("Notifications").Sections!,"Controls"=>Category("Visibility").Sections!,_=>Array.Empty<string>()};
        foreach(var section in page.Children.OfType<Border>().Where(b=>b.Tag is string).ToArray())
        {
            string key=(string)section.Tag;
            if(definition.Sections is {} allowed && !allowed.Contains(key) || excluded.Contains(key))page.Children.Remove(section);
        }
        var ordered=CategorySections(id);
        var positions=page.Children.OfType<Border>().Where(section=>section.Tag is string key&&ordered.Contains(key))
            .Select(section=>page.Children.IndexOf(section)).ToArray();
        var sections=positions.Select(position=>(Border)page.Children[position])
            .OrderBy(section=>Array.IndexOf(ordered,(string)section.Tag)).ToArray();
        for(int index=0;index<positions.Length;index++)
        {
            int position=positions[index];var section=sections[index];
            if(ReferenceEquals(page.Children[position],section))continue;
            int source=page.Children.IndexOf(section);
            var displaced=page.Children[position];
            page.Children.RemoveAt(source);page.Children.RemoveAt(position);
            page.Children.Insert(position,section);page.Children.Insert(source,displaced);
        }
        if(definition.Sections!=null)foreach(var note in page.Children.OfType<TextBlock>().Skip(1).ToArray())page.Children.Remove(note);
        var retained=page.Children.OfType<Border>().Select(b=>b.Tag as string).ToHashSet();settingExamples.RemoveAll(scene=>!retained.Contains(scene.Section));
    }
    private void WeatherSettingsPage()
    {
        page.Children.Add(Section("Weather",new WeatherView(app,true,Draft,Save,(title,glyph,control,detail)=>
        {
            var heading=RowHeading(RowBadge(title,()=>Icons.Create(glyph,16,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White)),RowTitle(title),"");
            if(detail!=null){detail.Margin=new(0,3,0,0);((Panel)heading.Children[1]).Children.Add(detail);}
            return RowFrame(RowLayout(heading,control));
        })));
    }
}
