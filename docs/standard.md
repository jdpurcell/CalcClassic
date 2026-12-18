# Standard mode

Standard evaluates arithmetic as each new operator is entered. The [basic cases](../Tests/spec/standard-cases.tsv) and [boundary cases](../Tests/spec/standard-boundaries.tsv) cover entry, arithmetic, memory and recovery.

## Reading the examples

Start a new session with an editable zero, empty memory, no pending calculation and no repeat operation. Examples use a period as decimal separator and grouping off. Spaces separate actions. A number stands for its individual keystrokes. Examples show numeric values unless explicitly described as display text. Thus `5` and a display of `5.` can describe the same result.

## 1. Entry and display

Keep track of whether the user is **editing**, **waiting for a right operand**, or **viewing a value**. An error temporarily blocks calculation. Pending arithmetic can coexist with editing or viewing a transformed right operand.

| Action | While editing | While waiting or viewing |
|---|---|---|
| Digit | Append to the entry. Replace the initial zero with the first nonzero digit. | Start a fresh entry with that digit. |
| Decimal separator | Insert once. Ignore a second separator. | Start a fresh entry with zero and the separator. |
| Backspace | Delete the last entered digit or explicit separator. If no digits remain, return to unsigned zero. | Leave the value and pending operation unchanged. |
| ± | Toggle the sign without ending entry. Initial zero stays unsigned. | Negate the displayed value. When waiting, use the negated value as the right operand. |
| CE | Replace the entry with editable zero. | Supply editable zero, preserving any pending binary operation. |
| C | Reset the calculation to its initial state, preserving memory and preferences. | Same. |

Preserve typed fractional zeros and the position of an explicit separator while editing. An integer has a trailing separator in the classic display. Typing the separator explicitly may therefore leave the screen unchanged. For example, typing `1 2 . ⌫ 3` gives `123.`, while `1 2 . 3` gives `12.3`. Backspace never removes the sign as a separate character.

Commit an entry before arithmetic, MS, M+ or MR. MC only clears memory and leaves an active entry editable (M07). Subsequent arithmetic uses the underlying value even when the display is rounded. Computed values omit redundant fractional zeros. Show zero without a negative sign. Grouping affects only the presentation of the integer part. See the [decimal specification](numbers.md) for input limits, rounding, grouping and notation.

## 2. Immediate arithmetic

Keep a pending pair **(left value, operator)** and, separately, a repeat pair **(operator, right value)**. Either may be absent. The pairs describe behavior and need no particular storage representation.

1. Pressing +, −, × or ÷ with no pending pair saves the current value and chosen operator. Leave that value on display and wait for a right operand. Discard any repeat pair.
2. Another binary operator while waiting replaces just the operator. For example, `8 + × 3 =` gives 24.
3. Once a right operand exists, the next binary operator evaluates the pending pair immediately, displays the result and uses it as the new left value. All four operators have equal priority. In `2 + 3 × 4 =`, pressing × displays 5, then = displays 20.
4. A digit after a completed result starts an independent calculation. A binary operator after a result continues from that result. A decimal separator also begins independent input.

### Equals

| Situation | Result |
|---|---|
| Pending operator, still waiting | Use the saved left value as the right operand. Thus `5 + =` gives 10. |
| Pending operator, right operand available | Evaluate left operator right, in that order. |
| No pending operator, repeat available | Apply the repeat operator and saved right value to the displayed result. |
| Neither available | Commit the current entry and leave its value unchanged. |

On a successful pending calculation completed by equals, save the operator and the **actual right value used** for repeat, clear the pending pair and show the result. Repeating does not change the repeat pair. For example, `24 ÷ 4 = =` gives 6 then 1.5. Errors take precedence over recording a new repeat pair.

After equals the next action determines whether the repeat pair survives.

| Next action | Effect on repeat |
|---|---|
| Equals, Backspace, MC, MS or M+ | Keep the pair. Equals also applies it. |
| Digit, decimal separator, MR, CE, C, ±, √, reciprocal or % | Discard the pair. With no new binary operator, equals commits the current value. |
| New binary operator | Replace repeat with a new pending operation. |

For example, in `2 + 3 = 9 =`, entering 9 clears the repeat pair. The final equals leaves 9 on display.

## 3. Unary functions and percent

Square root returns the nonnegative root. Reciprocal returns one divided by the current value. Apply either immediately. If waiting, take the left value as input. Keep the original left value and operator pending, and make the transformed result the right operand. For example, `9 + √ =` gives 12. A digit after a transformation replaces its result.

For a pending calculation with left value **A** and current right value **B**, pressing % replaces B with **A × B ÷ 100**. If still waiting, use A for B. Display this intermediate value immediately. The binary operation remains pending. Another % uses the transformed value as B. The keyboard and button perform the same action.

| Sequence | After % | After = | After a second = |
|---|---:|---:|---:|
| 200 + 10 % | 20 | 220 | 240 |
| 200 − 10 % | 20 | 180 | 160 |
| 200 × 10 % | 20 | 4,000 | 80,000 |
| 200 ÷ 10 % | 20 | 10 | 0.5 |

This rule makes `200 × 10 %` useful even without pressing equals. The final equals is a separate action. Without a pending operation, divide the current value by 100. Thus after `8 + 2 = 50 %`, show 0.5.

## 4. Memory

There is one independent numeric register, initially zero. Show **M** exactly when the register is nonzero. Preserve memory across C, CE and arithmetic errors.

| Action | Effect |
|---|---|
| MC | Set memory to zero without ending an entry or changing the calculation. |
| MS | Replace memory with the current value and end editing. |
| M+ | Add the current value to memory and end editing. A negative value subtracts. |
| MR | Replace the current operand with memory, including zero. Leave memory unchanged. |

MS and M+ leave the current value visible. MR produces a value that the next digit replaces. When waiting for a right operand, MR supplies it. MS and M+ while waiting use the visible left value and keep waiting. Memory uses the underlying number, independent of display formatting.

## 5. Errors and interruption

Distinguish nonzero divided by zero (including reciprocal of zero), zero divided by zero (undefined), and square root of a negative number (invalid input). Show a localized explanation in place of the value. Reject further calculation and memory commands until C or CE. C starts a clean calculation. CE supplies a replacement zero and restores any pending pair as it stood immediately before the failed action. If pressing a new binary operator triggered the failure, discard that new operator. Thus `8 ÷ 0 + CE 2 =` retries division and gives 4. A failed unary operation on a right operand follows the same rule. With no recoverable pair, CE starts a fresh entry. Discard any repeat pair on recovery. Never commit a failed result to memory.

Keep the interface responsive during expensive operations. While busy, ignore calculator input except cancellation. When showing progress, offer Cancel and accept Esc. If the result has already been committed, keep it. Otherwise, accepting cancellation restores the state immediately before the triggering command, including editable text, pending and repeat pairs, and memory. Discard any late result.

## 6. Input equivalence

Keyboard equivalents include Enter or = for equals, Esc for C when idle, Delete for CE, Backspace for correction, F9 for ±, R for reciprocal and % for percent. Ctrl+L, Ctrl+R, Ctrl+M and Ctrl+P correspond to MC, MR, MS and M+. Preserve the distinction between a command and how it was invoked. See [keyboard input](keyboard.md), [clipboard parsing](clipboard.md) and [Scientific mode](scientific.md) for details.

## Using the acceptance cases

Read the TSV as UTF-8 text. Each row starts in a new session. Tokens are separated by spaces. Expand a run of digits to consecutive keypresses. BS means Backspace and 1/x is one reciprocal action. Compare the final numeric value, exact display text or error category as indicated by the prefix in the expected column. Check memory separately, including the M indicator. A nonzero memory value must show M.

### Checking cancellation

Delay the final equals in `7 MS C 8 + 2 =`, cancel before completion, then press 3 and equals. Expect 31 from 8 + 23, with memory still 7. Check again after the canceled work would have completed.
