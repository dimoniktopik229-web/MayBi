using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.Wave;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly GeneralGroup[] NotificationGroups =
    [
        new("Notifications","Delivery and events","Where alerts appear and which events create them.","bell","delivery",
        [
            new("delivery","Notification delivery","Show alerts in the island, Windows, both, or without pop-ups.","route"),
            new("timer","Timer finished","Alerts you when the countdown reaches zero.","timer"),
            new("focus","Focus finished","Alerts you at the end of a focus session.","focus"),
            new("downloaded","Downloads ready","Alerts you when new files are ready in the watched folder.","download"),
            new("updates","Update available","Controls alerts in builds with update support.","update"),
            new("failures","Important app failures","Alerts you when a MayBi action fails.","caution"),
            new("test","Test notification","Sends a test to the island, or to Windows if the island is hidden manually.","send"),
            new("center","Notification center","Shows recent alerts in MayBi.","inbox")
        ]),
        new("Notification presentation","Island notification banner","How a notification appears and how long it stays visible.","island","presentation",
        [
            new("animation","Notification animation","Chooses the motion when the banner appears.","motion"),
            new("lifetime","Notification display time","Sets how long the indicator stays visible. Interacting with the banner keeps it open.","time"),
            new("replay","Island notification example","Plays the selected transition and shows an expanded example.","sample")
        ]),
        new("Quiet hours and snooze","Quiet hours and snooze","Scheduled silence and a pause of 15, 30 or 60 minutes.","moon","quiet",
        [
            new("quiet","Scheduled quiet hours","Silences MayBi pop-ups and completion sounds.","moon"),
            new("quietStart","Quiet hours start","Uses the local Windows time.","sunset"),
            new("quietEnd","Quiet hours end","Regular delivery is available again at this time.","sunrise"),
            new("snoozed","Pause notifications","Temporarily silences alerts while Timer and Focus continue.","pause"),
            new("resume","Resume notifications","Ends the manual pause. Scheduled quiet hours still apply.","play")
        ]),
        new("Completion sound","Timer and Focus sound","Completion sound, volume and your own WAV file.","tone","sound",
        [
            new("sound","Completion tone","Use a built-in tone, your own WAV file, or silence.","sound"),
            new("volume","Completion volume","Sets the volume of the Timer and Focus completion sound.","volume"),
            new("wav","Custom WAV file","Choose a WAV up to 15 seconds and under 10 MB. Its path is stored locally.","fileAudio"),
            new("soundTest","Listen to completion sound","Plays the chosen sound through the current Windows output.","tone")
        ]),
        new("Other apps","Other apps","Which Windows alerts to read, how to show them and when to merge them.","apps","external",
        [
            new("external","Notifications from other apps","Adds available Windows alerts to the MayBi notification center.","apps"),
            new("permission","Windows notification access","Shows where to allow notification access in Windows.","unlock"),
            new("externalPopup","Pop up on the island","Adds a banner alongside the entry in the MayBi center.","island"),
            new("externalText","Message text in the banner","Turn off to show the source without its message text.","mask"),
            new("externalQuiet","External alerts during quiet hours","Lets alerts from other apps appear in the island during quiet hours.","moonBell"),
            new("merge","Merge identical external alerts","Groups identical alerts within 5 or 15 minutes.","merge"),
            new("apps","Apps in the notification center","Choose which sources are allowed in MayBi.","rule")
        ]),
        new("Downloads","Completed downloads","Watch a folder for new files and choose its path.","package","downloads",
        [
            new("watch","Watch for completed downloads","Checks new files in the selected folder. Subfolders and existing files are ignored.","watch"),
            new("folder","Download folder","Choose the Windows Downloads folder or another folder.","folder"),
            new("defaultFolder","Restore Windows Downloads","Uses the system folder, including a relocated folder.","stock")
        ]),
        new("Progress on the island","Progress on the island","A thin progress line on the closed island and a list of transfers on hover.","download","downloads",
        [
            new("progressSteam","Steam downloads and updates","Reads Steam's own download state. No Steam account access is needed.","package"),
            new("progressBrowser","Browser downloads","Unfinished files in the downloads folder from Chrome, Edge, Firefox and Opera.","download"),
            new("progressCopy","Copying and moving in Explorer","Reads the Windows copy window: progress, speed and time left.","folder")
        ])
    ];

    private bool notificationReplayRequested;

    private void NotificationCards()
    {
        var s=Draft;
        var controls=new Dictionary<string,FrameworkElement>
        {
            ["delivery"]=IllustratedChoice([("Both","Island and Windows"),("Notch","Island only"),("Windows","Windows only"),("Off","No notification pop-ups")],
                s.NotificationDelivery,value=>s.NotificationDelivery=value),
            ["timer"]=GeneralSwitch(s.NotifyTimer,value=>s.NotifyTimer=value),
            ["focus"]=GeneralSwitch(s.NotifyFocus,value=>s.NotifyFocus=value),
            ["downloaded"]=GeneralSwitch(s.NotifyDownloads,value=>s.NotifyDownloads=value),
            ["updates"]=GeneralSwitch(s.NotifyUpdates,value=>s.NotifyUpdates=value),
            ["failures"]=GeneralSwitch(s.NotifyFailures,value=>s.NotifyFailures=value),
            ["test"]=GeneralAction("Send test notification","Send test alert",SendSettingsTestNotification),
            ["center"]=GeneralAction("Open notification center","Open center",app.OpenNotifications),
            ["animation"]=IllustratedChoice([("Lift","Lift up"),("Fade","Fade in"),("Soft scale","Gentle scale")],
                s.NotificationAnimation,value=>s.NotificationAnimation=value),
            ["lifetime"]=IllustratedSlider(s.NotificationSeconds,4,30,"s",value=>s.NotificationSeconds=value),
            ["replay"]=GeneralAction("Island notification example","Play example",ShowNotificationReplay),
            ["progressSteam"]=GeneralSwitch(s.ProgressSteam,value=>s.ProgressSteam=value),
            ["progressBrowser"]=GeneralSwitch(s.ProgressBrowser,value=>s.ProgressBrowser=value),
            ["progressCopy"]=GeneralSwitch(s.ProgressCopy,value=>s.ProgressCopy=value)
        };
        AppearanceOptions.Decorate((ComboBox)controls["animation"],"notification-transition",s,["Lift","Fade","Soft scale"]);
        var supplements=new Dictionary<string,FrameworkElement>
        {
            ["replay"]=GeneralAction("Show on the island","Show on the island",ShowPreviewOnIsland)
        };

        AddNotificationQuietEditors(s,controls,supplements);
        AddNotificationSoundEditors(s,controls,supplements);
        AddNotificationExternalEditors(s,controls,supplements);
        AddNotificationDownloadEditors(s,controls,supplements);
        BuildIllustratedSettings(NotificationGroups,controls,BuildNotificationSettingPreview,supplements);
    }

    private void SendSettingsTestNotification()
    {
        if(!app.DiagnosticMode)
        {
            app.SendTestNotification();
            return;
        }
        app.Notifications.Post(app.Settings,new("test",Localization.Text("Test notification"),
            Localization.Text("This is how alerts appear on your dock. Click it, or let it fold away on its own."),null,"MayBi"),
            false,_=>{},DateTimeOffset.UtcNow);
    }

    private void ShowNotificationReplay()
    {
        notificationReplayRequested=true;
        ShowIllustratedPreview("replay");
    }

    private void ShowPreviewOnIsland()
    {
        if(app.DiagnosticMode)
        {
            ShowNotificationReplay();
            return;
        }
        app.Notifications.Post(new Settings{NotificationDelivery="Notch"},
            new("preview",Localization.Text("A little update, right here"),Localization.Text("This is a preview. Your files and running sessions stay as they are.")),
            false,_=>{},DateTimeOffset.UtcNow);
        app.OpenNotifications();
    }

    private static TextBlock NotificationStatus()
    {
        var text=UI.Text("",11,SettingsTheme.Quiet);
        Accessibility.Live(text);
        return text;
    }

    private void RefreshOpenNotificationPreview()
    {
        if(illustratedPreviewId is string id)illustratedPreview?.Invoke(id,false);
    }

    private void AddNotificationQuietEditors(Settings s,Dictionary<string,FrameworkElement> controls,Dictionary<string,FrameworkElement> supplements)
    {
        var hours=Enumerable.Range(0,24).Select(hour=>(hour,hour.ToString("00",CultureInfo.InvariantCulture)+":00")).ToArray();
        controls["quiet"]=GeneralSwitch(s.QuietHours,value=>s.QuietHours=value);
        controls["quietStart"]=IllustratedChoice(hours,s.QuietStart,value=>s.QuietStart=value);
        controls["quietEnd"]=IllustratedChoice(hours,s.QuietEnd,value=>s.QuietEnd=value);

        var pause=new ComboBox{SelectedValuePath=nameof(ComboBoxItem.Tag)};
        foreach(var (minutes,caption) in new (int,string)[]{(0,"No pause"),(15,"15 minutes"),(30,"30 minutes"),(60,"60 minutes")})
            pause.Items.Add(new ComboBoxItem{Tag=minutes,Content=Localization.Text(caption)});
        var activePause=new ComboBoxItem{Tag=-1,Content=Localization.Text("Current pause"),IsEnabled=false};
        pause.Items.Add(activePause);
        bool syncingSelection=false;

        var status=NotificationStatus();
        var expiry=new DispatcherTimer(DispatcherPriority.Background);
        void UpdateStatus()
        {
            expiry.Stop();
            var remaining=s.NotificationsSnoozedUntil.GetValueOrDefault()-DateTimeOffset.UtcNow;
            bool paused=remaining>TimeSpan.Zero;
            Accessibility.Announce(status,paused
                ?Localization.Format("Notifications paused until {0}.",s.NotificationsSnoozedUntil.GetValueOrDefault().ToLocalTime().ToString("HH:mm",CultureInfo.InvariantCulture))
                :Localization.Text("Notifications are not snoozed."));
            if(!paused || pause.SelectedIndex<0)
            {
                syncingSelection=true;
                pause.SelectedValue=paused?-1:0;
                syncingSelection=false;
            }
            activePause.Visibility=paused&&Equals(pause.SelectedValue,-1)?Visibility.Visible:Visibility.Collapsed;
            if(paused && status.IsLoaded)
            {
                expiry.Interval=remaining>TimeSpan.FromHours(1)?TimeSpan.FromHours(1):remaining;
                expiry.Start();
            }
        }
        expiry.Tick+=(_,_)=>{UpdateStatus();RefreshOpenNotificationPreview();};
        status.Loaded+=(_,_)=>UpdateStatus();
        status.Unloaded+=(_,_)=>expiry.Stop();
        UpdateStatus();
        void SetPause(int minutes)
        {
            if(minutes==0 && s.NotificationsSnoozedUntil==null)return;
            s.NotificationsSnoozedUntil=minutes>0?DateTimeOffset.UtcNow.AddMinutes(minutes):null;
            UpdateStatus();
            Save();
        }

        pause.SelectionChanged+=(_,eventArgs) =>
        {
            if(syncingSelection)eventArgs.Handled=true;
            else if(pause.SelectedValue is int minutes && minutes>=0)SetPause(minutes);
        };
        controls["snoozed"]=pause;
        controls["resume"]=GeneralAction("Resume notifications","Resume alerts",()=>
        {
            SetPause(0);
            RefreshOpenNotificationPreview();
        });
        supplements["snoozed"]=status;
    }

    private void AddNotificationSoundEditors(Settings s,Dictionary<string,FrameworkElement> controls,Dictionary<string,FrameworkElement> supplements)
    {
        var sounds=IllustratedChoice([("Chime","Built-in chime"),("Bell","Built-in bell"),("Custom","Custom WAV"),("Off","No completion sound")],
            s.CountdownSound,value=>s.CountdownSound=value);
        var path=NotificationStatus();
        var feedback=NotificationStatus();
        void UpdatePath()=>Accessibility.Announce(path,s.CountdownSoundFile.Length==0
            ?Localization.Text("No custom sound chosen"):Path.GetFileName(s.CountdownSoundFile));
        UpdatePath();

        void ChooseWav()
        {
            string filename;
            if(app.DiagnosticMode)filename=@"C:\MayBi demo\Completion.wav";
            else
            {
                var dialog=new OpenFileDialog
                {
                    Title=Localization.Text("Choose a completion sound (up to 15 seconds)"),
                    Filter=Localization.Text("Wave audio files (*.wav)")+"|*.wav",
                    CheckFileExists=true
                };
                if(dialog.ShowDialog(this)!=true)return;
                filename=dialog.FileName;
                try
                {
                    var file=new FileInfo(filename);
                    if(!file.Extension.Equals(".wav",StringComparison.OrdinalIgnoreCase) || file.Length>=10*1024*1024)
                    {
                        Accessibility.Announce(path,Localization.Text("Choose a WAV file under 10 MB."));
                        return;
                    }
                    using var reader=new WaveFileReader(filename);
                    if(reader.TotalTime.TotalSeconds>15)
                    {
                        Accessibility.Announce(path,Localization.Text("Choose a sound no longer than 15 seconds."));
                        return;
                    }
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException)
                {
                    app.Store.Log(ex);
                    Accessibility.Announce(path,Localization.Text("The WAV file could not be read."));
                    return;
                }
            }
            s.CountdownSoundFile=filename;
            UpdatePath();
            if(s.CountdownSound=="Custom")Save();
            else sounds.SelectedValue="Custom";
            RefreshOpenNotificationPreview();
        }

        void Listen()
        {
            if(s.CountdownSound=="Off" || s.CountdownSoundVolume<=0)
            {
                Accessibility.Announce(feedback,Localization.Text("The completion sound is muted."));
                return;
            }
            if(app.DiagnosticMode)
            {
                Accessibility.Announce(feedback,Localization.Text("Sample sound selected."));
                return;
            }
            app.CountdownAudio.Play(s);
            Accessibility.Announce(feedback,app.CountdownAudio.LastError is string error
                ?Localization.Text(error):Localization.Text("Played through the current Windows output."));
        }

        controls["sound"]=sounds;
        controls["volume"]=IllustratedSlider(s.CountdownSoundVolume*100,0,100,"%",value=>s.CountdownSoundVolume=value/100);
        controls["wav"]=GeneralAction("Custom WAV file","Choose WAV file…",ChooseWav);
        controls["soundTest"]=GeneralAction("Listen to completion sound","Listen",Listen);
        supplements["wav"]=path;
        supplements["soundTest"]=feedback;
    }
}
