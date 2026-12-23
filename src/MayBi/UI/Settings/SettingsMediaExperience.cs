using System;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void DockEditingSettings()
    {
        page.Children.Add(Section("Move & resize",new DockPositionEditor(app,Save,Draft),Check("Show island move and resize handles",Draft.DockUnlocked,value=>Draft.DockUnlocked=value),UI.Text(Localization.Text("Drag the top grip to reposition the island. Drag either lower corner to resize the current state: closed, hover or open panel. Position and each size are saved separately. Hold Alt while the island is focused to reveal handles temporarily; Esc cancels a drag. Dragging down detaches a notch into a pill; a drag that begins as a notch can snap back to the top edge."),11,UI.Muted)));
    }
}
