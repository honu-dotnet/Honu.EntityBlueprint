namespace Honu.EntityBlueprint.Tool;

static class Program
{
    /// <returns>0 = success, 1 = the model or a template has errors, 2 = wrong command line.</returns>
    static int Main(string[] args)
    {
        CommandLine cli;
        try
        {
            cli = CommandLine.Parse(args);
        }
        catch (UsageException ex)
        {
            Console.Error.WriteLine($"{ex.Message}\n\n{CommandLine.Usage}");
            return 2;
        }

        if (cli.ShowHelp)
        {
            Console.WriteLine(CommandLine.Usage);
            return 0;
        }

        if (cli.ListTargets)
        {
            foreach (var name in TargetFolders.Bundled(cli.TemplatesRoot))
            {
                Console.WriteLine(name);
            }

            return 0;
        }

        if (!cli.IsComplete)
        {
            Console.Error.WriteLine(CommandLine.Usage);
            return 2;
        }

        var model = LoadModel(cli);
        if (model == null)
        {
            return 1;
        }

        ConsoleReport.ModelLoaded(model);

        if (cli.CheckOnly)
        {
            return 0;
        }

        if (cli.Focus != null && !ModelFocus.Apply(model, cli.Focus, cli.Depth))
        {
            Console.Error.WriteLine($"--focus: unknown entity '{cli.Focus}'");
            return 1;
        }

        try
        {
            foreach (var target in cli.Targets)
            {
                if (!Generate(model, target, cli))
                {
                    return 1;
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Scriban.Syntax.ScriptRuntimeException)
        {
            Console.Error.WriteLine("error: " + ex.Message);
            return 1;
        }

        return 0;
    }

    static ModelDef? LoadModel(CommandLine cli)
    {
        var loader = new ModelLoader();
        var model = loader.Load(cli.ModelPath!, TargetFolders.KnownNames(cli.TemplatesRoot, cli.Targets));
        ConsoleReport.Diagnostics(cli.ModelPath!, loader.Diagnostics);
        return model;
    }

    static bool Generate(ModelDef model, string target, CommandLine cli)
    {
        var targetDir = TargetFolders.Resolve(cli.TemplatesRoot, target);
        if (targetDir == null)
        {
            Console.Error.WriteLine($"unknown target '{target}' (try --list)");
            return false;
        }

        var renderer = new Renderer(model, targetDir, cli.Focus);
        // With several targets, each gets its own subfolder.
        var outputDir = cli.Targets.Count > 1 ? Path.Combine(cli.OutputDir!, renderer.TargetName) : cli.OutputDir!;
        var result = OutputFolder.Sync(outputDir, renderer.Render());

        ConsoleReport.TargetWritten(renderer.TargetName, outputDir, result);
        return true;
    }
}
