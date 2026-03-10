using System.Collections.ObjectModel;

namespace Parasheet
{
    public class Parasheet : IParasheet
    {
        class Cell : ICell
        {
            /// <summary>
            /// An empty, read-only collection of cells used as placeholder whenever empty collection is needed.
            /// </summary>
            private static IReadOnlyCollection<ICell> emptyList = new ReadOnlyCollection<ICell>([]);

            /// <summary>
            /// Internal value (either computed or set).
            /// </summary>
            private int value = 0;

            private bool inconsistent = false;

            /// <summary>
            /// Indicates whether the last computed value was incosistent due to race conditions.
            /// </summary>
            public bool IsInconsistent { get { return inconsistent; } }

            /// <summary>
            /// How many times the function of a cell is re-evaluated when the cell is updated.
            /// This simulates more complex functions as well as increases robustness when checking for
            /// possible race conditions.
            /// </summary>
            private readonly int computationalCost = 1;

            /// <summary>
            /// A function that computes new value from a list of cells.
            /// If null, the cell holds a static value (not an expression)
            /// </summary>
            public Func<IEnumerable<ICell>, int>? CellFunction { get; set; }

            /// <summary>
            /// List of cells that this cell depends on (i.e. the cells that are used as arguments for the function).
            /// </summary>
            private IEnumerable<ICell> dependencies = emptyList;

            /// <summary>
            /// List of cells that depend on this cell (i.e. the cells that have this cell in their dependencies list).
            /// </summary>
            private readonly Collection<ICell> dependents = new Collection<ICell>();

            /// <summary>
            /// Insert another dependent into the internal reference collection.
            /// </summary>
            /// <param name="cell">Cell that depends on this cell.</param>
            /// <returns>True if the cell was added, false if it is already on the list.</returns>
            private bool addDependent(ICell cell)
            {
                if (!dependencies.Contains(cell)) {
                    dependents.Add(cell);
                    return true;
                }
                return false;
            }

            /// <summary>
            /// Remove dependent from the internal reference collection.
            /// </summary>
            /// <param name="cell">Cell that no longer depends on this cell.</param>
            /// <returns>True if the cell was removed, false if it is not in the collection.</returns>
            private bool removeDependent(ICell cell)
            {
                if (dependents.Contains(cell)) {
                    dependents.Remove(cell);
                    return true;
                }
                return false;
            }

            public int Row { get; }
            public int Column { get; }
            public Cell(int row, int column, int cost = 1)
            {
                Row = row;
                Column = column;
                computationalCost = cost;
            }

            /// <summary>
            /// Whether the cell was initialized at the beginning.
            /// </summary>
            private bool initialized = false;

            /// <summary>
            /// Perform one time initialization when constructing the sheet.
            /// This ensures that functions get evaluated at the beginning after all cells are loaded.
            /// </summary>
            public void Initialize()
            {
                // guard that makes sure the function is evaluated at most once
                if (initialized == true) {
                    return;
                }
                initialized = true;

                if (CellFunction != null) {
                    // the dependencies needs to be resolved before the function is evaluated
                    foreach (Cell c in dependencies) {
                        c.Initialize();
                    }
                    value = CellFunction(dependencies);
                }
            }

            public IEnumerable<ICell> GetDependencies()
            {
                return dependencies;
            }

            public IEnumerable<ICell> GetDependents()
            {
                return dependents;
            }

            public int GetValue()
            {
                return value;
            }

            public void SetValue(int newValue)
            {
                value = newValue;
                CellFunction = null;
                foreach (Cell c in dependencies) {
                    c.removeDependent(this);
                }

                dependencies = emptyList;
            }

            public void SetFunction(Func<IEnumerable<ICell>, int> function, IEnumerable<ICell> dependencies)
            {
                CellFunction = function;
                this.dependencies = dependencies;
                foreach (Cell c in dependencies) {
                    c.addDependent(this);
                }
            }

            public bool UpdateValue()
            {
                inconsistent = false;
                if (CellFunction != null) {
                    // the function must be computed at least once (regardless of the cost)
                    int res = CellFunction(dependencies);

                    // use cost to repeat the evaluation (check the results many times)
                    for (int i = 1; i < computationalCost; i++) {
                        int checkRes = CellFunction(dependencies);
                        if (checkRes != res) {
                            inconsistent = true;
                            res = checkRes; // last change is saved
                        }
                    }

                    if (res != value) {
                        value = res;
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// The main data structure holding the cells of the parasheet.
        /// </summary>
        private Cell[,] cells;

        /// <summary>
        /// Initialize new sheet with given dimensions and random values in the cells.
        /// Each cell is assigned a random computational cost between minCost and maxCost (inclusive)
        /// using the provided random seed (seed is provided to ensure reproducibility of the tests).
        /// </summary>
        /// <param name="rows">Number of rows</param>
        /// <param name="columns">Number of columns</param>
        /// <param name="minCost">Minimal computational cost for cells</param>
        /// <param name="maxCost">Maximal computational cost for cells</param>
        /// <param name="randomSeed">Seed used to randomize cells' costs (in given min-max interval)</param>
        public Parasheet(int rows, int columns, int minCost = 1, int maxCost = 1, int randomSeed = 42)
        {
            RowCount = rows;
            ColumnCount = columns;
            cells = new Cell[rows, columns];
            var random = new Random(randomSeed);
            for (int r = 0; r < rows; r++) {
                for (int c = 0; c < columns; c++) {
                    int cost = minCost >= maxCost ? minCost : random.Next(minCost, maxCost + 1);
                    cells[r, c] = new Cell(r, c, cost);
                }
            }
        }

        #region IParasheet

        public int RowCount { get; }

        public int ColumnCount { get; }

        public ICell GetCell(int row, int column)
        {
            return cells[row, column];
        }

        #endregion

        /// <summary>
        /// Internal list of available cell functions. The key is the name (as it appears in CSV file).
        /// </summary>
        public static readonly Dictionary<string, Func<IEnumerable<ICell>, int> > KnownFunctions = new() {
            ["SUM"] = deps => deps.Sum(d => d.GetValue()),
            ["MIN"] = deps => deps.Min(d => d.GetValue()),
            ["MAX"] = deps => deps.Max(d => d.GetValue()),
        };

        /// <summary>
        /// Attempts to parse a coordinate string in the format 'row%column' into a Coordinates object.
        /// </summary>
        /// <param name="token">The coordinate string to parse.</param>
        /// <param name="cell">When this method returns, contains the parsed Coordinates object if parsing succeeds; otherwise, contains
        /// the default value.</param>
        /// <returns>true if parsing succeeds; otherwise, false.</returns>
        public static bool ParseCoordinates(string token, out Coordinates cell)
        {
            var parts = token.Split('%');
            cell = new Coordinates();
            if (parts.Length != 2) {
                return false;
            }

            int rows, columns;
            if (!int.TryParse(parts[0], out rows) || !int.TryParse(parts[1], out columns)) {
                return false;
            }

            cell = new Coordinates(rows, columns);
            return true;
        }

        /// <summary>
        /// Parses a cell string to extract a function name and its coordinate dependencies.
        /// </summary>
        /// <param name="cell">The cell string containing the function and its dependencies.</param>
        /// <param name="name">When the method returns, contains the parsed function name if successful; otherwise, an empty string.</param>
        /// <param name="dependencies">When the method returns, contains an array of parsed coordinate dependencies if successful; otherwise, an
        /// empty array.</param>
        /// <returns>true if parsing succeeds; otherwise, false.</returns>
        public static bool ParseFunction(string cell, out string name, out Coordinates[] dependencies)
        {
            var tokens = cell.Split(' ');
            if (tokens.Length < 2) {
                name = "";
                dependencies = [];
                return false;
            }

            name = tokens[0];
            dependencies = new Coordinates[tokens.Length-1];
            for (int i = 1; i < tokens.Length; ++i) {
                if (!ParseCoordinates(tokens[i], out dependencies[i - 1])) {
                    return false;
                }
            }

            return true;
        }

        // Helper class used to temporarily hold the parsed cell values and formulas before the actual sheet is constructed.
        private class CellProto
        {
            public int Value = 0;
            public string? Name = null;
            public Coordinates[]? Dependencies = null;
        }

        /// <summary>
        /// Load CSV file into a parasheet object.
        /// </summary>
        /// <param name="fileName">Path to a file which is to be loaded.</param>
        /// <param name="separator">Separator used in the CSV</param>
        /// <returns>An initialized (loaded) Parasheet object with the contents of the file.</returns>
        public static Parasheet Load(string fileName, char separator = ';',
            int minCost = 1, int maxCost = 1, int randomSeed = 42)
        {
            // read the whole CSV file
            string[] lines = File.ReadAllLines(fileName);
            var rows = new List<CellProto[]>(capacity: lines.Length);
            int maxCols = 0;

            // parse the loaded lines...
            for (int r = 0; r < lines.Length; r++) {
                string line = lines[r] ?? string.Empty;
                string[] cells = line.Split(separator);

                // longest line defines the number of columns
                maxCols = Math.Max(maxCols, cells.Length);

                // try parsing individual cells
                CellProto[] values = new CellProto[cells.Length];
                for (int c = 0; c < cells.Length; c++) {
                    string token = cells[c].Trim();
                    CellProto cell = new CellProto();
                    values[c] = cell;

                    if (token.Length == 0) {
                        continue;
                    }

                    if (int.TryParse(token, out int parsed)) {
                        cell.Value = parsed;
                        continue;
                    }

                    // not an integer, must be a formula...
                    if (!ParseFunction(token, out cell.Name, out cell.Dependencies)) {
                        throw new FormatException($"Invalid value at row {r}, column {c}: '{cells[c]}'");
                    }

                    if (!KnownFunctions.ContainsKey(cell.Name)) {
                        throw new FormatException($"Unknown function name '{cell.Name}' at row {r}, column {c}!");
                    }
                }

                rows.Add(values);
            }

            var sheet = new Parasheet(rows.Count, maxCols, minCost, maxCost, randomSeed);
            for (int r = 0; r < sheet.RowCount; r++) {
                CellProto[] rowCells = rows[r];
                for (int c = 0; c < sheet.ColumnCount; c++) {
                    if (c < rowCells.Length) {
                        CellProto cell = rowCells[c];
                        if (cell.Name != null) {
                            var func = KnownFunctions[cell.Name];
                            sheet.GetCell(r, c).SetFunction(func, cell.Dependencies!.Select(d => sheet.GetCell(d.Row, d.Column)));

                        }
                        else {
                            sheet.GetCell(r, c).SetValue(cell.Value);
                        }
                    }
                }
            }

            // let's make sure all the formulas are evaluated at least once (in case there are any)
            for (int r = 0; r < sheet.RowCount; r++) {
                for (int c = 0; c < sheet.ColumnCount; c++) {
                    (sheet.GetCell(r, c) as Cell)?.Initialize();
                }
            }

            return sheet;
        }

        /// <summary>
        /// Print the contents of the cells (values) in a grid to standard output.
        /// Cells computed from formulas have the values prefixed by '='.
        /// The first row and column holds column and row indices respectively.
        /// </summary>
        public void Print()
        {
            // prepare string representation for each cell
            string[,] tokens = new string[RowCount+1, ColumnCount+1];
            tokens[0, 0] = ""; 
            int maxLen = 1; // max cell length

            for (int c = 0; c < ColumnCount; ++c) {
                tokens[0, c+1] = c.ToString();
                maxLen = Math.Max(maxLen, tokens[0, c].Length);
            }

            for (int r = 0; r < RowCount; ++r) {
                tokens[r+1, 0] = r.ToString();
                maxLen = Math.Max(maxLen, tokens[r + 1, 0].Length);
                for (int c = 0; c < ColumnCount; ++c) {
                    if (cells[r, c].IsInconsistent) {
                        throw new Exception($"Cell {r}%{c} is in inconsistent state during printout.");
                    }

                    string token = (cells[r, c].CellFunction == null ? "" : "=") + cells[r, c].GetValue().ToString();
                    tokens[r+1, c+1] = token;
                    maxLen = Math.Max(maxLen, token.Length);
                }
            }

            // print the tokens to the console
            for (int r = 0; r <= RowCount; ++r) {
                for (int c = 0; c <= ColumnCount; ++c) {
                    Console.Write(tokens[r, c].PadLeft(maxLen, ' '));
                    Console.Write(c == 0 ? '|' : ' ');
                }
                Console.WriteLine();
                if (r == 0) {
                    Console.WriteLine("".PadRight((maxLen+1) * (RowCount+1), '-'));
                }
            }
        }
    }
}
