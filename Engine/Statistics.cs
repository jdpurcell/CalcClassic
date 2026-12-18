namespace CalcClassic.Engine;

public enum Statistic { Sum, Average, Deviation }

public sealed partial class CalculatorEngine {
	private readonly List<CalcNumber> _observations = [];
	public IReadOnlyList<CalcNumber> Observations => _observations;
	public int SelectedObservation { get; private set; } = -1;
	public bool StatisticsOpen { get; private set; }

	public void OpenStatistics() {
		if (Mode == CalcMode.Scientific && !HasError) StatisticsOpen = true;
	}

	public void CloseStatistics() {
		ClearObservations();
		StatisticsOpen = false;
	}

	public void SelectObservation(int index) {
		if (index >= -1 && index < _observations.Count) SelectedObservation = index;
	}

	public void ClearObservations() {
		_observations.Clear();
		SelectedObservation = -1;
	}

	public void DeleteObservation() {
		if (SelectedObservation < 0) { Reject(); return; }
		_observations.RemoveAt(SelectedObservation);
		SelectedObservation = Math.Min(SelectedObservation, _observations.Count - 1);
	}

	public void AddObservation() {
		if (!StatisticsOpen || HasError) { Reject(); return; }
		Inv = false;
		CommitIfEditing();
		_observations.Add(_currentValue);
		SelectedObservation = _observations.Count - 1;
	}

	public void LoadObservation() {
		if (!StatisticsOpen || HasError || SelectedObservation < 0) { Reject(); return; }
		AcceptStatistic(_observations[SelectedObservation]);
	}

	private void AcceptStatistic(CalcNumber value) {
		_currentValue = Base == NumberBase.Dec ? value
			: CalcNumber.FromUInt64(ScientificMath.ToUnsignedFixed(value, Width));
		_repeatOp = null;
		ShowOperand();
	}

	// Return the required sample size on insufficient data, leaving the operand intact.
	public int CalculateStatistic(Statistic operation) {
		if (!StatisticsOpen || HasError) { Reject(); return 0; }
		bool inverse = Inv;
		Inv = false;
		int count = _observations.Count;
		int minimum = operation switch {
			Statistic.Sum => 0,
			Statistic.Deviation when !inverse => 2,
			_ => 1
		};
		if (count < minimum) return minimum;

		try {
			CalcNumber sum = CalcNumber.Zero;
			foreach (CalcNumber value in _observations)
				sum += inverse && operation != Statistic.Deviation ? value * value : value;
			if (operation == Statistic.Sum) {
				AcceptStatistic(sum);
				return 0;
			}
			CalcNumber mean = sum / CalcNumber.FromInt64(count);
			if (operation == Statistic.Average) {
				AcceptStatistic(mean);
				return 0;
			}
			// Center first to retain small differences between large observations.
			CalcNumber squares = CalcNumber.Zero;
			foreach (CalcNumber value in _observations) {
				CalcNumber delta = value - mean;
				squares += delta * delta;
			}
			AcceptStatistic(ScientificMath.Sqrt(squares / CalcNumber.FromInt64(inverse ? count : count - 1)));
		}
		catch (CalcException ex) {
			SetError(ex.Kind);
		}
		return 0;
	}
}
