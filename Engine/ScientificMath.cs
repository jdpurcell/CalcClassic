using System.Numerics;
using System.Text;

namespace CalcClassic.Engine;

public static class ScientificMath {
	public const int MaxIntegerFactorial = 50000;

	public static CalcNumber Pi() => CalcNumber.FromBigFloat(BigFloat.Pi);
	public static CalcNumber TwoPi() => CalcNumber.FromBigFloat(BigFloat.TwoPi);

	// ---- Exact angle reduction for Circular Trig ----

	public static CalcNumber Sin(CalcNumber x, AngleUnit unit) {
		if (TryReduceExactAngle(x, unit, out int quadrant, out CalcNumber remRad, out bool exactQuarter)) {
			if (exactQuarter) {
				return quadrant switch {
					0 => CalcNumber.Zero,
					1 => CalcNumber.One,
					2 => CalcNumber.Zero,
					_ => CalcNumber.FromInt64(-1)
				};
			}
			// Check exact 30° / 150° / 210° / 330° (sin = ±1/2)
			if (TryExactSinHalf(x, unit, out CalcNumber halfVal))
				return halfVal;
			BigFloat.SinCos(remRad.ToBigFloat(), out BigFloat sr, out BigFloat cr);
			return CalcNumber.FromBigFloat(quadrant switch {
				0 => sr,
				1 => cr,
				2 => -sr,
				_ => -cr
			});
		}
		return CalcNumber.FromBigFloat(BigFloat.Sin(x.ToBigFloat()));
	}

	public static CalcNumber Cos(CalcNumber x, AngleUnit unit) {
		if (TryReduceExactAngle(x, unit, out int quadrant, out CalcNumber remRad, out bool exactQuarter)) {
			if (exactQuarter) {
				return quadrant switch {
					0 => CalcNumber.One,
					1 => CalcNumber.Zero,
					2 => CalcNumber.FromInt64(-1),
					_ => CalcNumber.Zero
				};
			}
			if (TryExactCosHalf(x, unit, out CalcNumber halfVal))
				return halfVal;
			BigFloat.SinCos(remRad.ToBigFloat(), out BigFloat sr, out BigFloat cr);
			return CalcNumber.FromBigFloat(quadrant switch {
				0 => cr,
				1 => -sr,
				2 => -cr,
				_ => sr
			});
		}
		return CalcNumber.FromBigFloat(BigFloat.Cos(x.ToBigFloat()));
	}

	public static CalcNumber Tan(CalcNumber x, AngleUnit unit) {
		if (TryReduceExactAngle(x, unit, out int quadrant, out CalcNumber remRad, out bool exactQuarter)) {
			if (exactQuarter) {
				if (quadrant is 1 or 3)
					throw new CalcException(CalcErrorKind.InvalidInput);
				return CalcNumber.Zero;
			}
			if (TryExactTanOne(x, unit, out CalcNumber oneVal))
				return oneVal;
			BigFloat.SinCos(remRad.ToBigFloat(), out BigFloat sr, out BigFloat cr);
			BigFloat s, c;
			switch (quadrant) {
				case 0: s = sr; c = cr; break;
				case 1: s = cr; c = -sr; break;
				case 2: s = -sr; c = -cr; break;
				default: s = -cr; c = sr; break;
			}
			if (c.IsZero)
				throw new CalcException(CalcErrorKind.InvalidInput);
			return CalcNumber.FromBigFloat(s / c);
		}
		BigFloat.SinCos(x.ToBigFloat(), out BigFloat sv, out BigFloat cv);
		if (cv.IsZero)
			throw new CalcException(CalcErrorKind.InvalidInput);
		return CalcNumber.FromBigFloat(sv / cv);
	}

	private static bool TryReduceExactAngle(CalcNumber x, AngleUnit unit, out int quadrant, out CalcNumber remRad, out bool exactQuarter) {
		if (unit is AngleUnit.Degrees or AngleUnit.Grads) {
			long quarterTurn = unit == AngleUnit.Degrees ? 90 : 100;
			// q = round(x / quarterTurn)
			CalcNumber scaled = x / CalcNumber.FromInt64(quarterTurn);
			BigInteger q;
			if (scaled.IsRational) {
				// Nearest integer to num/den
				BigInteger absN = BigInteger.Abs(scaled.Numerator);
				BigInteger d = scaled.Denominator;
				BigInteger div = BigInteger.DivRem(absN, d, out BigInteger r);
				if ((r << 1) >= d) div += 1;
				q = scaled.Sign < 0 ? -div : div;
			}
			else {
				q = scaled.ToBigFloat().RoundToNearestBigInteger();
			}
			quadrant = (int)(((q % 4) + 4) % 4);
			CalcNumber rem = x - CalcNumber.FromBigInteger(q) * CalcNumber.FromInt64(quarterTurn);
			exactQuarter = rem.IsZero;
			if (exactQuarter) {
				remRad = CalcNumber.Zero;
				return true;
			}
			// Convert small remainder to radians: rem * (pi/2) / quarterTurn
			BigFloat rad = rem.ToBigFloat() * BigFloat.HalfPi / BigFloat.FromInt64(quarterTurn);
			remRad = CalcNumber.FromBigFloat(rad);
			return true;
		}
		else {
			// Radians: detect exact calculator-Pi multiples (within 2^-260 of a quarter turn).
			BigFloat bf = x.ToBigFloat();
			BigFloat scaled = bf / BigFloat.HalfPi;
			BigInteger q = scaled.RoundToNearestBigInteger();
			BigFloat diff = scaled - BigFloat.FromBigInteger(q);
			quadrant = (int)(((q % 4) + 4) % 4);
			if (diff.IsZero || (!q.IsZero && !x.IsRational && diff.FloorLog2() < -260)) {
				exactQuarter = true;
				remRad = CalcNumber.Zero;
				return true;
			}
			exactQuarter = false;
			remRad = CalcNumber.FromBigFloat(bf - BigFloat.FromBigInteger(q) * BigFloat.HalfPi);
			return true;
		}
	}

	private static bool TryExactSinHalf(CalcNumber x, AngleUnit unit, out CalcNumber value) {
		value = default;
		if (unit != AngleUnit.Degrees || !x.IsRational) return false;
		// Reduce x mod 360 in exact rationals.
		CalcNumber mod = ExactMod(x, 360);
		if (mod.CompareTo(CalcNumber.FromInt64(30)) == 0 || mod.CompareTo(CalcNumber.FromInt64(150)) == 0) {
			value = CalcNumber.FromRational(1, 2);
			return true;
		}
		if (mod.CompareTo(CalcNumber.FromInt64(210)) == 0 || mod.CompareTo(CalcNumber.FromInt64(330)) == 0) {
			value = CalcNumber.FromRational(-1, 2);
			return true;
		}
		return false;
	}

	private static bool TryExactCosHalf(CalcNumber x, AngleUnit unit, out CalcNumber value) {
		value = default;
		if (unit != AngleUnit.Degrees || !x.IsRational) return false;
		CalcNumber mod = ExactMod(x, 360);
		if (mod.CompareTo(CalcNumber.FromInt64(60)) == 0 || mod.CompareTo(CalcNumber.FromInt64(300)) == 0) {
			value = CalcNumber.FromRational(1, 2);
			return true;
		}
		if (mod.CompareTo(CalcNumber.FromInt64(120)) == 0 || mod.CompareTo(CalcNumber.FromInt64(240)) == 0) {
			value = CalcNumber.FromRational(-1, 2);
			return true;
		}
		return false;
	}

	private static bool TryExactTanOne(CalcNumber x, AngleUnit unit, out CalcNumber value) {
		value = default;
		if (!x.IsRational) return false;
		long halfTurn = unit == AngleUnit.Degrees ? 180 : unit == AngleUnit.Grads ? 200 : 0;
		if (halfTurn == 0) return false;
		CalcNumber mod = ExactMod(x, halfTurn);
		if (mod.CompareTo(CalcNumber.FromInt64(halfTurn / 4)) == 0) {
			value = CalcNumber.One;
			return true;
		}
		if (mod.CompareTo(CalcNumber.FromInt64(3 * halfTurn / 4)) == 0) {
			value = CalcNumber.FromInt64(-1);
			return true;
		}
		return false;
	}

	private static CalcNumber ExactMod(CalcNumber x, long period) {
		CalcNumber p = CalcNumber.FromInt64(period);
		BigInteger k = (x / p).TruncateToBigInteger();
		CalcNumber r = x - CalcNumber.FromBigInteger(k) * p;
		if (r.Sign < 0) r += p;
		return r;
	}

	public static CalcNumber Asin(CalcNumber x, AngleUnit unit) {
		BigFloat rad = BigFloat.Asin(x.ToBigFloat());
		if (unit == AngleUnit.Radians) return CalcNumber.FromBigFloat(rad);
		long quarter = unit == AngleUnit.Degrees ? 90 : 100;
		if (x.CompareTo(CalcNumber.One) == 0) return CalcNumber.FromInt64(quarter);
		if (x.CompareTo(CalcNumber.FromInt64(-1)) == 0) return CalcNumber.FromInt64(-quarter);
		if (x.IsZero) return CalcNumber.Zero;
		if (unit == AngleUnit.Degrees && x.CompareTo(CalcNumber.FromRational(1, 2)) == 0) return CalcNumber.FromInt64(30);
		if (unit == AngleUnit.Degrees && x.CompareTo(CalcNumber.FromRational(-1, 2)) == 0) return CalcNumber.FromInt64(-30);
		return CalcNumber.FromBigFloat(rad * BigFloat.FromInt64(quarter) / BigFloat.HalfPi);
	}

	public static CalcNumber Acos(CalcNumber x, AngleUnit unit) {
		BigFloat rad = BigFloat.Acos(x.ToBigFloat());
		if (unit == AngleUnit.Radians) return CalcNumber.FromBigFloat(rad);
		long quarter = unit == AngleUnit.Degrees ? 90 : 100;
		if (x.CompareTo(CalcNumber.One) == 0) return CalcNumber.Zero;
		if (x.CompareTo(CalcNumber.FromInt64(-1)) == 0) return CalcNumber.FromInt64(2 * quarter);
		if (x.IsZero) return CalcNumber.FromInt64(quarter);
		if (unit == AngleUnit.Degrees && x.CompareTo(CalcNumber.FromRational(1, 2)) == 0) return CalcNumber.FromInt64(60);
		if (unit == AngleUnit.Degrees && x.CompareTo(CalcNumber.FromRational(-1, 2)) == 0) return CalcNumber.FromInt64(120);
		return CalcNumber.FromBigFloat(rad * BigFloat.FromInt64(quarter) / BigFloat.HalfPi);
	}

	public static CalcNumber Atan(CalcNumber x, AngleUnit unit) {
		BigFloat rad = BigFloat.Atan(x.ToBigFloat());
		if (unit == AngleUnit.Radians) return CalcNumber.FromBigFloat(rad);
		long quarter = unit == AngleUnit.Degrees ? 90 : 100;
		if (x.IsZero) return CalcNumber.Zero;
		if (x.CompareTo(CalcNumber.One) == 0) return CalcNumber.FromRational(quarter, 2);
		if (x.CompareTo(CalcNumber.FromInt64(-1)) == 0) return CalcNumber.FromRational(-quarter, 2);
		return CalcNumber.FromBigFloat(rad * BigFloat.FromInt64(quarter) / BigFloat.HalfPi);
	}

	public static CalcNumber Sinh(CalcNumber x) => x.IsZero ? CalcNumber.Zero : CalcNumber.FromBigFloat(BigFloat.Sinh(x.ToBigFloat()));
	public static CalcNumber Cosh(CalcNumber x) => x.IsZero ? CalcNumber.One : CalcNumber.FromBigFloat(BigFloat.Cosh(x.ToBigFloat()));
	public static CalcNumber Tanh(CalcNumber x) => x.IsZero ? CalcNumber.Zero : CalcNumber.FromBigFloat(BigFloat.Tanh(x.ToBigFloat()));
	public static CalcNumber Asinh(CalcNumber x) => x.IsZero ? CalcNumber.Zero : CalcNumber.FromBigFloat(BigFloat.Asinh(x.ToBigFloat()));
	public static CalcNumber Acosh(CalcNumber x) => CalcNumber.FromBigFloat(BigFloat.Acosh(x.ToBigFloat()));
	public static CalcNumber Atanh(CalcNumber x) => CalcNumber.FromBigFloat(BigFloat.Atanh(x.ToBigFloat()));

	// ---- Powers, Roots, Logs, Exponentials ----

	public static CalcNumber Sqrt(CalcNumber x) {
		if (x.Sign < 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		if (x.IsZero)
			return CalcNumber.Zero;
		if (x.IsRational && TryExactNthRoot(x.Numerator, 2, out BigInteger rn) && TryExactNthRoot(x.Denominator, 2, out BigInteger rd))
			return CalcNumber.FromRational(rn, rd);
		return CalcNumber.FromBigFloat(BigFloat.Sqrt(x.ToBigFloat()));
	}

	public static CalcNumber Cbrt(CalcNumber x) => Root(x, CalcNumber.FromInt64(3));

	public static CalcNumber Pow(CalcNumber x, CalcNumber y) {
		if (y.IsZero)
			return CalcNumber.One;
		if (x.IsZero) {
			if (y.Sign < 0)
				throw new CalcException(CalcErrorKind.InvalidInput);
			return CalcNumber.Zero;
		}

		// Integer exponent (exact rational when small enough).
		if (y.IsInteger) {
			BigInteger expBig = y.Numerator;
			bool negExp = expBig.Sign < 0;
			BigInteger absExp = BigInteger.Abs(expBig);
			if (absExp <= 1000 && x.IsRational) {
				int e = (int)absExp;
				// Check bit length won't blow up rational.
				if (e * Math.Max(1, x.Numerator.GetBitLength()) <= 2048 && e * Math.Max(1, x.Denominator.GetBitLength()) <= 2048) {
					BigInteger num = BigInteger.Pow(x.Numerator, e);
					BigInteger den = BigInteger.Pow(x.Denominator, e);
					return negExp ? CalcNumber.FromRational(den, num) : CalcNumber.FromRational(num, den);
				}
			}
			bool negResult = x.Sign < 0 && !absExp.IsEven;
			BigFloat mag = BigFloat.Pow(BigFloat.Abs(x.ToBigFloat()), y.ToBigFloat());
			return CalcNumber.FromBigFloat(negResult ? -mag : mag);
		}

		// Negative base with exact rational exponent p/q.
		if (x.Sign < 0) {
			if (!y.IsRational)
				throw new CalcException(CalcErrorKind.InvalidInput);
			BigInteger p = y.Numerator;
			BigInteger q = y.Denominator; // reduced, positive
			if (q.IsEven)
				throw new CalcException(CalcErrorKind.InvalidInput);
			bool negResult = !BigInteger.Abs(p).IsEven;
			CalcNumber absBase = -x;
			CalcNumber mag = PowPositive(absBase, y);
			return negResult ? -mag : mag;
		}

		return PowPositive(x, y);
	}

	private static CalcNumber PowPositive(CalcNumber x, CalcNumber y) {
		// Try exact rational root when y = p/q with small q and exact rational base.
		if (x.IsRational && y.IsRational && y.Denominator <= 32 && BigInteger.Abs(y.Numerator) <= 64) {
			int q = (int)y.Denominator;
			int absP = (int)BigInteger.Abs(y.Numerator);
			if (TryExactNthRoot(x.Numerator, q, out BigInteger rn) && TryExactNthRoot(x.Denominator, q, out BigInteger rd)) {
				CalcNumber res = CalcNumber.FromRational(BigInteger.Pow(rn, absP), BigInteger.Pow(rd, absP));
				return y.Sign < 0 ? CalcNumber.One / res : res;
			}
		}
		return CalcNumber.FromBigFloat(BigFloat.Pow(x.ToBigFloat(), y.ToBigFloat()));
	}

	public static CalcNumber Root(CalcNumber x, CalcNumber index) {
		if (index.IsZero)
			throw new CalcException(CalcErrorKind.DivideByZero);
		return Pow(x, CalcNumber.One / index);
	}

	private static bool TryExactNthRoot(BigInteger value, int n, out BigInteger root) {
		root = BigInteger.Zero;
		if (value.Sign < 0 || n <= 0) return false;
		if (value <= BigInteger.One) { root = value; return true; }
		if (n == 1) { root = value; return true; }
		// Integer Newton's method for floor(value^(1/n)).
		long bits = value.GetBitLength();
		BigInteger x = BigInteger.One << (int)((bits + n - 1) / n);
		while (true) {
			BigInteger xPow = BigInteger.Pow(x, n - 1);
			BigInteger next = ((n - 1) * x + value / xPow) / n;
			if (next >= x)
				break;
			x = next;
		}
		if (BigInteger.Pow(x, n) == value) {
			root = x;
			return true;
		}
		return false;
	}

	public static CalcNumber Ln(CalcNumber x) {
		if (x.Sign <= 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		if (x.CompareTo(CalcNumber.One) == 0)
			return CalcNumber.Zero;
		return CalcNumber.FromBigFloat(BigFloat.Ln(x.ToBigFloat()));
	}

	public static CalcNumber Log10(CalcNumber x) {
		if (x.Sign <= 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		if (x.CompareTo(CalcNumber.One) == 0)
			return CalcNumber.Zero;
		// Check exact power of 10 for rational values.
		if (x.IsRational) {
			if (x.Denominator == BigInteger.One && TryExactLog10(x.Numerator, out int posExp))
				return CalcNumber.FromInt64(posExp);
			if (x.Numerator == BigInteger.One && TryExactLog10(x.Denominator, out int negExp))
				return CalcNumber.FromInt64(-negExp);
		}
		return CalcNumber.FromBigFloat(BigFloat.Log10(x.ToBigFloat()));
	}

	private static bool TryExactLog10(BigInteger value, out int exp) {
		exp = 0;
		if (value <= BigInteger.Zero) return false;
		while (value > BigInteger.One) {
			value = BigInteger.DivRem(value, 10, out BigInteger rem);
			if (!rem.IsZero) return false;
			exp++;
		}
		return true;
	}

	public static CalcNumber Exp(CalcNumber x) =>
		x.IsZero ? CalcNumber.One : CalcNumber.FromBigFloat(BigFloat.Exp(x.ToBigFloat()));

	public static CalcNumber Pow10(CalcNumber x) {
		if (x.IsZero) return CalcNumber.One;
		if (x.IsInteger && BigInteger.Abs(x.Numerator) <= 600) {
			int n = (int)x.Numerator;
			return n > 0
				? CalcNumber.FromBigInteger(BigInteger.Pow(10, n))
				: CalcNumber.FromRational(BigInteger.One, BigInteger.Pow(10, -n));
		}
		return CalcNumber.FromBigFloat(BigFloat.Exp(x.ToBigFloat() * BigFloat.Ln10));
	}

	// ---- Factorial (integer + Gamma(x + 1)) ----

	public static CalcNumber Factorial(CalcNumber x, CancellationToken cancellation = default) {
		if (x.IsInteger) {
			if (x.Sign < 0)
				throw new CalcException(CalcErrorKind.InvalidInput);
			if (x.Numerator > MaxIntegerFactorial)
				throw new CalcException(CalcErrorKind.Overflow);
			int n = (int)x.Numerator;
			// A product tree keeps the factors balanced and preserves the exact integer.
			BigInteger Product(int first, int last) {
				cancellation.ThrowIfCancellationRequested();
				if (last - first < 32) {
					BigInteger result = BigInteger.One;
					for (int i = first; i <= last; i++) result *= i;
					return result;
				}
				int mid = (first + last) / 2;
				return Product(first, mid) * Product(mid + 1, last);
			}
			return CalcNumber.FromBigInteger(Product(2, n));
		}
		// Non-integer: x! = Gamma(x + 1)
		BigFloat z = x.ToBigFloat() + BigFloat.One;
		return CalcNumber.FromBigFloat(BigFloat.Gamma(z));
	}

	// ---- DMS Encode / Decode ----

	public static CalcNumber EncodeDms(CalcNumber x) {
		bool neg = x.Sign < 0;
		CalcNumber abs = CalcNumber.Abs(x);
		BigInteger d = abs.TruncateToBigInteger();
		CalcNumber rem1 = (abs - CalcNumber.FromBigInteger(d)) * CalcNumber.FromInt64(60);
		BigInteger m = rem1.TruncateToBigInteger();
		CalcNumber s = (rem1 - CalcNumber.FromBigInteger(m)) * CalcNumber.FromInt64(60);
		CalcNumber result = CalcNumber.FromBigInteger(d)
			+ CalcNumber.FromRational(m, 100)
			+ s / CalcNumber.FromInt64(10000);
		return neg ? -result : result;
	}

	public static CalcNumber DecodeDms(CalcNumber x) {
		bool neg = x.Sign < 0;
		CalcNumber abs = CalcNumber.Abs(x);
		BigInteger d = abs.TruncateToBigInteger();
		CalcNumber frac = abs - CalcNumber.FromBigInteger(d);
		// First 2 fractional digits = minutes, next 2 = whole seconds, rest = fractional seconds.
		CalcNumber scaledMin = frac * CalcNumber.FromInt64(100);
		BigInteger m = scaledMin.TruncateToBigInteger();
		CalcNumber s = (scaledMin - CalcNumber.FromBigInteger(m)) * CalcNumber.FromInt64(100);
		// Reject M >= 60 or S >= 60.
		if (m >= 60 || s.CompareTo(CalcNumber.FromInt64(60)) >= 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		CalcNumber result = CalcNumber.FromBigInteger(d)
			+ CalcNumber.FromRational(m, 60)
			+ s / CalcNumber.FromInt64(3600);
		return neg ? -result : result;
	}

	// ---- Number Base & Bitwise helpers ----

	public static int BitWidth(WordSize size) => size switch {
		WordSize.Byte => 8,
		WordSize.Word => 16,
		WordSize.Dword => 32,
		_ => 64
	};

	public static ulong Mask(WordSize size) => size switch {
		WordSize.Byte => 0xFFUL,
		WordSize.Word => 0xFFFFUL,
		WordSize.Dword => 0xFFFF_FFFFUL,
		_ => ulong.MaxValue
	};

	public static ulong ToUnsignedFixed(CalcNumber value, WordSize size) {
		// Truncate toward zero first, then keep low w bits (unique remainder in [0, 2^w)).
		BigInteger truncated = value.TruncateToBigInteger();
		int bits = BitWidth(size);
		BigInteger modulus = BigInteger.One << bits;
		BigInteger rem = truncated % modulus;
		if (rem.Sign < 0)
			rem += modulus;
		return (ulong)rem;
	}

	public static string FormatInteger(ulong value, NumberBase numberBase, WordSize size, bool grouping) {
		ulong masked = value & Mask(size);
		if (masked == 0)
			return "0";
		int radix = numberBase switch {
			NumberBase.Hex => 16,
			NumberBase.Oct => 8,
			NumberBase.Bin => 2,
			_ => 10
		};
		const string alphabet = "0123456789ABCDEF";
		StringBuilder sb = new(64);
		ulong v = masked;
		while (v > 0) {
			sb.Append(alphabet[(int)(v % (ulong)radix)]);
			v /= (ulong)radix;
		}
		// Reverse
		for (int l = 0, r = sb.Length - 1; l < r; l++, r--)
			(sb[l], sb[r]) = (sb[r], sb[l]);
		string raw = sb.ToString();
		if (!grouping)
			return raw;

		int groupSize = numberBase == NumberBase.Oct ? 3 : 4;
		StringBuilder grouped = new(raw.Length + raw.Length / groupSize);
		int count = 0;
		for (int i = raw.Length - 1; i >= 0; i--) {
			if (count == groupSize) {
				grouped.Append(' ');
				count = 0;
			}
			grouped.Append(raw[i]);
			count++;
		}
		for (int l = 0, r = grouped.Length - 1; l < r; l++, r--)
			(grouped[l], grouped[r]) = (grouped[r], grouped[l]);
		return grouped.ToString();
	}

	public static CalcNumber DecimalMod(CalcNumber a, CalcNumber b) {
		if (b.IsZero)
			throw new CalcException(CalcErrorKind.UndefinedResult);
		CalcNumber q = (a / b).Truncate();
		return a - q * b;
	}

	public static CalcNumber DecimalShift(CalcNumber a, CalcNumber b, bool right) {
		BigInteger lhs = a.TruncateToBigInteger();
		BigInteger shiftBig = b.TruncateToBigInteger();
		if (right)
			shiftBig = -shiftBig;
		if (shiftBig.IsZero)
			return CalcNumber.FromBigInteger(lhs);
		if (BigInteger.Abs(shiftBig) > 100_000)
			throw new CalcException(CalcErrorKind.Overflow);
		int k = (int)shiftBig;
		if (k > 0) {
			if (lhs.GetBitLength() + k > 200_000)
				throw new CalcException(CalcErrorKind.Overflow);
			return CalcNumber.FromBigInteger(lhs << k);
		}
		// Arithmetic right shift (floor division by 2^(-k), matching C# BigInteger >>).
		return CalcNumber.FromBigInteger(lhs >> (-k));
	}
}
