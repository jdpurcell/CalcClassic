# Scientific mode · expressions and modifiers

Decimal Scientific mode shares [number formatting](numbers.md), ordinary entry, memory and clearing with [Standard mode](standard.md) except where described below.

## 1. Expressions

Read each sequence as button presses. In the examples `^` means the xʸ button. Unary functions act on the current operand immediately. For example, `2 + 3 x² =` gives 11. A closed group also counts as one operand.

| Priority, highest first | Binary operations |
|---|---|
| 1 | Power and its inverse, the indexed root |
| 2 | Multiply, divide, Mod, left shift, right shift |
| 3 | Add, subtract |
| 4 | And |
| 5 | Or, Xor |

**Evaluate equal priorities from left to right, including powers.** Thus `2 ^ 3 ^ 2` means (2³)² = 64. To obtain 512, enter `2 ^ ( 3 ^ 2 )`. A shift has the same priority as multiplication. This table defines evaluation order only. See [number bases](bases.md) for word widths, signed interpretation and fractional inputs.

When a binary operator arrives after an operand, evaluate pending operations of equal or higher priority in the current group, starting with the most recent. Stop at a lower priority or the group boundary. Show the last result if anything evaluated, otherwise leave the operand visible. Save the new operation and await input.

| Keys so far | Display | What remains |
|---|---:|---|
| 2 + 3 × | 3 | Add 2 after the product is known |
| 2 + 3 × 4 ^ | 4 | Finish the power, then multiply, then add |
| 2 + 3 × 4 ^ 2 = | 50 | Repeating equals adds 48 |
| 2 + 3 × 4 ^ 2 = = | 98 | Repeating equals still adds 48 |

### Replacement and equals

- A second operator while waiting replaces the one just selected. Recheck priority against any deferred operations. Calculations already completed stay completed.
- If equals immediately follows an operator, use that operator's own left operand as its missing right operand, once. For example, `2 + 3 × =` becomes 2 + 3 × 3 = 11.
- Finish pending operations in order. Save the **last operation actually evaluated by equals** and its fully evaluated right operand for repeat. In `2 + 3 × 4 = =` the results are 14 and 26. In `2 × 3 ^ 2 = =` they are 18 and 162.
- If the whole expression was already completed by closing a group, equals leaves that result alone. `( 2 + 3 ) = =` stays at 5. Apply the Standard repeat reset rules after a completed result.

## 2. Parentheses

Opening a group suspends the outer expression. Show the nesting depth, with one opening parenthesis per level in the classic display until input begins. Closing a complete group evaluates only that group. Return its value to the outer expression without prematurely evaluating the outer operator. For example, `2 + ( 3 × 4 )` shows 12. Pressing equals then gives 14. CE resets the current operand without leaving the group. C discards every group and pending operation.

Reject an unmatched closing parenthesis without changing the expression. Signal the rejected action to the user.

- Equals closes complete open groups from the inside out, then finishes the outer expression. An empty group still needs an operand. Reject equals on an empty group. Use the operator’s left operand for a missing right operand after a binary operator.
- Reject an explicit close on an empty group or immediately after a binary operator. Retain the open group for correction.
- For button and keyboard entry, an opening parenthesis directly after an entered value or a closed group acts as an explicit multiplication followed by an opening parenthesis. Thus `2 ( 3 + 4 ) =` gives 14. At startup and after C, zero is a placeholder and opening a group starts a new expression. [Pasted expressions](clipboard.md) require explicit multiplication and balanced groups.
- If a nesting limit is reached, reject the next opening action without altering the expression. The nesting limit is implementation-specific.

## 3. Inv, Hyp and angle units

Inv and Hyp are independent visible toggles. Pressing a toggle again turns it off. A successful function consumes only the modifiers it uses. The [Statistics Box](statistics.md) has a specific Inv rule for Dat, Ave, Sum and s. Both C and CE clear both modifiers and preserve the selected angle unit. Toggling either modifier leaves an active numeric entry editable.

| Function key | Neither | Inv only | Hyp only | Both |
|---|---|---|---|---|
| sin | sine | arcsine | hyperbolic sine | inverse hyperbolic sine |
| cos | cosine | arccosine | hyperbolic cosine | inverse hyperbolic cosine |
| tan | tangent | arctangent | hyperbolic tangent | inverse hyperbolic tangent |

For circular functions, interpret the input angle in the selected unit. Inverse circular functions return an angle in that unit. A quarter turn is 90 degrees, π/2 radians or 100 gradians. Hyperbolic functions and their inverses take dimensionless values regardless of the angle setting. The order of Inv and Hyp makes no difference. All three keys consume both active modifiers on success.

| Key | Ordinary action | With Inv |
|---|---|---|
| Int | Truncate toward zero | Signed fractional remainder, x − trunc(x) |
| x², x³ | Square, cube | Square root, cube root |
| log, ln | Base-10 or natural logarithm | 10 raised to x, e raised to x |
| π | Enter π | Enter 2π |
| dms | Decimal degrees to packed degrees, minutes and seconds | Reverse conversion |
| Lsh | Left shift | Right shift |
| xʸ | Raise the left value to the right value | Take the right-indexed root of the left value |

These actions consume Inv and leave Hyp alone. In packed DMS, 1.5 degrees becomes 1.30 (1 degree and 30 minutes), displayed as 1.3. Reciprocal and factorial leave both toggles alone. Ordinary addition also leaves them alone.

Choose a binary operation when its key is pressed. Inv followed by xʸ selects root immediately. Later modifiers affect subsequent commands. Repeating equals repeats the selected operation. For `8 Inv ^ 3 = =` the first result is 2 and the second is the cube root of 2.

## 4. Acceptance cases

The [88 cases](../Tests/spec/scientific-cases.tsv) start independently in decimal Scientific mode with degrees, grouping off, Inv and Hyp off, and no pending input. Expand runs of digits into separate presses. Deg, Rad and Grad select units. Text following `text=` is literal. Plain numbers compare numerically. A leading `~` permits an absolute difference up to 10⁻¹⁴ solely for identifying the function selected. These cases do not specify the final accuracy of transcendental functions.

Compare final display, open depth, both toggles, angle unit and number of rejected actions. Rejection may use visual feedback. A sound is optional. The tests check expression semantics and modifier selection. The [function specification](functions.md) covers mathematical domains, precision and errors separately. The [Statistics Box](statistics.md) covers data entry and statistical functions.
