using System.Text;

namespace ClikClok.Gui;

static class Program
{
    /// <param name="args">Optionally a video file, e.g. from "Open with" or a file dropped on the program.</param>
    [STAThread]
    static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(args.FirstOrDefault()));
    }
}
