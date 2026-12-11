using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// "What’s new": release notes of recent versions. A line ending in {{Category}} gets a button that opens that Settings page.
public sealed partial class SettingsWindow
{
    private static readonly Regex releaseNoteTarget=new(@"\s*\{\{\s*([A-Za-z0-9_-]+)\s*\}\}\s*$",RegexOptions.Compiled,TimeSpan.FromMilliseconds(100));

    private FrameworkElement ReleaseHistoryView(MayBiReleaseFeed feed)
    {
        var list=new StackPanel();
        var installed=OfficialUpdates.InstalledVersion;
        var releases=feed.History.ToList();
        if(feed.Available is {} pending && releases.All(r=>r.Version!=pending.Version))
            releases.Insert(0,new(pending.Version,pending.Page,pending.Notes,null));
        if(releases.Count==0)
        {
            list.Children.Add(UI.Caption("Release notes will appear here when an update is available.",12,UI.Muted));
            return list;
        }
        foreach(var release in releases.Take(12))
        {
            bool isNew=release.Version>installed;bool isCurrent=release.Version==installed;
            var header=new DockPanel{Margin=new(0,0,0,6)};
            var title=UI.Heading(Localization.Format("MayBi {0}",release.Version.ToString(3)),14);title.FontWeight=FontWeights.SemiBold;
            header.Children.Add(title);
            if(isNew||isCurrent)
            {
                var badge=new Border{CornerRadius=new(8),Padding=new(8,1,8,2),Margin=new(10,0,0,0),VerticalAlignment=VerticalAlignment.Center,
                    Child=UI.Text(Localization.Text(isNew?"New version":"Installed"),11,isNew?Brushes.Black:UI.Muted)};
                if(isNew)badge.SetResourceReference(Border.BackgroundProperty,"Accent");else badge.SetResourceReference(Border.BackgroundProperty,"ControlFill");
                header.Children.Add(badge);
            }
            if(release.Published is {} date)
            {
                var when=UI.Text(date.ToLocalTime().ToString("d",System.Globalization.CultureInfo.CurrentCulture),11,UI.Muted);
                when.VerticalAlignment=VerticalAlignment.Center;when.Margin=new(10,0,0,0);header.Children.Add(when);
            }
            var body=new StackPanel();body.Children.Add(header);
            body.Children.Add(ReleaseNotesBody(release.Notes));
            var card=new Border{BorderThickness=new(1),CornerRadius=new(12),Padding=new(14,12,14,10),Margin=new(0,0,0,10),Child=body};
            card.SetResourceReference(Border.BackgroundProperty,"ControlFill");card.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");
            list.Children.Add(card);
        }
        return list;
    }

    private FrameworkElement ReleaseNotesBody(string notes)
    {
        var panel=new StackPanel();
        if(string.IsNullOrWhiteSpace(notes))
        {
            panel.Children.Add(UI.Caption("The publisher did not include release notes.",12,UI.Muted));
            return panel;
        }
        var chunk=new StringBuilder();
        void Flush()
        {
            if(chunk.Length==0)return;
            panel.Children.Add(AssistantMarkdown.Render(chunk.ToString()));chunk.Clear();
        }
        foreach(string raw in notes.Replace("\r","").Split('\n').Take(200))
        {
            var match=releaseNoteTarget.Match(raw);
            var category=match.Success?SettingsCategories.FirstOrDefault(c=>c.Id.Equals(match.Groups[1].Value,StringComparison.OrdinalIgnoreCase)):null;
            if(category==null){chunk.AppendLine(raw);continue;}
            Flush();
            var row=new DockPanel{Margin=new(0,1,0,1)};
            var go=UI.Button(Localization.Format("Go to {0}",Localization.Text(category.Title)),()=>OpenCategory(category.Id));
            go.Margin=new(12,0,0,0);go.Padding=new(10,2,10,3);go.VerticalAlignment=VerticalAlignment.Center;go.FontSize=11;
            DockPanel.SetDock(go,Dock.Right);row.Children.Add(go);
            row.Children.Add(AssistantMarkdown.Render(raw[..match.Index]));
            panel.Children.Add(row);
        }
        Flush();
        return panel;
    }
}
