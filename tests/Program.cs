using System;

namespace Armageddon.Tests
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length != 0 && args.Length != 3)
            {
                Console.Error.WriteLine("Usage: Armageddon.Tests.exe [gameRoot sampleDirectory outputDirectory]");
                return 2;
            }

            try
            {
                SyntheticTests.Run();
                Console.WriteLine("Synthetic campaign tests passed.");
                if (args.Length == 0)
                    return 0;
                if (IntegrationTests.Run(args) != 0)
                    return 1;
                InterfaceTests.Run(args[0], System.IO.Directory.GetFiles(args[1], "*.whsav")[0]);
                Console.WriteLine("Editor interface tests passed.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }
    }
}
