import sys
import random
import csv
import argparse
import copy


class Cell:
    def __init__(self, row, col, value=0):
        self.row = row
        self.col = col
        self.idx = -1  # not assigned yet
        self.value = value
        self.dependencies = []
        self.dependents = []

    def __str__(self):
        if self.dependencies:
            fncs = ['SUM', 'MIN', 'MAX']
            fnc = fncs[random.randint(0, len(fncs) - 1)]
            return f"{fnc} {' '.join(f'{d.row}%{d.col}' for d in self.dependencies)}"
        return str(self.value)

    def get_coordinates(self):
        return f"{self.row}%{self.col}"

    def add_dependency(self, cell: 'Cell'):
        self.dependencies.append(cell)
        cell.dependents.append(self)

    def clear_dependencies(self):
        for dep in self.dependencies:
            dep.dependents.remove(self)
        self.dependencies.clear()


def _linearize_cells(data):
    '''
    Linearize cells and shuffle them.
    Cell idx values are assigned positions in this new order.
    '''
    cells = [cell for row in data for cell in row]
    random.shuffle(cells)
    for i in range(len(cells)):
        cells[i].idx = i
    return cells


def _distribute_degrees(cell_count, functions):
    degrees = [1 for _ in range(functions)]
    for _ in range(cell_count):
        i = random.randint(0, functions - 1)
        degrees[i] += 1

    for i in range(functions-1, 0, -1):
        max_deg = cell_count - i - 1
        over = degrees[i] - max_deg
        if over > 0:
            degrees[i] -= over
            for _ in range(over):  # redistribute overflow
                degrees[random.randint(0, i-1)] += 1
    if degrees[0] > cell_count - 1:
        degrees[0] = cell_count - 1
    return degrees


def generate_random(data, functions: int, avg_degree: float = 1.5):
    '''
    Generate a random grid of cells with specified number of functions.
    All values are covered by at least one function.
    Each cell gets linear (random) index to ensure acyclic dependencies
    (a function at index i can only depend on cells with index > i).
    '''
    if functions <= 0:
        return

    # linearize, shuffle, and split cells into functions and values
    cells = _linearize_cells(data)
    if functions >= len(cells):
        functions = len(cells) - 1

    cell_count = len(cells)
    degrees = _distribute_degrees(int(cell_count * avg_degree), functions)

    # lets make sure all values are covered by at least one function
    candidates = []
    for i in range(functions):
        for j in range(degrees[i]):
            candidates.append(i)
    random.shuffle(candidates)

    for cell in cells[functions:]:
        i = candidates.pop()
        cells[i].add_dependency(cell)
        degrees[i] -= 1

    for i in range(functions):
        candidates = [j for j in range(functions, cell_count)
                      if cells[j] not in cells[i].dependencies]
        random.shuffle(candidates)
        for j in range(degrees[i]):
            cells[i].add_dependency(cells[candidates[j]])


def plan_random(data, steps: int, print_frequency: float = 0.1,
                min_val: int = 0, max_val: int = 9):

    print(f"Planning {steps} steps with print_freq={print_frequency}, "
          f"min_val={min_val}, max_val={max_val}")

    # prepare cell list
    cells = [cell for row in data for cell in row]
    cells.sort(key=lambda c: c.idx)  # ensure order to keep the graph acyclic
    plan = []
    for _ in range(steps):
        candidates = list(filter(lambda c: len(c.dependencies) == 0, cells))
        if not candidates:
            raise ValueError("No candidate cells available for update!")

        cell = random.choice(candidates)
        cell.value = random.randint(min_val, max_val)
        plan.append(copy.copy(cell))

        # printing
        if print_frequency >= 1.0:
            plan.append(None)
        elif print_frequency > 0.0 and random.random() < print_frequency:
            plan.append(None)

    return plan


def generate_grid(data: list):
    '''
    First column are values, remaining columns are functions. Each function
    depends on the previous column +- one row (i.e., up to 3 dependencies).

    '''
    rows = len(data)
    cols = len(data[0]) if rows > 0 else 0
    for r in range(rows):
        for c in range(cols-1):
            data[r][c+1].add_dependency(data[r][c])
            if r > 0:
                data[r][c+1].add_dependency(data[r-1][c])
            if r < rows - 1:
                data[r][c+1].add_dependency(data[r+1][c])


def generate_clusters(data: list, clusters: int):
    '''
    Generate clusters of cells where each cluster has one value cell
    and the rest are functions depending on that value and/or each other.
    '''
    cells = _linearize_cells(data)
    clusters = min(clusters, len(cells) // 2)  # at least 2 cells per cluster
    min_size = len(cells) // clusters
    sizes = [min_size for _ in range(clusters)]
    remaining = len(cells) - min_size * clusters
    for _ in range(remaining):
        i = random.randint(0, clusters - 1)
        sizes[i] += 1

    offset = 0
    for c in range(clusters):
        cluster_cells = cells[offset:offset + sizes[c]]
        offset += sizes[c]
        for i in range(1, len(cluster_cells)):
            candidates = cluster_cells[:i]  # only depend on previous cells
            deps = random.sample(candidates, random.randint(1, len(candidates)))
            for dep in deps:
                cluster_cells[i].add_dependency(dep)


def plan_clusters(data: list, steps: int, print_frequency: float = 0.1,
                  min_val: int = 0, max_val: int = 9):

    print(f"Planning {steps} updates of clusters with print_freq={print_frequency}, "
          f"min_val={min_val}, max_val={max_val}")

    # prepare cell list
    cells = [cell for row in data for cell in row]
    cells = list(filter(lambda c: len(c.dependencies) == 0, cells))  # values
    if not cells:
        raise ValueError("No value cells available for update!")

    # number of independent updates between printing steps
    if print_frequency <= 0.0:
        print_steps = steps
    else:
        print_steps = min(len(cells), int(1.0 / print_frequency))
        print_steps = max(1, print_steps)

    plan = []
    while steps > 0:
        cur_steps = min(steps, print_steps)
        for c in random.sample(cells, cur_steps):
            c.value = random.randint(min_val, max_val)
            plan.append(copy.copy(c))

        steps -= cur_steps
        if steps > 0:
            plan.append(None)  # print step

    return plan


def generate_layers(data: list, functions: int, layers: int):
    '''
    Generate a layered structure of functions where each cell in a layer depends on
    all cells in the previous layer. The first layer contains only value cells.
    '''
    cells = _linearize_cells(data)
    functions = min(functions, len(cells) - 1)
    layer_size = functions // layers
    if layer_size == 0:
        raise ValueError("Invalid parameters, functions // layers must be > 0.")

    last_layer = cells[:layer_size]
    cells = cells[layer_size:]
    while cells:
        size = min(layer_size, len(cells))
        new_layer = cells[:size]
        cells = cells[size:]

        for cell in last_layer:
            for dep in new_layer:
                cell.add_dependency(dep)


def write_csv(filename: str, separator: str, data: list):
    with open(filename, "w", newline="", encoding="utf-8") as f:
        writer = csv.writer(f, delimiter=separator)
        writer.writerows(data)


def write_plan(filename: str, steps: list[Cell]):
    with open(filename, "w", newline="") as f:
        for step in steps:
            if step is None:
                f.write("P\n")
            else:
                f.write(f"{step.get_coordinates()}\t{str(step)}\n")


def generate():
    parser = argparse.ArgumentParser(description="Generate test files.")
    parser.add_argument("prefix", type=str, help="Prefix for generated files")
    parser.add_argument("--rows", type=int, default=10, help="Number of rows")
    parser.add_argument("--cols", type=int, default=10, help="Number of cols")
    parser.add_argument("--pattern", type=str, default="random",
                        help="Generation pattern (random, grid, clusters, layers)")
    parser.add_argument("--min", type=int, default=0, help="Minimum value")
    parser.add_argument("--max", type=int, default=9, help="Maximum value")
    parser.add_argument("--functions", type=int, default=0,
                        help="Number of functions on the random pattern")
    parser.add_argument("--avg-degree", type=float, default=2,
                        help="Average number of dependencies per function (only for random pattern)")
    parser.add_argument("--clusters", type=int, default=64,
                        help="Number of clusters of cells (only for clusters pattern)")
    parser.add_argument("--layers", type=int, default=4,
                        help="Number of layers (only for layers pattern)")
    parser.add_argument("--steps", type=int, default=10,
                        help="Number of steps in the update plan")
    parser.add_argument("--print-frequency", type=float, default=0.1,
                        help="Print frequency in the update plan")
    parser.add_argument("--separator", type=str, default=";",
                        help="CSV separator used in the generated file")
    args = parser.parse_args()
    if args.rows * args.cols < 6:
        print("At least 6 cells are required to generate a meaningful test file.", file=sys.stderr)
        sys.exit(1)
    if args.steps < 1:
        print("At least 1 step is required in the update plan.",
              file=sys.stderr)
        sys.exit(1)

    # prepare a grid of cells
    print(f"Preparing a sheet with {args.rows} x {args.cols} cells...")
    data = [[Cell(r, c, random.randint(args.min, args.max))
             for c in range(args.cols)]
            for r in range(args.rows)]

    if args.pattern == "grid":
        print("Generating a regular left->right grid pattern...")
        generate_grid(data)
    elif args.pattern == "random":
        print(f"Generating random values and {args.functions} functions...")
        generate_random(data, args.functions, avg_degree=args.avg_degree)
    elif args.pattern == "clusters":
        print(f"Generating {args.clusters} clusters of cells...")
        generate_clusters(data, args.clusters)
    elif args.pattern == "layers":
        print(f"Generating a layered structure with {args.layers} layers and "
              f"{args.functions} functions...")
        generate_layers(data, args.functions, args.layers)
    else:
        print(f"Unknown pattern: {args.pattern}", file=sys.stderr)
        sys.exit(1)

    print(f"Writing output files {args.prefix}.csv and {args.prefix}.plan...")
    write_csv(f"{args.prefix}.csv", args.separator, data)

    plan = None
    if args.pattern == "random" or args.pattern == "grid" or args.pattern == "layers":
        plan = plan_random(data, args.steps,
                           print_frequency=args.print_frequency,
                           min_val=args.min,
                           max_val=args.max)
    elif args.pattern == "clusters":
        plan = plan_clusters(data, args.steps,
                             print_frequency=args.print_frequency,
                             min_val=args.min,
                             max_val=args.max)

    if plan is not None:
        write_plan(f"{args.prefix}.plan", plan)


if __name__ == "__main__":
    generate()
