namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// The parsed arguments of <c>honu-blueprint</c>.
/// </summary>
sealed class CommandLine
{
    public const string Usage = """
        honu-blueprint – code generator for domain models (blueprints) in YAML

        usage:
          honu-blueprint <blueprint.yaml> -t <target> [-t <target> ...] -o <output folder> [options]
          honu-blueprint <blueprint.yaml> --check             validate the blueprint only
          honu-blueprint --list                               list available targets
          honu-blueprint --agent-help                         print instructions for AI coding agents
          honu-blueprint [<blueprint.yaml>] --init-agents     add or update a section in AGENTS.md
                                                              that points agents to --agent-help

        options:
          -t, --target <target>  xpo | ef | litedb | dto | mermaid | path to a template folder
          -o, --out <folder>     output folder; with several targets, one subfolder per target
          --templates <folder>   folder containing the targets (default: templates next to the tool)
          --focus <Entity>       keep only the part of the model around this entity (for diagrams)
          --depth <n>            how many relation hops --focus keeps, default 1
          --agents-file <file>   file that --init-agents writes to, default AGENTS.md

        *.g.* files in the output folder that the generator no longer produces are deleted.
        """;

    public string? ModelPath { get; private set; }
    public List<string> Targets { get; } = [];
    public string? OutputDir { get; private set; }
    public string TemplatesRoot { get; private set; } = Path.Combine(AppContext.BaseDirectory, "templates");
    public string? Focus { get; private set; }
    public int Depth { get; private set; } = 1;
    public bool CheckOnly { get; private set; }
    public bool ListTargets { get; private set; }
    public bool ShowHelp { get; private set; }
    public bool ShowAgentHelp { get; private set; }
    public bool InitAgents { get; private set; }
    public string AgentsFile { get; private set; } = "AGENTS.md";

    /// <summary>
    /// True when there is enough to do something: a model to check, or a model, targets and an output folder.
    /// </summary>
    public bool IsComplete => ModelPath != null && (CheckOnly || (Targets.Count > 0 && OutputDir != null));

    /// <exception cref="UsageException">An unknown option, or an option without its value.</exception>
    public static CommandLine Parse(string[] args)
    {
        var cli = new CommandLine();
        var queue = new Queue<string>(args);
        while (queue.TryDequeue(out var arg))
        {
            string Value() => queue.TryDequeue(out var value) ? value : throw new UsageException($"{arg} needs a value");

            switch (arg)
            {
                case "-t" or "--target": cli.Targets.Add(Value()); break;
                case "-o" or "--out": cli.OutputDir = Value(); break;
                case "--templates": cli.TemplatesRoot = Value(); break;
                case "--focus": cli.Focus = Value(); break;
                case "--depth":
                    cli.Depth = int.TryParse(Value(), out var depth) && depth >= 0
                        ? depth
                        : throw new UsageException("--depth needs a number of hops, e.g. --depth 2");
                    break;
                case "--check": cli.CheckOnly = true; break;
                case "--list": cli.ListTargets = true; break;
                case "--agent-help": cli.ShowAgentHelp = true; break;
                case "--init-agents": cli.InitAgents = true; break;
                case "--agents-file": cli.AgentsFile = Value(); break;
                case "-h" or "--help":
                    cli.ShowHelp = true;
                    return cli;
                default:
                    if (arg.StartsWith('-') || cli.ModelPath != null)
                    {
                        throw new UsageException($"unknown argument {arg}");
                    }

                    cli.ModelPath = arg;
                    break;
            }
        }
        return cli;
    }
}
