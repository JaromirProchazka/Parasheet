using System.Diagnostics;

namespace Parasheet
{
    /// <summary>
    /// Class that represents and executes the plan of (possibly conccurent) updates on the sheet.
    /// </summary>
    public class UpdatePlan
    {
        /// <summary>
        /// Helper that represents each update operation.
        /// </summary>
        private class Operation
        {
            public readonly int Row;
            public readonly int Column;
            public readonly int NewValue = 0;
            public readonly Func<IEnumerable<ICell>, int>? NewFunction = null;
            public readonly Coordinates[]? Dependencies = null;

            public Operation(Coordinates coordinates, int newValue)
            {
                Row = coordinates.Row;
                Column = coordinates.Column;
                NewValue = newValue;
            }

            public Operation(Coordinates coordinates, Func<IEnumerable<ICell>, int> newFunction, Coordinates[] dependencies)
            {
                Row = coordinates.Row;
                Column = coordinates.Column;
                NewFunction = newFunction;
                Dependencies = dependencies;
            }
        }

        private double lastExecTime = 0.0;
        private double lastBlockingTime = 0.0;

        public double LastExecTime { get { return lastExecTime; } }
        public double LastBloclingTime { get { return lastBlockingTime; } }

        /// <summary>
        /// Sheet being updated.
        /// </summary>
        private Parasheet parasheet;

        /// <summary>
        /// Sequence of update operations as loaded from a file.
        /// </summary>
        private List<Operation?> operations = new List<Operation?>();

        private UpdatePlan(Parasheet parasheet)
        {
            this.parasheet = parasheet;
        }

        /// <summary>
        /// Makes sure loaded coordinates are not out of range.
        /// </summary>
        /// <param name="c">Coordinates to be checked</param>
        /// <param name="lineNum">If error occurs, it is reported on this line number.</param>
        /// <exception cref="ArgumentException">Thrown if the coordinates are off.</exception>
        private void CheckCoordinates(Coordinates c, int lineNum)
        {
            if (c.Row < 0 || c.Column < 0 || c.Row >= parasheet.RowCount || c.Column >= parasheet.ColumnCount) {
                throw new ArgumentException($"Invalid coordinates at line [{lineNum}]: ({c.Row}, {c.Column})");
            }
        }

        /// <summary>
        /// Loads the plan from given 2-column TSV file.
        /// </summary>
        /// <param name="planFile">Path to a file to be loaded</param>
        /// <param name="parasheet">Associated parasheet where the operations will take place</param>
        /// <returns>Newly constructed and loaded plan</returns>
        /// <exception cref="ArgumentException"></exception>
        public static UpdatePlan Load(string planFile, Parasheet parasheet)
        {
            var plan = new UpdatePlan(parasheet);

            // load the plan from file line by line
            int lineNum = 0;
            using (var reader = new StreamReader(planFile)) {
                ++lineNum;
                string? line;
                while ((line = reader.ReadLine()) != null) {
                    if (line == "P") {
                        plan.operations.Add(null);  // null indicates a sync (barrier) + printout
                        continue;
                    }

                    // updates are in the format <row>%<col>\t<value/function>
                    var tokens = line.Split('\t');
                    if (tokens.Length != 2) {
                        throw new ArgumentException($"Invalid line format [{lineNum}]: {line}");
                    }

                    // parse coordinates (first token)
                    Coordinates coordinates;
                    if (!Parasheet.ParseCoordinates(tokens[0], out coordinates)) {
                        throw new ArgumentException($"Invalid coordinates format at line [{lineNum}]: {tokens[0]}");
                    }
                    plan.CheckCoordinates(coordinates, lineNum);

                    // parse value/function (second token)
                    if (int.TryParse(tokens[1], out int newValue)) {
                        // Additional check for this restricted version, value updates are restricted to value cells only.
                        if (parasheet.GetCell(coordinates.Row, coordinates.Column).GetDependencies().Any()) {
                            throw new NotImplementedException("This version does not support when values overwrite functional cells.");
                        }
                        plan.operations.Add(new Operation(coordinates, newValue));
                    } else if (Parasheet.ParseFunction(tokens[1], out string name, out Coordinates[] dependencies)) {
                        if (!Parasheet.KnownFunctions.ContainsKey(name)) {
                            throw new ArgumentException($"Unknown function at line [{lineNum}]: {name}");
                        }

                        plan.operations.Add(new Operation(coordinates, Parasheet.KnownFunctions[name], dependencies));
                    } else {
                        // neither a value nor a function
                        throw new ArgumentException($"Invalid value/function format at line [{lineNum}]: {tokens[1]}");
                    }
                }
            }

            if (plan.operations.Count == 0 || plan.operations[plan.operations.Count - 1] != null) {
                plan.operations.Add(null);  // ensure the plan ends with a sync (barrier) + printout
            }

            return plan;
        }

        /// <summary>
        /// Perform the updates in the plan using given updater and return the total execution time in seconds.
        /// </summary>
        /// <returns>Measured time in seconds (without print time)</returns>
        public void Execute(IParasheetUpdater updater)
        {
            List<Task> tasks = new List<Task>(); // pending tasks

            var execStopwatch = Stopwatch.StartNew();
            var blockingStopwatch = Stopwatch.StartNew();
            foreach (var op in operations) {
                if (op == null) {
                    blockingStopwatch.Stop();

                    // sync (barrier)
                    if (tasks.Count > 0) {
                        Task.WaitAll(tasks.ToArray());
                    }

                    // print the sheet after the barrier (witout measuring the print time)
                    execStopwatch.Stop();
                    tasks.Clear();
                    parasheet.Print();
                    Console.WriteLine();
                    execStopwatch.Start();
                    blockingStopwatch.Start();
                } else if (op.NewFunction != null && op.Dependencies != null) {
                    throw new NotImplementedException("This version does not support changing formulas in cells.");
                } else {
                    // update value
                    Task? t = updater.UpdateValue(op.Row, op.Column, op.NewValue);
                    if (t != null) {
                        tasks.Add(t);
                    }
                }
            }
            execStopwatch.Stop();
            blockingStopwatch.Stop();
            lastExecTime = execStopwatch.Elapsed.TotalSeconds;
            lastBlockingTime = blockingStopwatch.Elapsed.TotalSeconds;
        }
    }
}
