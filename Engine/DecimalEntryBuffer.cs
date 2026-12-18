using System.Numerics;
using System.Text;

namespace CalcClassic.Engine;

/// <summary>
/// Editable entry buffer for decimal (with optional exponent).
/// Allows up to 32 counted digits (excluding sign, separator, and the leading 0 of 0.xxx).
/// </summary>
public sealed class DecimalEntryBuffer {
	public const int MaxDecimalDigits = 32;
	public const int MaxExponentDigits = 4;

	private readonly StringBuilder _intDigits = new("0");
	private readonly StringBuilder _fracDigits = new();
	private readonly StringBuilder _expDigits = new();

	public bool IsNegative { get; private set; }
	public bool HasDecimalPoint { get; private set; }
	public bool InExponent { get; private set; }
	public bool ExponentNegative { get; private set; }
	public bool HasUserInput { get; private set; }

	public void Reset() {
		_intDigits.Clear().Append('0');
		_fracDigits.Clear();
		_expDigits.Clear();
		IsNegative = false;
		HasDecimalPoint = false;
		InExponent = false;
		ExponentNegative = false;
		HasUserInput = false;
	}

	private int CountedDigitCount() {
		int intCount = (_intDigits.Length == 1 && _intDigits[0] == '0') ? 0 : _intDigits.Length;
		return intCount + _fracDigits.Length;
	}

	internal void LoadValidated(string text) {
		string[] parts = text.Split('e');
		string[] mantissa = parts[0].TrimStart('-').Split('.');
		foreach (char digit in mantissa[0]) AddDigit(digit - '0');
		if (mantissa.Length == 2) {
			AddDecimalPoint();
			_fracDigits.Append(mantissa[1]);
		}
		if (text[0] == '-') ToggleSign();
		if (parts.Length == 2) {
			StartExponent();
			if (parts[1][0] == '-') ToggleSign();
			foreach (char digit in parts[1].TrimStart('+', '-')) AddDigit(digit - '0');
		}
	}

	public bool AddDigit(int digit) {
		if (digit < 0 || digit > 9)
			return false;
		char c = (char)('0' + digit);

		if (InExponent) {
			if (_expDigits.Length == 1 && _expDigits[0] == '0') {
				_expDigits[0] = c;
				return true;
			}
			if (_expDigits.Length >= MaxExponentDigits)
				return false;
			_expDigits.Append(c);
			return true;
		}

		HasUserInput = true;
		if (HasDecimalPoint) {
			if (CountedDigitCount() >= MaxDecimalDigits)
				return false;
			_fracDigits.Append(c);
			return true;
		}

		if (_intDigits.Length == 1 && _intDigits[0] == '0') {
			if (c == '0')
				return true;
			_intDigits[0] = c;
			return true;
		}

		if (CountedDigitCount() >= MaxDecimalDigits)
			return false;
		_intDigits.Append(c);
		return true;
	}

	public bool AddDecimalPoint() {
		if (InExponent || HasDecimalPoint)
			return false;
		HasUserInput = true;
		HasDecimalPoint = true;
		return true;
	}

	public bool StartExponent() {
		if (InExponent)
			return false;
		HasUserInput = true;
		InExponent = true;
		ExponentNegative = false;
		_expDigits.Clear().Append('0');
		return true;
	}

	public void ToggleSign() {
		if (InExponent) {
			ExponentNegative = !ExponentNegative;
			return;
		}
		if (IsZeroValue()) {
			IsNegative = false;
			return;
		}
		IsNegative = !IsNegative;
	}

	public void Backspace() {
		if (InExponent) {
			if (_expDigits.Length > 1) {
				_expDigits.Length--;
			}
			else if (_expDigits.Length == 1 && _expDigits[0] != '0') {
				_expDigits[0] = '0';
			}
			else {
				InExponent = false;
				ExponentNegative = false;
				_expDigits.Clear();
			}
			return;
		}

		if (HasDecimalPoint) {
			if (_fracDigits.Length > 0)
				_fracDigits.Length--;
			else
				HasDecimalPoint = false;
		}
		else if (_intDigits.Length > 1) {
			_intDigits.Length--;
		}
		else {
			_intDigits[0] = '0';
		}

		if (IsZeroValue() && !HasDecimalPoint)
			IsNegative = false;
	}

	private bool IsZeroValue() {
		for (int i = 0; i < _intDigits.Length; i++)
			if (_intDigits[i] != '0') return false;
		for (int i = 0; i < _fracDigits.Length; i++)
			if (_fracDigits[i] != '0') return false;
		return true;
	}

	public CalcNumber ToNumber() {
		StringBuilder sb = new();
		if (IsNegative && !IsZeroValue())
			sb.Append('-');
		sb.Append(_intDigits);
		if (HasDecimalPoint && _fracDigits.Length > 0) {
			sb.Append('.');
			sb.Append(_fracDigits);
		}
		if (InExponent) {
			sb.Append('e');
			sb.Append(ExponentNegative ? '-' : '+');
			sb.Append(_expDigits.Length > 0 ? _expDigits.ToString() : "0");
		}
		return CalcNumber.ParseDecimal(sb.ToString());
	}

	public string Format(NumberFormatProfile profile) {
		StringBuilder sb = new();
		if (IsNegative && (!IsZeroValue() || HasDecimalPoint))
			sb.Append('-');
		sb.Append(profile.GroupIntegerDigits(_intDigits.ToString()));
		sb.Append(profile.DecimalSeparator);
		if (HasDecimalPoint)
			sb.Append(_fracDigits);
		if (InExponent) {
			sb.Append('e');
			sb.Append(ExponentNegative ? '-' : '+');
			sb.Append(_expDigits.Length > 0 ? _expDigits.ToString() : "0");
		}
		return sb.ToString();
	}
}
