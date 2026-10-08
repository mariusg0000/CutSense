// WHAT: Headless command-line entry point (platform-architecture.md): `cutsense post <file.cts>`
// produces gcode without the UI; later tasks add more commands.
// HOW: Uses the same Core pipeline as the application (GcodeProducer). Options: -o <file> (`-` for
// standard output), --system <folder>, --part <name>, --mop <name>. Warnings go to standard error;
// exit code 0 on success, 1 on a usage or processing error.
using CutSense.Core.Io;
using CutSense.Core.Post;

return Cli.Run(args);

internal static class Cli
{
    private const string Usage = "usage: cutsense post <file.cts> [-o <out.nc|->] [--system <folder>] [--part <name>] [--mop <name>]";

    public static int Run(string[] args)
    {
        if (args.Length == 0 || args[0] is "help" or "-h" or "--help")
        {
            Console.WriteLine(Usage);
            return args.Length == 0 ? 1 : 0;
        }
        if (args[0] != "post") return Fail($"unknown command '{args[0]}'");
        return Post(args[1..]);
    }

    private static int Post(string[] args)
    {
        string? file = null, output = null, system = null, partName = null, mopName = null;
        for (var i = 0; i < args.Length; i++)
        {
            string Value() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"missing value for {args[i]}");
            try
            {
                switch (args[i])
                {
                    case "-o": output = Value(); break;
                    case "--system": system = Value(); break;
                    case "--part": partName = Value(); break;
                    case "--mop": mopName = Value(); break;
                    default: file = args[i]; break;
                }
            }
            catch (ArgumentException e) { return Fail(e.Message); }
        }
        if (file is null) return Fail("no drawing file given");
        try
        {
            var drawing = DrawingFile.Load(file);
            if (drawing.Name == "") drawing.Name = Path.GetFileNameWithoutExtension(file);
            var folder = new SystemFolder(Path.GetFullPath(SystemFolder.Expand(system ?? SystemFolder.DefaultPath)));
            folder.EnsureCreated();
            var part = partName is null ? null : drawing.Machining.Parts.FirstOrDefault(p => p.Name == partName);
            if (partName is not null && part is null) return Fail($"no Part named '{partName}'");
            var mop = mopName is null ? null : drawing.Machining.AllMops.FirstOrDefault(m => m.Name == mopName);
            if (mopName is not null && mop is null) return Fail($"no MOP named '{mopName}'");
            var result = GcodeProducer.Produce(drawing, folder.LoadLibraries(), DateTime.Now, part, mop);
            foreach (var warning in result.Warnings) Console.Error.WriteLine("warning: " + warning);
            if (output == "-") Console.Write(result.Text);
            else
            {
                var path = output ?? (drawing.Machining.OutFile != ""
                    ? drawing.Machining.OutFile
                    : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, GcodeProducer.SuggestedName(drawing, ".nc", part, mop)));
                GcodeProducer.Write(path, result.Text);
                Console.WriteLine(path);
            }
            return 0;
        }
        catch (Exception e) when (e is IOException or FileFormatException or UnauthorizedAccessException)
        {
            return Fail(e.Message);
        }
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine("cutsense: " + message);
        Console.Error.WriteLine(Usage);
        return 1;
    }
}
