using System.Numerics;

namespace CalcClassic.Engine;

/// <summary>
/// High-precision binary floating-point value: Mantissa * 2^Exponent.
/// Working precision is 320 bits (~96 decimal digits), providing ample guard bits
/// for 32-digit correctly rounded display including near-pole trig and near-1 logarithms.
/// </summary>
public readonly struct BigFloat : IComparable<BigFloat> {
	public const int WorkingBits = 320;
	private const int MaxBinaryExponent = 1_200_000; // ~10^360000

	public static readonly BigFloat Zero = new(BigInteger.Zero, 0);
	public static readonly BigFloat One = FromInt64(1);
	public static readonly BigFloat Two = FromInt64(2);
	public static readonly BigFloat Half = new(BigInteger.One << (WorkingBits - 1), -WorkingBits);

	public BigInteger Mantissa { get; }
	public int Exponent { get; }

	public bool IsZero => Mantissa.IsZero;
	public int Sign => Mantissa.Sign;

	private BigFloat(BigInteger mantissa, int exponent) {
		Mantissa = mantissa;
		Exponent = exponent;
	}

	public static BigFloat Create(BigInteger mantissa, int exponent) {
		if (mantissa.IsZero)
			return Zero;

		bool neg = mantissa.Sign < 0;
		BigInteger abs = neg ? -mantissa : mantissa;
		long bits = abs.GetBitLength();
		long exp = exponent;

		if (bits > WorkingBits) {
			int shift = (int)(bits - WorkingBits);
			BigInteger half = BigInteger.One << (shift - 1);
			BigInteger rounded = (abs + half) >> shift;
			exp += shift;
			if (rounded.GetBitLength() > WorkingBits) {
				rounded >>= 1;
				exp += 1;
			}
			abs = rounded;
		}
		else if (bits < WorkingBits) {
			int shift = (int)(WorkingBits - bits);
			abs <<= shift;
			exp -= shift;
		}

		if (exp > MaxBinaryExponent)
			throw new CalcException(CalcErrorKind.Overflow);
		if (exp < -MaxBinaryExponent)
			return Zero;

		return new BigFloat(neg ? -abs : abs, (int)exp);
	}

	public static BigFloat FromInt64(long value) => Create(value, 0);
	public static BigFloat FromBigInteger(BigInteger value) => Create(value, 0);

	public static BigFloat FromRational(BigInteger num, BigInteger den) {
		if (den.IsZero)
			throw new CalcException(CalcErrorKind.DivideByZero);
		if (num.IsZero)
			return Zero;
		bool neg = (num.Sign < 0) ^ (den.Sign < 0);
		BigInteger a = BigInteger.Abs(num);
		BigInteger b = BigInteger.Abs(den);
		int shift = (int)(WorkingBits + 4 - (a.GetBitLength() - b.GetBitLength()));
		BigInteger q;
		if (shift >= 0) {
			BigInteger scaled = a << shift;
			q = BigInteger.DivRem(scaled, b, out BigInteger rem);
			if ((rem << 1) >= b)
				q += 1;
		}
		else {
			BigInteger shiftedDen = b << (-shift);
			q = BigInteger.DivRem(a, shiftedDen, out BigInteger rem);
			if ((rem << 1) >= shiftedDen)
				q += 1;
		}
		return Create(neg ? -q : q, -shift);
	}

	public static BigFloat Negate(BigFloat a) => a.IsZero ? Zero : new BigFloat(-a.Mantissa, a.Exponent);
	public static BigFloat Abs(BigFloat a) => a.Sign < 0 ? new BigFloat(-a.Mantissa, a.Exponent) : a;

	public static BigFloat operator -(BigFloat a) => Negate(a);

	public static BigFloat operator +(BigFloat a, BigFloat b) {
		if (a.IsZero) return b;
		if (b.IsZero) return a;
		if (a.Exponent < b.Exponent)
			(a, b) = (b, a);
		long diff = (long)a.Exponent - b.Exponent;
		if (diff > WorkingBits + 8)
			return a;
		BigInteger m = (a.Mantissa << (int)diff) + b.Mantissa;
		return Create(m, b.Exponent);
	}

	public static BigFloat operator -(BigFloat a, BigFloat b) => a + (-b);

	public static BigFloat operator *(BigFloat a, BigFloat b) {
		if (a.IsZero || b.IsZero)
			return Zero;
		long exp = (long)a.Exponent + b.Exponent;
		BigInteger prod = a.Mantissa * b.Mantissa;
		if (exp > MaxBinaryExponent + WorkingBits)
			throw new CalcException(CalcErrorKind.Overflow);
		if (exp < -MaxBinaryExponent - WorkingBits)
			return Zero;
		// Normalize down before passing to int exponent.
		long bits = prod.GetBitLength();
		if (bits > WorkingBits + 8) {
			int shift = (int)(bits - WorkingBits - 4);
			prod >>= shift;
			exp += shift;
		}
		if (exp > MaxBinaryExponent)
			throw new CalcException(CalcErrorKind.Overflow);
		if (exp < -MaxBinaryExponent)
			return Zero;
		return Create(prod, (int)exp);
	}

	public static BigFloat operator /(BigFloat a, BigFloat b) {
		if (b.IsZero)
			throw new CalcException(CalcErrorKind.DivideByZero);
		if (a.IsZero)
			return Zero;
		int shift = WorkingBits + 4;
		bool neg = (a.Sign < 0) ^ (b.Sign < 0);
		BigInteger absA = BigInteger.Abs(a.Mantissa) << shift;
		BigInteger absB = BigInteger.Abs(b.Mantissa);
		BigInteger q = BigInteger.DivRem(absA, absB, out BigInteger rem);
		if ((rem << 1) >= absB)
			q += 1;
		long exp = (long)a.Exponent - b.Exponent - shift;
		if (exp > MaxBinaryExponent)
			throw new CalcException(CalcErrorKind.Overflow);
		if (exp < -MaxBinaryExponent)
			return Zero;
		return Create(neg ? -q : q, (int)exp);
	}

	public BigFloat ScaleByPow2(int k) {
		if (IsZero) return Zero;
		long exp = (long)Exponent + k;
		if (exp > MaxBinaryExponent)
			throw new CalcException(CalcErrorKind.Overflow);
		if (exp < -MaxBinaryExponent)
			return Zero;
		return new BigFloat(Mantissa, (int)exp);
	}

	public int CompareTo(BigFloat other) {
		if (Sign != other.Sign)
			return Sign.CompareTo(other.Sign);
		if (IsZero)
			return 0;
		// Both have identical bit length = WorkingBits.
		if (Exponent != other.Exponent)
			return Sign > 0 ? Exponent.CompareTo(other.Exponent) : other.Exponent.CompareTo(Exponent);
		return Mantissa.CompareTo(other.Mantissa);
	}

	public static bool operator <(BigFloat a, BigFloat b) => a.CompareTo(b) < 0;
	public static bool operator >(BigFloat a, BigFloat b) => a.CompareTo(b) > 0;
	public static bool operator <=(BigFloat a, BigFloat b) => a.CompareTo(b) <= 0;
	public static bool operator >=(BigFloat a, BigFloat b) => a.CompareTo(b) >= 0;

	/// <summary>Returns Floor(log2(|this|)).</summary>
	public int FloorLog2() => IsZero ? int.MinValue : (int)(Mantissa.GetBitLength() - 1) + Exponent;

	public BigInteger TruncateToBigInteger() {
		if (IsZero) return BigInteger.Zero;
		if (Exponent >= 0) return Mantissa << Exponent;
		int shift = -Exponent;
		if (shift >= Mantissa.GetBitLength())
			return BigInteger.Zero;
		bool neg = Mantissa.Sign < 0;
		BigInteger abs = BigInteger.Abs(Mantissa) >> shift;
		return neg ? -abs : abs;
	}

	public BigInteger RoundToNearestBigInteger() {
		if (IsZero) return BigInteger.Zero;
		BigFloat half = Sign >= 0 ? Half : -Half;
		return (this + half).TruncateToBigInteger();
	}

	public double ToDouble() {
		if (IsZero) return 0.0;
		int shift = (int)(Mantissa.GetBitLength() - 55);
		BigInteger top = shift > 0 ? Mantissa >> shift : Mantissa << (-shift);
		return Math.ScaleB((double)top, Exponent + shift);
	}

	// ---- Constants & Transcendentals (320-bit) ----

	private static BigFloat? _cachedPi;
	private static BigFloat? _cachedLn2;
	private static BigFloat? _cachedLn10;

	public static BigFloat Pi => _cachedPi ??= ComputePi();
	public static BigFloat TwoPi => Pi.ScaleByPow2(1);
	public static BigFloat HalfPi => Pi.ScaleByPow2(-1);
	public static BigFloat Ln2 => _cachedLn2 ??= ComputeLn2();
	public static BigFloat Ln10 => _cachedLn10 ??= ComputeLn10();

	private static BigFloat ComputePi() {
		// Machin-like formula: pi/4 = 4*atan(1/5) - atan(1/239)
		BigFloat a = AtanReciprocal(5);
		BigFloat b = AtanReciprocal(239);
		return (a.ScaleByPow2(2) - b).ScaleByPow2(2);
	}

	private static BigFloat AtanReciprocal(int n) {
		BigFloat invN = One / FromInt64(n);
		BigFloat invN2 = invN * invN;
		BigFloat term = invN;
		BigFloat sum = term;
		for (int k = 1; ; k++) {
			term = term * invN2;
			BigFloat add = term / FromInt64(2L * k + 1);
			if (add.IsZero || add.FloorLog2() < sum.FloorLog2() - WorkingBits - 4)
				break;
			sum = (k & 1) == 1 ? sum - add : sum + add;
		}
		return sum;
	}

	private static BigFloat ComputeLn2() {
		// ln(2) = 2 * atanh(1/3)
		return AtanhSmall(One / FromInt64(3)).ScaleByPow2(1);
	}

	private static BigFloat ComputeLn10() {
		// ln(10) = 3*ln(2) + ln(10/8) = 3*ln(2) + 2*atanh(1/9)
		return Ln2 * FromInt64(3) + AtanhSmall(One / FromInt64(9)).ScaleByPow2(1);
	}

	private static BigFloat AtanhSmall(BigFloat x) {
		BigFloat x2 = x * x;
		BigFloat term = x;
		BigFloat sum = term;
		for (int k = 1; ; k++) {
			term = term * x2;
			BigFloat add = term / FromInt64(2L * k + 1);
			if (add.IsZero || add.FloorLog2() < sum.FloorLog2() - WorkingBits - 4)
				break;
			sum += add;
		}
		return sum;
	}

	public static BigFloat Sqrt(BigFloat x) {
		if (x.Sign < 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		if (x.IsZero)
			return Zero;
		// Normalize exponent to even: x = m * 2^(2k), m in [1, 4).
		int fl2 = x.FloorLog2();
		int k = fl2 >= 0 ? fl2 / 2 : (fl2 - 1) / 2;
		BigFloat scaled = x.ScaleByPow2(-2 * k);
		BigFloat y = Create(new BigInteger(Math.Sqrt(scaled.ToDouble()) * (1L << 50)), -50);
		for (int i = 0; i < 8; i++)
			y = (y + scaled / y).ScaleByPow2(-1);
		return y.ScaleByPow2(k);
	}

	public static BigFloat Exp(BigFloat x) {
		if (x.IsZero) return One;
		// Guard extreme overflow/underflow.
		if (x.FloorLog2() > 19)
			throw x.Sign > 0 ? new CalcException(CalcErrorKind.Overflow) : new CalcException(CalcErrorKind.Overflow); // handle below
		double approx = x.ToDouble();
		if (approx > 800_000)
			throw new CalcException(CalcErrorKind.Overflow);
		if (approx < -800_000)
			return Zero;

		// Range reduction: x = k * ln(2) + r, |r| <= ln(2)/2
		BigInteger kBig = (x / Ln2).RoundToNearestBigInteger();
		int k = (int)kBig;
		BigFloat r = x - FromInt64(k) * Ln2;

		// Further halve r s times so |r| < 2^-10 for rapid Taylor convergence.
		const int halvings = 10;
		BigFloat u = r.ScaleByPow2(-halvings);
		BigFloat sum = One;
		BigFloat term = One;
		for (int n = 1; ; n++) {
			term = term * u / FromInt64(n);
			if (term.IsZero || term.FloorLog2() < -WorkingBits - 4)
				break;
			sum += term;
		}
		for (int i = 0; i < halvings; i++)
			sum = sum * sum;
		return sum.ScaleByPow2(k);
	}

	public static BigFloat Ln(BigFloat x) {
		if (x.Sign <= 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		if (x.CompareTo(One) == 0)
			return Zero;

		// Range reduction: x = m * 2^k with m in [sqrt(1/2), sqrt(2)]
		int k = x.FloorLog2();
		BigFloat m = x.ScaleByPow2(-k);
		// If m > 1.414..., divide by 2 and increment k.
		if (m.ToDouble() > 1.41421356) {
			m = m.ScaleByPow2(-1);
			k += 1;
		}
		// ln(m) = 2 * atanh((m - 1) / (m + 1)), |(m-1)/(m+1)| <= 0.172
		BigFloat t = (m - One) / (m + One);
		BigFloat lnM = AtanhSmall(t).ScaleByPow2(1);
		return lnM + FromInt64(k) * Ln2;
	}

	public static BigFloat Log10(BigFloat x) => Ln(x) / Ln10;

	public static BigFloat Pow(BigFloat x, BigFloat y) {
		if (y.IsZero) return One;
		if (x.IsZero) {
			if (y.Sign < 0) throw new CalcException(CalcErrorKind.InvalidInput);
			return Zero;
		}
		if (x.Sign < 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		return Exp(y * Ln(x));
	}

	public static BigFloat Sin(BigFloat x) {
		SinCos(x, out BigFloat s, out _);
		return s;
	}

	public static BigFloat Cos(BigFloat x) {
		SinCos(x, out _, out BigFloat c);
		return c;
	}

	public static void SinCos(BigFloat x, out BigFloat sinVal, out BigFloat cosVal) {
		if (x.IsZero) {
			sinVal = Zero;
			cosVal = One;
			return;
		}
		// Reduce modulo pi/2: x = q*(pi/2) + r, |r| <= pi/4.
		BigInteger qBig = (x / HalfPi).RoundToNearestBigInteger();
		int quadrant = (int)(((qBig % 4) + 4) % 4);
		BigFloat r = x - FromBigInteger(qBig) * HalfPi;

		SinCosSmall(r, out BigFloat sr, out BigFloat cr);
		switch (quadrant) {
			case 0: sinVal = sr; cosVal = cr; break;
			case 1: sinVal = cr; cosVal = -sr; break;
			case 2: sinVal = -sr; cosVal = -cr; break;
			default: sinVal = -cr; cosVal = sr; break;
		}
	}

	private static void SinCosSmall(BigFloat r, out BigFloat s, out BigFloat c) {
		BigFloat r2 = r * r;
		BigFloat sTerm = r;
		BigFloat sSum = r;
		for (int n = 1; ; n++) {
			sTerm = -(sTerm * r2) / FromInt64((2L * n) * (2L * n + 1));
			if (sTerm.IsZero || sTerm.FloorLog2() < sSum.FloorLog2() - WorkingBits - 4)
				break;
			sSum += sTerm;
		}
		BigFloat cTerm = One;
		BigFloat cSum = One;
		for (int n = 1; ; n++) {
			cTerm = -(cTerm * r2) / FromInt64((2L * n - 1) * (2L * n));
			if (cTerm.IsZero || cTerm.FloorLog2() < -WorkingBits - 4)
				break;
			cSum += cTerm;
		}
		s = sSum;
		c = cSum;
	}

	public static BigFloat Atan(BigFloat x) {
		if (x.IsZero) return Zero;
		bool neg = x.Sign < 0;
		BigFloat a = Abs(x);
		bool invert = a > One;
		if (invert)
			a = One / a;
		// Halve argument using atan(a) = 2 * atan(a / (1 + sqrt(1 + a^2))) until a < 0.05
		int doublings = 0;
		while (a.ToDouble() > 0.05) {
			a = a / (One + Sqrt(One + a * a));
			doublings++;
		}
		BigFloat a2 = a * a;
		BigFloat term = a;
		BigFloat sum = a;
		for (int k = 1; ; k++) {
			term = -(term * a2);
			BigFloat add = term / FromInt64(2L * k + 1);
			if (add.IsZero || add.FloorLog2() < sum.FloorLog2() - WorkingBits - 4)
				break;
			sum += add;
		}
		BigFloat res = sum.ScaleByPow2(doublings);
		if (invert)
			res = HalfPi - res;
		return neg ? -res : res;
	}

	public static BigFloat Asin(BigFloat x) {
		int cmpPos = x.CompareTo(One);
		int cmpNeg = x.CompareTo(-One);
		if (cmpPos > 0 || cmpNeg < 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		if (cmpPos == 0) return HalfPi;
		if (cmpNeg == 0) return -HalfPi;
		return Atan(x / Sqrt(One - x * x));
	}

	public static BigFloat Acos(BigFloat x) {
		int cmpPos = x.CompareTo(One);
		int cmpNeg = x.CompareTo(-One);
		if (cmpPos > 0 || cmpNeg < 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		if (cmpPos == 0) return Zero;
		if (cmpNeg == 0) return Pi;
		return HalfPi - Asin(x);
	}

	public static BigFloat Sinh(BigFloat x) {
		if (x.IsZero) return Zero;
		if (Abs(x).ToDouble() < 0.25) {
			// Avoid cancellation near 0 via Taylor series.
			BigFloat x2 = x * x;
			BigFloat term = x;
			BigFloat sum = x;
			for (int n = 1; ; n++) {
				term = term * x2 / FromInt64((2L * n) * (2L * n + 1));
				if (term.IsZero || term.FloorLog2() < sum.FloorLog2() - WorkingBits - 4)
					break;
				sum += term;
			}
			return sum;
		}
		BigFloat ep = Exp(x);
		return (ep - One / ep).ScaleByPow2(-1);
	}

	public static BigFloat Cosh(BigFloat x) {
		if (x.IsZero) return One;
		BigFloat ep = Exp(Abs(x));
		return (ep + One / ep).ScaleByPow2(-1);
	}

	public static BigFloat Tanh(BigFloat x) {
		if (x.IsZero) return Zero;
		double d = x.ToDouble();
		if (d > 150) return One;
		if (d < -150) return -One;
		return Sinh(x) / Cosh(x);
	}

	public static BigFloat Asinh(BigFloat x) {
		if (x.IsZero) return Zero;
		bool neg = x.Sign < 0;
		BigFloat a = Abs(x);
		// ln(a + sqrt(a^2 + 1)) = ln1p-safe via atanh when small:
		BigFloat res = Ln(a + Sqrt(a * a + One));
		return neg ? -res : res;
	}

	public static BigFloat Acosh(BigFloat x) {
		int cmp = x.CompareTo(One);
		if (cmp < 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		if (cmp == 0)
			return Zero;
		return Ln(x + Sqrt(x * x - One));
	}

	public static BigFloat Atanh(BigFloat x) {
		if (x.CompareTo(One) >= 0 || x.CompareTo(-One) <= 0)
			throw new CalcException(CalcErrorKind.InvalidInput);
		if (x.IsZero)
			return Zero;
		return Ln((One + x) / (One - x)).ScaleByPow2(-1);
	}

	/// <summary>
	/// Computes Gamma(z) to ~60+ decimal digits using Stirling's asymptotic series with argument shift.
	/// Handles negative non-integers via Euler's reflection formula: Gamma(z)*Gamma(1-z) = pi / sin(pi*z).
	/// </summary>
	public static BigFloat Gamma(BigFloat z) {
		if (z.Sign <= 0) {
			// Reflection formula: Gamma(z) = pi / (sin(pi * z) * Gamma(1 - z))
			BigInteger zFloor = z.TruncateToBigInteger();
			if ((z - FromBigInteger(zFloor)).IsZero)
				throw new CalcException(CalcErrorKind.InvalidInput);
			// Compute sin(pi * z) cleanly by reducing z mod 2 first.
			BigInteger k = z.RoundToNearestBigInteger();
			BigFloat frac = z - FromBigInteger(k);
			BigFloat sinPiZ = Sin(Pi * frac);
			if (!k.IsEven)
				sinPiZ = -sinPiZ;
			return Pi / (sinPiZ * Gamma(One - z));
		}

		// Shift z upward until z >= 50 so Stirling's series converges to >70 digits rapidly.
		const int minZ = 50;
		BigFloat prod = One;
		BigFloat x = z;
		while (x.ToDouble() < minZ) {
			prod = prod * x;
			x += One;
		}

		// ln(Gamma(x)) = (x - 0.5)*ln(x) - x + 0.5*ln(2*pi) + sum_{k=1..N} B_{2k} / (2k*(2k-1)*x^(2k-1))
		BigFloat invX = One / x;
		BigFloat invX2 = invX * invX;
		BigFloat power = invX;
		BigFloat series = Zero;
		BigFloat[] bernoulli = GetEvenBernoulli();
		for (int k = 1; k < bernoulli.Length; k++) {
			BigFloat term = bernoulli[k] * power / FromInt64((2L * k) * (2L * k - 1));
			if (term.IsZero || term.FloorLog2() < -WorkingBits + 40)
				break;
			series += term;
			power = power * invX2;
		}

		BigFloat lnGammaX = (x - Half) * Ln(x) - x + Ln(TwoPi).ScaleByPow2(-1) + series;
		return Exp(lnGammaX) / prod;
	}

	private static BigFloat[]? _cachedBernoulli;
	private static BigFloat[] GetEvenBernoulli() {
		if (_cachedBernoulli is not null)
			return _cachedBernoulli;
		// Compute B_0, B_2, B_4, ..., B_70 via exact Akiyama-Tanigawa / recurrence using rationals.
		const int maxK = 36; // up to B_72
		BigInteger[] bNum = new BigInteger[2 * maxK + 1];
		BigInteger[] bDen = new BigInteger[2 * maxK + 1];
		bNum[0] = 1; bDen[0] = 1;
		// Pascal's triangle rows for binomial(m+1, j)
		for (int m = 1; m <= 2 * maxK; m++) {
			if (m > 1 && (m & 1) == 1) {
				bNum[m] = 0; bDen[m] = 1;
				continue;
			}
			// B_m = -1/(m+1) * sum_{j=0..m-1} C(m+1, j) * B_j
			BigInteger sumN = 0, sumD = 1;
			BigInteger binom = 1;
			for (int j = 0; j < m; j++) {
				if (j > 0)
					binom = binom * (m + 1 - (j - 1)) / j;
				if (!bNum[j].IsZero) {
					BigInteger termN = binom * bNum[j];
					BigInteger termD = bDen[j];
					sumN = sumN * termD + termN * sumD;
					sumD *= termD;
					BigInteger g = BigInteger.GreatestCommonDivisor(BigInteger.Abs(sumN), sumD);
					if (g > 1) { sumN /= g; sumD /= g; }
				}
			}
			BigInteger n = -sumN;
			BigInteger d = sumD * (m + 1);
			BigInteger g2 = BigInteger.GreatestCommonDivisor(BigInteger.Abs(n), d);
			if (g2 > 1) { n /= g2; d /= g2; }
			bNum[m] = n;
			bDen[m] = d;
		}
		BigFloat[] result = new BigFloat[maxK + 1];
		for (int k = 0; k <= maxK; k++)
			result[k] = FromRational(bNum[2 * k], bDen[2 * k]);
		_cachedBernoulli = result;
		return result;
	}
}
