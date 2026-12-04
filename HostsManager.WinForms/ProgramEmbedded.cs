using System;
using System.Windows.Forms;

namespace HostsManager;

internal static class ProgramEmbedded
{
    [STAThread]
    private static void Main()
    {
        EmbeddedAssets.Initialize(AppContext.BaseDirectory);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
