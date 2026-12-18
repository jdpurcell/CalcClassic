# Layout changes and preferences

Standard and Scientific are layouts. Hex, Dec, Oct and Bin are [number bases](bases.md) within Scientific. Changing base converts a value. Changing layout starts a fresh calculation.

## State across transitions

| State | Switch between Standard and Scientific | Relaunch |
| --- | --- | --- |
| Layout | Use the selected layout | Restore last saved layout, initially Standard |
| Digit grouping | Keep the current choice | Restore last saved choice, initially off |
| Decimal and grouping symbols | Follow regional settings | Read current regional settings |
| Entry and result | Start at zero in decimal | Start at zero in decimal |
| Pending operation, repeat, parentheses and deferred operations | Clear all | Start empty |
| Memory | Keep the exact value and M indicator | Zero, no indicator |
| Angle unit and word size | Remember both for the session | Degrees and Qword |
| Inv, Hyp and forced scientific display (F-E) | Turn off | Off |
| Statistics | Hide the box and keep observations for the session | Closed and empty |

Apply these rules only when the layout actually changes. Selecting the current layout leaves every field untouched. In particular, selecting Scientific while editing Hex keeps Hex. If an arithmetic error is displayed, reject layout and grouping commands until C or CE, leaving saved preferences unchanged.

### Switching layouts

Start a new calculation without evaluating unfinished work. Clear the editable text, operator history and all nested groups together. Show the local equivalent of `0.`. The next digit starts an entry and equals alone leaves zero. Examples follow.

- After `12 × 4`, switch to Scientific and press `3 =`. Expect 3.
- After `12 + 3 =`, switch to Scientific and press equals. Expect 0.
- In Scientific, select Hex and Byte, enter FF and store it in memory. Switch to Standard. Expect zero with M visible. MR gives 255. Returning to Scientific starts in decimal and selecting Hex restores Byte.
- Store one third, switch layouts, recall and multiply by three. Expect 1. Memory retains the underlying number.

When switching to Standard, hide the [Statistics Box](statistics.md) and disable its commands. Returning to Scientific leaves it hidden until Sta restores the list and selection. Explicit Close ends the statistics session. CAD clears the list. Exiting discards it. No statistics data is stored in preferences.

### Formatting changes

Grouping is one preference shared by both layouts and all bases. Reformat immediately using the [number formatting rules](numbers.md). Preserve entry position, typed zeros, exponent, precision, pending and repeat operations, modifiers, memory and observations. For example, `1234 . 50 Group 6` shows `1,234.506`. After `12 + Group` keep 12 visible and let equals produce 24.

On a regional setting change, update separators and grouping without parsing the old display or committing the entry. With grouping on, `1,234.50` becomes `1.234,50` under a decimal-comma profile. Typing 6 then gives `1.234,506`. An unchanged settings notification has no effect.

### Saving and restoration

Save each layout or grouping change independently when accepted. A missing, invalid or unreadable preference uses its own default. Preserve the other valid choice. If saving fails, keep the user's choice for this session. On the next launch use whatever was successfully stored. The storage mechanism is platform-specific. Never save calculation contents as preferences.

## Acceptance cases

The [78 cases](../Tests/spec/mode-cases.tsv) start independently. Blank input settings mean absent. For these fixtures, layout 0 means Scientific and 1 means Standard. UseSep 1 enables grouping and 0 disables it. Values labeled text or short simulate invalid types or sizes. Ignore the `legacy_layout` and `legacy_UseSep` columns even when the current preferences are missing. Deny 1 makes the store inaccessible.

Split actions on spaces. Expand digit runs, including A–F in Hex. Clear and ClearEntry denote the editing commands. C and CE in a hexadecimal digit run denote digits. Group toggles grouping, F-E toggles forced scientific display, and Restart relaunches with the same settings store. US and EU simulate live regional notifications using a decimal period and comma respectively, with the other symbol grouping in threes. Begin with US.

Compare the final layout, display, exact memory, grouping, radix, width, angle (0 degrees, 1 radians, 2 gradians), formatting and modifier flags, error, parenthesis depth, number of deferred operations, pending operation flag, open box and visible observation count. In this table, opening Standard hides the box and reports zero visible rows. The list survives. Minimizing Scientific is a separate window event in the [UI cases](ui.md). MT32–MT33 check the list after reopening.
