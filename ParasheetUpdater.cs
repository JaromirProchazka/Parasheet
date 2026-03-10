using System.Collections.Concurrent;

namespace Parasheet
{
    /// <summary>
    /// Baseline serial implementation of the updater algorithm.
    /// </summary>
    internal class ParasheetUpdater : IParasheetUpdater
    {
        /// <summary>
        /// Attached sheet on which the updates will be performed. Must be set before any update is executed.
        /// </summary>
        private IParasheet? sheet;
        //private List<CancellationTokenSource>? CancelTokens;

        //private CancellationTokenSource CancelToken(int row, int column) => CancelTokens[((row) * sheet.ColumnCount) + (column)];
        //private CancellationTokenSource getCancelToken(ICell c) => CancelToken(c.Row, c.Column);
        //private static List<CancellationTokenSource> makeSheetCancelTokens(IParasheet? sheet)
        //{
        //    if (sheet == null)
        //        return new List<CancellationTokenSource>();

        //    var s = sheet.ColumnCount * sheet.RowCount;
        //    List<CancellationTokenSource> ct = new List<CancellationTokenSource>(s);
        //    for (int i = 0; i < s; i++)
        //        ct.Add(new CancellationTokenSource());
        //    return ct;
        //}
        public void AttachSheet(IParasheet sheet)
		{
			this.sheet = sheet;
			//CancelTokens = ParasheetUpdater.makeSheetCancelTokens(sheet);
        }

        /// <summary>
        /// Helper method to perform a breadth-first traversal of the dependency graph, starting from the updated cell.
        /// If a cell's value changes, we add its dependents to the queue to be updated as well.
        /// </summary>
        private void Recalculate(ICell updatedCell)
        {
            // initialize queue
            var queue = new ConcurrentQueue<IEnumerable<ICell>>();
			queue.Enqueue(updatedCell.GetDependents());

            //foreach (ICell c in updatedCell.GetDependents()) {
            //    queue.Enqueue(c);
            //}
			//while (queue.Count > 0) {
			//    var cell = queue.Dequeue();
			//    if (cell.UpdateValue()) {
			//        foreach (var c in cell.GetDependents()) {
			//            queue.Enqueue(c);
			//        }
			//    }
			//}

			// perform BFS using the queue, updating cells as we go
			while (queue.TryDequeue(out var cells))
			{
                Parallel.ForEach(cells, cell =>
                {
                    if (cell.UpdateValue())
                    {
                        queue.Enqueue(cell.GetDependents());
                    }
                });
			}
		}

        public Task? UpdateValue(int row, int column, int value)
        {
            if (sheet == null) {
                throw new InvalidOperationException("No sheet attached to updater");
            }

            var updatedCell = sheet.GetCell(row, column);
            updatedCell.SetValue(value);
            var updating = Task.Run(() =>
                Recalculate(updatedCell)
            );

            return updating; // this is serial version; parallel/async version could return a task
        }
    }
}
