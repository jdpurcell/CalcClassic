# Keyboard input

Use the same calculator command for a shortcut and its corresponding button. Resolve it against the current mode, base and focus before changing any state. The tables use Windows key names. A plus sign between keys means hold them together. “Then” means release the first key or combination before pressing the next.

Menu and dialog access keys below follow the English Windows labels. The active window determines which commands receive input.

## Main calculator

| Keys | Action |
| --- | --- |
| 0–9 | Enter a digit allowed by the current base |
| Period or comma | Enter the configured decimal separator in Dec |
| `+` or keypad `+`, `-` (hyphen), `*`, `/` | Add, subtract, multiply, divide |
| Enter or = | Equals, including repeat |
| F9 | Change sign of the current entry or exponent |
| Backspace | Delete the last editable character |
| Delete | Clear entry (CE) |
| Esc | Clear calculation (C) when idle, request cancellation during a running calculation |
| R | Reciprocal |
| @ | Square root in Standard, square in Scientific, square root with Inv |
| % | Percentage in Standard, remainder in Scientific |
| X in decimal | Begin an exponent |
| Ctrl+M, Ctrl+P, Ctrl+R, Ctrl+L | Store, add to memory, recall, clear memory respectively |
| Ctrl+C or Ctrl+Insert | Copy |
| Ctrl+V or Shift+Insert | Paste |

Use the numeric keypad's digits, decimal, arithmetic keys and Enter like their main keyboard equivalents. Respond to the logical key delivered by the platform. With Num Lock off, keep navigation keys as navigation. Process a keystroke once even when the platform also supplies text for it. Both decimal keys work regardless of grouping. For example, typing `1 , 5` in a period locale produces `1.5`. Pasting `1,5` follows the stricter [clipboard rules](clipboard.md).

Use X for exponent entry in either layout when the base is decimal. E is reserved for Hex. Show `2.e+0` after `2 X`. Ignore redundant leading exponent zeros and limit the exponent magnitude to four digits. F9 changes the exponent sign, Backspace corrects its digits, and equals commits the value. For example, `1 X F9 3 Enter` gives 0.001.

## Scientific shortcuts

Single-letter shortcuts in both layouts accept shifted and unshifted forms, including R, X and the Hex digits A–F. Shift alone does not select Inv. Give explicit modified shortcuts priority, so Ctrl+R recalls memory and R computes a reciprocal.

| Keys | Action |
| --- | --- |
| F5, F6, F7, F8 | Hex, Dec, Oct, Bin respectively |
| F2, F3, F4 in Dec | Degrees, radians, gradians respectively |
| F2, F3, F4 outside Dec | Dword, Word, Byte respectively |
| F12 outside Dec | Qword |
| A–F in Hex | Enter hexadecimal digits, including C and E |
| ( and ) | Open and close a group |
| I, H | Toggle Inv and Hyp independently |
| S, O, T | Sine, cosine, tangent |
| N, L | Natural and base-10 logarithms |
| P, M, V | π, DMS conversion, toggle scientific display (F-E) |
| Y, #, ! | Power, cube, factorial |
| Semicolon (`;`) | Integer part |
| `&`, vertical bar (`\|`), `^`, `~`, `<` | AND, OR, XOR, NOT, left shift |

Apply [Scientific modifiers](scientific.md), [base restrictions](bases.md) and [statistics availability](statistics.md) as for buttons. For example, `2 Y 3 Enter` gives 8 while `2 ^ 3 Enter` gives 1. F2–F4 affect only the active selection. In decimal, F12 leaves an entry editable. Pressing S while entering 30 in Standard leaves the number editable and the next 2 produces 302.

Vista allowed some shortcuts for hidden functions. For example, `2 Y 3 =` computed 8 even in Standard. For consistency, only enable shortcuts for commands available in the current layout.

For an alternate function, press I (Inv) or H (Hyp) before the function key. For example, I then `<` shifts right, I then Y selects an indexed root, and H then S computes hyperbolic sine. See the [full modifier table](scientific.md#3-inv-hyp-and-angle-units).

## Statistics from the main calculator

Use these shortcuts with the **main Scientific window** focused. Ctrl+S brings the Statistics Box forward. Return focus to the calculator to enter values. Dat and the three calculations require an open box.

| Keys | Button | Action | With Inv active |
| --- | --- | --- | --- |
| Ctrl+S | Sta | Open or focus the Statistics Box | Same |
| Insert | Dat | Append the current operand | Same |
| Ctrl+A | Ave | Arithmetic mean | Mean of squares |
| Ctrl+T | Sum | Sum | Sum of squares |
| Ctrl+D | s | Sample standard deviation | Population standard deviation |

**Insert alone is Dat.** Ctrl+Insert copies and Shift+Insert pastes in both layouts. Neither clipboard shortcut adds a row. Plain Insert has no data-entry action in Standard or with the box closed. See [Statistics](statistics.md) for selection and minimum sample sizes.

## Statistics Box access keys

With the **Statistics Box** focused, hold Alt to see the underlined letters.

| Keys | Button | Action |
| --- | --- | --- |
| Alt+R | **R**ET | Return focus to the calculator. Keep the box open, including its data and selection. |
| Alt+L | **L**OAD | Load the selected observation into the calculator without removing it. |
| Alt+C | **C**D | Delete the selected observation. |
| Alt+A | C**A**D | Delete all observations and keep the box open. |

RET is the default button. Enter activates it when the list has focus. If another button has focus, Enter activates that button. Closing the box discards its data. Use RET to resume calculation with the data intact.

For example, in Scientific mode, press Ctrl+S, then Alt+R. Enter `4`, press Insert, enter `6`, press Insert, then press Ctrl+A. The display should show 5 and the list should still contain two observations.

## Menus and help

Press the Alt combination to open a menu, then press the indicated letter. In the View menu, the available letters depend on the layout and base.

| Open menu | Then press | Action |
| --- | --- | --- |
| Alt+E (Edit) | C or P | Copy or paste |
| Alt+V (View) | T or S | Standard or Scientific |
| Alt+V (View) | I | Toggle digit grouping |
| Alt+V (View), Scientific | H, D, O or B | Hex, Decimal, Octal or Binary |
| Alt+V (View), Scientific Dec | E, R or G | Degrees, Radians or Grads |
| Alt+V (View), Scientific outside Dec | Q, R, W or Y | Qword, Dword, Word or Byte |
| Alt+H (Help) | H or A | Help Topics or About Calculator |

**Ctrl+Shift+K** opens About Calculator directly. **F1** requests help through [Windows help handling](https://learn.microsoft.com/en-us/windows/win32/shell/wm-help). The separate “What’s This?” context menu specifies W when displayed.

## Long calculation prompt

In the original Vista prompt, Alt+C continues the calculation and Alt+S stops it. Continue is the default. Enter activates the default unless another button has focus. Esc invokes Stop through [Windows dialog key handling](https://learn.microsoft.com/en-us/windows/win32/dlgbox/dlgbox-programming-considerations).

For a responsive interface, let Esc [cancel the calculation directly](standard.md#5-errors-and-interruption) without waiting for a prompt.

## Focus, errors and repeat

Give active dialogs, menus and text fields first use of their keys. Keep shortcuts local to the calculator. In a text field, Ctrl+A selects text. In the main calculator with statistics open, it calculates an average. Preserve normal focus navigation and Space activation of focused buttons. Allow held digits and Backspace to repeat. Require a fresh press for equals, toggles, memory changes and other commands.

During a calculation error reject digits, arithmetic, memory, layout, grouping and clipboard actions. Disable Copy and Paste as specified in the [interface rules](ui.md). Esc clears the calculation. Delete recovers the entry using the [error recovery rules](standard.md#5-errors-and-interruption). Backspace cannot dismiss an error. Preserve memory. During cancellation apply the [interruption rules](standard.md).

## Verification

The [107 cases](../Tests/spec/keyboard-cases.tsv) start independently with empty memory, grouping off, Dec, degrees and Qword. Split keys on spaces, expand digit runs and treat `Num+` as keypad addition. These tokens describe keyboard shortcuts. For example, `^` invokes XOR and `Y` invokes power. In Scientific and function button sequences, `^` denotes power. In pasted text neither shortcut is valid. The paste field supplies private clipboard text. A blank copy field means no write. Compare exact final display, memory, radix, bits, angle (0 degrees, 1 radians, 2 gradians), Inv, Hyp, error flag and copied text. Profiles us and eu use period and comma decimal separators respectively.

Test physical input separately on each supported platform.

1. Enter 12 plus 3 entirely on the keypad and press keypad Enter once. Expect 15. A second distinct Enter gives 18.
2. With a decimal comma, type keypad 1, decimal, 5. Expect `1,5`. Check that a layout requiring Shift for + still adds once.
3. Hold I in Scientific. Inv turns on once. Release and press again to turn it off. Hold Backspace on 1234 and verify successive deletion.
4. Open Statistics with Ctrl+S, return focus to the main calculator, enter 4 and press Insert. Enter 6 and press Insert. Ctrl+A should give 5. Check that Shift+Insert pastes without adding an observation.
5. Open a modal dialog and press Esc. Verify that dismissing it leaves the underlying calculation intact.
