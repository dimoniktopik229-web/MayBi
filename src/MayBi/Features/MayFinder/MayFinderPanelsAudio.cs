using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using NAudio.CoreAudioApi;

namespace MayBi;
internal sealed partial class MayFinderPanels
{
    private sealed record Endpoint(string Id,string Name,double Level,bool Muted,bool Default=false,int Channels=0,double? Balance=null,string Icon="volume"){public override string ToString()=>Name;}
    internal static string EndpointIcon(int? formFactor,bool capture=false)=>formFactor switch{9=>"screen",3 or 5=>"headphones",4=>"mic",1=>"volume",_=>capture?"mic":"volume"};
    private string[]? audioPickerFixture;
    internal void SetAudioPickerFixture(string[]? names){if(!system.Diagnostics)throw new InvalidOperationException("Audio picker fixtures require isolated diagnostics.");audioPickerFixture=names;}
    private void Audio(Panel root,bool microphone)
    {
        var overview=new StackPanel();var outputs=new StackPanel();var applications=new StackPanel();var status=Text("Загрузка устройств…",10,true);
        if(microphone)LocalTabs(root,"Устройства",overview,outputs);else SegmentedTabs(root,("Обзор",overview,null),("Приложения",applications,null),("Выходы",outputs,null));
        var master=new StackPanel();var balance=new StackPanel();var meter=new StackPanel();overview.Children.Add(master);
        var picker=MayFinderDevicePicker.Create(microphone?"Input device":"Output device");picker.Margin=new(0,3,0,8);overview.Children.Add(Text(microphone?"Устройство ввода":"Выход по умолчанию",10,true));overview.Children.Add(picker);
        var details=new StackPanel();overview.Children.Add(balance);overview.Children.Add(details);overview.Children.Add(meter);root.Children.Add(status);Endpoint[] endpoints=[];bool initializing=true;int selectedRequest=0;
        Endpoint[] Read()
        {
            if(system.Diagnostics)return audioPickerFixture?.Select((name,index)=>new Endpoint("fixture-"+index,name,.65,false,index==0,2,50,microphone?"mic":"volume")).ToArray()??[new("fixture",microphone?"Студийный микрофон":"Динамики",.65,false,true,2,50,microphone?"mic":"volume"),new("fixture-2",microphone?"Микрофон гарнитуры":"Наушники",.45,false,false,2,50,microphone?"mic":"headphones")];
            using var enumerator=new MMDeviceEnumerator();string? defaultId=null;try{using var current=enumerator.GetDefaultAudioEndpoint(microphone?DataFlow.Capture:DataFlow.Render,Role.Multimedia);defaultId=current.ID;}catch{}
            return enumerator.EnumerateAudioEndPoints(microphone?DataFlow.Capture:DataFlow.Render,DeviceState.Active).Select(device=>
            {
                using(device)
                {
                    var volume=device.AudioEndpointVolume;int channels=0;double? position=null;
                    try{channels=volume.Channels.Count;if(channels>=2)position=MayFinderAudioConfiguration.BalancePosition(volume.Channels[0].VolumeLevelScalar,volume.Channels[1].VolumeLevelScalar);}catch{}
                    int? formFactor=null;try{formFactor=Convert.ToInt32(device.Properties[PropertyKeys.PKEY_AudioEndpoint_FormFactor].Value);}catch{}
                    return new Endpoint(device.ID,device.FriendlyName,volume.MasterVolumeLevelScalar,volume.Mute,device.ID==defaultId,channels,position,EndpointIcon(formFactor,microphone));
                }
            }).ToArray();
        }
        bool Write(Endpoint endpoint,Action<MMDevice> action)
        {
            if(system.Diagnostics){status.Text="Диагностика: изменения отключены";return false;}
            try{using var enumerator=new MMDeviceEnumerator();using var device=enumerator.GetDevice(endpoint.Id);system.Write(()=>action(device));status.Text="Изменение применено";return true;}catch(Exception error){status.Text="Не удалось изменить: "+error.Message;return false;}
        }
        void Remember(Endpoint changed)=>endpoints=endpoints.Select(item=>item.Id==changed.Id?changed:item).ToArray();
        void Default(Endpoint endpoint)
        {
            if(system.Diagnostics){status.Text="Диагностика: изменения отключены";return;}
            try{system.Write(()=>AudioOutputPolicy.SetDefault(endpoint.Id));endpoints=endpoints.Select(item=>item with{Default=item.Id==endpoint.Id}).ToArray();initializing=true;picker.ItemsSource=endpoints;picker.SelectedItem=endpoints.First(item=>item.Id==endpoint.Id);initializing=false;status.Text="Устройство выбрано для всех ролей Windows";RenderOutputs();}
            catch(Exception error)
            {
                var knownDefault=endpoints.FirstOrDefault(item=>item.Default);
                try{var actual=Read();if(actual.Length>0){endpoints=actual;knownDefault=actual.FirstOrDefault(item=>item.Default)??knownDefault;}}catch{}
                initializing=true;try{picker.ItemsSource=endpoints;picker.SelectedItem=knownDefault==null?null:endpoints.FirstOrDefault(item=>item.Id==knownDefault.Id);if(picker.SelectedItem==null){master.Children.Clear();balance.Children.Clear();details.Children.Clear();meter.Children.Clear();}RenderOutputs();}finally{initializing=false;}
                status.Text="Windows не изменила устройство: "+error.Message;
            }
        }
        void RenderOutputs()
        {
            outputs.Children.Clear();foreach(var endpoint in endpoints)
            {
                var saved=endpoint;outputs.Children.Add(DeviceRow(endpoint.Icon,endpoint.Name,endpoint.Default?"По умолчанию":"Сделать основным",endpoint.Default,_=>{initializing=true;picker.SelectedItem=endpoint;initializing=false;Default(saved);}));
            }
            if(endpoints.Length==0)outputs.Children.Add(Text("Активных устройств нет",11,true));
        }
        void Selected(Endpoint endpoint)
        {
            endpoint=endpoints.FirstOrDefault(item=>item.Id==endpoint.Id)??endpoint;
            StopMeter();master.Children.Clear();balance.Children.Clear();details.Children.Clear();meter.Children.Clear();int request=++selectedRequest;
            var volumeBody=new StackPanel();var header=new Grid();header.ColumnDefinitions.Add(new());header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var caption=Text(microphone?"Уровень микрофона":"Общая громкость",12);caption.Margin=new(0,0,0,5);header.Children.Add(caption);var value=Text("",11,true);value.Margin=new(0);Grid.SetColumn(value,1);header.Children.Add(value);volumeBody.Children.Add(header);
            Slider? volumeSlider=null;volumeSlider=ControlSlider(endpoint.Level*100,level=>{if(Write(endpoint,device=>device.AudioEndpointVolume.MasterVolumeLevelScalar=(float)(level/100))){endpoint=endpoint with{Level=level/100};Remember(endpoint);}else if(volumeSlider!=null)volumeSlider.Value=endpoint.Level*100;},value);UI.Named(volumeSlider,microphone?"Уровень микрофона":"Общая громкость");volumeBody.Children.Add(volumeSlider);master.Children.Add(Card(volumeBody));
            CheckBox? mute=null;mute=CompactToggle("Без звука",endpoint.Muted,muted=>{if(Write(endpoint,device=>device.AudioEndpointVolume.Mute=muted)){endpoint=endpoint with{Muted=muted};Remember(endpoint);}else if(mute!=null)mute.IsChecked=endpoint.Muted;});master.Children.Add(ToggleLine("Без звука",mute));
            if(microphone)meter.Children.Add(BorderedAction("check","Использовать по умолчанию",()=>Default(endpoint)));
            if(endpoint.Balance is double initial)
            {
                var body=new StackPanel();var heading=new Grid();heading.ColumnDefinitions.Add(new());heading.ColumnDefinitions.Add(new(){Width=GridLength.Auto});heading.Children.Add(Text("Баланс · слева / справа",11));var percent=Text("",10,true);Grid.SetColumn(percent,1);heading.Children.Add(percent);body.Children.Add(heading);
                Slider? slider=null;
                void WriteBalance(double position)
                {
                    if(Write(endpoint,device=>{var channels=device.AudioEndpointVolume.Channels;if(channels.Count<2)throw new InvalidOperationException("Устройство больше не предоставляет два канала.");var levels=MayFinderAudioConfiguration.BalanceLevels(Math.Max(channels[0].VolumeLevelScalar,channels[1].VolumeLevelScalar),position);channels[0].VolumeLevelScalar=levels.Left;channels[1].VolumeLevelScalar=levels.Right;})){endpoint=endpoint with{Balance=position};Remember(endpoint);}
                    else if(slider!=null)slider.Value=endpoint.Balance??50;
                }
                slider=ControlSlider(initial,WriteBalance,percent);UI.Named(slider,"Баланс левого и правого каналов");body.Children.Add(slider);var labels=new Grid();labels.ColumnDefinitions.Add(new());labels.ColumnDefinitions.Add(new(){Width=GridLength.Auto});labels.ColumnDefinitions.Add(new());labels.Children.Add(Text("Л",10,true));var center=UI.CaptionButton("Center",()=>{slider.Value=50;WriteBalance(50);});center.Content=Localization.Text("Center");center.Background=Brushes.Transparent;center.Margin=new(0);center.Padding=new(3);center.MinHeight=20;Grid.SetColumn(center,1);labels.Children.Add(center);var right=Text("П",10,true);right.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(right,2);labels.Children.Add(right);body.Children.Add(labels);balance.Children.Add(Card(body));
            }
            else balance.Children.Add(Text(endpoint.Channels==1?"Один канал · баланс недоступен":"Устройство не предоставляет регулировку баланса",11,true));
            details.Children.Add(Text("Чтение формата устройства…",11,true));
            Run(()=>Task.Run(()=>MayFinderAudioConfiguration.Read(endpoint.Id,microphone,system.Diagnostics)),configuration=>
            {
                if(request!=selectedRequest)return;details.Children.Clear();var format=new StackPanel();Add(format,Text(configuration.Format,11,true),Text("Изменение системного формата в MayBi пока недоступно.",11,true));details.Children.Add(MayFinderDisclosure.Create("Формат общего микшера",format));
                var extra=new StackPanel();
                if(microphone)Add(extra,Text(configuration.Access,11,true),Text("MayBi показывает своё разрешение. Управление общим доступом и разрешениями других приложений здесь недоступно.",11,true));
                else Add(extra,Text(configuration.Spatial,11,true),Text("Смена пространственного формата разрешена его поставщику. MayBi не может переключать Windows Sonic, Dolby или DTS.",11,true));
                details.Children.Add(MayFinderDisclosure.Create(microphone?"Доступ к микрофону":"Пространственный звук",extra));
            },status);
            if(microphone)MicrophoneMeter(meter,endpoint,status);
        }
        picker.SelectionChanged+=(_,_)=>{if(picker.SelectedItem is not Endpoint endpoint)return;Selected(endpoint);if(!initializing&&!endpoint.Default)Default(endpoint);};
        void Refresh()=>Run(()=>Task.Run(Read),items=>{endpoints=items;initializing=true;picker.ItemsSource=items;picker.SelectedItem=items.FirstOrDefault(item=>item.Default)??items.FirstOrDefault();initializing=false;RenderOutputs();if(items.Length==0){++selectedRequest;StopMeter();master.Children.Clear();balance.Children.Clear();details.Children.Clear();meter.Children.Clear();}status.Text=items.Length==0?"Активных устройств нет":"Уровень устройства · 0–100%";},status);
        Refresh();
        if(!microphone)ApplicationMixer(applications,status);
        root.Children.Add(IconRow("reset","Обновить устройства",null,Refresh));
    }
    private void ApplicationMixer(Panel panel,TextBlock status)
    {
        var rows=new StackPanel();panel.Children.Add(rows);MixerSnapshot? last=null;
        void Refresh()=>Run(()=>Task.Run(()=>system.Diagnostics?new MixerSnapshot([],new[]{new MixerItem(new(MixerScope.Apps,"fixture","music"),"Музыка","Динамики",.6,false),new MixerItem(new(MixerScope.Apps,"fixture","system"),"System sounds","Динамики",.65,false)},[]):new AudioMixer().Snapshot()),snapshot=>
        {
            last=snapshot;rows.Children.Clear();foreach(var item in snapshot.Apps)
            {
                var body=new StackPanel();var heading=new Grid();heading.ColumnDefinitions.Add(new());heading.ColumnDefinitions.Add(new(){Width=GridLength.Auto});heading.ColumnDefinitions.Add(new(){Width=new GridLength(27)});
                var name=Text(item.Name=="System sounds"?Localization.Text("System sounds"):item.Name,11);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;heading.Children.Add(name);var value=Text("",10,true);Grid.SetColumn(value,1);heading.Children.Add(value);bool muted=item.Muted;
                var mute=UI.CaptionButton("Mute",()=>{});mute.Width=25;mute.Height=25;mute.MinHeight=0;mute.Padding=new(5);mute.Margin=new(2,0,0,0);mute.Background=Brushes.Transparent;mute.Content=Symbol(muted?"muted":"volume",14);Grid.SetColumn(mute,2);heading.Children.Add(mute);
                mute.Click+=(_,_)=>{if(system.Diagnostics){status.Text="Диагностика: изменения отключены";return;}string? error=null;system.Write(()=>error=new AudioMixer().Set(item.Target,null,!muted));status.Text=error??"Звук приложения изменён";if(error==null){muted=!muted;mute.Content=Symbol(muted?"muted":"volume",14);}};body.Children.Add(heading);
                var slider=ControlSlider(item.Volume*100,level=>{if(system.Diagnostics){status.Text="Диагностика: изменения отключены";return;}string? error=null;system.Write(()=>error=new AudioMixer().Set(item.Target,level/100,null));status.Text=error??"Громкость приложения изменена";},value);UI.Named(slider,"Громкость приложения · "+item.Name);body.Children.Add(slider);rows.Children.Add(Card(body));
            }
            if(snapshot.Apps.Count==0)rows.Children.Add(Text("Нет активных звуковых сеансов",11,true));if(snapshot.Errors.Count>0)status.Text=string.Join(" · ",snapshot.Errors);
        },status);
        panel.Children.Add(IconRow("reset","Сбросить микшер",null,()=>
        {
            if(system.Diagnostics){status.Text="Диагностика: изменения отключены";return;}if(last==null)return;int changed=0;var errors=new System.Collections.Generic.List<string>();
            foreach(var item in last.Apps.DistinctBy(item=>item.Target)){string? error=null;system.Write(()=>error=new AudioMixer().Set(item.Target,1,false));if(error==null)changed++;else errors.Add(error);}status.Text=errors.Count>0?string.Join(" · ",errors):"Громкость сброшена · "+changed+" сеансов";Refresh();
        }));panel.Children.Add(IconRow("reset","Обновить микшер",null,Refresh));Refresh();
    }
    private void MicrophoneMeter(Panel panel,Endpoint endpoint,TextBlock status)
    {
        var meter=new ProgressBar{Minimum=0,Maximum=100,Height=7,Margin=new(0,6,0,6)};var meterStatus=Text("Проверка уровня не запущена",10,true);
        meter.Resources["MayFinderMeterTrack"]=Accessibility.HighContrast?SystemColors.ControlBrush:MayFinderAppearance.Tile;meter.Resources["MayFinderMeterFill"]=MayFinderAppearance.Ink;
        meter.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ProgressBar">
          <Border x:Name="PART_Track" Height="6" CornerRadius="3" Background="{DynamicResource MayFinderMeterTrack}"><Border x:Name="PART_Indicator" Height="6" CornerRadius="3" HorizontalAlignment="Left" Background="{DynamicResource MayFinderMeterFill}"/></Border>
        </ControlTemplate>
        """);MayFinderAppearance.Preserve(meter);
        panel.Children.Add(BorderedAction("mic","Проверить уровень · 8 секунд",()=>
        {
            StopMeter();if(system.Diagnostics){meter.Value=42;meterStatus.Text="Пример уровня · диагностика";meterTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1500)};meterTimer.Tick+=(_,_)=>{StopMeter();meter.Value=0;meterStatus.Text="Проверка завершена";};meterTimer.Start();return;}
            try
            {
                using var enumerator=new MMDeviceEnumerator();meterDevice=enumerator.GetDevice(endpoint.Id);meterCapture=new NAudio.CoreAudioApi.WasapiCapture(meterDevice);meterCapture.DataAvailable+=(_,_)=>{};system.Write(()=>meterCapture.StartRecording());var end=DateTime.UtcNow.AddSeconds(8);meterTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
                meterTimer.Tick+=(_,_)=>{try{if(DateTime.UtcNow>=end){StopMeter();meter.Value=0;meterStatus.Text="Проверка завершена";return;}meter.Value=meterDevice!.AudioMeterInformation.MasterPeakValue*100;}catch(Exception error){StopMeter();meterStatus.Text=error.Message;}};meterTimer.Start();meterStatus.Text="Проверка уровня · звук не сохраняется";
            }
            catch(Exception error){StopMeter();meterStatus.Text=error.Message;}
        }));UI.Named(meter,"Уровень сигнала микрофона");panel.Children.Add(meter);panel.Children.Add(meterStatus);
    }
}
