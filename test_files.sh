#!/bin/bash

# Build Parasheet
echo "Building Parasheet..."
dotnet build -c Release ./Parasheet.sln
if [ $? -ne 0 ]; then
    echo "Build failed. Exiting."
    exit 1
fi
echo "Build succeeded."

# Paths
INPUT="C:\\Users\\jarom\\Desktop\\PG_EXER\\Para\\parasheet (2)\\data\\clusters-1k.csv"
PLAN="C:\\Users\\jarom\\Desktop\\PG_EXER\\Para\\parasheet (2)\\data\\clusters-1k.plan"

# Run first version (parasheet updater)
echo "Running parasheet updater..."
PARASHEET_STDOUT=$(mktemp)
PARASHEET_STDERR=$(mktemp)
./Parasheet --minCost 1000 --maxCost 20000 --updater parasheet "$INPUT" "$PLAN" \
    >"$PARASHEET_STDOUT" 2>"$PARASHEET_STDERR"

# Extract time from stderr (assuming it's the only number in stderr)
PARASHEET_TIME=$(grep -oE '[0-9]+(\.[0-9]+)?' "$PARASHEET_STDERR" | head -n1)
echo "Parasheet time: $PARASHEET_TIME s"

# Run second version (serial updater)
echo "Running serial updater..."
SERIAL_STDOUT=$(mktemp)
SERIAL_STDERR=$(mktemp)
./Parasheet --minCost 1000 --maxCost 20000 --updater serial "$INPUT" "$PLAN" \
    >"$SERIAL_STDOUT" 2>"$SERIAL_STDERR"

SERIAL_TIME=$(grep -oE '[0-9]+(\.[0-9]+)?' "$SERIAL_STDERR" | head -n1)
echo "Serial time: $SERIAL_TIME s"

# Compare outputs
if cmp -s "$PARASHEET_STDOUT" "$SERIAL_STDOUT"; then
    echo "OK"
else
    echo "NOK"
fi

# Compute speedup ratio
if [[ -n "$PARASHEET_TIME" && -n "$SERIAL_TIME" ]]; then
    SPEEDUP=$(awk "BEGIN {print $SERIAL_TIME / $PARASHEET_TIME}")
    echo "Speedup (serial / parasheet): $SPEEDUP"
else
    echo "Could not extract times."
fi

# Cleanup
rm "$PARASHEET_STDOUT" "$PARASHEET_STDERR" "$SERIAL_STDOUT" "$SERIAL_STDERR"