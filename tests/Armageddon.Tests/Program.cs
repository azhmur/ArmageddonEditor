using System;

namespace Armageddon.Tests
{
    internal static class Program
    {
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
                return args.Length == 3 ? IntegrationTests.Run(args) : 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }
    }
}
