using System.Numerics;
using System.Text;

namespace CalcClassic.Engine;

public enum CalcErrorKind {
	DivideByZero,
	InvalidInput,
	UndefinedResult,
	Overflow
}

public sealed class CalcException(CalcErrorKind kind) : Exception(kind.ToString()) {
	public CalcErrorKind Kind { get; } = kind;
}

/// <summary>
/// Exact rational + 320-bit BigFloat hybrid number for classic 32-digit calculator arithmetic.
/// Preserves exact rational results (1/3 * 3 == 1, 0.1 + 0.2 - 0.3 == 0, (-8)^(2/3) == 4)
/// and falls back to 320-bit BigFloat when denominators grow very large or for transcendentals.
/// </summary>
public readonly struct CalcNumber : IComparable<CalcNumber> {
	private const int MaxRationalBits = 2048;
	public const int DisplaySignificantDigits = 32;
	private const int MaxFixedIntegerDigits = 32;
	private const int MaxFixedFractionalPlaces = 34;

	public static readonly CalcNumber Zero = FromInt64(0);
	public static readonly CalcNumber One = FromInt64(1);
	public static readonly CalcNumber Hundred = FromInt64(100);

	private readonly bool _isFloat;
	private readonly BigInteger _num;
	private readonly BigInteger _den; // always > 0 when !isFloat
	private readonly BigFloat _floatValue;

	public bool IsRational => !_isFloat;
	public BigInteger Numerator => _num;
	public BigInteger Denominator => _den;

	private CalcNumber(BigInteger num, BigInteger den) {
		_isFloat = false;
		_num = num;
		_den = den;
		_floatValue = default;
	}

	private CalcNumber(BigFloat floatValue) {
		_isFloat = true;
		_num = default;
		_den = default;
		_floatValue = floatValue;
	}

	public bool IsZero => _isFloat ? _floatValue.IsZero : _num.IsZero;
	public int Sign => _isFloat ? _floatValue.Sign : _num.Sign;
	public bool IsInteger => !_isFloat && _den == BigInteger.One;

	public static CalcNumber FromInt64(long v) => new(v, BigInteger.One);
	public static CalcNumber FromUInt64(ulong v) => new(v, BigInteger.One);
	public static CalcNumber FromBigInteger(BigInteger v) => new(v, BigInteger.One);
	public static CalcNumber FromBigFloat(BigFloat f) => f.IsZero ? Zero : new(f);

	public static CalcNumber FromRational(BigInteger n, BigInteger d) {
		if (d.IsZero)
			throw new CalcException(CalcErrorKind.DivideByZero);
		if (n.IsZero)
			return Zero;
		if (d.Sign < 0) {
			n = -n;
			d = -d;
		}
		if (d != BigInteger.One) {
			BigInteger g = BigInteger.GreatestCommonDivisor(BigInteger.Abs(n), d);
			if (g > BigInteger.One) {
				n /= g;
				d /= g;
			}
		}
		// Keep integers through 50000! (708357 bits) exact across subsequent arithmetic.
		if (d.IsOne && n.GetBitLength() <= 710_000)
			return FromBigInteger(n);
		if (n.GetBitLength() > MaxRationalBits || d.GetBitLength() > MaxRationalBits)
			return new CalcNumber(BigFloat.FromRational(n, d));
		return new CalcNumber(n, d);
	}

	public static CalcNumber ParseDecimal(string text) {
		// Parses normalized decimal text (period decimal separator, optional leading sign, optional e[+-]exp).
		text = text.Trim();
		if (text.Length == 0)
			return Zero;
		bool neg = false;
		int idx = 0;
		if (text[0] == '-') { neg = true; idx = 1; }
		else if (text[0] == '+') { idx = 1; }

		int expIndex = text.IndexOfAny(['e', 'E'], idx);
		string mantissaPart = expIndex >= 0 ? text[idx..expIndex] : text[idx..];
		int exp10 = 0;
		if (expIndex >= 0) {
			if (!int.TryParse(text[(expIndex + 1)..], out exp10))
				throw new CalcException(CalcErrorKind.Overflow);
		}

		int dotIndex = mantissaPart.IndexOf('.');
		string digits;
		if (dotIndex >= 0) {
			int fracDigits = mantissaPart.Length - dotIndex - 1;
			digits = mantissaPart[..dotIndex] + mantissaPart[(dotIndex + 1)..];
			exp10 -= fracDigits;
		}
		else {
			digits = mantissaPart;
		}

		if (digits.Length == 0)
			return Zero;
		BigInteger intVal = BigInteger.Parse(digits);
		if (intVal.IsZero)
			return Zero;
		if (neg)
			intVal = -intVal;

		if (exp10 == 0)
			return FromBigInteger(intVal);
		if (Math.Abs(exp10) > 600) {
			// Use BigFloat for huge exponents.
			BigFloat bf = BigFloat.FromBigInteger(intVal) * Pow10Float(exp10);
			return FromBigFloat(bf);
		}
		if (exp10 > 0)
			return FromBigInteger(intVal * BigInteger.Pow(10, exp10));
		return FromRational(intVal, BigInteger.Pow(10, -exp10));
	}

	private static BigFloat Pow10Float(int exp10) {
		if (exp10 == 0) return BigFloat.One;
		bool neg = exp10 < 0;
		long e = Math.Abs((long)exp10);
		if (e > 300_000)
			throw neg ? new CalcException(CalcErrorKind.Overflow) : new CalcException(CalcErrorKind.Overflow);
		BigFloat result = BigFloat.One;
		BigFloat baseVal = BigFloat.FromInt64(10);
		while (e > 0) {
			if ((e & 1) == 1)
				result *= baseVal;
			e >>= 1;
			if (e > 0)
				baseVal *= baseVal;
		}
		return neg ? BigFloat.One / result : result;
	}

	public BigFloat ToBigFloat() => _isFloat ? _floatValue : BigFloat.FromRational(_num, _den);

	public static CalcNumber operator -(CalcNumber a) =>
		a.IsZero ? Zero : a._isFloat ? new CalcNumber(-a._floatValue) : new CalcNumber(-a._num, a._den);

	public static CalcNumber Abs(CalcNumber a) => a.Sign < 0 ? -a : a;

	public static CalcNumber operator +(CalcNumber a, CalcNumber b) {
		if (a.IsZero) return b;
		if (b.IsZero) return a;
		if (!a._isFloat && !b._isFloat)
			return FromRational(a._num * b._den + b._num * a._den, a._den * b._den);
		return FromBigFloat(a.ToBigFloat() + b.ToBigFloat());
	}

	public static CalcNumber operator -(CalcNumber a, CalcNumber b) => a + (-b);

	public static CalcNumber operator *(CalcNumber a, CalcNumber b) {
		if (a.IsZero || b.IsZero) return Zero;
		if (!a._isFloat && !b._isFloat)
			return FromRational(a._num * b._num, a._den * b._den);
		return FromBigFloat(a.ToBigFloat() * b.ToBigFloat());
	}

	public static CalcNumber operator /(CalcNumber a, CalcNumber b) {
		if (b.IsZero)
			throw new CalcException(a.IsZero ? CalcErrorKind.UndefinedResult : CalcErrorKind.DivideByZero);
		if (a.IsZero) return Zero;
		if (!a._isFloat && !b._isFloat)
			return FromRational(a._num * b._den, a._den * b._num);
		return FromBigFloat(a.ToBigFloat() / b.ToBigFloat());
	}

	public BigInteger TruncateToBigInteger() {
		if (IsZero) return BigInteger.Zero;
		return _isFloat ? _floatValue.TruncateToBigInteger() : _num / _den;
	}

	public CalcNumber Truncate() => FromBigInteger(TruncateToBigInteger());

	public CalcNumber FractionalPart() => this - Truncate();

	public int CompareTo(CalcNumber other) {
		if (!_isFloat && !other._isFloat)
			return (_num * other._den).CompareTo(other._num * _den);
		return ToBigFloat().CompareTo(other.ToBigFloat());
	}

	// ---- 32-significant-digit formatting ----

	public string FormatDecimal(NumberFormatProfile profile, bool forceScientific = false) {
		if (IsZero) {
			return forceScientific
				? $"0{profile.DecimalSeparator}e+0"
				: $"0{profile.DecimalSeparator}";
		}

		bool neg = Sign < 0;
		string rawDigits;
		int exp10;

		if (!_isFloat) {
			ExtractDecimalDigitsRational(BigInteger.Abs(_num), _den, out rawDigits, out exp10);
		}
		else {
			ExtractDecimalDigitsFloat(BigFloat.Abs(_floatValue), out rawDigits, out exp10);
		}

		// Strip trailing zeros from the 32 significant digits.
		int sigLen = rawDigits.Length;
		while (sigLen > 1 && rawDigits[sigLen - 1] == '0')
			sigLen--;
		string trimmed = rawDigits[..sigLen];

		int fracPlaces = exp10 >= sigLen - 1 ? 0 : (sigLen - 1) - exp10;
		bool useFixed = !forceScientific && exp10 < MaxFixedIntegerDigits && fracPlaces <= MaxFixedFractionalPlaces;

		StringBuilder sb = new(48);
		if (neg)
			sb.Append('-');

		if (useFixed) {
			if (exp10 >= 0) {
				int intLen = exp10 + 1;
				string intPart = intLen <= sigLen
					? trimmed[..intLen]
					: trimmed + new string('0', intLen - sigLen);
				sb.Append(profile.GroupIntegerDigits(intPart));
				sb.Append(profile.DecimalSeparator);
				if (intLen < sigLen)
					sb.Append(trimmed[intLen..]);
			}
			else {
				sb.Append('0');
				sb.Append(profile.DecimalSeparator);
				sb.Append('0', -exp10 - 1);
				sb.Append(trimmed);
			}
		}
		else {
			sb.Append(trimmed[0]);
			sb.Append(profile.DecimalSeparator);
			if (sigLen > 1)
				sb.Append(trimmed[1..]);
			sb.Append('e');
			sb.Append(exp10 >= 0 ? '+' : '-');
			sb.Append(Math.Abs(exp10));
		}

		return sb.ToString();
	}

	private static void ExtractDecimalDigitsRational(BigInteger absNum, BigInteger absDen, out string digits32, out int exp10) {
		// Estimate exp10 = floor(log10(absNum / absDen)).
		exp10 = (int)Math.Floor(BigInteger.Log10(absNum) - BigInteger.Log10(absDen));

		// Adjust exp10 so 10^exp10 <= absNum / absDen < 10^(exp10 + 1).
		while (CompareToPow10(absNum, absDen, exp10 + 1) >= 0)
			exp10++;
		while (CompareToPow10(absNum, absDen, exp10) < 0)
			exp10--;

		int scale = (DisplaySignificantDigits - 1) - exp10;
		BigInteger scaledNum, scaledDen;
		if (scale >= 0) {
			scaledNum = absNum * BigInteger.Pow(10, scale);
			scaledDen = absDen;
		}
		else {
			scaledNum = absNum;
			scaledDen = absDen * BigInteger.Pow(10, -scale);
		}

		BigInteger q = BigInteger.DivRem(scaledNum, scaledDen, out BigInteger rem);
		// Nearest, ties away from zero.
		if ((rem << 1) >= scaledDen)
			q += 1;

		BigInteger limit = BigInteger.Pow(10, DisplaySignificantDigits);
		if (q >= limit) {
			q /= 10;
			exp10++;
		}
		digits32 = q.ToString();
	}

	private static int CompareToPow10(BigInteger absNum, BigInteger absDen, int k) {
		if (k >= 0)
			return absNum.CompareTo(absDen * BigInteger.Pow(10, k));
		return (absNum * BigInteger.Pow(10, -k)).CompareTo(absDen);
	}

	private static void ExtractDecimalDigitsFloat(BigFloat absFlt, out string digits32, out int exp10) {
		// absFlt = m * 2^e, m > 0.
		BigInteger m = absFlt.Mantissa;
		int e = absFlt.Exponent;

		// Estimate exp10 = floor(log10(m) + e * log10(2)).
		double approxLog10 = BigInteger.Log10(m) + e * 0.30102999566398119521;
		exp10 = (int)Math.Floor(approxLog10);

		// Build scaled fraction representing m * 2^e * 10^(31 - exp10).
		// For huge exponents where BigInteger.Pow(10, |scale|) would be huge, reduce using BigFloat first.
		int scale = (DisplaySignificantDigits - 1) - exp10;
		if (Math.Abs(scale) > 4000) {
			BigFloat scaled = absFlt * Pow10Float(scale);
			BigInteger rounded = scaled.RoundToNearestBigInteger();
			BigInteger lim = BigInteger.Pow(10, DisplaySignificantDigits);
			BigInteger low = BigInteger.Pow(10, DisplaySignificantDigits - 1);
			while (rounded >= lim) { rounded /= 10; exp10++; }
			while (rounded < low && rounded > 0) {
				exp10--;
				scaled = absFlt * Pow10Float((DisplaySignificantDigits - 1) - exp10);
				rounded = scaled.RoundToNearestBigInteger();
			}
			digits32 = rounded.ToString();
			return;
		}

		// Exact rational path for m * 2^e * 10^scale.
		BigInteger num = scale >= 0 ? m * BigInteger.Pow(10, scale) : m;
		BigInteger den = scale >= 0 ? BigInteger.One : BigInteger.Pow(10, -scale);
		if (e >= 0) num <<= e;
		else den <<= (-e);

		BigInteger limit10 = BigInteger.Pow(10, DisplaySignificantDigits);
		BigInteger low10 = BigInteger.Pow(10, DisplaySignificantDigits - 1);

		while (num >= den * limit10) {
			den *= 10;
			exp10++;
		}
		while (num < den * low10) {
			num *= 10;
			exp10--;
		}

		BigInteger q = BigInteger.DivRem(num, den, out BigInteger rem);
		if ((rem << 1) >= den)
			q += 1;
		if (q >= limit10) {
			q /= 10;
			exp10++;
		}
		digits32 = q.ToString();
	}
}
