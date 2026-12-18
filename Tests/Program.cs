using System.Numerics;
using Aprillz.MewUI;
using Aprillz.MewUI.Controls;
using CalcClassic;
using CalcClassic.Engine;

string specDir = Path.Combine(AppContext.BaseDirectory, "spec");

int totalPassed = 0;
int totalFailed = 0;

RunNumberCases();
RunStandardFile("standard-cases.tsv");
RunStandardFile("standard-boundaries.tsv");
RunScientificCases();
RunFunctionCases();
RunBaseCases();
RunClipboardCases();
RunStatisticsCases();
RunModeCases();
RunKeyboardCases();
RunUiCases();
RunRegressions();

Console.WriteLine($"\nTOTAL: {totalPassed} passed, {totalFailed} failed");
return totalFailed == 0 ? 0 : 1;

void RunRegressions() {
	int passed = 0, failed = 0;
	void Check(bool ok, string label) {
		if (ok) passed++;
		else { failed++; Console.WriteLine($"FAIL regression: {label}"); }
	}

	foreach ((string keys, string expected) in new[] {
		("( 8 ÷ 0 ) CE 2 ) =", "4."),
		("8 ÷ 0 ^ + CE 2 =", "4."),
		("201 ! + 1 − 201 ! =", "1."),
		("500 ! + 1 − 500 ! =", "1."),
		("Rad 1 Exp ± 100 sin", "1.e-100"),
		("Rad 1 Exp ± 100 tan", "1.e-100")
	}) {
		CalculatorEngine e = new();
		e.SetMode(CalcMode.Scientific);
		ExecuteActions(e, keys, false);
		Check(e.DisplayText == expected, $"{keys} expected {expected}, got {e.DisplayText}");
	}

	CalculatorEngine calc = new();
	calc.SetMode(CalcMode.Scientific);
	foreach (string text in new[] { "2(3+4)=", "(2+3=", "1+", "1\t+2=", "1+=", "()", "(1)2" }) {
		ExecuteActions(calc, "Clear 77", false);
		bool accepted = calc.PasteText(text);
		ExecuteActions(calc, "5 =", false);
		Check(!accepted && calc.DisplayText == "775.", $"invalid paste {text}");
	}
	ExecuteActions(calc, "Clear 77", false);
	Check(calc.PasteText("(2+3)*4=") && calc.DisplayText == "20.", "leading group replaces entry");
	ExecuteActions(calc, "Clear 1 ÷ 300 =", false);
	string third = calc.DisplayText;
	Check(calc.PasteText(third) && calc.DisplayText == third, "34-place round trip");
	ExecuteActions(calc, "Hex Clear 77", true);
	bool invalidHex = calc.PasteText("F+G=");
	ExecuteActions(calc, "5 =", true);
	Check(!invalidHex && calc.DisplayText == "775", "no partial hex operations");
	Check(!calc.PasteText("A B"), "invalid hex grouping");

	CalculatorEngine e1 = new();
	ExecuteActions(e1, "7 MS C 8 + 2", false);
	using CancellationTokenSource cancellation = new();
	Action commit = e1.PrepareCalculationAsync(false, cancellation.Token).GetAwaiter().GetResult();
	cancellation.Cancel();
	ExecuteActions(e1, "3 =", false);
	commit();
	Check(e1.DisplayText == "31." && Exact(e1.MemoryValue) == "7", "D5 discards late result");
	ExecuteActions(e1, "C 8 ÷ 0", false);
	e1.PrepareCalculationAsync(false, CancellationToken.None).GetAwaiter().GetResult()();
	ExecuteActions(e1, "CE 2 =", false);
	Check(e1.DisplayText == "4.", "CE after background error");
	ExecuteActions(e1, "C 5", false);
	e1.PrepareCalculationAsync(true, CancellationToken.None).GetAwaiter().GetResult()();
	Check(e1.DisplayText == "120.", "background factorial");
	Check(PreferencesStore.Parse("""{"mode":99,"digitGrouping":true}""") == new CalcPreferences(CalcMode.Standard, true),
		"keep valid grouping on invalid mode");
	Check(PreferencesStore.Parse("""{"mode":1,"digitGrouping":"bad"}""") == new CalcPreferences(CalcMode.Scientific, false),
		"keep valid mode on invalid grouping");
	if (OperatingSystem.IsMacOS()) {
		CalculatorEngine e = new();
		e.SetMode(CalcMode.Scientific);
		e.OpenStatistics();
		MainWindow window = new(e, new TestClipboard(""));
		SendKey(window, "1");
		SendKey(window, "2");
		SendKey(window, "Ctrl+I");
		Check(e.Observations.Count == 1, "Ctrl+I adds an observation");
		SendKey(window, "3");
		SendKey(window, "4");
		window.OnCalcPreviewKeyDown(new KeyEventArgs(Key.Backspace, 0, ModifierKeys.Meta, false));
		Check(e.DisplayText == "0.", "Command+Delete clears the entry");
	}
	Report("Additional regressions", passed, failed);
}

void RunNumberCases() {
	int passed = 0, failed = 0;
	foreach (string line in File.ReadAllLines(Path.Combine(specDir, "number-cases.tsv")).Skip(1)) {
		if (string.IsNullOrWhiteSpace(line)) continue;
		string[] cols = line.Split('\t');
		string id = cols[0], stage = cols[1], input = cols[2], profileName = cols[3], expected = cols[4];
		NumberFormatProfile profile = profileName switch {
			"plain" => NumberFormatProfile.Plain,
			"us" => NumberFormatProfile.Us,
			"eu" => NumberFormatProfile.Eu,
			"india" => NumberFormatProfile.India,
			_ => throw new Exception($"Unknown profile: {profileName}")
		};

		string actual;
		if (stage == "entry") {
			DecimalEntryBuffer buf = new();
			foreach (char ch in input) {
				if (ch == '.') buf.AddDecimalPoint();
				else if (ch >= '0' && ch <= '9') buf.AddDigit(ch - '0');
			}
			actual = buf.Format(profile);
		}
		else if (stage == "result") {
			string[] parts = input.Split('/');
			CalcNumber val = CalcNumber.FromRational(BigInteger.Parse(parts[0]), BigInteger.Parse(parts[1]));
			actual = val.FormatDecimal(profile);
		}
		else {
			string[] tokens = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			CalcNumber acc = CalcNumber.ParseDecimal(tokens[0]);
			List<string> outputs = new();
			for (int i = 1; i < tokens.Length; i += 2) {
				string op = tokens[i];
				CalcNumber rhs = CalcNumber.ParseDecimal(tokens[i + 1]);
				acc = op switch {
					"+" => acc + rhs,
					"-" => acc - rhs,
					"*" => acc * rhs,
					"/" => acc / rhs,
					_ => throw new Exception($"Unknown op {op}")
				};
				outputs.Add(acc.FormatDecimal(profile));
			}
			actual = string.Join(" | ", outputs);
		}

		if (actual == expected) passed++;
		else {
			failed++;
			Console.WriteLine($"FAIL number {id}: expected '{expected}', got '{actual}'");
		}
	}
	Report("number-cases.tsv", passed, failed);
}

void RunStandardFile(string filename) {
	int passed = 0, failed = 0;
	foreach (string line in File.ReadAllLines(Path.Combine(specDir, filename)).Skip(1)) {
		if (string.IsNullOrWhiteSpace(line)) continue;
		string[] cols = line.Split('\t');
		string id = cols[0], actions = cols[2], expected = cols[3], expectedMem = cols[4];
		CalculatorEngine eng = new();
		ExecuteActions(eng, actions, hexDigitsMode: false);

		bool ok = CheckExpected(eng, expected, tol: 0) && CheckMemory(eng, expectedMem);
		if (ok) passed++;
		else {
			failed++;
			Console.WriteLine($"FAIL {filename} {id} [{actions}]: expected ({expected}, mem={expectedMem}), got ('{eng.DisplayText}', err={eng.Error}, mem={eng.MemoryValue.FormatDecimal(NumberFormatProfile.Plain)})");
		}
	}
	Report(filename, passed, failed);
}

void RunScientificCases() {
	int passed = 0, failed = 0;
	foreach (string line in File.ReadAllLines(Path.Combine(specDir, "scientific-cases.tsv")).Skip(1)) {
		if (string.IsNullOrWhiteSpace(line)) continue;
		string[] cols = line.Split('\t');
		string id = cols[0], actions = cols[2], expected = cols[3];
		int expDepth = int.Parse(cols[4]);
		bool expInv = cols[5] == "1";
		bool expHyp = cols[6] == "1";
		AngleUnit expAngle = cols[7] switch { "Deg" => AngleUnit.Degrees, "Rad" => AngleUnit.Radians, "Grad" => AngleUnit.Grads, _ => throw new Exception(cols[7]) };
		int expRej = int.Parse(cols[8]);

		CalculatorEngine eng = new();
		eng.SetMode(CalcMode.Scientific);
		ExecuteActions(eng, actions, hexDigitsMode: false);

		bool ok = CheckExpected(eng, expected, tol: 1e-14)
			&& eng.OpenParenDepth == expDepth
			&& eng.Inv == expInv
			&& eng.Hyp == expHyp
			&& eng.Angle == expAngle
			&& eng.RejectedCount == expRej;

		if (ok) passed++;
		else {
			failed++;
			Console.WriteLine($"FAIL scientific {id} [{actions}]: expected ({expected}, d={expDepth}, inv={expInv}, hyp={expHyp}, ang={expAngle}, rej={expRej}), got ('{eng.DisplayText}', err={eng.Error}, d={eng.OpenParenDepth}, inv={eng.Inv}, hyp={eng.Hyp}, ang={eng.Angle}, rej={eng.RejectedCount})");
		}
	}
	Report("scientific-cases.tsv", passed, failed);
}

void RunFunctionCases() {
	int passed = 0, failed = 0;
	foreach (string line in File.ReadAllLines(Path.Combine(specDir, "function-cases.tsv")).Skip(1)) {
		if (string.IsNullOrWhiteSpace(line)) continue;
		string[] cols = line.Split('\t');
		string id = cols[0], actions = cols[2], expected = cols[3];

		CalculatorEngine eng = new();
		eng.SetMode(CalcMode.Scientific);
		ExecuteActions(eng, actions, hexDigitsMode: false);

		bool ok = CheckExpected(eng, expected, tol: 0);
		if (ok) passed++;
		else {
			failed++;
			Console.WriteLine($"FAIL function {id} [{actions}]: expected '{expected}', got '{eng.DisplayText}' (err={eng.Error})");
		}
	}
	Report("function-cases.tsv", passed, failed);
}

void RunBaseCases() {
	int passed = 0, failed = 0;
	foreach (string line in File.ReadAllLines(Path.Combine(specDir, "base-cases.tsv")).Skip(1)) {
		if (string.IsNullOrWhiteSpace(line)) continue;
		string[] cols = line.Split('\t');
		string id = cols[0], actions = cols[2];
		bool grouping = cols[3] == "1";
		string expected = cols[4];
		int expRadix = int.Parse(cols[5]);
		int expBits = int.Parse(cols[6]);
		int expRej = int.Parse(cols[7]);

		CalculatorEngine eng = new() {
			FormatProfile = NumberFormatProfile.Us,
			DigitGrouping = grouping
		};
		eng.SetMode(CalcMode.Scientific);
		ExecuteActions(eng, actions, hexDigitsMode: true);

		int actRadix = Radix(eng);
		int actBits = ScientificMath.BitWidth(eng.Width);

		bool ok = CheckBaseExpected(eng, expected)
			&& actRadix == expRadix
			&& actBits == expBits
			&& eng.RejectedCount == expRej;

		if (ok) passed++;
		else {
			failed++;
			Console.WriteLine($"FAIL base {id} [{actions}]: expected ('{expected}', r={expRadix}, b={expBits}, rej={expRej}), got ('{eng.DisplayText}', err={eng.Error}, r={actRadix}, b={actBits}, rej={eng.RejectedCount})");
		}
	}
	Report("base-cases.tsv", passed, failed);
}

string Exact(CalcNumber value) => value.Denominator.IsOne ? value.Numerator.ToString() : $"{value.Numerator}/{value.Denominator}";

void RunStatisticsCases() {
	int passed = 0, failed = 0;
	foreach (string line in File.ReadLines(Path.Combine(specDir, "statistics-cases.tsv")).Skip(1)) {
		string[] c = line.Split('\t');
		CalculatorEngine e = new();
		e.SetMode(CalcMode.Scientific);
		int needed = 0;
		foreach (string key in c[2].Split(' ')) {
			needed = 0;
			switch (key) {
				case "Sta": e.OpenStatistics(); break;
				case "Close": e.CloseStatistics(); break;
				case "RET": break; // Focus only
				case "Dat": e.AddObservation(); break;
				case "CD": e.DeleteObservation(); break;
				case "CAD": e.ClearObservations(); break;
				case "Double": case "LOAD": e.LoadObservation(); break;
				case "Sum": needed = e.CalculateStatistic(Statistic.Sum); break;
				case "Ave": needed = e.CalculateStatistic(Statistic.Average); break;
				case "s": needed = e.CalculateStatistic(Statistic.Deviation); break;
				default:
					if (key.StartsWith('#')) e.SelectObservation(int.Parse(key[1..]) - 1);
					else ExecuteActions(e, key, false);
					break;
			}
		}
		string rows = string.Join(" | ", e.Observations.Select(Exact));
		bool ok = (needed > 0 ? c[3] == $"need-{needed}" : CheckExpected(e, c[3], 0))
			&& e.StatisticsOpen == (c[4] == "1") && e.Observations.Count == int.Parse(c[5])
			&& e.SelectedObservation + 1 == int.Parse(c[6]) && rows == c[7] && CheckMemory(e, c[8])
			&& e.Inv == (c[9] == "1") && e.Hyp == (c[10] == "1") && e.RejectedCount == int.Parse(c[11]);
		if (ok) passed++;
		else {
			failed++;
			Console.WriteLine($"FAIL {c[0]} {c[2]}: display={e.DisplayText}, rows={rows}, needed={needed}");
		}
	}
	Report("statistics-cases.tsv", passed, failed);
}

// Construct the real control tree without opening OS windows or reading preferences.
void RunUiCases() {
	int passed = 0, failed = 0;
	foreach (string line in File.ReadLines(Path.Combine(specDir, "ui-cases.tsv")).Skip(1)) {
		string[] c = line.Split('\t');
		CalculatorEngine e = new() { FormatProfile = NumberFormatProfile.Us };
		foreach (string token in c[2].Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
			switch (token) {
				case "Standard": e.SetMode(CalcMode.Standard); break;
				case "Scientific": e.SetMode(CalcMode.Scientific); break;
				case "Group": e.DigitGrouping = !e.DigitGrouping; break;
				case "Sta": e.OpenStatistics(); break;
				case "Dat": e.AddObservation(); break;
				default: ExecuteActions(e, token, true); break;
			}
		}
		if (c[3] == "Close") e.CloseStatistics();
		MainWindow window = new(e, new TestClipboard(c[3] == "Text" ? "123" : ""));
		T Field<T>(string name) => (T)typeof(MainWindow).GetField("_" + name,
			System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;
		string Enabled(List<Button> buttons) => buttons.All(b => b.IsEnabled) ? "1"
			: buttons.All(b => !b.IsEnabled) ? "0" : "mixed";
		List<MenuItem> menu = window.BuildViewMenu().Items.OfType<MenuItem>().ToList();
		bool Checked(Command command) => menu.Any(item => item.Command == command && item.IsChecked);
		bool sci = Checked(CalcCommands.Scientific);
		bool angles = Field<Panel>("anglePanel").IsVisible;
		string selectors = !sci ? "-" : angles ? "angle" : "width";
		string Selected(params string[] names) => names.Single(n => Field<RadioButton>(n.ToLowerInvariant() + "Radio").IsChecked);
		string digits = sci ? string.Concat(Field<Button[]>("digitButtons").Concat(Field<Button[]>("hexButtons"))
			.Select((b, i) => b.IsEnabled ? i.ToString("X") : "")) : "0123456789";
		string paste = c[3] is "Text" or "Empty" ? Bit(window.CommandRouter.CanExecute(CalcCommands.Paste)) : "";
		string[] actual = [
			!sci ? "106" : menu.Any(item => item.Command == CalcCommands.Deg) ? "107" : "108",
			Bit(Checked(CalcCommands.DigitGrouping)), sci ? Selected("Hex", "Dec", "Oct", "Bin") : "-",
			digits, Bit(!sci || Field<Button>("sciDecimalDotButton").IsEnabled),
			sci ? Enabled(Field<List<Button>>("decimalOnlyButtons")) : "-",
			sci ? Enabled(Field<List<Button>>("statisticButtons")) : "-", selectors,
			!sci ? "-" : angles ? Selected("Deg", "Rad", "Grad") : Selected("Qword", "Dword", "Word", "Byte"),
			Field<TextBlock>(sci ? "sciMemIndicator" : "stdMemIndicator").Text ?? "",
			Field<TextBlock>("sciParenIndicator").Text ?? "", Bit(Field<CheckBox>("invCheck").IsChecked == true),
			Bit(Field<CheckBox>("hypCheck").IsChecked == true), paste,
			!e.StatisticsOpen ? "closed" : MainWindow.ShouldShowStatisticsBox(c[3] == "Minimize" ? WindowState.Minimized : WindowState.Normal) ? "visible" : "hidden"
		];
		if (actual.SequenceEqual(c[4..]) && (!sci || angles != Field<Panel>("wordSizePanel").IsVisible)) passed++;
		else {
			failed++;
			Console.WriteLine($"FAIL {c[0]} {c[2]}: {string.Join(" ", actual)}");
		}
	}
	Report("ui-cases.tsv (headless)", passed, failed);
}

void RunKeyboardCases() {
	int passed = 0, failed = 0;
	foreach (string line in File.ReadLines(Path.Combine(specDir, "keyboard-cases.tsv")).Skip(1)) {
		string[] c = line.Split('\t');
		CalculatorEngine e = new() { FormatProfile = c[3] == "eu" ? NumberFormatProfile.Eu : NumberFormatProfile.Us };
		if (c[2] == "Sci") e.SetMode(CalcMode.Scientific);
		TestClipboard clipboard = new(c[5]);
		MainWindow window = new(e, clipboard);
		foreach (string token in c[4].Split(' ')) {
			if (token.All(char.IsAsciiDigit)) {
				foreach (char digit in token) SendKey(window, digit.ToString());
			}
			else SendKey(window, token);
		}
		string[] actual = [e.DisplayText, Exact(e.MemoryValue), Radix(e).ToString(),
			ScientificMath.BitWidth(e.Width).ToString(), ((int)e.Angle).ToString(),
			Bit(e.Inv), Bit(e.Hyp), Bit(e.HasError), clipboard.Copied ?? ""];
		if (actual.SequenceEqual(c[6..])) passed++;
		else {
			failed++;
			Console.WriteLine($"FAIL {c[0]} {c[4]}: {string.Join(" ", actual)}");
		}
	}
	Report("keyboard-cases.tsv", passed, failed);
}

void SendKey(MainWindow window, string token) {
	ModifierKeys modifier = token.StartsWith("Shift+") ? ModifierKeys.Shift :
		token.StartsWith("Ctrl+") ? ModifierKeys.Control : ModifierKeys.None;
	string key = modifier == ModifierKeys.None ? token : token.Split('+')[1];
	Key code = key switch {
		"Esc" => Key.Escape, "Num+" => Key.Add,
		_ when key.Length == 1 && char.IsAsciiDigit(key[0]) => Key.D0 + (key[0] - '0'),
		_ => Enum.TryParse<Key>(key, out Key k) ? k : default
	};
	KeyEventArgs ev = new(code, 0, modifier, false) { KeySymbol = key.Length == 1 ? key : "" };
	window.OnCalcPreviewKeyDown(ev);
	if (ev.Handled) return;
	// Simulate the application gesture lookup after the window preview.
	Command? command = code switch {
		Key.F5 => CalcCommands.Hex, Key.F6 => CalcCommands.Dec,
		Key.F7 => CalcCommands.Oct, Key.F8 => CalcCommands.Bin, Key.F12 => CalcCommands.Qword,
		_ => null
	};
	if (code is Key.F2 or Key.F3 or Key.F4) {
		// The keyboard cases use Windows key names.
		Key expectedKey = OperatingSystem.IsMacOS() ? Key.D2 + (code - Key.F2) : code;
		ModifierKeys expectedModifiers = OperatingSystem.IsMacOS() ? ModifierKeys.Primary : ModifierKeys.None;
		foreach (Command choice in new[] {CalcCommands.Deg, CalcCommands.Rad, CalcCommands.Grad,
			CalcCommands.Dword, CalcCommands.Word, CalcCommands.Byte})
			if (window.InputMap.TryGetPrimaryGesture(choice, out KeyGesture gesture)
				&& gesture.Key == expectedKey && gesture.Modifiers == expectedModifiers
				&& window.CommandRouter.CanExecute(choice)) command = choice;
	}
	if (command != null && window.CommandRouter.CanExecute(command))
		window.CommandRouter.ExecuteAsync(command).GetAwaiter().GetResult();
}

void RunModeCases() {
	int passed = 0, failed = 0;
	foreach (string line in File.ReadLines(Path.Combine(specDir, "mode-cases.tsv")).Skip(1)) {
		string[] c = line.Split('\t');
		// Translate the Vista fixture's inverted layout encoding to the app's JSON schema.
		string mode = c[2] switch { "0" => "1", "1" => "0", _ => "null" };
		string group = c[3] switch { "0" => "false", "1" => "true", _ => "null" };
		bool denied = c[6] == "1";
		string saved = denied ? "{}" : $"{{\"mode\":{mode},\"digitGrouping\":{group}}}";
		NumberFormatProfile profile = NumberFormatProfile.Us;
		CalculatorEngine Start() {
			CalcPreferences prefs = PreferencesStore.Parse(saved);
			CalculatorEngine engine = new() { DigitGrouping = prefs.DigitGrouping, FormatProfile = profile };
			engine.SetMode(prefs.Mode);
			return engine;
		}
		CalculatorEngine e = Start();
		foreach (string key in c[7].Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
			switch (key) {
				case "Restart": e = Start(); break;
				case "Standard": e.SetMode(CalcMode.Standard); break;
				case "Scientific": e.SetMode(CalcMode.Scientific); break;
				case "Group": e.DigitGrouping = !e.DigitGrouping; break;
				case "EU": e.FormatProfile = profile = NumberFormatProfile.Eu; break;
				case "US": e.FormatProfile = profile = NumberFormatProfile.Us; break;
				case "Sta": e.OpenStatistics(); break;
				case "Dat": e.AddObservation(); break;
				case "Sum": e.CalculateStatistic(Statistic.Sum); break;
				default: ExecuteActions(e, key, true); break;
			}
			if (!denied && key is "Standard" or "Scientific" or "Group")
				saved = PreferencesStore.Serialize(new CalcPreferences(e.Mode, e.DigitGrouping));
		}
		string[] actual = [e.Mode.ToString(), e.DisplayText, Exact(e.MemoryValue), Bit(e.DigitGrouping),
			Radix(e).ToString(), ScientificMath.BitWidth(e.Width).ToString(), ((int)e.Angle).ToString(),
			Bit(e.IsForceScientific), Bit(e.Inv), Bit(e.Hyp), Bit(e.HasError), e.OpenParenDepth.ToString(),
			e.DeferredCount.ToString(), Bit(e.HasPendingOperation), Bit(e.StatisticsOpen),
			(e.StatisticsOpen ? e.Observations.Count : 0).ToString()];
		if (actual.SequenceEqual(c[8..])) passed++;
		else {
			failed++;
			Console.WriteLine($"FAIL {c[0]} {c[7]}: {string.Join(" ", actual)}");
		}
	}
	Report("mode-cases.tsv", passed, failed);
}

string Bit(bool value) => value ? "1" : "0";
int Radix(CalculatorEngine e) => e.Base switch {
	NumberBase.Hex => 16, NumberBase.Dec => 10, NumberBase.Oct => 8, NumberBase.Bin => 2,
	_ => throw new InvalidOperationException()
};

void RunClipboardCases() {
	int passed = 0, failed = 0;
	foreach (string line in File.ReadLines(Path.Combine(specDir, "clipboard-cases.tsv")).Skip(1)) {
		string[] c = line.Split('\t');
		CalculatorEngine engine = new() {
			FormatProfile = c[3] == "eu" ? NumberFormatProfile.Eu : NumberFormatProfile.Us,
			DigitGrouping = c[4] == "1"
		};
		if (c[2] == "Sci") engine.SetMode(CalcMode.Scientific);
		ExecuteActions(engine, c[5], hexDigitsMode: true);
		string? paste = System.Text.Json.JsonSerializer.Deserialize<string>(c[6]);
		string? copied = null;
		if (paste is null) copied = engine.CopyText();
		else engine.PasteText(paste);
		string immediate = engine.DisplayText;
		if (c[7] == "Copy") copied = engine.CopyText();
		else ExecuteActions(engine, c[7], hexDigitsMode: true);

		bool ok = copied == System.Text.Json.JsonSerializer.Deserialize<string>(c[8])
			&& immediate == c[9] && engine.DisplayText == c[10]
			&& CheckMemory(engine, c[11]) && Radix(engine) == int.Parse(c[12]);
		if (ok) passed++;
		else {
			failed++;
			Console.WriteLine($"FAIL clipboard {c[0]}: expected {string.Join(" | ", c[8..])}, got {System.Text.Json.JsonSerializer.Serialize(copied)} | {immediate} | {engine.DisplayText} | {engine.MemoryValue.FormatDecimal(NumberFormatProfile.Plain)} | {Radix(engine)}");
		}
	}
	Report("clipboard-cases.tsv", passed, failed);
}

void ExecuteActions(CalculatorEngine eng, string actions, bool hexDigitsMode) {
	foreach (string tok in actions.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
		switch (tok) {
			case "+": eng.PressBinaryOp(BinaryOp.Add); break;
			case "-": case "−": eng.PressBinaryOp(BinaryOp.Subtract); break;
			case "*": case "×": eng.PressBinaryOp(BinaryOp.Multiply); break;
			case "/": case "÷": eng.PressBinaryOp(BinaryOp.Divide); break;
			case "Mod": eng.PressBinaryOp(BinaryOp.Mod); break;
			case "^": case "x^y": case "xʸ": eng.PressBinaryOp(BinaryOp.Pow); break;
			case "Lsh": eng.PressBinaryOp(BinaryOp.Lsh); break;
			case "And": eng.PressBinaryOp(BinaryOp.And); break;
			case "Or": eng.PressBinaryOp(BinaryOp.Or); break;
			case "Xor": eng.PressBinaryOp(BinaryOp.Xor); break;
			case "Not": eng.PressNot(); break;
			case "=": eng.PressEquals(); break;
			case "(": eng.PressOpenParen(); break;
			case ")": eng.PressCloseParen(); break;
			case ".": eng.PressDecimalPoint(); break;
			case "±": case "+/-": eng.PressNegate(); break;
			case "BS": case "⌫": eng.PressBackspace(); break;
			case "CE": case "ClearEntry": eng.PressClearEntry(); break;
			case "C" when !hexDigitsMode:
			case "Clear": eng.PressClear(); break;
			case "%": eng.PressPercent(); break;
			case "√": case "sqrt": eng.PressSqrt(); break;
			case "1/x": eng.PressReciprocal(); break;
			case "x²": case "x^2": eng.PressSquare(); break;
			case "x³": case "x^3": eng.PressCube(); break;
			case "ln": eng.PressLn(); break;
			case "log": eng.PressLog(); break;
			case "n!": case "!": eng.PressFactorial(); break;
			case "sin": eng.PressSin(); break;
			case "cos": eng.PressCos(); break;
			case "tan": eng.PressTan(); break;
			case "dms": eng.PressDms(); break;
			case "Int": eng.PressInt(); break;
			case "π": case "pi": eng.PressPi(); break;
			case "Exp": eng.PressExp(); break;
			case "F-E": eng.ToggleFE(); break;
			case "Inv": eng.ToggleInv(); break;
			case "Hyp": eng.ToggleHyp(); break;
			case "MC": eng.PressMemoryClear(); break;
			case "MR": eng.PressMemoryRecall(); break;
			case "MS": eng.PressMemoryStore(); break;
			case "M+": eng.PressMemoryAdd(); break;
			case "Deg": eng.SetAngle(AngleUnit.Degrees); break;
			case "Rad": eng.SetAngle(AngleUnit.Radians); break;
			case "Grad": eng.SetAngle(AngleUnit.Grads); break;
			case "Hex": eng.SetBase(NumberBase.Hex); break;
			case "Dec": eng.SetBase(NumberBase.Dec); break;
			case "Oct": eng.SetBase(NumberBase.Oct); break;
			case "Bin": eng.SetBase(NumberBase.Bin); break;
			case "Qword": eng.SetWidth(WordSize.Qword); break;
			case "Dword": eng.SetWidth(WordSize.Dword); break;
			case "Word": eng.SetWidth(WordSize.Word); break;
			case "Byte": eng.SetWidth(WordSize.Byte); break;
			default:
				// Expand digit/hex runs
				foreach (char ch in tok) {
					if (ch is >= '0' and <= '9') eng.PressDigit(ch - '0');
					else if (ch is >= 'A' and <= 'F') eng.PressDigit(ch - 'A' + 10);
					else if (ch == '.') eng.PressDecimalPoint();
					else throw new Exception($"Unknown token '{tok}'");
				}
				break;
		}
	}
}

bool CheckExpected(CalculatorEngine eng, string expected, double tol) {
	if (expected.StartsWith("error="))
		expected = expected["error=".Length..];
	if (expected is "divide-by-zero" or "invalid-input" or "undefined-result" or "undefined" or "overflow") {
		CalcErrorKind expKind = expected switch {
			"divide-by-zero" => CalcErrorKind.DivideByZero,
			"invalid-input" => CalcErrorKind.InvalidInput,
			"undefined-result" or "undefined" => CalcErrorKind.UndefinedResult,
			"overflow" => CalcErrorKind.Overflow,
			_ => throw new Exception(expected)
		};
		return eng.Error == expKind;
	}
	if (eng.HasError) return false;

	if (expected.StartsWith("text="))
		return eng.DisplayText == expected["text=".Length..];

	bool approx = false;
	if (expected.StartsWith("value="))
		expected = expected["value=".Length..];
	else if (expected.StartsWith("~")) {
		approx = true;
		expected = expected[1..];
	}

	CalcNumber expNum = CalcNumber.ParseDecimal(expected);
	if (approx) {
		double diff = Math.Abs((eng.CurrentValue - expNum).ToBigFloat().ToDouble());
		return diff <= Math.Max(tol, 1e-14);
	}
	string expFormatted = expNum.FormatDecimal(NumberFormatProfile.Plain);
	string actFormatted = eng.CurrentValue.FormatDecimal(NumberFormatProfile.Plain);
	return actFormatted == expFormatted;
}

bool CheckBaseExpected(CalculatorEngine eng, string expected) {
	if (expected is "divide-by-zero" or "invalid-input" or "undefined-result" or "undefined" or "overflow")
		return CheckExpected(eng, expected, 0);
	if (eng.HasError) return false;
	return eng.DisplayText == expected;
}

bool CheckMemory(CalculatorEngine eng, string expectedMem) {
	CalcNumber exp = CalcNumber.ParseDecimal(expectedMem);
	return eng.MemoryValue.FormatDecimal(NumberFormatProfile.Plain) == exp.FormatDecimal(NumberFormatProfile.Plain);
}

void Report(string name, int passed, int failed) {
	Console.WriteLine($"{name}: {passed} passed, {failed} failed");
	totalPassed += passed;
	totalFailed += failed;
}
