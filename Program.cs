namespace Parasheet
{
    internal class Settings
    {
        public readonly int MinCost;
        public readonly int MaxCost;
        public readonly int RandomSeed;
        public readonly string SheetFile;
        public readonly string UpdatePlanFile;
        public readonly IParasheetUpdater Updater;

        public Settings(string[] args)
        {
            int idx = 0;
            Dictionary<string, int> intArgs = new() {
                ["minCost"] = 1,
                ["maxCost"] = 1,
                ["randomSeed"] = 42,
            };
            Dictionary<string, IParasheetUpdater> updaters = new() {
                ["serial"] = new SerialUpdater(),
                ["parasheet"] = new ParasheetUpdater(),
            };
            Updater = updaters["parasheet"]; // default updater

            while (idx < args.Length-2) {
                if (args[idx].StartsWith("--")) {
                    string name = args[idx++][2..]; // get the name and move to the value

                    if (name == "updater") {
                        if (!updaters.ContainsKey(args[idx])) {
                            throw new ArgumentException($"Unknown --updater value '{args[idx]}'");
                        }
                        Updater = updaters[args[idx]];
                        ++idx; // move to the next argument (after the value)
                        continue;
                    }
                    
                    // integer args
                    if (!intArgs.ContainsKey(name)) {
                        throw new ArgumentException($"Unknown argument '--{name}'");
                    }
                    if (int.TryParse(args[idx], out int value)) {
                        intArgs[name] = value;
                    } else {
                        throw new ArgumentException($"Expected an integer value for argument '{args[idx-1]}', but got '{args[idx]}'");
                    }
                    ++idx; // move to the next argument (after the value)
                } else {
                    break;
                }
            }

            if (idx != args.Length-2) {
                throw new ArgumentException($"Expected 2 positional arguments, but got {args.Length-idx}");
            }

            MinCost = intArgs["minCost"];
            MaxCost = intArgs["maxCost"];
            RandomSeed = intArgs["randomSeed"];
            SheetFile = args[idx];
            UpdatePlanFile = args[idx+1];

            // check the input files exists
            if (!Path.Exists(SheetFile)) {
                throw new ArgumentException($"Sheet file '{SheetFile}' does not exist");
            }
            if (!Path.Exists(UpdatePlanFile)) {
                throw new ArgumentException($"Update plan file '{UpdatePlanFile}' does not exist");
            }
        }

        public static void PrintUsage()
        {
            Console.WriteLine("Usage: Parasheet [options] <sheetFile> <updatePlanFile>");
            Console.WriteLine("  <sheetFile>           Path to CSV file representing the parasheet.");
            Console.WriteLine("  <updatePlanFile>      Path to text file with the update plan that is executed in the tests.");
            Console.WriteLine();
            Console.WriteLine("Options:");
            Console.WriteLine("  --minCost <int>       Minimum cost for updating a cell (default: 1)");
            Console.WriteLine("  --maxCost <int>       Maximum cost for updating a cell (default: 1)");
            Console.WriteLine("  --randomSeed <int>    Random seed for cost generation (default: 42)");
            Console.WriteLine("  --updater <updater>   Which class is used as parasheet updater (parasheet, serial)");
        }
    }

    internal class Program
    {
        static void WarmUpThreadPool()
        {
            var tasks = new Task[Environment.ProcessorCount];
            for (int i = 0; i < tasks.Length; ++i) {
                tasks[i] = Task.Delay(50);
            }
            Task.WaitAll(tasks);
        }

        static int Main(string[] args)
        {
            if (args.Length < 2) {
                Settings.PrintUsage();
                return 1;
            }

            Settings settings;
            try {
                settings = new Settings(args);
            }
            catch (ArgumentException ex) {
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine();
                Settings.PrintUsage();
                return 1;
            }

            var sheet = Parasheet.Load(settings.SheetFile, ';', settings.MinCost, settings.MaxCost, settings.RandomSeed);
            var plan = UpdatePlan.Load(settings.UpdatePlanFile, sheet);

            var updater = settings.Updater;
            updater.AttachSheet(sheet);

            WarmUpThreadPool();
            try {
                plan.Execute(updater);
                Console.Error.WriteLine($"{plan.LastExecTime} {plan.LastBloclingTime}"); // time goes to stderr, so that it is not mixed with the output of the program
            }
            catch (Exception ex) {
                Console.Error.WriteLine("ERROR"); // instead of time
                Console.Error.WriteLine(ex.ToString());
            }

            return 0;
        }
    }
}
