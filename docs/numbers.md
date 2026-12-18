# Decimal entry, precision and display

These rules apply in [Standard](standard.md) and [Scientific mode](scientific.md). The 32-digit entry limit counts the mantissa. [Exponent entry](keyboard.md) has its own limit. The formatting steps below describe automatic notation with F-E off. The choice of number representation and working precision belongs to the implementer. The [test vectors](../Tests/spec/number-cases.tsv) include exact text.

## 1. Editing

Keep the user's decimal entry until it is committed. Suppress redundant leading integer zeros. Preserve an explicit decimal separator, fractional zeros and the editable position. Ignore a second separator. Integer entries show a trailing separator even before the user types it. See [Standard mode](standard.md) for editing and Backspace.

Allow **32 digits**. Count every retained integer and fractional digit except the single zero before the separator for values below one in magnitude. Ignore the sign, separator and grouping marks. For example, 0 followed by a separator can accept 32 fractional digits, while 1 followed by a separator can accept 31. At the limit ignore an additional digit. Backspace makes room again after deleting a counted digit.

## 2. Arithmetic and precision

Interpret entered decimals exactly. Carry the underlying value through pending operations, repeated equals and memory. In particular, grouping, copying and displaying a value cannot reduce its precision. Preserve exact results of ordinary decimal and rational arithmetic within the supported range. Where a result requires approximation, retain enough precision to round correctly for display. No user-selectable precision setting is required.

| Operation sequence | Required outcome |
|---|---|
| 0.1 + 0.2 − 0.3 | Zero |
| 1 ÷ 3, then multiply by 3 | One, even after displaying the quotient |
| Produce 10³², add 1, then subtract 10³² | Both intermediate displays are `1.e+32`. The final display is `1.` |

The last example is an engine test. It does not require typing a 33-digit number. These examples set a minimum level of precision. See [Scientific functions](functions.md) for numerical targets and domain tests. Maximum magnitude and resource limits are implementation-specific.

## 3. Formatting a committed value

For ordinary decimal display, perform the following steps in order.

1. If the value is zero, show `0.` with no negative sign. Otherwise work with the magnitude and retain the sign.
2. Round once to **32 significant decimal digits**, choosing the nearest value and rounding an exact tie away from zero. Leading fractional zeros do not count. For example, rounding ±(1 + 5 × 10⁻³²) gives ±(1 + 10⁻³¹).
3. Consider the shortest fixed-point spelling of the rounded value without redundant fractional zeros. Count integer digits and fractional places separately. Fractional places include zeros between the separator and the first nonzero digit.
4. Use fixed-point notation if the integer part has **at most 32 digits** and the fractional part has **at most 34 places**. Otherwise use scientific notation. This comparison can be made from the decimal exponent and significant digit count without building a long string.
5. In scientific notation use one nonzero digit before the separator, omit redundant fractional zeros, then append lowercase `e`, an explicit sign and the unpadded decimal exponent. Keep the separator even for an integral mantissa. In fixed notation also keep the separator for integers.
6. Restore the sign and apply localization. Text comparisons exclude layout padding.

| Exact input | Display or rule |
|---|---|
| 12.5000 after commit | `12.5` |
| 10³¹ | 1 followed by 31 zeros and a separator |
| 10³² | `1.e+32` |
| 10⁻³⁴ | Fixed, with 33 zeros before the 1 after the separator |
| 10⁻³⁵ | `1.e-35` |
| 1 ÷ 300 | `0.0033333333333333333333333333333333` |
| 1 ÷ 3,000 | `3.3333333333333333333333333333333e-4` |
| 1 ÷ 10,000 | `0.0001` |

The last two rows show why a single small-magnitude cutoff fails. The smaller number fits fixed notation because it needs fewer fractional places. Rounding can also change the notation. For example, 10³² − 0.5 rounds up to `1.e+32`, whereas 10³² − 0.6 displays as 32 nines and a separator.

## 4. Localization and grouping

Use the active decimal separator in entries, fixed results and mantissas. When grouping is enabled, group only integer digits, working from right to left. Repeat the last group width. Leave the sign, fractional digits and exponent untouched. Grouping never consumes entry capacity. Use the locale's separators and grouping pattern. The following profiles make tests independent of system settings.

| Profile | Decimal | Group widths from right | Example |
|---|---|---|---|
| plain | period | disabled | `-123456789.01` |
| us | period | 3 | `-123,456,789.01` |
| eu | comma | 3 | `-123.456.789,01` |
| india | period | 3 then 2 | `-12,34,56,789.01` |

## 5. Running the cases

Treat all fields of the UTF-8 TSV as text. For **entry**, feed each character to the editor, treating a period as the decimal action. For **result**, pass the exact numerator and denominator to the formatter. For **chain**, supply the operands directly to the arithmetic engine, including the 33-digit operand in N49. Apply the space-separated operations left to right to the underlying value, recording formatted text after each operation. Compare the outputs separated by ` | `.
