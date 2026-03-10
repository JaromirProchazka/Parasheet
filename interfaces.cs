namespace Parasheet
{
    /// <summary>
    /// Interface that all Parasheet cells must implement.
    /// The methods are not thread-safe. The updater must make sure that at most one thread (Task)
    /// operates on a cell at any given time.
    /// </summary>
    public interface ICell
    {
        /// <summary>
        /// Zero-based row index within the sheet.
        /// </summary>
        int Row { get; }

        /// <summary>
        /// Zero-based column index within the sheet.
        /// </summary>
        int Column { get; }

        /// <summary>
        /// Gets the collection of cells that this cell's value directly depends on.
        /// </summary>
        /// <returns>Enumerable collection of cell objects.</returns>
        IEnumerable<ICell> GetDependencies();

        /// <summary>
        /// Gets the collection of cells that directly depend on this cell's value.
        /// </summary>
        /// <returns>Enumerable collection of cell objects.</returns>
        IEnumerable<ICell> GetDependents();

        /// <summary>
        /// Retrieves the current integer value.
        /// </summary>
        int GetValue();

        /// <summary>
        /// Sets an integer value for this cell.
        /// If the cell was a function, it becomes a literal.
        /// </summary>
        /// <param name="value">New value to be set.</param>
        void SetValue(int newValue);

        /// <summary>
        /// Assigns a calculation function and its dependent cells.
        /// If the cell was a literal, it becomes a function.
        /// The cell does not update its value, the updater is responsible for calling UpdateValue() later.
        /// </summary>
        /// <param name="function">A delegate that computes an integer value based on a collection of cells.</param>
        /// <param name="dependencies">The cells that the function depends on.</param>
        void SetFunction(Func<IEnumerable<ICell>, int> function, IEnumerable<ICell> dependencies);

        /// <summary>
        /// If the cell contains a formula, this method evaluates it and updates the cell's value accordingly.
        /// If the cell is a literal, this method does nothing.
        /// </summary>
        /// <returns>True if the value was actually updated (new value was computed), false otherwise (value remains unchanged).</returns>
        bool UpdateValue();
    }

    /// <summary>
    /// Interface that all para-sheets must implement.
    /// The sheet is desigend as fixed-sized and all its methods must be thread-safe.
    /// </summary>
    public interface IParasheet
    {
        /// <summary>
        /// Gets the number of rows in the collection.
        /// </summary>
        int RowCount { get; }

        /// <summary>
        /// Gets the number of columns in the collection.
        /// </summary>
        int ColumnCount { get; }

        /// <summary>
        /// Gets the cell at the specified row and column.
        /// </summary>
        /// <param name="row">Zero-based row index.</param>
        /// <param name="column">Zero-based column index.</param>
        /// <returns>The cell at the specified position</returns>
        ICell GetCell(int row, int column);
    }

    public struct Coordinates
    {
        public readonly int Row;
        public readonly int Column;
        public Coordinates(int row = -1, int column = -1)
        {
            Row = row;
            Column = column;
        }
    }

    /// <summary>
    /// Interface for the updating algorithm that recalculates cell values when a change occurs.
    /// The algorithm is separated from the data structures to allow for different independent implementations
    /// (namely a serial and parallel one).
    /// </summary>
    public interface IParasheetUpdater
    {
        /// <summary>
        /// Associate existing sheet with the updater and all subsequent updates are performed on this sheet.
        /// The updater may perform some initialization work on the sheet before it can be used for updates.
        /// This method is called in the main thread before the time measurement starts.
        /// </summary>
        void AttachSheet(IParasheet sheet);

        /// <summary>
        /// Performs a value update on a tagret cell, recomputes all dependencies in the sheet.
        /// </summary>
        /// <param name="row">of the target cell</param>
        /// <param name="column">of the target cell</param>
        /// <param name="value">New value to be written in the target cell</param>
        /// <returns>Task that represents the update operation, null if the updater performed the job synchronously.</returns>
        Task? UpdateValue(int row, int column, int value);
    }
}
