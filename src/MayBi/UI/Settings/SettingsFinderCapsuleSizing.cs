using System;
using System.Windows;
using System.Windows.Controls;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private void FinderCapsuleSizingSettings()
    {
        var s=Draft;var body=new StackPanel();
        void Side(string title,bool left)
        {
            body.Children.Add(UI.Caption(title,14));
            double width=left?s.MayFinderLeftCapsuleWidth:s.MayFinderRightCapsuleWidth,height=left?s.MayFinderLeftCapsuleHeight:s.MayFinderRightCapsuleHeight;
            double defaultWidth=left?Math.Round(MayFinderCapsuleSizing.Left(new Settings(),MayFinderSlotSettings.ActiveSource(s)).Width):168;
            var custom=new StackPanel{IsEnabled=width>0||height>0};
            AddSlider(custom,left?"Left capsule width":"Right capsule width",width>0?width:defaultWidth,left?108:140,left?360:400,v=>{width=v;if(left)s.MayFinderLeftCapsuleWidth=v;else s.MayFinderRightCapsuleWidth=v;}," px",2);
            AddSlider(custom,left?"Left capsule height":"Right capsule height",height>0?height:38,32,72,v=>{height=v;if(left)s.MayFinderLeftCapsuleHeight=v;else s.MayFinderRightCapsuleHeight=v;}," px",2);
            body.Children.Add(Check(left?"Default left capsule size":"Default right capsule size",!custom.IsEnabled,value=>
            {
                custom.IsEnabled=!value;
                if(left){s.MayFinderLeftCapsuleWidth=value?0:width>0?width:defaultWidth;s.MayFinderLeftCapsuleHeight=value?0:height>0?height:38;}
                else{s.MayFinderRightCapsuleWidth=value?0:width>0?width:defaultWidth;s.MayFinderRightCapsuleHeight=value?0:height>0?height:38;}
            }));body.Children.Add(custom);
        }
        Side("Left capsule size",true);Side("Right capsule size",false);
        body.Children.Add(UI.Caption("Width and height are independent for each capsule. Default preserves its original size. Content scales or trims long text to remain readable; both capsules stay inside their display.",11,UI.Muted));
        page.Children.Add(Section("Capsule sizes",body));
    }
}
