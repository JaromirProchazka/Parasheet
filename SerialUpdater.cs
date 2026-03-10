namespace Parasheet
{
    /// <summary>
    /// Baseline serial implementation of the updater algorithm.
    /// </summary>
    internal class SerialUpdater : IParasheetUpdater
    {
        /// <summary>
        /// Attached sheet on which the updates will be performed. Must be set before any update is executed.
        /// </summary>
        private IParasheet? sheet;

        public void AttachSheet(IParasheet sheet)
        {
            this.sheet = sheet;
        }

        /// <summary>
        /// Helper method to perform a breadth-first traversal of the dependency graph, starting from the updated cell.
        /// If a cell's value changes, we add its dependents to the queue to be updated as well.
        /// </summary>
        private void Recalculate(ICell updatedCell)
        {
            // initialize queue
            var queue = new Queue<ICell>();
            foreach (ICell c in updatedCell.GetDependents()) {
                queue.Enqueue(c);
            }

            // perform BFS using the queue, updating cells as we go
            while (queue.Count > 0) {
                var cell = queue.Dequeue();
                if (cell.UpdateValue()) {
                    foreach (var c in cell.GetDependents()) {
                        queue.Enqueue(c);
                    }
                }
            }
        }

        public Task? UpdateValue(int row, int column, int value)
        {
            if (sheet == null) {
                throw new InvalidOperationException("No sheet attached to updater");
            }

            var updatedCell = sheet.GetCell(row, column);
            updatedCell.SetValue(value);
            Recalculate(updatedCell);
            return null; // this is serial version; parallel/async version could return a task
        }
    }
}