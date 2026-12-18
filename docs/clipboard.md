# Copy and paste

Copy and Paste use plain text and the current number base and regional settings.

## Copy

Copy the visible operand in the active base. Omit padding, grouping marks and base prefixes. Use the current decimal separator and a plain minus sign. Preserve an explicit separator, fractional zeros and exponent while editing. Omit the implicit separator on an integer. For a committed result use the [formatted value](numbers.md) including any scientific notation. Keep the calculator's internal precision intact.

| Display and state | Clipboard text |
| --- | --- |
| Integer 12 displayed as `12.` | `12` |
| User typed `12.` | `12.` |
| Editing `1.234,50` with decimal comma | `1234,50` |
| Hexadecimal `AB CDEF` | `ABCDEF` |
| Result `1.e+32` | `1.e+32` |

Copy leaves editing, pending operations, repeat, memory and display unchanged. After `12 + Copy`, the clipboard contains `12` and pressing equals gives 24. During an error leave the clipboard untouched.

## Paste a value

Trim surrounding whitespace. Empty text does nothing. A number replaces the active entry and supplies the operand of any pending operation. Keep it editable. For example, pasting `12.00` over 7 then typing 3 gives `12.003`. Pasting `-3` after `9 ×` then pressing equals gives −27.

* Accept an optional leading `+` or `-`. In decimal require at least one digit across the integer and fraction. Allow one local decimal separator, including `.5` and `12.` in a period locale.
* Allow decimal `e` or `E` followed by an optional sign and one to four digits. Count all pasted exponent digits, including leading zeros. The interactive editor instead ignores redundant leading zeros (keyboard KB104). Pasting `1E-3` shows `1.e-3` until equals gives `0.001`.
* Accept ungrouped digits or correctly grouped integers even when display grouping is off. For the two tested profiles the first group has one to three digits and each subsequent group has three. Never infer another locale. With a decimal period, `1,234.50` is valid and `1,5` is invalid. With a decimal comma, `1,5` is valid.
* Apply the [entry limit](numbers.md) to each mantissa. Also accept a canonical copied result that needs up to 34 fractional places because of leading zeros. Keep those digits and allow deletion before further digit entry. Copying and pasting a rounded result transfers only the printed precision.
* In [integer bases](bases.md) use the current base and width. Accept only digits in range, with case-insensitive A–F in Hex. E is a digit in Hex. Reject fractions, prefixes and magnitudes above the unsigned width limit. Apply sign as for ±. Allow spaces grouping from the right in fours for Bin and Hex or threes for Oct, with a possibly shorter first group.

## Paste an expression

Validate the entire text before applying any commands. Start with an operand, which may be a signed literal or a parenthesized expression in Scientific mode. Separate operands by `+`, `-`, `*` or `/`. Standard supports postfix percent and Scientific supports binary remainder, both written `%`. Allow spaces between tokens and one optional final equals sign. Require balanced parentheses and explicit multiplication. Reject pasted `2(3+4)=` as a whole even though the equivalent Scientific key sequence inserts multiplication (G17). A sign after an operator belongs to the next literal, so `2*-3=` gives −6.

Use the current calculator state and normal evaluation rules. The first literal replaces the current entry. Continue any pending operation. Only an explicit equals performs the equals action.

| Starting state | Paste | Immediate outcome |
| --- | --- | --- |
| Standard | `2+3*4=` | 20 |
| Scientific | `2+3*4=` | 14 |
| Standard | `2+3*4` | 4, then equals gives 20 |
| Standard after `9 ×` | `2+3=` | 21 |
| Standard | `200+10%=` | 220 |
| Scientific | `17%5=` | 2 |

## Failures

Reject the whole paste on invalid syntax, excess digits, misplaced grouping, internal tabs or line breaks, or any unsupported character. Never execute shortcut commands such as `:m` or `:5`. Give brief feedback and preserve the entry, display, pending and repeat operations, mode, memory and statistics. After rejecting `12?34` while editing 77, typing 5 must give 775.

A valid expression can still fail during calculation. Stop at the first arithmetic error and use normal error recovery. For example, `1/0=` gives division by zero. Reject `1/0=9` before evaluating anything because the equals sign is internal.

## Acceptance cases

The [108 cases](../Tests/spec/clipboard-cases.tsv) start from reset. Apply the indicated mode, separator profile and display grouping, then the space-separated keys in `before`. The period key means the local decimal separator. Profiles `us` and `eu` use period and comma respectively as the decimal separator and the opposite for grouping.

In the before and after columns, expand runs of hexadecimal digits into individual presses. Use Clear for the clear action and C for the hexadecimal digit. Decode the two JSON columns literally. A null paste means invoke Copy. A null copy means no clipboard write. Check `immediate` before pressing the `after` keys, then check `final`, memory, radix and any copied text. Read the TSV with quoting disabled.
