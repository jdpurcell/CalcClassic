using System.Numerics;

namespace CalcClassic.Engine;

public enum CalcMode { Standard, Scientific }
public enum NumberBase { Hex, Dec, Oct, Bin }
public enum AngleUnit { Degrees, Radians, Grads }
public enum WordSize { Qword, Dword, Word, Byte }

public enum BinaryOp {
	Add,
	Subtract,
	Multiply,
	Divide,
	Mod,
	Pow,
	Root,
	Lsh,
	Rsh,
	And,
	Or,
	Xor
}

public sealed partial class CalculatorEngine {
	private sealed class GroupFrame {
		public List<(CalcNumber Left, BinaryOp Op)> Pending { get; } = [];
		public bool HasValue { get; set; }
	}

	private DecimalEntryBuffer _decEntry = new();
	private IntegerEntryBuffer _intEntry = new();
	private readonly Stack<GroupFrame> _groups = new();
	private readonly List<(CalcNumber Left, BinaryOp Op)> _rootPending = [];

	private CalcNumber _currentValue = CalcNumber.Zero;
	private CalcNumber _memory = CalcNumber.Zero;
	private BinaryOp? _repeatOp;
	private CalcNumber _repeatRhs = CalcNumber.Zero;

	private enum EntryState { Editing, WaitingForOperand, ShowingValue }

	private EntryState _entryState = EntryState.Editing;
	private bool IsEditing => _entryState == EntryState.Editing;
	private bool WaitingForOperand => _entryState == EntryState.WaitingForOperand;
	// The initial zero can survive a commit (e.g. MS) without implying multiplication before '('.
	private bool _isInitialPlaceholder = true;

	private CalcErrorKind? _error;
	private bool _forceScientific;

	public CalcMode Mode { get; private set; } = CalcMode.Standard;
	public NumberBase Base { get; private set; } = NumberBase.Dec;
	public AngleUnit Angle { get; private set; } = AngleUnit.Degrees;
	public WordSize Width { get; private set; } = WordSize.Qword;
	public bool Inv { get; private set; }
	public bool Hyp { get; private set; }
	public bool DigitGrouping { get; set { if (!HasError) field = value; } }
	public NumberFormatProfile FormatProfile { get; set; } = NumberFormatProfile.Plain;

	public bool HasError => _error.HasValue;
	public CalcErrorKind? Error => _error;
	public bool HasMemory => !_memory.IsZero;
	public CalcNumber MemoryValue => _memory;
	public CalcNumber CurrentValue => IsEditing ? GetEditableNumber() : _currentValue;
	public bool HasPendingOperation => !HasError && ActivePending.Count > 0;
	public int DeferredCount => _groups.Count + Math.Max(0, _rootPending.Count - 1)
		+ _groups.Sum(group => Math.Max(0, group.Pending.Count - 1));
	public int OpenParenDepth => _groups.Count;
	public int RejectedCount { get; private set; }
	public bool IsForceScientific => _forceScientific;

	private List<(CalcNumber Left, BinaryOp Op)> ActivePending =>
		_groups.Count > 0 ? _groups.Peek().Pending : _rootPending;

	public string DisplayText {
		get {
			if (_error.HasValue)
				return FormatError(_error.Value);

			if (_groups.Count > 0 && WaitingForOperand && !_groups.Peek().HasValue && _groups.Peek().Pending.Count == 0)
				return new string('(', _groups.Count);

			if (Base == NumberBase.Dec) {
				NumberFormatProfile profile = FormatProfile with { GroupingEnabled = DigitGrouping && FormatProfile.GroupSizes.Length > 0 };
				if (IsEditing)
					return _decEntry.Format(profile);
				return _currentValue.FormatDecimal(profile, _forceScientific);
			}
			else {
				if (IsEditing)
					return _intEntry.Format(Base, DigitGrouping);
				ulong u = ScientificMath.ToUnsignedFixed(_currentValue, Width);
				return ScientificMath.FormatInteger(u, Base, Width, DigitGrouping);
			}
		}
	}

	public static string FormatError(CalcErrorKind kind) => kind switch {
		CalcErrorKind.DivideByZero => "Cannot divide by zero.",
		CalcErrorKind.InvalidInput => "Invalid input for function.",
		CalcErrorKind.UndefinedResult => "Result of function is undefined.",
		CalcErrorKind.Overflow => "Overflow.",
		_ => "Error."
	};

	// ---- Mode, Base, Angle, Width ----

	public void SetMode(CalcMode newMode) {
		if (HasError || Mode == newMode)
			return;
		StatisticsOpen = false;
		Mode = newMode;
		// Reset whole calculation on layout change, keeping memory, angle, width.
		Base = NumberBase.Dec;
		ResetCalculation();
	}

	public void SetBase(NumberBase newBase) {
		if (Mode != CalcMode.Scientific || HasError) {
			if (HasError) Reject();
			return;
		}
		if (Base == newBase)
			return;

		CommitIfEditing();
		bool wasDecimal = Base == NumberBase.Dec;
		Base = newBase;
		if (Base != NumberBase.Dec) {
			// Truncate toward zero, then keep low w bits.
			_currentValue = CalcNumber.FromUInt64(ScientificMath.ToUnsignedFixed(_currentValue, Width));
			_forceScientific = false;
		}
		else if (!wasDecimal) {
			// Returning to decimal shows unsigned value; width no longer constrains.
			_currentValue = CalcNumber.FromUInt64(ScientificMath.ToUnsignedFixed(_currentValue, Width));
		}
	}

	public void SetWidth(WordSize newWidth) {
		if (Mode != CalcMode.Scientific || Base == NumberBase.Dec || HasError) {
			if (HasError) Reject();
			return;
		}
		CommitIfEditing();
		Width = newWidth;
		_currentValue = CalcNumber.FromUInt64(ScientificMath.ToUnsignedFixed(_currentValue, Width));
	}

	public void SetAngle(AngleUnit newAngle) {
		if (Mode != CalcMode.Scientific || Base != NumberBase.Dec || HasError) {
			if (HasError) Reject();
			return;
		}
		Angle = newAngle;
	}

	public void ToggleInv() {
		if (Mode != CalcMode.Scientific || HasError) {
			if (HasError) Reject();
			return;
		}
		// Toggling Inv leaves an active numeric entry editable.
		Inv = !Inv;
	}

	public void ToggleHyp() {
		if (Mode != CalcMode.Scientific || HasError) {
			if (HasError) Reject();
			return;
		}
		Hyp = !Hyp;
	}

	public void ToggleFE() {
		if (Mode != CalcMode.Scientific || Base != NumberBase.Dec || HasError) {
			Reject();
			return;
		}
		CommitIfEditing();
		_forceScientific = !_forceScientific;
	}

	// ---- Entry & Editing ----

	public void PressDigit(int digit) {
		if (HasError) {
			Reject();
			return;
		}

		if (Base == NumberBase.Dec) {
			if (digit < 0 || digit > 9) {
				Reject();
				return;
			}
			if (!IsEditing)
				_decEntry.Reset();
			if (!_decEntry.AddDigit(digit)) {
				Reject();
				return;
			}
		}
		else {
			int radix = Base switch { NumberBase.Hex => 16, NumberBase.Oct => 8, NumberBase.Bin => 2, _ => 10 };
			if (digit < 0 || digit >= radix) {
				Reject();
				return;
			}
			if (!IsEditing)
				_intEntry.Reset();
			if (!_intEntry.AddDigit(digit, Base, Width)) {
				Reject();
				return;
			}
		}
		AcceptEntry();
	}

	public void PressDecimalPoint() {
		if (HasError || Base != NumberBase.Dec) {
			Reject();
			return;
		}
		if (!IsEditing)
			_decEntry.Reset();
		if (_decEntry.AddDecimalPoint())
			AcceptEntry();
	}

	public void PressExp() {
		if (HasError || Base != NumberBase.Dec) {
			Reject();
			return;
		}
		if (!IsEditing) {
			// Seed the exponent editor from the displayed value.
			string formatted = _currentValue.FormatDecimal(NumberFormatProfile.Plain, false);
			if (formatted.Contains('e') || formatted.Contains('E')) {
				Reject();
				return;
			}
			if (formatted.StartsWith('-')) {
				formatted = formatted[1..];
				SeedDecimalEntry(formatted, true);
			}
			else {
				SeedDecimalEntry(formatted, false);
			}
		}
		if (!_decEntry.StartExponent())
			Reject();
		else
			AcceptEntry();
	}

	private void SeedDecimalEntry(string unsignedPlain, bool neg) {
		_decEntry.Reset();
		if (unsignedPlain.EndsWith('.'))
			unsignedPlain = unsignedPlain[..^1];
		foreach (char ch in unsignedPlain) {
			if (ch == '.') _decEntry.AddDecimalPoint();
			else if (ch >= '0' && ch <= '9') _decEntry.AddDigit(ch - '0');
		}
		if (neg) _decEntry.ToggleSign();
	}

	public void PressBackspace() {
		if (HasError) {
			Reject();
			return;
		}
		if (!IsEditing)
			return; // Leaves value, pending op, and repeat unchanged.
		if (Base == NumberBase.Dec)
			_decEntry.Backspace();
		else
			_intEntry.Backspace();
	}

	public void PressNegate() {
		if (HasError) {
			Reject();
			return;
		}
		if (IsEditing) {
			if (Base == NumberBase.Dec)
				_decEntry.ToggleSign();
			else
				_intEntry.ToggleSign();
			return;
		}
		// When waiting for right operand, ± supplies the negated left value as the right operand.
		// Discard repeat on sign change.
		_repeatOp = null;
		if (Base == NumberBase.Dec) {
			_currentValue = -_currentValue;
		}
		else {
			ulong u = ScientificMath.ToUnsignedFixed(_currentValue, Width);
			ulong neg = (0UL - u) & ScientificMath.Mask(Width);
			_currentValue = CalcNumber.FromUInt64(neg);
		}
		ShowOperand();
	}

	public void PressClearEntry() {
		// CE after error clears the failed operand and retains pending left value and operator.
		_error = null;
		Inv = false;
		Hyp = false;
		_repeatOp = null;
		_currentValue = CalcNumber.Zero;
		_decEntry.Reset();
		_intEntry.Reset();
		_entryState = EntryState.Editing;
		if (_groups.Count > 0)
			_groups.Peek().HasValue = true;
	}

	public void PressClear() => ResetCalculation();

	private void ResetCalculation() {
		_error = null;
		_rootPending.Clear();
		_groups.Clear();
		_currentValue = CalcNumber.Zero;
		_repeatOp = null;
		_repeatRhs = CalcNumber.Zero;
		Inv = false;
		Hyp = false;
		_forceScientific = false;
		_decEntry.Reset();
		_intEntry.Reset();
		_entryState = EntryState.Editing;
		_isInitialPlaceholder = true;
	}

	// ---- Memory ----

	public void PressMemoryClear() {
		if (HasError) { Reject(); return; }
		// MC preserves active entry and repeat.
		_memory = CalcNumber.Zero;
	}

	public void PressMemoryStore() {
		if (HasError) { Reject(); return; }
		// Immediately after binary op, MS uses visible left value without filling right operand.
		CommitIfEditing();
		_memory = _currentValue;
	}

	public void PressMemoryAdd() {
		if (HasError) { Reject(); return; }
		CommitIfEditing();
		try {
			_memory = _memory + _currentValue;
		}
		catch (CalcException ex) {
			SetError(ex.Kind);
		}
	}

	public void PressMemoryRecall() {
		if (HasError) { Reject(); return; }
		_repeatOp = null;
		_currentValue = Base == NumberBase.Dec
			? _memory
			: CalcNumber.FromUInt64(ScientificMath.ToUnsignedFixed(_memory, Width));
		ShowOperand();
	}

	// ---- Binary Operators & Parentheses ----

	public void PressBinaryOp(BinaryOp op) {
		if (HasError) {
			Reject();
			return;
		}

		// Consume Inv at selection time for Pow/Root and Lsh/Rsh.
		if (op == BinaryOp.Pow && Inv) {
			op = BinaryOp.Root;
			Inv = false;
		}
		else if (op == BinaryOp.Lsh && Inv) {
			op = BinaryOp.Rsh;
			Inv = false;
		}

		if (Mode == CalcMode.Standard && op is not (BinaryOp.Add or BinaryOp.Subtract or BinaryOp.Multiply or BinaryOp.Divide)) {
			Reject();
			return;
		}

		List<(CalcNumber Left, BinaryOp Op)> pending = ActivePending;

		// Operator replacement when waiting for right operand.
		if (WaitingForOperand && pending.Count > 0) {
			pending[^1] = (pending[^1].Left, op);
			if (Mode == CalcMode.Scientific) {
				// Recheck priority against earlier deferred operations in current group.
				try {
					ReevaluateAfterOperatorReplacement(pending);
				}
				catch (CalcException ex) {
					SetError(ex.Kind);
				}
			}
			return;
		}

		// If waiting inside an empty group (e.g. `( +`), treat placeholder 0 as left operand.
		CommitIfEditing();
		_repeatOp = null;

		try {
			if (Mode == CalcMode.Standard) {
				if (pending.Count > 0) {
					(CalcNumber left, BinaryOp previousOp) = pending[^1];
					CalcNumber result = EvaluateBinary(left, previousOp, _currentValue);
					pending.RemoveAt(pending.Count - 1);
					_currentValue = result;
				}
			}
			else {
				int priority = GetPriority(op);
				while (pending.Count > 0 && GetPriority(pending[^1].Op) >= priority) {
					(CalcNumber left, BinaryOp previousOp) = pending[^1];
					CalcNumber result = EvaluateBinary(left, previousOp, _currentValue);
					pending.RemoveAt(pending.Count - 1);
					_currentValue = result;
				}
			}
			pending.Add((_currentValue, op));
			_entryState = EntryState.WaitingForOperand;
			_isInitialPlaceholder = false;
		}
		catch (CalcException ex) {
			// Keep pending state intact on error so CE can recover.
			SetError(ex.Kind);
		}
	}

	private void ReevaluateAfterOperatorReplacement(List<(CalcNumber Left, BinaryOp Op)> pending) {
		if (pending.Count < 2)
			return;
		// Temporarily set aside the replacement while resolving earlier operations.
		(CalcNumber value, BinaryOp op) = pending[^1];
		int priority = GetPriority(op);
		pending.RemoveAt(pending.Count - 1);
		while (pending.Count > 0 && GetPriority(pending[^1].Op) >= priority) {
			(CalcNumber left, BinaryOp previousOp) = pending[^1];
			value = EvaluateBinary(left, previousOp, value);
			pending.RemoveAt(pending.Count - 1);
			_currentValue = value;
		}
		pending.Add((value, op));
	}

	public void PressOpenParen() {
		if (HasError || Mode != CalcMode.Scientific) {
			Reject();
			return;
		}
		if (_groups.Count >= 25) {
			Reject();
			return;
		}

		// An opening paren after an entered value or closed group acts as explicit multiplication.
		if (!WaitingForOperand && !_isInitialPlaceholder) {
			PressBinaryOp(BinaryOp.Multiply);
			if (HasError) return;
		}

		_groups.Push(new GroupFrame());
		_entryState = EntryState.WaitingForOperand;
		_isInitialPlaceholder = false;
		_repeatOp = null;
	}

	public void PressCloseParen() {
		if (HasError || Mode != CalcMode.Scientific || _groups.Count == 0) {
			Reject();
			return;
		}
		GroupFrame top = _groups.Peek();
		// Reject explicit close on an empty group or immediately after a binary operator.
		if (WaitingForOperand) {
			Reject();
			return;
		}

		CommitIfEditing();
		try {
			CalcNumber value = _currentValue;
			while (top.Pending.Count > 0) {
				(CalcNumber left, BinaryOp op) = top.Pending[^1];
				value = EvaluateBinary(left, op, value);
				top.Pending.RemoveAt(top.Pending.Count - 1);
			}
			_groups.Pop();
			_currentValue = value;
			ShowOperand();
		}
		catch (CalcException ex) {
			SetError(ex.Kind);
		}
	}

	public void PressEquals() {
		if (HasError) {
			Reject();
			return;
		}

		// Reject equals on an empty open group (no operand and no pending op).
		if (_groups.Count > 0 && WaitingForOperand && _groups.Peek().Pending.Count == 0 && !_groups.Peek().HasValue) {
			Reject();
			return;
		}

		CommitIfEditing();

		try {
			if (_groups.Count > 0 || _rootPending.Count > 0) {
				FinishExpression();
				ShowOperand();
			}
			else if (_repeatOp.HasValue) {
				_currentValue = EvaluateBinary(_currentValue, _repeatOp.Value, _repeatRhs);
				ShowOperand();
			}
		}
		catch (CalcException ex) {
			SetError(ex.Kind);
		}
	}

	private void FinishExpression() {
		// Only the innermost pending operation can be missing its right operand.
		List<(CalcNumber Left, BinaryOp Op)> active = ActivePending;
		CalcNumber result = WaitingForOperand && active.Count > 0 ? active[^1].Left : _currentValue;
		BinaryOp? lastOperator = null;
		CalcNumber lastRight = CalcNumber.Zero;

		// Finish each group from the inside out, then the outer expression.
		while (true) {
			List<(CalcNumber Left, BinaryOp Op)> pending = ActivePending;
			while (pending.Count > 0) {
				(CalcNumber left, BinaryOp op) = pending[^1];
				CalcNumber next = EvaluateBinary(left, op, result);
				pending.RemoveAt(pending.Count - 1);
				lastOperator = op;
				lastRight = result;
				result = next;
			}
			if (_groups.Count == 0)
				break;
			_groups.Pop();
		}

		_currentValue = result;
		if (lastOperator.HasValue) {
			_repeatOp = lastOperator;
			_repeatRhs = lastRight;
		}
	}

	// ---- Unary Functions & Percent ----

	public void PressPercent() {
		if (HasError || Mode != CalcMode.Standard) {
			Reject();
			return;
		}
		CommitIfEditing();
		_repeatOp = null;
		try {
			if (_rootPending.Count > 0) {
				CalcNumber left = _rootPending[^1].Left;
				CalcNumber right = WaitingForOperand ? left : _currentValue;
				_currentValue = (left * right) / CalcNumber.Hundred;
			}
			else {
				// With no pending operation, divide by 100.
				_currentValue = _currentValue / CalcNumber.Hundred;
			}
			ShowOperand();
		}
		catch (CalcException ex) {
			SetError(ex.Kind);
		}
	}

	public void PressSqrt() => ApplyUnary(ScientificMath.Sqrt, consumesInv: false, consumesHyp: false, decimalOnly: false);

	public void PressReciprocal() => ApplyUnary(x => CalcNumber.One / x, consumesInv: false, consumesHyp: false, decimalOnly: false);

	public void PressSquare() => ApplyUnary(
		x => Inv ? ScientificMath.Sqrt(x) : x * x,
		consumesInv: true, consumesHyp: false, decimalOnly: false);

	public void PressCube() => ApplyUnary(
		x => Inv ? ScientificMath.Cbrt(x) : x * x * x,
		consumesInv: true, consumesHyp: false, decimalOnly: false);

	public void PressLn() => ApplyUnary(
		x => Inv ? ScientificMath.Exp(x) : ScientificMath.Ln(x),
		consumesInv: true, consumesHyp: false, decimalOnly: false);

	public void PressLog() => ApplyUnary(
		x => Inv ? ScientificMath.Pow10(x) : ScientificMath.Log10(x),
		consumesInv: true, consumesHyp: false, decimalOnly: false);

	public void PressFactorial() => ApplyUnary(
		x => ScientificMath.Factorial(x),
		consumesInv: false, consumesHyp: false, decimalOnly: false);

	public void PressSin() => ApplyUnary(x => (Inv, Hyp) switch {
		(false, false) => ScientificMath.Sin(x, Angle),
		(true, false) => ScientificMath.Asin(x, Angle),
		(false, true) => ScientificMath.Sinh(x),
		(true, true) => ScientificMath.Asinh(x)
	}, consumesInv: true, consumesHyp: true, decimalOnly: true);

	public void PressCos() => ApplyUnary(x => (Inv, Hyp) switch {
		(false, false) => ScientificMath.Cos(x, Angle),
		(true, false) => ScientificMath.Acos(x, Angle),
		(false, true) => ScientificMath.Cosh(x),
		(true, true) => ScientificMath.Acosh(x)
	}, consumesInv: true, consumesHyp: true, decimalOnly: true);

	public void PressTan() => ApplyUnary(x => (Inv, Hyp) switch {
		(false, false) => ScientificMath.Tan(x, Angle),
		(true, false) => ScientificMath.Atan(x, Angle),
		(false, true) => ScientificMath.Tanh(x),
		(true, true) => ScientificMath.Atanh(x)
	}, consumesInv: true, consumesHyp: true, decimalOnly: true);

	public void PressDms() => ApplyUnary(
		x => Inv ? ScientificMath.DecodeDms(x) : ScientificMath.EncodeDms(x),
		consumesInv: true, consumesHyp: false, decimalOnly: true);

	public void PressInt() => ApplyUnary(
		x => Inv ? x.FractionalPart() : x.Truncate(),
		consumesInv: true, consumesHyp: false, decimalOnly: false);

	public void PressNot() {
		if (HasError || Mode != CalcMode.Scientific) {
			Reject();
			return;
		}
		CommitIfEditing();
		_repeatOp = null;
		try {
			if (Base == NumberBase.Dec) {
				// Two's complement Not x = -trunc(x) - 1.
				BigInteger t = _currentValue.TruncateToBigInteger();
				_currentValue = CalcNumber.FromBigInteger(-t - BigInteger.One);
			}
			else {
				ulong u = ScientificMath.ToUnsignedFixed(_currentValue, Width);
				ulong inverted = (~u) & ScientificMath.Mask(Width);
				_currentValue = CalcNumber.FromUInt64(inverted);
			}
			ShowOperand();
		}
		catch (CalcException ex) {
			SetError(ex.Kind);
		}
	}

	public void PressPi() {
		if (HasError || Mode != CalcMode.Scientific || Base != NumberBase.Dec) {
			Reject();
			return;
		}
		_repeatOp = null;
		_currentValue = Inv ? ScientificMath.TwoPi() : ScientificMath.Pi();
		Inv = false;
		ShowOperand();
	}

	private void ApplyUnary(Func<CalcNumber, CalcNumber> fn, bool consumesInv, bool consumesHyp, bool decimalOnly) {
		if (HasError) {
			Reject();
			return;
		}
		if (decimalOnly && Base != NumberBase.Dec) {
			Reject();
			return;
		}
		CommitIfEditing();
		_repeatOp = null;
		try {
			CalcNumber input = _currentValue;
			if (Base != NumberBase.Dec)
				input = CalcNumber.FromUInt64(ScientificMath.ToUnsignedFixed(input, Width));
			CalcNumber result = fn(input);
			if (Base != NumberBase.Dec)
				result = CalcNumber.FromUInt64(ScientificMath.ToUnsignedFixed(result, Width));
			_currentValue = result;
			if (consumesInv) Inv = false;
			if (consumesHyp) Hyp = false;
			ShowOperand();
		}
		catch (CalcException ex) {
			SetError(ex.Kind);
		}
	}

	// ---- Core Binary Evaluator ----

	private CalcNumber EvaluateBinary(CalcNumber left, BinaryOp op, CalcNumber right) {
		if (Base != NumberBase.Dec)
			return EvaluateFixedWidthBinary(left, op, right);

		return op switch {
			BinaryOp.Add => left + right,
			BinaryOp.Subtract => left - right,
			BinaryOp.Multiply => left * right,
			BinaryOp.Divide => left / right,
			BinaryOp.Mod => ScientificMath.DecimalMod(left, right),
			BinaryOp.Pow => ScientificMath.Pow(left, right),
			BinaryOp.Root => ScientificMath.Root(left, right),
			BinaryOp.Lsh => ScientificMath.DecimalShift(left, right, right: false),
			BinaryOp.Rsh => ScientificMath.DecimalShift(left, right, right: true),
			BinaryOp.And => CalcNumber.FromBigInteger(left.TruncateToBigInteger() & right.TruncateToBigInteger()),
			BinaryOp.Or => CalcNumber.FromBigInteger(left.TruncateToBigInteger() | right.TruncateToBigInteger()),
			BinaryOp.Xor => CalcNumber.FromBigInteger(left.TruncateToBigInteger() ^ right.TruncateToBigInteger()),
			_ => throw new CalcException(CalcErrorKind.InvalidInput)
		};
	}

	private CalcNumber EvaluateFixedWidthBinary(CalcNumber left, BinaryOp op, CalcNumber right) {
		// Apply width at every arithmetic step.
		ulong mask = ScientificMath.Mask(Width);
		int bits = ScientificMath.BitWidth(Width);
		ulong a = ScientificMath.ToUnsignedFixed(left, Width);
		ulong b = ScientificMath.ToUnsignedFixed(right, Width);

		ulong res = op switch {
			BinaryOp.Add => unchecked(a + b) & mask,
			BinaryOp.Subtract => unchecked(a - b) & mask,
			BinaryOp.Multiply => unchecked(a * b) & mask,
			BinaryOp.Divide => b == 0
				? throw new CalcException(a == 0 ? CalcErrorKind.UndefinedResult : CalcErrorKind.DivideByZero)
				: (a / b) & mask,
			BinaryOp.Mod => b == 0
				? throw new CalcException(CalcErrorKind.UndefinedResult)
				: (a % b) & mask,
			BinaryOp.And => (a & b) & mask,
			BinaryOp.Or => (a | b) & mask,
			BinaryOp.Xor => (a ^ b) & mask,
			BinaryOp.Lsh => b >= (ulong)bits ? 0UL : (a << (int)b) & mask,
			BinaryOp.Rsh => b >= (ulong)bits ? 0UL : (a >> (int)b) & mask,
			BinaryOp.Pow => ScientificMath.ToUnsignedFixed(ScientificMath.Pow(CalcNumber.FromUInt64(a), CalcNumber.FromUInt64(b)), Width),
			BinaryOp.Root => ScientificMath.ToUnsignedFixed(ScientificMath.Root(CalcNumber.FromUInt64(a), CalcNumber.FromUInt64(b)), Width),
			_ => throw new CalcException(CalcErrorKind.InvalidInput)
		};
		return CalcNumber.FromUInt64(res);
	}

	private static int GetPriority(BinaryOp op) => op switch {
		BinaryOp.Pow or BinaryOp.Root => 5,
		BinaryOp.Multiply or BinaryOp.Divide or BinaryOp.Mod or BinaryOp.Lsh or BinaryOp.Rsh => 4,
		BinaryOp.Add or BinaryOp.Subtract => 3,
		BinaryOp.And => 2,
		BinaryOp.Or or BinaryOp.Xor => 1,
		_ => 0
	};

	// ---- Helpers ----

	private CalcNumber GetEditableNumber() =>
		Base == NumberBase.Dec
			? _decEntry.ToNumber()
			: _intEntry.ToCommittedNumber(Base, Width);

	private void CommitIfEditing() {
		if (!IsEditing)
			return;
		_currentValue = GetEditableNumber();
		_entryState = EntryState.ShowingValue;
	}

	private void AcceptEntry() {
		_entryState = EntryState.Editing;
		_repeatOp = null;
		MarkHasOperand();
	}

	private void ShowOperand() {
		_entryState = EntryState.ShowingValue;
		MarkHasOperand();
	}

	private void MarkHasOperand() {
		_isInitialPlaceholder = false;
		if (_groups.Count > 0)
			_groups.Peek().HasValue = true;
	}

	private void SetError(CalcErrorKind kind) {
		_error = kind;
		_entryState = EntryState.ShowingValue;
	}

	private void Reject() => RejectedCount++;

	// ---- Clipboard ----

	public string? CopyText() {
		// Copy leaves the current entry editable.
		if (HasError)
			return null;
		if (Base != NumberBase.Dec)
			return IsEditing ? _intEntry.Format(Base, false)
				: ScientificMath.FormatInteger(ScientificMath.ToUnsignedFixed(_currentValue, Width), Base, Width, false);
		NumberFormatProfile profile = FormatProfile with { GroupingEnabled = false };
		string text = IsEditing ? _decEntry.Format(profile) : _currentValue.FormatDecimal(profile, _forceScientific);
		if ((!IsEditing || !_decEntry.HasDecimalPoint) && text.EndsWith(profile.DecimalSeparator, StringComparison.Ordinal))
			return text[..^profile.DecimalSeparator.Length];
		return text;
	}

	public bool PasteText(string? raw) {
		if (HasError || string.IsNullOrWhiteSpace(raw))
			return false;
		string text = raw.Trim();
		if (text.IndexOfAny(['\t', '\r', '\n']) < 0 && TryPasteArithmeticExpression(text))
			return true;
		Reject();
		return false;
	}

	// Prepare editable operands without touching the live calculation during validation.
	private Action? ParseOperand(string text) {
		if (Base == NumberBase.Dec) {
			if (!TryValidateDecimalPaste(text, FormatProfile, out string normalized))
				return null;
			DecimalEntryBuffer entry = new();
			entry.LoadValidated(normalized);
			return () => _decEntry = entry;
		}

		bool negative = text[0] == '-';
		if (text[0] is '+' or '-') text = text[1..];
		int width = Base == NumberBase.Oct ? 3 : 4;
		string[] parts = text.Split(' ');
		IntegerEntryBuffer integer = new();
		for (int i = 0; i < parts.Length; i++) {
			if (parts[i].Length == 0 || (parts.Length > 1 && (i == 0 ? parts[i].Length > width : parts[i].Length != width)))
				return null;
			foreach (char ch in parts[i]) {
				int digit = ch switch {
					>= '0' and <= '9' => ch - '0',
					>= 'A' and <= 'F' => ch - 'A' + 10,
					>= 'a' and <= 'f' => ch - 'a' + 10,
					_ => -1
				};
				if (!integer.AddDigit(digit, Base, Width)) return null;
			}
		}
		if (negative) integer.ToggleSign();
		return () => _intEntry = integer;
	}

	private static bool TryValidateDecimalPaste(string text, NumberFormatProfile profile, out string normalized) {
		normalized = string.Empty;
		int i = 0;
		bool neg = false;
		if (i < text.Length && (text[i] == '+' || text[i] == '-')) {
			neg = text[i] == '-';
			i++;
		}
		if (i >= text.Length)
			return false;

		string decSep = profile.DecimalSeparator;
		string grpSep = profile.GroupSeparator;

		// Split off optional exponent.
		int expPos = text.IndexOfAny(['e', 'E'], i);
		string body = expPos >= 0 ? text[i..expPos] : text[i..];
		string? expPart = expPos >= 0 ? text[(expPos + 1)..] : null;

		if (expPart is not null) {
			if (expPart.Length == 0) return false;
			int ei = 0;
			if (expPart[0] is '+' or '-') ei++;
			if (ei >= expPart.Length || expPart.Length - ei > DecimalEntryBuffer.MaxExponentDigits)
				return false;
			for (int k = ei; k < expPart.Length; k++)
				if (expPart[k] is < '0' or > '9') return false;
		}

		// Split integer and fractional parts by DecimalSeparator.
		int decIdx = body.IndexOf(decSep, StringComparison.Ordinal);
		if (decIdx >= 0 && body.IndexOf(decSep, decIdx + decSep.Length, StringComparison.Ordinal) >= 0)
			return false;

		string intPart = decIdx >= 0 ? body[..decIdx] : body;
		string fracPart = decIdx >= 0 ? body[(decIdx + decSep.Length)..] : "";

		if (intPart.Length == 0 && fracPart.Length == 0)
			return false;

		// Validate grouping in intPart (if group separator appears, verify valid group lengths).
		string cleanInt;
		if (!string.IsNullOrEmpty(grpSep) && grpSep != decSep && intPart.Contains(grpSep, StringComparison.Ordinal)) {
			if (profile.GroupSizes.Length == 0)
				return false;
			string[] groups = intPart.Split(grpSep, StringSplitOptions.None);
			if (groups.Length < 2) return false;
			for (int g = 0; g < groups.Length; g++) {
				if (groups[g].Length == 0) return false;
				foreach (char ch in groups[g])
					if (ch is < '0' or > '9') return false;
			}
			// Check group widths from right to left.
			int sizeIdx = 0;
			for (int g = groups.Length - 1; g >= 1; g--) {
				int expected = profile.GroupSizes[sizeIdx];
				if (groups[g].Length != expected)
					return false;
				if (sizeIdx + 1 < profile.GroupSizes.Length)
					sizeIdx++;
			}
			if (groups[0].Length > profile.GroupSizes[sizeIdx])
				return false;
			cleanInt = string.Concat(groups);
		}
		else {
			foreach (char ch in intPart)
				if (ch is < '0' or > '9') return false;
			cleanInt = intPart;
		}

		foreach (char ch in fracPart)
			if (ch is < '0' or > '9') return false;

		// Check 32-digit limit.
		string trimmedInt = cleanInt.TrimStart('0');
		int counted = trimmedInt.Length + fracPart.Length;
		if (counted > DecimalEntryBuffer.MaxDecimalDigits) {
			// A copied fixed-point result may use 34 places including leading zeros.
			if (expPart != null || cleanInt != "0" || fracPart.Length > 34 || fracPart.EndsWith('0')
				|| fracPart.TrimStart('0').Length > DecimalEntryBuffer.MaxDecimalDigits)
				return false;
		}

		if (cleanInt.Length == 0) cleanInt = "0";
		normalized = (neg ? "-" : "") + cleanInt + (decIdx >= 0 ? "." + fracPart : "") + (expPart is not null ? "e" + expPart : "");
		return true;
	}

	private bool TryPasteArithmeticExpression(string text) {
		List<Action> steps = new();
		int depth = 0;
		bool expectValue = true;
		for (int i = 0; i < text.Length;) {
			char ch = text[i];
			if (ch == ' ') { i++; continue; }
			if (expectValue) {
				if (ch == '(' && Mode == CalcMode.Scientific) {
					if (++depth + _groups.Count > 25) return false;
					steps.Add(PressOpenParen);
					i++;
					continue;
				}
				int start = i;
				if (ch is '+' or '-') i++;
				while (i < text.Length) {
					char c = text[i];
					if (Base == NumberBase.Dec && c is 'e' or 'E') {
						i++;
						if (i < text.Length && text[i] is '+' or '-') i++;
					}
					else if (c is '+' or '-' or '*' or '/' or '(' or ')' or '%' or '=' or '×' or '÷' or '−') break;
					else i++;
				}
				if (i == start) return false;
				Action? load = ParseOperand(text[start..i].TrimEnd(' '));
				if (load is null) return false;
				steps.Add(() => {
					load();
					AcceptEntry();
				});
				expectValue = false;
				continue;
			}
			i++;
			switch (ch) {
				case ')' when depth > 0:
					depth--;
					steps.Add(PressCloseParen);
					break;
				case '=' when i == text.Length:
					steps.Add(PressEquals);
					break;
				case '%' when Mode == CalcMode.Standard:
					steps.Add(PressPercent);
					break;
				default:
					BinaryOp? op = ch switch {
						'+' => BinaryOp.Add, '-' or '−' => BinaryOp.Subtract,
						'*' or '×' => BinaryOp.Multiply, '/' or '÷' => BinaryOp.Divide,
						'%' => BinaryOp.Mod, _ => null
					};
					if (op is null) return false;
					steps.Add(() => PressBinaryOp(op.Value));
					expectValue = true;
					break;
			}
		}
		if (depth != 0 || expectValue) return false;
		// A leading group replaces the current entry just like a pasted literal.
		if (text[0] == '(') _isInitialPlaceholder = true;
		foreach (Action step in steps) {
			step();
			if (HasError) break;
		}
		return true;
	}
}
