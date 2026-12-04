using System;
using System.Windows.Forms;

namespace HostsManager;

internal static class ProgramProfiles
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainFormProfiles());
    }
}
