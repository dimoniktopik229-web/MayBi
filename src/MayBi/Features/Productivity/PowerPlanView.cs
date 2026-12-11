using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace MayBi;
internal sealed record PowerPlan(Guid Id,string Name,bool Active)
{
    public override string ToString()=>Active?Localization.Format("{0} · active",Name):Name;
}
internal sealed class PowerPlanView : StackPanel
{
    private readonly ComboBox choices=new(){Margin=new(0,0,0,8)};
    private readonly TextBlock status=UI.Text(Localization.Text(""),12,UI.Muted);
    private readonly Button apply,refresh;
    private CancellationTokenSource? lifetime;
    internal PowerPlanView()
    {
        Children.Add(IslandPages.Header(Localization.Text("Power plan"),Localization.Text("Windows power schemes")));
        var label=new FrameworkElementFactory(typeof(TextBlock));label.SetBinding(TextBlock.TextProperty,new Binding());label.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        choices.ItemTemplate=new(){VisualTree=label};UI.LocalizedName(choices,"Available Windows power plans");Children.Add(choices);
        apply=UI.CaptionButton("Apply power plan",async()=>await Apply(),true);apply.Content=Localization.Text("Apply");apply.ToolTip=Localization.Text("Apply power plan");
        apply.SetResourceReference(Control.ForegroundProperty,"AccentText");
        refresh=IslandPages.IconAction("rotate-right","Refresh plans",async()=>await Refresh(),34);
        apply.HorizontalAlignment=HorizontalAlignment.Left;apply.Padding=new(12,5,12,5);apply.Margin=new(0,0,8,0);refresh.Margin=new(0);
        Children.Add(UI.Row(apply,refresh));
        status.Margin=new(0,8,0,0);Children.Add(status);
        Loaded+=async(_,_)=>{var previous=lifetime;lifetime=new();if(previous!=null){try{previous.Cancel();}catch(ObjectDisposedException){}previous.Dispose();}await Refresh();};Unloaded+=(_,_)=>{lifetime?.Cancel();};
    }
    internal static PowerPlan[] Parse(string text)
    {
        var plans=new List<PowerPlan>();
        foreach(string line in text.Split('\n'))
        {
            var match=Regex.Match(line,@"([0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12})\s+\((.*)\)\s*(\*)?",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
            if(match.Success && Guid.TryParse(match.Groups[1].Value,out var id))plans.Add(new(id,match.Groups[2].Value,match.Groups[3].Success));
        }
        return plans.ToArray();
    }
    private static async Task<string> Run(string argument,CancellationToken token)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(8));
        using var process=new Process{StartInfo=new(){FileName=System.IO.Path.Combine(Environment.SystemDirectory,"powercfg.exe"),Arguments=argument,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true}};
        process.Start();
        try
        {
            var output=process.StandardOutput.ReadToEndAsync(timeout.Token);var error=process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);string result=await output,detail=await error;
            if(process.ExitCode!=0)throw new InvalidOperationException(string.IsNullOrWhiteSpace(detail)?Localization.Text("Windows could not change this power plan."):detail.Trim());
            return result;
        }
        catch(OperationCanceledException){try{if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}throw;}
    }
    private void Busy(bool value){apply.IsEnabled=refresh.IsEnabled=choices.IsEnabled=!value;}
    private async Task Refresh()
    {
        if(lifetime==null)return;Busy(true);status.ToolTip=null;
        try
        {
            var plans=Parse(await Run("/list",lifetime.Token));if(lifetime.IsCancellationRequested)return;
            choices.ItemsSource=plans;choices.SelectedItem=Array.Find(plans,p=>p.Active);if(choices.SelectedIndex<0 && plans.Length>0)choices.SelectedIndex=0;
            status.Text=Localization.Text(plans.Length==0?"No selectable plans were returned by Windows.":plans.Length==1?"One plan available.":"Changes affect the whole PC.");
            status.ToolTip=plans.Length==1?Localization.Text("This PC exposes one power plan. Additional power modes may be managed by Windows or your manufacturer."):null;
        }
        catch(OperationCanceledException){if(!lifetime.IsCancellationRequested)status.Text=Localization.Text("Windows took too long to respond. Try Refresh.");}
        catch(Exception ex){if(!lifetime.IsCancellationRequested)status.Text=ex.Message;}
        finally{Busy(false);}
    }
    private async Task Apply()
    {
        if(lifetime==null || choices.SelectedItem is not PowerPlan selected)return;Busy(true);status.ToolTip=null;
        try{await Run("/setactive "+selected.Id.ToString("D"),lifetime.Token);if(lifetime.IsCancellationRequested)return;await Refresh();status.Text=Localization.Text("Applied · ")+selected.Name;status.ToolTip=null;}
        catch(OperationCanceledException){if(!lifetime.IsCancellationRequested)status.Text=Localization.Text("Change timed out. Refresh to check the active plan.");}
        catch(Exception ex){if(!lifetime.IsCancellationRequested)status.Text=Localization.Text("Not applied · ")+ex.Message;}
        finally{Busy(false);}
    }
}
