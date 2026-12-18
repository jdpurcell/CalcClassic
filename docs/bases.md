# Scientific mode · number bases and bitwise operations

[Scientific mode](scientific.md) supports hexadecimal (Hex), decimal (Dec), octal (Oct) and binary (Bin).

## 1. Value model

Start in decimal with Qword as the remembered width. Decimal mode supports signed and fractional numbers under the [decimal rules](numbers.md). Hexadecimal, octal and binary share a single **unsigned integer** interpretation at the selected width. Changing among them changes how the same bits are written. No separate signed mode is required.

| Size | Bits | Largest decimal value | Hex digits | Octal digits | First octal digit at full length |
|---|---:|---:|---:|---:|---|
| Byte | 8 | 255 | 2 | 3 | 1–3 |
| Word | 16 | 65,535 | 4 | 6 | 1 |
| Dword | 32 | 4,294,967,295 | 8 | 11 | 1–3 |
| Qword | 64 | 18,446,744,073,709,551,615 | 16 | 22 | 1 |

In nondecimal modes show the size controls in place of the angle controls. Preserve both selections when switching. Show zero as a single 0. Use uppercase A–F, no base prefix, no decimal separator and no leading padding. Optional grouping inserts spaces every four binary or hexadecimal digits, or every three octal digits, counting from the right. Decimal uses its regional settings.

### Converting a value

1. Commit the current entry under the old base. When entering a nondecimal mode, truncate toward zero and keep the low w bits. Equivalently use the unique remainder in [0, 2ʷ) after division by 2ʷ. Apply truncation before wrapping even for negative fractions.
2. Returning to decimal displays the unsigned value. It cannot recover discarded bits, signs or fractional parts. The remembered width no longer limits decimal arithmetic.
3. Narrowing discards high bits. Widening fills new high bits with zero. For example, reducing hexadecimal 1234 from Word to Byte gives 34. Returning to Word still gives 34.
4. A change of base or size ends editing. The next digit starts a new entry. Keep pending operators. Interpret new digits in the selected base. Thus `Hex Byte A + Dec 10 =` gives decimal 20. At evaluation use the current mode for both operands.
5. Leave the memory register unchanged by a base or width change. Apply current conversion rules to a recalled copy. Storing the value again replaces memory with that converted value.

For example, starting with Byte selected, decimal −1 becomes FF in Hex or 11111111 in Bin. Returning to Dec gives 255. The high bit does not imply a negative number. Hex 80 therefore returns 128.

## 2. Entry, editing and controls

Accept digits 0–1 in Bin, 0–7 in Oct and 0–9 plus A–F in Hex. Suppress redundant leading zeros. Accept an appended digit only if the resulting magnitude fits the width. Ignore and signal an invalid or excess digit without changing the entry. In Byte octal, typing 377 succeeds. Typing 400 leaves 40 because the final zero would make 256. Calculation overflow follows different rules below.

A decimal separator cannot be entered in these modes. Disable its button. A keyboard or test attempt still counts as a rejected action, with the entry unchanged (E27 and keyboard KB106). Keep trigonometric buttons, DMS, π, exponent entry and the F-E format toggle unavailable. During editing, ± can show a temporary minus before the magnitude. Commit converts that signed value to the selected width. In Byte Hex, typing 1 then ± shows `-1`. Pressing equals gives `FF`. For a committed value, ± performs modular negation immediately.

Clear resets the expression while retaining radix and width. Clear Entry affects only the active operand. Use the [Scientific priority rules](scientific.md#1-expressions) and modifier behavior. The % keyboard accelerator maps to Mod in Scientific mode.

## 3. Fixed-width arithmetic

Convert each operand to the selected unsigned width before evaluating it. Apply the following rules to **every completed operation**, including intermediate results inside a group or a deferred expression.

| Action | Rule | Byte Hex example |
|---|---|---|
| +, −, × | Keep the low w bits of the result | FF + 1 → 0, 0 − 1 → FF |
| ÷ | Discard the remainder | FF ÷ 2 → 7F |
| Mod | Unsigned remainder | FF Mod 10 → F |
| And, Or, Xor | Apply the operation to each corresponding pair of bits | A5 Xor 3C → 99 |
| Not | Invert exactly w bits | 0 → FF |
| Lsh | Shift left, dropping high bits and filling with zeros | 81 Lsh 1 → 2 |
| Inv Lsh | Shift right, dropping low bits and filling with zeros | 81 Inv Lsh 1 → 40 |

A zero shift leaves the value unchanged. A shift count at least w gives zero in either direction. Read the count in the current radix. In Hex, 10 means sixteen. A nonzero dividend divided by zero gives divide-by-zero. Both 0 ÷ 0 and Mod by zero give undefined result.

**Continue from the committed result.** On equals, save the operation and its right operand for repeat. A base or size change alone retains repeat. Reapply it to the visible converted value, using the mode in effect on that equals. For `Hex Byte FF + 1 = Dec =`, the first equals gives 0, Dec shows 0 and the second equals gives 1. A new decimal calculation can exceed 255.

## 4. Decimal logic

Decimal bitwise operations are independent of the remembered word width.

- Truncate each operand and shift count toward zero. Interpret integer bit patterns as two's complement with unlimited sign extension. And, Or and Xor must be commutative. Not x is −x − 1 after truncation.
- Left shift by k ≥ 0 multiplies the integer by 2ᵏ. Right shift is arithmetic, rounding division by 2ᵏ toward negative infinity. A negative count reverses direction. For example, −3 shifted right by 1 gives −2. Resource limits may restrict extraordinarily large shifts.
- Decimal Mod remains arithmetic, including fractional operands. For nonzero b, return a − trunc(a/b) × b. Thus −5 Mod 3 is −2 and 5.5 Mod 2 is 1.5.

## 5. Acceptance cases

The [178 cases](../Tests/spec/base-cases.tsv) use a fresh session per row. Runs of uppercase hexadecimal digits or decimal digits expand into individual keypresses. C always means the hex digit in this file. Clear and ClearEntry are distinct commands. BS is Backspace. Grouping is a starting preference. Check the final text, selected radix, remembered width and rejected action count. For errors compare the category in place of text. The plain decimal profile uses a period, with comma grouping when enabled. A rejection needs feedback but need not produce sound.
