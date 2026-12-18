# Calculator interface

The main window has one numeric display, a status area and a keypad. Standard and Scientific share the same entry, editing and memory actions. Use the [layout rules](modes.md) for state changes and the [keyboard rules](keyboard.md) for shortcuts.

## Main window

Right-align the read-only, single-line value. Keep the sign, decimal separator, fractional zeros and exponent legible. Use [numeric formatting](numbers.md) to determine the text. Allow horizontal scrolling for long values and keep the active end visible during entry. Make the full value accessible to assistive technology. Copy uses the [clipboard rules](clipboard.md) regardless of scrolling.

Keep the following status information separate from the number.

- Show M exactly while memory is nonzero. Clear and CE retain it. MC removes it.
- In Scientific, show the number of unmatched opening parentheses, for example `(=2`. Hide the indicator at zero. Keep it independent of M.
- Show Inv and Hyp as independent toggles. Reflect changes immediately when a function consumes a modifier. Show the active base and angle or width as mutually exclusive choices within each group.

Keep Backspace, CE and C together above the keypad. Keep the memory column next to the number pad. The following rows describe the familiar arrangement. Labels may be localized, and symbols can replace abbreviations.

| Standard | Memory | Digits and entry | Arithmetic | Function |
| --- | --- | --- | --- | --- |
| Top | MC | 7 8 9 | ÷ | √ |
| Second | MR | 4 5 6 | × | % |
| Third | MS | 1 2 3 | − | 1/x |
| Bottom | M+ | 0 ± decimal | + | = |

Scientific adds base and angle or width selectors below the display, followed by the status and editing controls. The extra function columns sit to the left of memory.

| Statistics | Functions | Memory or constant | Digits and entry | Operations |
| --- | --- | --- | --- | --- |
| Sta | F-E, (, ) | MC | 7 8 9 | ÷, Mod, And |
| Ave | dms, Exp, ln | MR | 4 5 6 | ×, Or, Xor |
| Sum | sin, xʸ, log | MS | 1 2 3 | −, Lsh, Not |
| s | cos, x³, n! | M+ | 0 ± decimal | +, =, Int |
| Dat | tan, x², 1/x | π | A B C D E F | |

## Availability and menus

Keep the digit grid stable. Disable invalid digits in place. Swap the angle and width choices in the same area and remove the inactive set from keyboard navigation. Reuse each group's last selection on return.

| State | Available digits | Visible choices | Decimal separator, F-E, dms, sin, cos, tan, Exp, π |
| --- | --- | --- | --- |
| Standard | 0–9 | None | Decimal separator only |
| Scientific Dec | 0–9 | Degrees, Radians, Grads | Enabled |
| Scientific Hex | 0–9 and A–F | Qword, Dword, Word, Byte | Disabled |
| Scientific Oct | 0–7 | Same widths | Disabled |
| Scientific Bin | 0–1 | Same widths | Disabled |

Keep Sta available in Scientific. Enable Ave, Sum, s and Dat while the Statistics Box is open. Minimizing the calculator temporarily hides an open box (UI45). Switching to Standard removes the controls and retains the list for Sta on return. Follow [statistics rules](statistics.md) for data requirements. A base change alone leaves the box open. Apply the same command checks to buttons, shortcuts and menu actions. An unavailable action must leave the entry and pending calculation intact.

- **Edit** offers Copy and Paste. Refresh Paste availability when opening the menu. Require text on the clipboard, then validate the contents on invocation.
- **View** offers Standard, Scientific and Digit grouping. In Scientific add the four bases and the active angle or width choices. Keep menu checks synchronized with the controls in both directions.
- **Help** offers calculator help and application information. Preserve the calculation when opening or dismissing either.

## Feedback, focus and window behavior

Give pointer and keyboard activation brief visual feedback. Trigger one command per activation. Show selected and unavailable states through shape, checks or styling in addition to color. For routine rejected input, use brief feedback without interrupting the user. On arithmetic failure show the localized error in the display and announce it. Keep C and CE available, block further calculation and disable Copy and Paste until recovery. Follow [error and cancellation rules](standard.md) for recovery and long-running work.

Keep keyboard focus on the control the user is navigating. Updating the display must not take focus from that control or the Statistics Box. Provide visible focus, predictable traversal, accessible names and checked or disabled states. Distinguish Clear from hexadecimal C, and name abbreviated actions such as MS and CE by function. Include the active meaning of modified functions, for example inverse sine. Use system text and background colors in high contrast.

On a layout change, retain the window's position where possible and keep controls reachable on the current screen. Allow larger text without clipping labels. Minimize the open Statistics Box with the calculator and restore it on return. Sta brings an existing box forward. RET returns input to the main calculator without closing the box. Switching to Standard hides the box. Minimize and restore alone must never discard observations.

## Verification

The [53 cases](../Tests/spec/ui-cases.tsv) start in Standard with grouping off. Apply the space-separated actions using the [mode case notation](modes.md), then the optional event. Text and Empty open Edit with or without clipboard text. Restore includes a preceding minimize. Close and RET target the Statistics Box.

In this table, menu values 106, 107 and 108 represent Standard, Scientific decimal and Scientific integer respectively. The digits column lists the base-valid keys. The decimal column tracks the separator separately. Functions covers the seven other decimal-only controls. Stats covers Ave, Sum, s and Dat. A dash means absent. Blank memory and depth mean hidden, and blank paste means the menu was not queried. Error cases check Paste separately from the base-dependent controls. In UI50, closed means there is no open statistics window in Standard. MT32–MT33 specify what happens to the data. The depth column checks the status indicator, separate from any opening parentheses temporarily shown in the main display.

### Checks for a running interface

1. Navigate to an operation using only the keyboard, press Space and verify one activation and a visible focus cue. Enter more digits without clicking the display.
2. Enter a long negative fraction with grouping enabled. Increase text size and verify that the sign and exponent are reachable, the full value is announced and Copy includes no grouping.
3. In high contrast distinguish selected, disabled and focused states. Verify that a screen reader distinguishes both C buttons in Hex and identifies the width selection.
4. Change the base from the menu and the width from the keypad. Reopen View and verify both checks. Switch to Dec and confirm that the hidden width choices no longer receive focus.
5. Store 7 and open two parentheses. Verify both indicators. Close the groups one at a time and confirm that only M remains.
6. Store observations, minimize and restore, then use RET. Confirm the list and selection survive. Change layouts near the screen edge and verify that all controls remain reachable.
7. Cause a division error and recover with CE. Confirm that the error is announced, the clipboard is untouched and Paste becomes available again if it contains text.
