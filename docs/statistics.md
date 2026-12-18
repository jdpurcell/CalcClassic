# Scientific mode · Statistics Box

The Statistics Box holds one ordered list of numeric observations. The main calculator supplies new values and displays calculated statistics. The examples use decimal [Scientific mode](scientific.md).

## Working with data

| Action | Effect |
|---|---|
| Sta | Open an empty Statistics Box or restore one hidden by a [layout change](modes.md). If already open, bring it forward without resetting the list or ending an entry. |
| Dat | Commit the current operand, append a copy, select the new last row and update n. The next digit begins a fresh entry. |
| Select a row | Change only the selection. Count rows from the top, including duplicate values. |
| LOAD or double-click | Copy the selected value to the main display as a completed operand. Keep the row and selection. The next digit replaces the value. |
| CD | Delete only the selected row. Select the row that takes its position, or the preceding row if the deleted row was last. |
| CAD | Remove all observations and clear the selection. Keep the box open. |
| RET | Return input focus to the calculator. Keep the box, data and selection intact. |
| Close | End the statistics session and discard its observations. Reopening starts empty. |

The count n always equals the number of rows. Empty lists have no selection. Reject CD and LOAD without a selection. CAD on an empty list is harmless. Deleting a row or clearing the list leaves the main display and calculator memory untouched. Leaving Scientific mode hides the box and retains the list until explicit Close or exit. RET provides a way to resume calculation without discarding data.

Store each observation at the precision of its underlying value. Format its label as a committed number. For example, entering `1.20` and pressing Dat adds a row labeled `1.2`. Storing 1 ÷ 3 and loading it later must still allow multiplication by 3 to give 1. Preserve insertion order, zeros, signs and duplicates. Selecting a row never limits a statistic to that row.

## Calculations

For values x₁ through xₙ, let μ be their arithmetic mean. Each command uses all stored observations exactly once, including duplicates. The currently displayed operand participates only if it was added with Dat.

| Command | Meaning | Result | Minimum n |
|---|---|---|---:|
| Sum | Sum | Σxᵢ | 0 |
| Inv Sum | Sum of squares | Σxᵢ² | 0 |
| Ave | Arithmetic mean | Σxᵢ / n | 1 |
| Inv Ave | Mean square | Σxᵢ² / n | 1 |
| s | Sample standard deviation | √(Σ(xᵢ − μ)² / (n − 1)) | 2 |
| Inv s | Population standard deviation | √(Σ(xᵢ − μ)² / n) | 1 |

For the list **2, 4**, Sum gives 6, Inv Sum gives 20, Ave gives 3 and Inv Ave gives 10. Sample deviation is √2 and population deviation is 1. Inv Ave stops after division. It does not take the square root.

An empty sum is zero. With one observation the population deviation is zero. An unavailable statistic reports how many values are required. Leave the current operand, pending expression, memory and data intact so the user can add an observation immediately. No arithmetic error reset is needed.

Apply the [numeric display rules](numbers.md) to completed results. Avoid losing small differences between large observations. The pair 10³⁰ and 10³⁰ + 2 has the same standard deviations as 2 and 4. Equal values have zero deviation whenever the requested statistic is defined.

## Interaction with the calculator

- While the box is closed, Dat, Ave, Sum and s are unavailable. With it open, Inv selects the alternate calculation once. Dat still appends one value with Inv active. These four commands clear Inv and preserve Hyp, including an insufficient-data response (ST04 and ST06).
- A statistic replaces the current operand without changing the list or selection. Use Dat explicitly to append the result. For example, `Sta 2 Dat 3 Dat Sum Dat` leaves the rows 2, 3 and 5.
- A statistic or LOAD can supply the right operand of a pending calculation. With 2 and 3 stored, `10 + Sum =` gives 15. Selecting the first row and using LOAD instead of Sum gives 12.
- Dat does not evaluate an outstanding binary operation. With an entered right operand, `9 + 3 Dat =` records 3 and gives 12. When still waiting for that operand, Dat records the visible left value and keeps waiting. Thus `9 + Dat =` records 9 and gives 18.
- C and CE retain the list. CAD leaves ordinary calculator memory intact. Changing memory does not insert an observation.

## Acceptance cases

The [98 cases](../Tests/spec/statistics-cases.tsv) start from a fresh decimal Scientific session. Read the button tokens left to right. `#2` selects row two and `Double` activates the selected row. A selected index of 0 means no selection. The values column contains exact rationals, separated by vertical bars. The displayed result compares numerically. The tokens `need-1` and `need-2` denote insufficient data and specify the minimum count. Check the open state, count, selection, ordered values, memory, Inv, Hyp and number of rejected actions independently.
