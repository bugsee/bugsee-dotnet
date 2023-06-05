using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace BugseePlugin.Symbols.Tool
{
    class Program
    {
        static void Main(string[] args)
        {
            var argsLine = string.Join("", args);
            var actualArgs = argsLine.Split(new string[] { ":::" }, StringSplitOptions.None);

            /*
                TargetFile: 
                TargetProjectDir: /Users/akarimov/Projects/My/NetSixTest/NetSixTest
                TargetFileOutputDir: /Users/akarimov/Projects/My/NetSixTest/NetSixTest/bin/Release/net6.0-android
                TargetIntermediateOutputDir: /Users/akarimov/Projects/My/NetSixTest/NetSixTest/obj/Release/net6.0-android/
             */
            // actualArgs = new string[] {
            //      "/Users/akarimov/Projects/My/NetSixTest/NetSixTest/bin/Release/net6.0-ios/ios-arm64/NetSixTest.dll",
            //      "/Users/akarimov/Projects/My/NetSixTest/NetSixTest/obj/Release/net6.0-ios/ios-arm64/",
            //      "/Users/akarimov/Projects/My/NetSixTest/NetSixTest",
            //      "",
            //      "",
            //      "7.0.302",
            //      " "
            //  };

            if (actualArgs.Length >= 5)
            {
                // {targetFile}:::{intermediatePath}:::{projectDir}:::{deviceSpecificDir}:::{deviceSpecificIntermediateDir}
                var netCoreSdkVersion = actualArgs.Length >= 6 ? actualArgs[5] : "";
                var targetRuntimeIdentifier = actualArgs.Length >= 7 ? actualArgs[6] : "";

                var context = new Context(
                    actualArgs[0],
                    actualArgs[1],
                    actualArgs[2],
                    actualArgs[3],
                    actualArgs[4],
                    netCoreSdkVersion,
                    targetRuntimeIdentifier
                );

                (new Runner()).Execute(context);
            }

            Environment.Exit(0);
        }
    }

}