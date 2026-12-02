using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private IReadOnlyDictionary<string,Control> CreateGeneralDiagnostics()
    {
        var preview=new TextBox
        {
            IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=180,MaxHeight=270
        };
        UI.LocalizedName(preview,"Private diagnostics report preview");
        string Report()
        {
            if(preview.Text.Length==0)preview.Text=PrivateDiagnostics.CreateReport(app.Store);
            return preview.Text;
        }
        preview.IsVisibleChanged+=(_,_)=> { if(preview.IsVisible)Report(); };
        var refresh=GeneralAction("Refresh diagnostics preview","Refresh report",()=>
        {
            preview.Text=PrivateDiagnostics.CreateReport(app.Store);
            SetSaveFeedback("Diagnostics preview refreshed.");
        });
        var copy=GeneralAction("Copy diagnostics report","Copy",()=>
        {
            try
            {
                Clipboard.SetText(Report());
                SetSaveFeedback("Diagnostics report copied.");
            }
            catch(Exception ex)
            {
                PrivateDiagnostics.Record(DiagnosticStage.DiagnosticsCopy,PrivateDiagnostics.Classify(ex));
                SetSaveFeedback("Could not copy the report. Try again.");
            }
        });
        var export=GeneralAction("Export diagnostics report","Save JSON",()=>
        {
            try
            {
                var dialog=new SaveFileDialog
                {
                    Title=Localization.Text("Export diagnostics report"),
                    Filter=Localization.Text("JSON report (*.json)|*.json"),DefaultExt=".json",AddExtension=true,
                    FileName="MayBi-diagnostics.json",OverwritePrompt=true,CheckPathExists=true
                };
                if(dialog.ShowDialog(this)!=true)return;
                using(var stream=new FileStream(dialog.FileName,FileMode.Create,FileAccess.Write,FileShare.None))
                {
                    var bytes=new UTF8Encoding(false).GetBytes(Report());
                    stream.Write(bytes,0,bytes.Length);stream.Flush(true);
                }
                SetSaveFeedback("Diagnostics report exported.");
            }
            catch(Exception ex)
            {
                PrivateDiagnostics.Record(DiagnosticStage.DiagnosticsExport,PrivateDiagnostics.Classify(ex));
                SetSaveFeedback("Could not export the report. Try another location.");
            }
        });
        return new Dictionary<string,Control>
        {
            ["report"]=preview,["refresh"]=refresh,["copy"]=copy,["export"]=export
        };
    }
}
