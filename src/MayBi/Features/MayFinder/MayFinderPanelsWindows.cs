using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;
internal sealed partial class MayFinderPanels
{
    private void WindowsPanel(Panel root)
    {
        var status=Text("",11,true);var snap=windowActions.Snap();
        CheckBox? toggle=null;
        toggle=CompactToggle("Привязка окон",snap.Enabled,enabled=>
        {
            status.Text=windowActions.SetSnap(enabled);var actual=windowActions.Snap();toggle!.IsChecked=actual.Enabled;toggle.IsEnabled=actual.Readable;
        });toggle.IsEnabled=snap.Readable;
        root.Children.Add(ToggleLine("Привязка окон",toggle));
        var target=windowActions.Capture(targetWindow());
        var body=new StackPanel();body.Children.Add(Text("Выбранное окно",11,true));body.Children.Add(Text(target?.Title??"Нет выбранного окна приложения",12));
        var actions=new UniformGrid{Columns=2};
        foreach(var (caption,action) in new[]{("Левая половина",MayFinderWindowAction.Left),("Правая половина",MayFinderWindowAction.Right),("Развернуть",MayFinderWindowAction.Maximize),("Восстановить",MayFinderWindowAction.Restore)})
        {
            var button=Button(caption,()=>status.Text=windowActions.Apply(target,action));button.IsEnabled=target!=null;button.Margin=new(2);button.Padding=new(5);button.HorizontalContentAlignment=HorizontalAlignment.Center;if(MayFinderAppearance.Light&&!Accessibility.HighContrast){button.Background=Brushes.White;button.BorderBrush=MayFinderAppearance.Line;button.BorderThickness=new(.8);button.Tag=new CornerRadius(10);MayFinderAppearance.Preserve(button);}actions.Children.Add(button);
        }
        body.Children.Add(actions);root.Children.Add(Card(body));
        root.Children.Add(MayFinderDisclosure.Create("Как выбрать окно",Text("Откройте нужное приложение, затем панель «Окна». Действия применяются к выбранному окну. Привязка управляет размещением окон у краёв экрана.",11,true)));
        status.Text=snap.Status;root.Children.Add(status);
    }
    private void ProjectionPanel(Panel root)
    {
        var summary=Text(projection.Status(),11,true);root.Children.Add(summary);
        var choices=new StackPanel();root.Children.Add(choices);var status=Text("",11,true);
        var confirm=Button("Сохранить проекцию",()=>{});var revert=Button("Вернуть прежнюю проекцию",()=>{});
        void Pending()
        {
            confirm.Visibility=revert.Visibility=projection.PreviewActive?Visibility.Visible:Visibility.Collapsed;
            confirm.IsEnabled=projection.CanConfirm;
            choices.IsEnabled=!projection.PreviewActive;
        }
        void Restored(){status.Text=projection.LastRestoreStatus;summary.Text=projection.Status();Pending();}
        foreach(var (mode,caption,description) in new[]{
            (MayFinderProjectionMode.Internal,"Только экран компьютера","Изображение на экране компьютера"),
            (MayFinderProjectionMode.Clone,"Дублировать","Одинаковое изображение на экранах"),
            (MayFinderProjectionMode.Extend,"Расширить","Общий рабочий стол на нескольких экранах"),
            (MayFinderProjectionMode.External,"Только второй экран","Изображение на внешнем экране")})
        {
            var button=ControlTile("projection",caption,description,()=>{status.Text=projection.Preview(mode,Restored);summary.Text=projection.Status();Pending();});
            button.ToolTip=description;button.MinHeight=49;button.Padding=new(3,5,3,5);choices.Children.Add(Card(button));
        }
        confirm.Click+=(_,_)=>{status.Text=projection.Confirm();summary.Text=projection.Status();Pending();};
        revert.Click+=(_,_)=>{projection.Revert();Restored();};
        Add(root,confirm,revert,status,MayFinderDisclosure.Create("Проверка проекции",Text("Выберите режим и подтвердите его в течение 15 секунд. Без подтверждения или при закрытии панели MayBi вернёт прежнюю проекцию. Доступность режима зависит от подключённых экранов.",11,true)));
        Pending();
    }
}
