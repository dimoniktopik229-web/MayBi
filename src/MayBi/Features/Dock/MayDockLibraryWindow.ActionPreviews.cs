using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    private void AddLibraryActionExample(Panel parent,FrameworkElement control,string caption)
    {
        if(control is Button button)
        {
            control.Width=double.NaN;
            control.HorizontalAlignment=HorizontalAlignment.Stretch;
            if(button.Content is TextBlock label)
            {
                label.MaxWidth=154;
                label.TextWrapping=TextWrapping.Wrap;
                label.TextAlignment=TextAlignment.Center;
            }
        }
        parent.Children.Add(SettingWithExample(control,LibraryActionExample(caption)));
    }

    private FrameworkElement LibraryActionExample(string caption)
    {
        FrameworkElement view;
        if(caption=="Add page widget")
        {
            var (width,height)=WidgetPresentation.PageSize("Mini");
            view=new UserControl
            {
                Focusable=false,IsTabStop=false,
                Content=WidgetPickerSample(new MayDockLibraryWidget{Kind="Clock",Width=width,Height=height},false,true)
            };
        }
        else
        {
            var sample=new LibrarySettingsSample((dc,frame)=>DrawLibraryAction(dc,frame,caption));
            librarySettingsSamples.Add(sample);
            view=sample;
        }
        view.Width=104;view.Height=48;view.IsHitTestVisible=false;
        AutomationProperties.SetAutomationId(view,"LibraryActionPreview"+caption.Replace(" ","",StringComparison.Ordinal));
        UI.Named(view,Localization.Format("{0} preview",Localization.Text(caption)));
        return view;
    }

    private void DrawLibraryAction(DrawingContext dc,Rect frame,string caption)
    {
        var surface=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#161F26");
        var ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#E2E9EA");
        var edge=new Pen(Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#758791"),.7);
        var mark=new Pen(Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#9FC4BA"),1.2);
        var first=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#739B91");
        var second=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#8C9CB0");
        var third=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#BFAC8B");
        dc.DrawRoundedRectangle(surface,edge,frame,6,6);
        dc.PushTransform(new TranslateTransform(frame.X+6,frame.Y+5));
        switch(caption)
        {
            case "Add folder or launch set":
            case "Application groups":
                Group(3,5);
                Group(49,5,true);
                break;
            case "Add section":
                Text("Aa",9,6,13);
                Line(edge,36,15,85,15);
                Apps(12,24,9,15);
                break;
            case "Add label":
                Apps(10,2,9,15);
                Text("Aa",10,18,12);
                break;
            case "Add separator":
                Apps(10,0,8,14);
                Line(mark,9,16,83,16);
                Apps(10,25,8,14);
                break;
            case "Add spacer":
                Apps(10,0,8,14);
                var dashed=new Pen(mark.Brush,.8){DashStyle=DashStyles.Dash};
                dc.DrawRoundedRectangle(null,dashed,new Rect(9,13,72,12),3,3);
                Apps(10,28,8,14);
                break;
            case "Manage library ribbon pins":
                dc.DrawRoundedRectangle(Fill,edge,new Rect(5,6,79,25),7,7);
                Apps(12,13,13,17);
                dc.DrawRoundedRectangle(null,mark,new Rect(10,11,17,17),3,3);
                Line(mark,45,10,45,26);
                break;
            case "Smart collections":
                Line(edge,18,7,75,7);
                Line(mark,8,17,21,17);
                Apps(31,12,11,16);
                Line(edge,18,30,75,30);
                break;
            case "Page icon and cover":
                Rect cover=new(12,3,68,32);
                dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(71,101,109),Color.FromRgb(34,51,65),18),edge,cover,4,4);
                Line(mark,19,24,33,12);Line(mark,33,12,45,21);Line(mark,45,21,65,8);
                Text("Aa",54,19,10);
                break;
            case "Show all application pages":
                Page(3,7,1,true);Page(33,7,2,true);Page(63,7,3,true);
                break;
            case "Application page name":
                dc.DrawRoundedRectangle(null,mark,new Rect(9,8,72,20),4,4);
                Text("Aa",16,11,12);
                Line(mark,33,12,33,23);
                break;
            case "New application page":
                Page(3,7,1,true);Page(33,7,2,true);
                dc.DrawRoundedRectangle(null,mark,new Rect(63,7,24,24),4,4);
                Line(mark,69,19,81,19);Line(mark,75,13,75,25);
                break;
            case "Remove empty page":
                Page(3,7,1,true);Page(33,7,2,true);Page(63,7,3,false);
                Line(mark,69,13,81,25);Line(mark,81,13,69,25);
                break;
            case "Apply layout preset":
            case "Use library layout on this page":
            case "Reset positions on this page":
            case "Align icons to grid":
            case "Undo layout change":
                bool undo=caption=="Undo layout change";
                App(6,12,8,first);App(20,8,8,second);App(14,24,8,third);
                Arrow(undo?53:35,19,undo?35:53,19);
                Apps(57,14,8,11);
                break;
            case "Sort applications":
                Text("C  A  B",8,4,11);
                string mode=app.Settings.MayDockLibrarySortMode=="Original"&&app.Settings.MayDockLibrarySortByCategory
                    ? "Category":app.Settings.MayDockLibrarySortMode;
                Text(mode switch{"NameAscending"=>"A  B  C","NameDescending"=>"C  B  A","Recent"=>"B  C  A","MostUsed"=>"B  A  C","Category"=>"A   B  C",_=>"C  A  B"},8,21,11);
                if(mode=="Category")
                {
                    Line(edge,8,34,18,34);
                    Line(edge,23,34,49,34);
                }
                Arrow(74,6,74,28);
                break;
            case "Page material":
                Rect material=new(15,4,62,30);
                var page=ArtworkPage;
                dc.DrawRoundedRectangle(first,null,new Rect(15,4,48,30),4,4);
                dc.DrawRoundedRectangle(PageMaterialBrush(page?.Material??"Inherit",page?.MaterialOpacity??55),edge,material,4,4);
                Apps(23,12,12,17);
                break;
            case "Library labels and artwork":
                Apps(12,5,15,23);
                Text("Aa",13,22,10);Text("Aa",36,22,10);Text("Aa",59,22,10);
                break;
            case "Import local icon set":
            case "Restore icons before import":
                App(12,9,19,first);
                Arrow(caption=="Import local icon set"?36:53,19,caption=="Import local icon set"?53:36,19);
                App(59,9,19,second);
                break;
            case "Use page icon size":
                App(11,12,12,first);
                Arrow(30,18,48,18);
                App(58,7,22,first);
                break;
            case "Remove from Mine":
                App(9,9,17,first);
                App(35,9,17,second);
                dc.DrawRoundedRectangle(null,edge,new Rect(61,9,17,17),4,4);
                Line(mark,65,13,74,22);Line(mark,74,13,65,22);
                break;
        }
        dc.Pop();

        void App(double x,double y,double size,Brush fill)
        {
            dc.DrawRoundedRectangle(fill,null,new Rect(x,y,size,size),size*.22,size*.22);
            var detail=new Pen(surface,.8);
            Line(detail,x+size*.26,y+size*.45,x+size*.74,y+size*.45);
        }
        void Apps(double x,double y,double size,double spacing)
        {
            App(x,y,size,first);App(x+spacing,y,size,second);App(x+spacing*2,y,size,third);
        }
        void Group(double x,double y,bool launchSet=false)
        {
            dc.DrawRoundedRectangle(Fill,edge,new Rect(x,y,36,26),5,5);
            if(launchSet)
            {
                Arrow(x+8,y+18,x+26,y+8);
                return;
            }
            App(x+7,y+4,8,first);App(x+21,y+4,8,second);
            App(x+7,y+14,8,third);App(x+21,y+14,8,first);
        }
        void Page(double x,double y,int number,bool filled)
        {
            dc.DrawRoundedRectangle(Fill,edge,new Rect(x,y,24,24),4,4);
            if(filled){Text(number.ToString(CultureInfo.InvariantCulture),x+8,y+4,11);Line(edge,x+5,y+18,x+19,y+18);}
        }
        void Line(Pen pen,double x1,double y1,double x2,double y2)=>dc.DrawLine(pen,new(x1,y1),new(x2,y2));
        void Arrow(double x1,double y1,double x2,double y2)
        {
            var end=new Point(x2,y2);
            var direction=new Vector(x2-x1,y2-y1);
            direction.Normalize();
            var wing=new Vector(-direction.Y,direction.X)*3;
            dc.DrawLine(mark,new Point(x1,y1),end);
            dc.DrawLine(mark,end,end-direction*5+wing);
            dc.DrawLine(mark,end,end-direction*5-wing);
        }
        void Text(string text,double x,double y,double size)
        {
            var formatted=new FormattedText(text,Localization.DisplayCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI Variable"),size,ink,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(formatted,new Point(x,y));
        }
    }
}
