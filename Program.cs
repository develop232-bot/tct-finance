using System;
using Velopack;

namespace TctFinance;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            VelopackApp.Build()
                .SetAutoApplyOnStartup(true)
                .Run();
        }
        catch
        {
            // Fallback gracefully in development / portable mode
        }

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
