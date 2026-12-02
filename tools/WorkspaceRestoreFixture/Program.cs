using System;
using System.Drawing;
using System.Windows.Forms;

// Separate, disposable executable: WorkspaceService intentionally excludes its
// own process, and its production launch path intentionally accepts no arguments.
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        using var form=new Form
        {
            Text="MayBi synthetic workspace restore fixture",
            ClientSize=new Size(500,280),StartPosition=FormStartPosition.CenterScreen,
            BackColor=Color.FromArgb(24,36,48)
        };
        form.Controls.Add(new Label{Dock=DockStyle.Fill,Text="MayBi\nSynthetic workspace fixture\nNo user documents",ForeColor=Color.White,Font=new Font("Segoe UI",20),TextAlign=ContentAlignment.MiddleCenter});
        using var timeout=new System.Windows.Forms.Timer{Interval=120000};
        timeout.Tick+=(_,_)=>form.Close();form.Shown+=(_,_)=>timeout.Start();
        Application.Run(form);
    }
}
