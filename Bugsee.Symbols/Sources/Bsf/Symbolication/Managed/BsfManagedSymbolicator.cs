using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Linq;
using System.Text.RegularExpressions;

namespace BugseePlugin.Symbols.Bsf.Symbolication.Managed
{
    internal class BsfManagedSymbolicator
    {
        private Formats.Bsf.Bsf bsf;
        private static readonly Regex fileRgx = new Regex(@"[^/]+$");

        public BsfManagedSymbolicator(Formats.Bsf.Bsf bsf)
        {
            this.bsf = bsf;
        }

        public void Symbolicate(Stream exceptionJsonStream)
        {
            using (var exceptionJson = new StreamReader(exceptionJsonStream))
            {
                var exception = Newtonsoft.Json.JsonConvert.DeserializeObject<BsfManagedException>(exceptionJson.ReadToEnd());
                if (exception != null)
                {
                    foreach (var frame in exception.Frames)
                    {
                        var module = bsf.Modules.FirstOrDefault(f => f.Id == frame.ModuleVersionId);
                        var seqPoint = module?.SequencePoints.LastOrDefault(seq => seq.MethodToken == frame.MethodToken && seq.Offset < frame.NativeOffset);
                        var method = module?.Methods.FirstOrDefault(m => m.Token == frame.MethodToken);

                        // var seqPoints = module?.SequencePoints.Where(seq => seq.MethodToken == frame.MethodToken);

                        if (seqPoint != null && method != null)
                        {
                            var file = module.Files[seqPoint.FileIndex];
                            var fileNameMatch = fileRgx.Match(file);

                            if (fileNameMatch.Success)
                            {
                                file = fileNameMatch.Value;
                            }

                            Console.WriteLine($"  at {method.Name} ({file}:{seqPoint.LineNumber.ToString()})");
                        }
                        else
                        {
                            Console.WriteLine(frame.Trace);
                        }
                    }
                }
            }
        }
    }
}
