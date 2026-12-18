namespace CalcClassic.Engine;

public sealed partial class CalculatorEngine {
	// Equals and factorial only read the entry and mutate the expression. Evaluate
	// on private stacks so cancellation cannot partially consume a pending group.
	internal Task<Action> PrepareCalculationAsync(bool factorial, CancellationToken cancellation) {
		CalculatorEngine work = new() {
			Mode = Mode, Base = Base, Width = Width, Angle = Angle,
			_currentValue = CurrentValue, _isInitialPlaceholder = _isInitialPlaceholder,
			_entryState = WaitingForOperand ? EntryState.WaitingForOperand : EntryState.ShowingValue,
			_repeatOp = _repeatOp, _repeatRhs = _repeatRhs
		};
		work._rootPending.AddRange(_rootPending);
		foreach (GroupFrame frame in _groups.Reverse()) {
			GroupFrame copy = new() { HasValue = frame.HasValue };
			copy.Pending.AddRange(frame.Pending);
			work._groups.Push(copy);
		}

		return Task.Run<Action>(() => {
			if (factorial)
				work.ApplyUnary(x => ScientificMath.Factorial(x, cancellation), false, false, false);
			else
				work.PressEquals();

			return () => {
				if (cancellation.IsCancellationRequested) return;
				if (work.RejectedCount != 0) { Reject(); return; }
				if (work.HasError) { SetError(work.Error!.Value); return; }
				_currentValue = work._currentValue;
				_entryState = work._entryState;
				_isInitialPlaceholder = work._isInitialPlaceholder;
				_repeatOp = work._repeatOp;
				_repeatRhs = work._repeatRhs;
				if (factorial) MarkHasOperand();
				else {
					_groups.Clear();
					_rootPending.Clear();
				}
			};
		}, cancellation);
	}
}
