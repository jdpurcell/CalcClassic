# Scientific functions · real-number behavior

These rules apply to real-valued functions in decimal [Scientific mode](scientific.md), whether the operand was typed, recalled or computed. The [142 acceptance cases](../Tests/spec/function-cases.tsv) give exact inputs, expected numbers and error categories.

## Results and errors

Calculate with the underlying operand at full available precision. Preserve exact integers and rational results where available. Round for presentation according to the [32-digit display rules](numbers.md). An exact special value such as sin(180°) is zero. Do not decide that an arbitrary nearby value is zero just because it is small.

Use the function cases for precision checks, including T29–T32 near tangent poles. The approximate comparisons in the [Scientific modifier cases](../Tests/spec/scientific-cases.tsv) only identify the selected function.

For these cases, compare the number shown with the mathematical result rounded to 32 significant decimal digits. Compare errors by category. **Invalid input** means that the function has no supported real result for the operand. **Divide by zero** applies to a zero root index and the existing reciprocal and division rules. Use the [Standard recovery rules](standard.md#5-errors-and-interruption). A failed function must not modify memory. Cancellation remains distinct from a domain error.

## Circular and hyperbolic functions

An angle unit determines one full turn, denoted here by T. T is 360° in degrees, 2π in radians and 400 in gradians. For sin, cos and tan, angles differing by a whole turn give the same value. Tan also repeats every half-turn.

| Function | Accepted inputs | Result |
|---|---|---|
| sin, cos | All supported real angles | In [−1, 1]. At multiples of T/4, cycle through 0, 1, 0, −1 for sin and 1, 0, −1, 0 for cos. |
| tan | All angles except T/4 plus an integer multiple of T/2 | Zero at multiples of T/2. Reject an exact pole as invalid input. |
| arcsin | [−1, 1] | Principal angle in [−T/4, T/4] |
| arccos | [−1, 1] | Principal angle in [0, T/2] |
| arctan | All supported real values | Principal angle strictly between −T/4 and T/4 |
| sinh, cosh, tanh | All supported real values | Standard hyperbolic functions. At zero return 0, 1 and 0 respectively. |
| asinh | All supported real values | Real inverse of sinh |
| acosh | [1, ∞) | Nonnegative inverse of cosh |
| atanh | Strictly between −1 and 1 | Real inverse of tanh. Both endpoints give invalid input. |

Circular inverses return angles in the selected unit. Hyperbolic functions and their inverses ignore the angle unit. Use the calculator's π constant for exact radian identities. A user-entered finite approximation to π/2 is an ordinary decimal input.

**Near a tangent pole**, distinguish exact input from either side, even at the entry limit. For a small positive δ in degrees, tan(90° − δ) is positive and tan(90° + δ) is its negative. For δ = 10⁻²⁸°, the expected magnitude is `572957795130823208767981548141.05`.

## Powers and roots

For xʸ use the following rules in order.

1. Any supported base raised to zero gives one, including 0⁰. A zero base raised to a positive power gives zero. A zero base raised to a negative power gives invalid input.
2. A positive base accepts any supported real exponent. Negative exponents take the reciprocal of the corresponding positive power.
3. For a negative base and an exact rational exponent p/q, reduce the fraction and make q positive. An even q gives invalid input. For odd q, compute the magnitude from the absolute base. Negate the result exactly when p is odd. This includes integers, where q = 1. For an exponent without a known real-valued interpretation on the negative base, give invalid input.

An indexed root of x with index n uses exponent 1/n. Check a zero index first and report divide by zero even for a zero base. Square and cube roots use indices 2 and 3. Square roots are nonnegative. Negative indices apply the reciprocal after taking the corresponding positive root.

| Expression | Expected result |
|---|---:|
| ∛(−8) | −2 |
| (−8)^(2/3) | 4 |
| (−8)^(−2/3) | 0.25 |
| (−32)^0.2 | −2 |
| (−4)^0.5 | Invalid input |
| (−8)^0.3333333333333333 | Invalid input |

The last decimal has an even denominator when reduced. Never infer an intended fraction from similar-looking digits. By contrast, a quotient computed from 1 ÷ 3 retains its exact meaning.

## Logarithms and exponentials

Both ln and log require strictly positive input. Zero and negative inputs give invalid input. ln uses base e and log uses base 10. Both return zero for 1. Inv ln computes eˣ and Inv log computes 10ˣ, with value 1 at zero. Preserve exact powers of ten where possible. Values just above and below one have logarithms of opposite signs. L22–L23 exercise a difference from one of only 10⁻²⁹.

## Factorial

For nonnegative integers, return the exact product from 1 through n, with 0! = 1. Large integer products are rounded only for presentation. Negative integers give invalid input.

For other real operands, use **x! = Γ(x + 1)**. This includes negative nonintegers. For example, (−0.5)! = √π and (−1.5)! = −2√π. Do not truncate to an integer. Apply the same responsiveness and cancellation policy as for other expensive operations.

## Degrees, minutes and seconds

The dms button converts decimal degrees to a packed decimal value. Inv dms reverses the conversion. Both interpret the value as degrees regardless of the current angle selector. Work on the magnitude and restore the sign to the entire result.

- **Encode.** Take the whole degrees D. Multiply the remaining fraction by 60, take the whole minutes M, then multiply the remaining fraction by 60 to obtain seconds S. Return D + M/100 + S/10000.
- **Decode.** Read the first two fractional digits as minutes and the next two as whole seconds. Further digits are fractional seconds. Pad absent digits on the right with zeros. Require 0 ≤ M < 60 and 0 ≤ S < 60. Return D + M/60 + S/3600.

For example, `12.345678` represents 12°34′56.78″. A displayed `1.3` represents 1°30′00″, while `1.03` represents 1°03′00″. A minus sign applies to the minutes and seconds even when the degree field is zero. Use unrounded components during conversion.

## Reading the tests

Each row is a fresh Scientific session using degrees unless changed by the sequence. The period is a decimal action, ± changes the sign of the current operand and ^ means the xʸ button. Runs of digits are individual presses. A rational exponent in parentheses is evaluated by the calculator. Numeric expectations are decimal values, independent of padding, grouping or exponent spelling. The exponent range, maximum factorial size and precision beyond the tested range are implementation-specific.
