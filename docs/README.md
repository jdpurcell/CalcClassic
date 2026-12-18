# Classic calculator behavior specification

These pages describe what a user should see after each action. The specification is based on reverse engineering Windows Vista Calculator. It includes a few deliberate changes, such as allowing users to cancel a long calculation directly. Use the rules and bundled examples as the target for a new implementation.

## Where to start

Start with [Standard mode](standard.md) and [decimal numbers](numbers.md). Keep the editable text, the underlying value and the formatted display distinct. For example, entering `12` and entering `12.` both show `12.`. Pressing Backspace gives `1.` in the first case and `12.` in the second. Copy also distinguishes the two entries.

Next, try `2 + 3 × 4 = =` in both layouts. This sequence checks when to evaluate an operation and which operand to reuse.

| Layout | After × | First equals | Second equals |
| --- | --- | --- | --- |
| Standard | 5 | 20 | 80 (multiply by 4 again) |
| Scientific | 3 | 14 | 26 (add 12 again) |

## Reference

| Topic | Rules and examples | Acceptance cases |
| --- | --- | --- |
| [Standard mode](standard.md) | Entry, immediate arithmetic, repeat, percent, memory, errors and cancellation | [Basic](../Tests/spec/standard-cases.tsv) · [Boundaries](../Tests/spec/standard-boundaries.tsv) |
| [Decimal numbers](numbers.md) | Entry limits, working precision, rounding, notation and grouping | [Numbers](../Tests/spec/number-cases.tsv) |
| [Scientific mode](scientific.md) | Precedence, parentheses, angle units, Inv and Hyp | [Expressions](../Tests/spec/scientific-cases.tsv) |
| [Scientific functions](functions.md) | Domains, accuracy, powers, roots, factorial and angle conversion | [Functions](../Tests/spec/function-cases.tsv) |
| [Number bases](bases.md) | Conversion, word widths, overflow, shifts and logic | [Bases](../Tests/spec/base-cases.tsv) |
| [Statistics](statistics.md) | Observations, selection, calculations and insufficient data | [Statistics](../Tests/spec/statistics-cases.tsv) |
| [Layouts and preferences](modes.md) | What resets or survives a layout change, formatting change or relaunch | [Modes](../Tests/spec/mode-cases.tsv) |
| [Copy and paste](clipboard.md) | Clipboard text, localized numbers, expression syntax and rejection | [Clipboard](../Tests/spec/clipboard-cases.tsv) |
| [Keyboard](keyboard.md) | Shortcuts, focus and key repeat | [Keys](../Tests/spec/keyboard-cases.tsv) |
| [Interface](ui.md) | Keypad layout, menus, feedback, accessibility and window behavior | [Controls](../Tests/spec/ui-cases.tsv) |

## Using the acceptance cases

Each topic explains how to interpret its table. For a new test runner, read the UTF-8 files as tab-separated text, preserve empty fields and leave quotation marks intact. Decode the clipboard JSON fields after splitting the row.

- Start each row independently. Identify a case by filename and `id` together. Where present, `basis` is metadata. Apply the same checks to `core` and numbered rows.
- Use the input channel specified by the table. In Scientific button sequences, `^` means power. On the keyboard, `^` means XOR and `Y` means power. Pasted expressions accept neither shortcut.
- Compare exact text where specified, including trailing separators and zeros. For numeric checks, preserve the precision of the expected value. Check error categories independently of localized messages.
- Check the state after the sequence, including pending operations, memory and modifiers where specified. Two sessions showing the same number can respond differently to the next key.

Check [cancellation](standard.md#checking-cancellation), [physical keyboard input](keyboard.md#verification) and [the running interface](ui.md#checks-for-a-running-interface) on each target platform.
