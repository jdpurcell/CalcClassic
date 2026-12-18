using System.Numerics;
using System.Text;

namespace CalcClassic.Engine;

/// <summary>
/// Editable entry buffer for Hex, Oct, and Bin modes.
/// Supports temporary minus sign during editing (converted on commit).
/// </summary>
public sealed class IntegerEntryBuffer {
	private readonly StringBuilder _digits = new("0");
	public bool IsNegative { get; private set; }
	public bool HasUserInput { get; private set; }

	public void Reset() {
		_digits.Clear().Append('0');
		IsNegative = false;
		HasUserInput = false;
	}

	public bool AddDigit(int digit, NumberBase numberBase, WordSize wordSize) {
		int radix = numberBase switch {
			NumberBase.Hex => 16,
			NumberBase.Oct => 8,
			NumberBase.Bin => 2,
			_ => 10
		};
		if (digit < 0 || digit >= radix)
			return false;

		char c = digit < 10 ? (char)('0' + digit) : (char)('A' + digit - 10);
		string candidate = (_digits.Length == 1 && _digits[0] == '0')
			? c.ToString()
			: _digits.ToString() + c;

		if (!TryParseUnsigned(candidate, radix, out ulong value))
			return false;
		if (value > ScientificMath.Mask(wordSize))
			return false;

		HasUserInput = true;
		_digits.Clear().Append(candidate);
		if (value == 0)
			IsNegative = false;
		return true;
	}

	public void ToggleSign() {
		if (IsZero()) {
			IsNegative = false;
			return;
		}
		IsNegative = !IsNegative;
	}

	public void Backspace() {
		if (_digits.Length > 1)
			_digits.Length--;
		else
			_digits[0] = '0';
		if (IsZero())
			IsNegative = false;
	}

	private bool IsZero() => _digits.Length == 1 && _digits[0] == '0';

	public CalcNumber ToCommittedNumber(NumberBase numberBase, WordSize wordSize) {
		int radix = numberBase switch {
			NumberBase.Hex => 16,
			NumberBase.Oct => 8,
			NumberBase.Bin => 2,
			_ => 10
		};
		TryParseUnsigned(_digits.ToString(), radix, out ulong mag);
		BigInteger signed = IsNegative ? -(BigInteger)mag : (BigInteger)mag;
		ulong wrapped = ScientificMath.ToUnsignedFixed(CalcNumber.FromBigInteger(signed), wordSize);
		return CalcNumber.FromUInt64(wrapped);
	}

	public string Format(NumberBase numberBase, bool grouping) {
		string raw = _digits.ToString();
		if (grouping && raw.Length > 1) {
			int groupSize = numberBase == NumberBase.Oct ? 3 : 4;
			StringBuilder sb = new(raw.Length + raw.Length / groupSize);
			int count = 0;
			for (int i = raw.Length - 1; i >= 0; i--) {
				if (count == groupSize) {
					sb.Append(' ');
					count = 0;
				}
				sb.Append(raw[i]);
				count++;
			}
			for (int l = 0, r = sb.Length - 1; l < r; l++, r--)
				(sb[l], sb[r]) = (sb[r], sb[l]);
			raw = sb.ToString();
		}
		return (IsNegative && !IsZero()) ? "-" + raw : raw;
	}

	private static bool TryParseUnsigned(string s, int radix, out ulong result) {
		result = 0;
		foreach (char ch in s) {
			int d = ch >= '0' && ch <= '9' ? ch - '0' : ch - 'A' + 10;
			if (result > (ulong.MaxValue - (ulong)d) / (ulong)radix)
				return false;
			result = result * (ulong)radix + (ulong)d;
		}
		return true;
	}
}
