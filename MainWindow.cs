using System.Globalization;
using Aprillz.MewUI;
using Aprillz.MewUI.Controls;
using Aprillz.MewUI.Platform;
using CalcClassic.Engine;

namespace CalcClassic;

sealed class MainWindow : Window {
	private const string StyleBlue = "calc-blue";
	private const string StyleRed = "calc-red";
	private const string StyleMagenta = "calc-magenta";
	private const double ButtonWidth = 42;
	private const double ButtonHeight = 30;
	private const double KeyGap = 5;
	private const double GroupGap = 10;

	private readonly CalculatorEngine _engine;
	private IClipboardService? Clipboard => field ?? Application.Current.PlatformServices.Clipboard;
	private bool _syncingControls;
	private CancellationTokenSource? _calculation;
	private readonly Button _cancelButton = new Button {
		IsVisible = false,
		Height = 32,
		Margin = new Thickness(0, 0, 6, 0),
		Padding = new Thickness(8, 0)
	}.Content("Cancel (Esc)");
	private StatisticsWindow? _statistics;
	private readonly List<Button> _statisticButtons = [];

	// Dynamic View menu (non-macOS in-window menu bar)
	private readonly MenuItem _viewMenuItem = new("_View");

	// Display & indicators
	private readonly TextBlock _displayText = new() {
		Text = "0.",
		FontSize = 15,
		TextAlignment = TextAlignment.Right,
		TextTrimming = TextTrimming.CharacterEllipsis,
		VerticalAlignment = VerticalAlignment.Center,
		HorizontalAlignment = HorizontalAlignment.Right
	};
	private readonly TextBlock _stdMemIndicator = IndicatorText();
	private readonly TextBlock _sciParenIndicator = IndicatorText();
	private readonly TextBlock _sciMemIndicator = IndicatorText();

	// Layouts
	private readonly Element _standardBody;
	private readonly Element _scientificBody;
	private readonly ContentControl _bodyHost = new();

	// Scientific radio & modifier controls
	private readonly RadioButton _hexRadio = new RadioButton().Content("Hex").GroupName("base");
	private readonly RadioButton _decRadio = new RadioButton().Content("Dec").GroupName("base").IsChecked(true);
	private readonly RadioButton _octRadio = new RadioButton().Content("Oct").GroupName("base");
	private readonly RadioButton _binRadio = new RadioButton().Content("Bin").GroupName("base");

	private readonly RadioButton _degRadio = new RadioButton().Content("Degrees").GroupName("angle").IsChecked(true);
	private readonly RadioButton _radRadio = new RadioButton().Content("Radians").GroupName("angle");
	private readonly RadioButton _gradRadio = new RadioButton().Content("Grads").GroupName("angle");

	private readonly RadioButton _qwordRadio = new RadioButton().Content("Qword").GroupName("wordSize").IsChecked(true);
	private readonly RadioButton _dwordRadio = new RadioButton().Content("Dword").GroupName("wordSize");
	private readonly RadioButton _wordRadio = new RadioButton().Content("Word").GroupName("wordSize");
	private readonly RadioButton _byteRadio = new RadioButton().Content("Byte").GroupName("wordSize");

	private readonly CheckBox _invCheck = new CheckBox().Content("Inv").CenterVertical();
	private readonly CheckBox _hypCheck = new CheckBox().Content("Hyp").CenterVertical();

	private readonly Panel _anglePanel;
	private readonly Panel _wordSizePanel;

	// Scientific buttons whose enabled state depends on number base
	private readonly Button[] _digitButtons = new Button[10];
	private readonly Button[] _hexButtons = new Button[6];
	private readonly List<Button> _decimalOnlyButtons = [];
	private Button? _sciDecimalDotButton;

	public MainWindow() : this(CreateEngine(), null) {
		Activated += () => {
			CultureInfo.CurrentCulture.ClearCachedData();
			_engine.FormatProfile = NumberFormatProfile.FromCurrentCulture(_engine.DigitGrouping);
			_statistics?.RefreshRows();
			RefreshUi(false);
		};
	}

	private static CalculatorEngine CreateEngine() {
		CalcPreferences prefs = PreferencesStore.Load();
		CalculatorEngine calculator = new() {
			FormatProfile = NumberFormatProfile.FromCurrentCulture(false),
			DigitGrouping = prefs.DigitGrouping
		};
		calculator.SetMode(prefs.Mode);
		return calculator;
	}

	internal MainWindow(CalculatorEngine engine, IClipboardService? clipboard) {
		_engine = engine;
		Clipboard = clipboard;
		Title = "Calculator";
		Icon = IconSource.FromResource<MainWindow>("CalcClassic.assets.App.ico");
		WindowSize = WindowSize.FitContentSize(900, 600);
		StartupLocation = WindowStartupLocation.CenterScreen;
		CanMaximize = false;
		Padding = new Thickness(0);

		StyleSheet = CreateStyleSheet();

		_anglePanel = BuildRadioRow(_degRadio, _radRadio, _gradRadio);
		_wordSizePanel = BuildRadioRow(_qwordRadio, _dwordRadio, _wordRadio, _byteRadio);

		_standardBody = BuildStandardBody();
		_scientificBody = BuildScientificBody();

		RegisterCommands();
		WireControls();

		Border displayBox = new Border {
			BorderThickness = 1,
			CornerRadius = 4,
			Padding = new Thickness(8, 5),
			Height = 32,
			Child = _displayText
		}.WithTheme((t, b) => {
			b.Background = t.Palette.ControlBackground;
			b.BorderBrush = t.Palette.ControlBorder;
		});

		Grid displayArea = new Grid { AutoIndexing = false }.Columns("Auto,*");
		Put(displayArea, _cancelButton, 0, 0);
		Put(displayArea, displayBox, 0, 1);
		_cancelButton.Click += CancelCalculation;

		StackPanel content = new StackPanel {
			Spacing = 10,
			Margin = new Thickness(12, OperatingSystem.IsMacOS() ? 10 : 8, 12, 12)
		}.Children(displayArea, _bodyHost);

		if (OperatingSystem.IsMacOS()) {
			Content = content;
		}
		else {
			MenuBar menuBar = new MenuBar()
				.Height(26)
				.Items(
					new MenuItem("_Edit").SubMenu(BuildEditMenu()),
					_viewMenuItem,
					new MenuItem("_Help").SubMenu(
						new Menu()
							.Item(CalcCommands.About)
					)
				);

			Grid root = new Grid { AutoIndexing = false }.Rows("Auto,*");
			Put(root, menuBar, 0, 0);
			Put(root, content, 1, 0);
			Content = root;
		}

		PreviewKeyDown += OnCalcPreviewKeyDown;
		if (OperatingSystem.IsMacOS()) {
			// Work around MewUI 0.23.0 dropping SetResizable(false) before NSWindow creation.
			// Toggle IsResizable (false -> true -> false) so Window.WindowSize calls _backend.SetResizable(false).
			Loaded += () => {
				WindowSize = WindowSize.Resizable(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
				WindowSize = WindowSize.FitContentSize(900, 600);
			};
		}
		WindowStateChanged += state => {
			if (!engine.StatisticsOpen || _statistics is null) return;
			if (ShouldShowStatisticsBox(state)) _statistics.Show(this);
			else _statistics.Hide();
		};
		Closed += () => {
			_calculation?.Cancel();
			_calculation?.Dispose();
			_calculation = null;
			_statistics?.Close();
			Program.ActivateNextWindowOnMacOS();
		};

		_bodyHost.Content = engine.Mode == CalcMode.Standard ? _standardBody : _scientificBody;
		RefreshUi(rebuildMenu: true);
	}

	private static StyleSheet CreateStyleSheet() {
		StyleSheet sheet = new();
		sheet.Define(StyleBlue, () => new Style(typeof(Button)) {
			Setters = [
				Setter.Create(TextElement.ForegroundProperty, t => t.IsDark ? Color.FromRgb(0x6C, 0xB4, 0xFF) : Color.FromRgb(0x00, 0x44, 0xCC)),
				Setter.Create(Control.PaddingProperty, new Thickness(2, 0))
			]
		});
		sheet.Define(StyleRed, () => new Style(typeof(Button)) {
			Setters = [
				Setter.Create(TextElement.ForegroundProperty, t => t.IsDark ? Color.FromRgb(0xFF, 0x7B, 0x7B) : Color.FromRgb(0xCC, 0x00, 0x00)),
				Setter.Create(Control.PaddingProperty, new Thickness(2, 0))
			]
		});
		sheet.Define(StyleMagenta, () => new Style(typeof(Button)) {
			Setters = [
				Setter.Create(TextElement.ForegroundProperty, t => t.IsDark ? Color.FromRgb(0xE8, 0x82, 0xFF) : Color.FromRgb(0xA6, 0x00, 0xA6)),
				Setter.Create(Control.PaddingProperty, new Thickness(2, 0))
			]
		});
		return sheet;
	}

	private void RegisterCommands() {
		bool Idle() => _calculation == null && !_engine.HasError;
		bool IdleSci() => Idle() && _engine.Mode == CalcMode.Scientific;

		Commands.Register(CalcCommands.Copy, CopyToClipboard, Idle);
		Commands.Register(CalcCommands.Paste, PasteFromClipboard, () => Idle() && Clipboard?.HasText() == true);
		Commands.Register(CalcCommands.Standard, () => SwitchMode(CalcMode.Standard), Idle);
		Commands.Register(CalcCommands.Scientific, () => SwitchMode(CalcMode.Scientific), Idle);
		Commands.Register(CalcCommands.Hex, () => SetBase(NumberBase.Hex), IdleSci);
		Commands.Register(CalcCommands.Dec, () => SetBase(NumberBase.Dec), IdleSci);
		Commands.Register(CalcCommands.Oct, () => SetBase(NumberBase.Oct), IdleSci);
		Commands.Register(CalcCommands.Bin, () => SetBase(NumberBase.Bin), IdleSci);
		Commands.Register(CalcCommands.Deg, () => SetAngleUnit(AngleUnit.Degrees), () => IdleSci() && _engine.Base == NumberBase.Dec);
		Commands.Register(CalcCommands.Rad, () => SetAngleUnit(AngleUnit.Radians), () => IdleSci() && _engine.Base == NumberBase.Dec);
		Commands.Register(CalcCommands.Grad, () => SetAngleUnit(AngleUnit.Grads), () => IdleSci() && _engine.Base == NumberBase.Dec);
		Commands.Register(CalcCommands.Qword, () => SetWordSize(WordSize.Qword), () => IdleSci() && _engine.Base != NumberBase.Dec);
		Commands.Register(CalcCommands.Dword, () => SetWordSize(WordSize.Dword), () => IdleSci() && _engine.Base != NumberBase.Dec);
		Commands.Register(CalcCommands.Word, () => SetWordSize(WordSize.Word), () => IdleSci() && _engine.Base != NumberBase.Dec);
		Commands.Register(CalcCommands.Byte, () => SetWordSize(WordSize.Byte), () => IdleSci() && _engine.Base != NumberBase.Dec);
		Commands.Register(CalcCommands.DigitGrouping, ToggleDigitGrouping, Idle);

		if (OperatingSystem.IsMacOS())
			Commands.Register(CalcCommands.CloseWindow, Close);
	}

	private void WireControls() {
		_hexRadio.CheckedChanged += c => { if (c && !_syncingControls) SetBase(NumberBase.Hex); };
		_decRadio.CheckedChanged += c => { if (c && !_syncingControls) SetBase(NumberBase.Dec); };
		_octRadio.CheckedChanged += c => { if (c && !_syncingControls) SetBase(NumberBase.Oct); };
		_binRadio.CheckedChanged += c => { if (c && !_syncingControls) SetBase(NumberBase.Bin); };

		_degRadio.CheckedChanged += c => { if (c && !_syncingControls) SetAngleUnit(AngleUnit.Degrees); };
		_radRadio.CheckedChanged += c => { if (c && !_syncingControls) SetAngleUnit(AngleUnit.Radians); };
		_gradRadio.CheckedChanged += c => { if (c && !_syncingControls) SetAngleUnit(AngleUnit.Grads); };

		_qwordRadio.CheckedChanged += c => { if (c && !_syncingControls) SetWordSize(WordSize.Qword); };
		_dwordRadio.CheckedChanged += c => { if (c && !_syncingControls) SetWordSize(WordSize.Dword); };
		_wordRadio.CheckedChanged += c => { if (c && !_syncingControls) SetWordSize(WordSize.Word); };
		_byteRadio.CheckedChanged += c => { if (c && !_syncingControls) SetWordSize(WordSize.Byte); };

		_invCheck.CheckedChanged += _ => { if (!_syncingControls) RunAction(_engine.ToggleInv); };
		_hypCheck.CheckedChanged += _ => { if (!_syncingControls) RunAction(_engine.ToggleHyp); };
	}

	private Element BuildStandardBody() {
		double keypadWidth = 5 * ButtonWidth + 4 * KeyGap;

		Grid clearRow = new Grid { AutoIndexing = false, Spacing = KeyGap, Width = keypadWidth }
			.Columns("*,*,*");
		Put(clearRow, WideKey("Backspace", StyleRed, _engine.PressBackspace), 0, 0);
		Put(clearRow, WideKey("CE", StyleRed, _engine.PressClearEntry), 0, 1);
		Put(clearRow, WideKey("C", StyleRed, _engine.PressClear), 0, 2);

		StackPanel topRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = GroupGap }
			.Children(IndicatorBox(ButtonWidth, ButtonHeight, _stdMemIndicator), clearRow);

		StackPanel memoryCol = new StackPanel { Spacing = KeyGap }
			.Children(
				CalcButton("MC", StyleRed, _engine.PressMemoryClear),
				CalcButton("MR", StyleRed, _engine.PressMemoryRecall),
				CalcButton("MS", StyleRed, _engine.PressMemoryStore),
				CalcButton("M+", StyleRed, _engine.PressMemoryAdd)
			);

		Grid keypad = new Grid { AutoIndexing = false, Spacing = KeyGap }
			.Rows("Auto,Auto,Auto,Auto")
			.Columns("Auto,Auto,Auto,Auto,Auto");

		Put(keypad, CalcButton("7", StyleBlue, () => _engine.PressDigit(7)), 0, 0);
		Put(keypad, CalcButton("8", StyleBlue, () => _engine.PressDigit(8)), 0, 1);
		Put(keypad, CalcButton("9", StyleBlue, () => _engine.PressDigit(9)), 0, 2);
		Put(keypad, CalcButton("/", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Divide)), 0, 3);
		Put(keypad, CalcButton("sqrt", StyleBlue, _engine.PressSqrt), 0, 4);

		Put(keypad, CalcButton("4", StyleBlue, () => _engine.PressDigit(4)), 1, 0);
		Put(keypad, CalcButton("5", StyleBlue, () => _engine.PressDigit(5)), 1, 1);
		Put(keypad, CalcButton("6", StyleBlue, () => _engine.PressDigit(6)), 1, 2);
		Put(keypad, CalcButton("*", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Multiply)), 1, 3);
		Put(keypad, CalcButton("%", StyleBlue, _engine.PressPercent), 1, 4);

		Put(keypad, CalcButton("1", StyleBlue, () => _engine.PressDigit(1)), 2, 0);
		Put(keypad, CalcButton("2", StyleBlue, () => _engine.PressDigit(2)), 2, 1);
		Put(keypad, CalcButton("3", StyleBlue, () => _engine.PressDigit(3)), 2, 2);
		Put(keypad, CalcButton("-", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Subtract)), 2, 3);
		Put(keypad, CalcButton("1/x", StyleBlue, _engine.PressReciprocal), 2, 4);

		Put(keypad, CalcButton("0", StyleBlue, () => _engine.PressDigit(0)), 3, 0);
		Put(keypad, CalcButton("+/-", StyleBlue, _engine.PressNegate), 3, 1);
		Put(keypad, CalcButton(".", StyleBlue, _engine.PressDecimalPoint), 3, 2);
		Put(keypad, CalcButton("+", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Add)), 3, 3);
		Put(keypad, CalcButton("=", StyleRed, _engine.PressEquals), 3, 4);

		StackPanel lower = new StackPanel { Orientation = Orientation.Horizontal, Spacing = GroupGap }
			.Children(memoryCol, keypad);

		return new StackPanel { Spacing = 8 }.Children(topRow, lower);
	}

	private Element BuildScientificBody() {
		double statsWidth = ButtonWidth;
		double sciWidth = 3 * ButtonWidth + 2 * KeyGap;
		double memWidth = ButtonWidth;
		double rightWidth = 6 * ButtonWidth + 5 * KeyGap;

		// Top radio row: Base group on left, Angle/WordSize group on right.
		Border baseGroup = GroupBoxBorder(BuildRadioRow(_hexRadio, _decRadio, _octRadio, _binRadio));
		Grid unitHost = new Grid { AutoIndexing = false }.Children(_anglePanel, _wordSizePanel);
		Border unitGroup = GroupBoxBorder(unitHost);

		Grid radioRow = new Grid { AutoIndexing = false, Spacing = GroupGap }.Columns("230,*");
		Put(radioRow, baseGroup, 0, 0);
		Put(radioRow, unitGroup, 0, 1);

		// Second row: Inv/Hyp checkboxes + 2 indicator boxes + Backspace/CE/C aligned over right 6 columns.
		Grid invHypGrid = new Grid { AutoIndexing = false, VerticalAlignment = VerticalAlignment.Center }
			.Columns("Auto,*,Auto");
		Put(invHypGrid, _invCheck, 0, 0);
		Put(invHypGrid, _hypCheck, 0, 2);
		Border invHyp = GroupBoxBorder(invHypGrid);
		invHyp.Height = ButtonHeight;

		Grid leftControls = new Grid { AutoIndexing = false, Spacing = GroupGap, Width = statsWidth + GroupGap + sciWidth + GroupGap + memWidth }
			.Columns("*,Auto,Auto");
		Put(leftControls, invHyp, 0, 0);
		Put(leftControls, IndicatorBox(34, ButtonHeight, _sciParenIndicator), 0, 1);
		Put(leftControls, IndicatorBox(34, ButtonHeight, _sciMemIndicator), 0, 2);

		Grid clearRow = new Grid { AutoIndexing = false, Spacing = KeyGap, Width = rightWidth }
			.Columns("*,*,*");
		Put(clearRow, WideKey("Backspace", StyleRed, _engine.PressBackspace), 0, 0);
		Put(clearRow, WideKey("CE", StyleRed, _engine.PressClearEntry), 0, 1);
		Put(clearRow, WideKey("C", StyleRed, _engine.PressClear), 0, 2);

		StackPanel controlRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = GroupGap }
			.Children(leftControls, clearRow);

		Button StatisticKey(string name, Action action) {
			Button button = CalcButton(name, StyleBlue, action);
			_statisticButtons.Add(button);
			return button;
		}
		StackPanel statsCol = new StackPanel { Spacing = KeyGap }
			.Children(
				CalcButton("Sta", StyleBlue, OpenStatistics),
				StatisticKey("Ave", () => CalculateStatistic(Statistic.Average)),
				StatisticKey("Sum", () => CalculateStatistic(Statistic.Sum)),
				StatisticKey("s", () => CalculateStatistic(Statistic.Deviation)),
				StatisticKey("Dat", AddObservation)
			);

		// Group 2: Scientific functions (3 cols × 5 rows).
		Grid sciGrid = new Grid { AutoIndexing = false, Spacing = KeyGap }
			.Rows("Auto,Auto,Auto,Auto,Auto")
			.Columns("Auto,Auto,Auto");

		Put(sciGrid, DecimalKey("F-E", StyleMagenta, _engine.ToggleFE), 0, 0);
		Put(sciGrid, CalcButton("(", StyleMagenta, _engine.PressOpenParen), 0, 1);
		Put(sciGrid, CalcButton(")", StyleMagenta, _engine.PressCloseParen), 0, 2);

		Put(sciGrid, DecimalKey("dms", StyleMagenta, _engine.PressDms), 1, 0);
		Put(sciGrid, DecimalKey("Exp", StyleMagenta, _engine.PressExp), 1, 1);
		Put(sciGrid, CalcButton("ln", StyleMagenta, _engine.PressLn), 1, 2);

		Put(sciGrid, DecimalKey("sin", StyleMagenta, _engine.PressSin), 2, 0);
		Put(sciGrid, CalcButton("x^y", StyleMagenta, () => _engine.PressBinaryOp(BinaryOp.Pow)), 2, 1);
		Put(sciGrid, CalcButton("log", StyleMagenta, _engine.PressLog), 2, 2);

		Put(sciGrid, DecimalKey("cos", StyleMagenta, _engine.PressCos), 3, 0);
		Put(sciGrid, CalcButton("x^3", StyleMagenta, _engine.PressCube), 3, 1);
		Put(sciGrid, CalcButton("n!", StyleMagenta, _engine.PressFactorial), 3, 2);

		Put(sciGrid, DecimalKey("tan", StyleMagenta, _engine.PressTan), 4, 0);
		Put(sciGrid, CalcButton("x^2", StyleMagenta, _engine.PressSquare), 4, 1);
		Put(sciGrid, CalcButton("1/x", StyleMagenta, _engine.PressReciprocal), 4, 2);

		// Group 3: Memory + pi.
		StackPanel memCol = new StackPanel { Spacing = KeyGap }
			.Children(
				CalcButton("MC", StyleRed, _engine.PressMemoryClear),
				CalcButton("MR", StyleRed, _engine.PressMemoryRecall),
				CalcButton("MS", StyleRed, _engine.PressMemoryStore),
				CalcButton("M+", StyleRed, _engine.PressMemoryAdd),
				DecimalKey("pi", StyleBlue, _engine.PressPi)
			);

		// Group 4: Digits, Hex A-F, and arithmetic/bitwise operators (6 cols × 5 rows).
		Grid rightGrid = new Grid { AutoIndexing = false, Spacing = KeyGap }
			.Rows("Auto,Auto,Auto,Auto,Auto")
			.Columns("Auto,Auto,Auto,Auto,Auto,Auto");

		Put(rightGrid, DigitKey(7), 0, 0);
		Put(rightGrid, DigitKey(8), 0, 1);
		Put(rightGrid, DigitKey(9), 0, 2);
		Put(rightGrid, CalcButton("/", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Divide)), 0, 3);
		Put(rightGrid, CalcButton("Mod", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Mod)), 0, 4);
		Put(rightGrid, CalcButton("And", StyleRed, () => _engine.PressBinaryOp(BinaryOp.And)), 0, 5);

		Put(rightGrid, DigitKey(4), 1, 0);
		Put(rightGrid, DigitKey(5), 1, 1);
		Put(rightGrid, DigitKey(6), 1, 2);
		Put(rightGrid, CalcButton("*", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Multiply)), 1, 3);
		Put(rightGrid, CalcButton("Or", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Or)), 1, 4);
		Put(rightGrid, CalcButton("Xor", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Xor)), 1, 5);

		Put(rightGrid, DigitKey(1), 2, 0);
		Put(rightGrid, DigitKey(2), 2, 1);
		Put(rightGrid, DigitKey(3), 2, 2);
		Put(rightGrid, CalcButton("-", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Subtract)), 2, 3);
		Put(rightGrid, CalcButton("Lsh", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Lsh)), 2, 4);
		Put(rightGrid, CalcButton("Not", StyleRed, _engine.PressNot), 2, 5);

		Put(rightGrid, DigitKey(0), 3, 0);
		Put(rightGrid, CalcButton("+/-", StyleBlue, _engine.PressNegate), 3, 1);
		_sciDecimalDotButton = CalcButton(".", StyleBlue, _engine.PressDecimalPoint);
		Put(rightGrid, _sciDecimalDotButton, 3, 2);
		Put(rightGrid, CalcButton("+", StyleRed, () => _engine.PressBinaryOp(BinaryOp.Add)), 3, 3);
		Put(rightGrid, CalcButton("=", StyleRed, _engine.PressEquals), 3, 4);
		Put(rightGrid, CalcButton("Int", StyleRed, _engine.PressInt), 3, 5);

		for (int i = 0; i < 6; i++) {
			int hexVal = 10 + i;
			_hexButtons[i] = CalcButton(((char)('A' + i)).ToString(), StyleBlue, () => _engine.PressDigit(hexVal));
			Put(rightGrid, _hexButtons[i], 4, i);
		}

		StackPanel buttonRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = GroupGap }
			.Children(statsCol, sciGrid, memCol, rightGrid);

		return new StackPanel { Spacing = 8 }.Children(radioRow, controlRow, buttonRow);
	}

	internal static bool ShouldShowStatisticsBox(WindowState state) => state != WindowState.Minimized;

	private void OpenStatistics() {
		_engine.OpenStatistics();
		if (!_engine.StatisticsOpen) return;
		if (_statistics is null) {
			_statistics = new StatisticsWindow(this, _engine);
			_statistics.Closed += () => {
				_statistics = null;
				_engine.CloseStatistics();
				foreach (Button button in _statisticButtons) button.IsEnabled = false;
			};
		}
		_statistics.RefreshRows();
		_statistics.Show(this);
		_statistics.Activate();
	}

	private void CalculateStatistic(Statistic operation) {
		int minimum = _engine.CalculateStatistic(operation);
		if (minimum > 0)
			_ = ShowNotice("Statistics Box", minimum == 1 ? "Enter at least one value." : "Enter at least two values.");
	}

	private void AddObservation() {
		_engine.AddObservation();
		_statistics?.RefreshRows();
	}

	public void LoadObservation() => RunAction(_engine.LoadObservation);

	public void SwitchMode(CalcMode newMode) {
		if (_calculation != null || _engine.HasError || _engine.Mode == newMode)
			return;
		_statistics?.Hide();
		_engine.SetMode(newMode);
		_bodyHost.Content = _engine.Mode == CalcMode.Standard ? _standardBody : _scientificBody;
		SavePreferences();
		RefreshUi(rebuildMenu: true);
		InvalidateMeasure();
	}

	public void SetBase(NumberBase newBase) {
		if (_calculation != null) return;
		_engine.SetBase(newBase);
		RefreshUi(rebuildMenu: true);
	}

	public void SetAngleUnit(AngleUnit unit) {
		if (_calculation != null) return;
		_engine.SetAngle(unit);
		RefreshUi(rebuildMenu: true);
	}

	public void SetWordSize(WordSize size) {
		if (_calculation != null) return;
		_engine.SetWidth(size);
		RefreshUi(rebuildMenu: true);
	}

	public void ToggleDigitGrouping() {
		if (_calculation != null || _engine.HasError) return;
		_engine.DigitGrouping = !_engine.DigitGrouping;
		_statistics?.RefreshRows();
		SavePreferences();
		RefreshUi(rebuildMenu: true);
	}

	private void CancelCalculation() {
		_calculation?.Cancel();
		_calculation?.Dispose();
		_calculation = null;
		_bodyHost.IsEnabled = true;
		_cancelButton.IsVisible = false;
		RefreshUi(false);
	}

	private void RunAction(Action action) {
		if (_calculation != null) return;
		if (Application.IsRunning && Application.Current.Dispatcher is { } dispatcher && !_engine.HasError &&
			(action == _engine.PressEquals || action == _engine.PressFactorial)) {
			CancellationTokenSource source = new();
			Task<Action> task = _engine.PrepareCalculationAsync(action == _engine.PressFactorial, source.Token);
			// Keep ordinary key sequences synchronous for up to one frame.
			if (!task.Wait(12)) {
				_calculation = source;
				_bodyHost.IsEnabled = false;
				_cancelButton.IsVisible = true;
				task.GetAwaiter().OnCompleted(() => dispatcher.BeginInvoke(() => {
					if (_calculation != source) return;
					_calculation = null;
					_bodyHost.IsEnabled = true;
					_cancelButton.IsVisible = false;
					source.Dispose();
					task.GetAwaiter().GetResult()();
					RefreshUi(false);
				}));
				return;
			}
			source.Dispose();
			task.GetAwaiter().GetResult()();
		}
		else action();
		RefreshUi(rebuildMenu: false);
	}

	public void CopyToClipboard() {
		if (_calculation != null) return;
		if (_engine.CopyText() is string text)
			Clipboard?.TrySetText(text);
	}

	public void PasteFromClipboard() {
		if (_calculation != null || _engine.HasError) return;
		if (Clipboard?.TryGetText(out string text) == true) {
			_engine.PasteText(text);
			RefreshUi(rebuildMenu: false);
		}
	}

	public static Task ShowAbout(Window? owner) =>
		MessageBox.PromptAsync(new MessageBoxOptions {
			Title = "About CalcClassic",
			Message = $"CalcClassic v{typeof(MainWindow).Assembly.GetName().Version!.ToString(3)}\n\nClassic Windows-inspired calculator built with MewUI.\n\n© J.D. Purcell",
			Icon = PromptIconKind.Info,
			Owner = owner
		});

	private Task ShowNotice(string title, string message) =>
		MessageBox.PromptAsync(new MessageBoxOptions {
			Title = title,
			Message = message,
			Icon = PromptIconKind.Info,
			Owner = this
		});

	private void SavePreferences() =>
		PreferencesStore.Save(new CalcPreferences(_engine.Mode, _engine.DigitGrouping));

	private void RefreshUi(bool rebuildMenu) {
		foreach (Button button in _statisticButtons)
			button.IsEnabled = _engine.StatisticsOpen && !_engine.HasError;
		_displayText.Text = _engine.DisplayText;
		string memText = _engine.HasMemory ? "M" : string.Empty;
		_stdMemIndicator.Text = memText;
		_sciMemIndicator.Text = memText;
		_sciParenIndicator.Text = _engine.OpenParenDepth > 0 ? $"(={_engine.OpenParenDepth}" : string.Empty;

		_syncingControls = true;
		try {
			_hexRadio.IsChecked = _engine.Base == NumberBase.Hex;
			_decRadio.IsChecked = _engine.Base == NumberBase.Dec;
			_octRadio.IsChecked = _engine.Base == NumberBase.Oct;
			_binRadio.IsChecked = _engine.Base == NumberBase.Bin;

			_degRadio.IsChecked = _engine.Angle == AngleUnit.Degrees;
			_radRadio.IsChecked = _engine.Angle == AngleUnit.Radians;
			_gradRadio.IsChecked = _engine.Angle == AngleUnit.Grads;

			_qwordRadio.IsChecked = _engine.Width == WordSize.Qword;
			_dwordRadio.IsChecked = _engine.Width == WordSize.Dword;
			_wordRadio.IsChecked = _engine.Width == WordSize.Word;
			_byteRadio.IsChecked = _engine.Width == WordSize.Byte;

			_invCheck.IsChecked = _engine.Inv;
			_hypCheck.IsChecked = _engine.Hyp;
		}
		finally {
			_syncingControls = false;
		}

		bool isDecimal = _engine.Base == NumberBase.Dec;
		_anglePanel.IsVisible = isDecimal;
		_wordSizePanel.IsVisible = !isDecimal;

		int maxDigit = _engine.Base switch {
			NumberBase.Bin => 1,
			NumberBase.Oct => 7,
			_ => 9
		};
		for (int d = 0; d < _digitButtons.Length; d++)
			_digitButtons[d].IsEnabled = d <= maxDigit;

		bool isHex = _engine.Base == NumberBase.Hex;
		foreach (Button button in _hexButtons)
			button.IsEnabled = isHex;

		foreach (Button button in _decimalOnlyButtons)
			button.IsEnabled = isDecimal;

		// D27: disable decimal separator in integer bases.
		if (_sciDecimalDotButton is not null)
			_sciDecimalDotButton.IsEnabled = isDecimal;

		if (isDecimal) {
			InputMap.Map(CalcCommands.Deg, CalcCommands.ViewShortcut(Key.F2, Key.D2));
			InputMap.Map(CalcCommands.Rad, CalcCommands.ViewShortcut(Key.F3, Key.D3));
			InputMap.Map(CalcCommands.Grad, CalcCommands.ViewShortcut(Key.F4, Key.D4));
		}
		else {
			InputMap.Map(CalcCommands.Dword, CalcCommands.ViewShortcut(Key.F2, Key.D2));
			InputMap.Map(CalcCommands.Word, CalcCommands.ViewShortcut(Key.F3, Key.D3));
			InputMap.Map(CalcCommands.Byte, CalcCommands.ViewShortcut(Key.F4, Key.D4));
		}

		if (rebuildMenu && !OperatingSystem.IsMacOS())
			_viewMenuItem.SubMenu = BuildViewMenu();
	}

	public static Menu BuildEditMenu() =>
		new Menu()
			.Item(CalcCommands.Copy)
			.Item(CalcCommands.Paste);

	public static Menu BuildWindowlessViewMenu() =>
		new Menu()
			.Item(CalcCommands.Standard)
			.Item(CalcCommands.Scientific)
			.Separator()
			.Item(CalcCommands.DigitGrouping);

	public Menu BuildViewMenu() {
		Menu menu = new();
		menu.Add(CheckableMenuItem(CalcCommands.Standard, _engine.Mode == CalcMode.Standard));
		menu.Add(CheckableMenuItem(CalcCommands.Scientific, _engine.Mode == CalcMode.Scientific));

		if (_engine.Mode == CalcMode.Scientific) {
			menu.Separator();
			menu.Add(CheckableMenuItem(CalcCommands.Hex, _engine.Base == NumberBase.Hex));
			menu.Add(CheckableMenuItem(CalcCommands.Dec, _engine.Base == NumberBase.Dec));
			menu.Add(CheckableMenuItem(CalcCommands.Oct, _engine.Base == NumberBase.Oct));
			menu.Add(CheckableMenuItem(CalcCommands.Bin, _engine.Base == NumberBase.Bin));

			menu.Separator();
			if (_engine.Base == NumberBase.Dec) {
				menu.Add(CheckableMenuItem(CalcCommands.Deg, _engine.Angle == AngleUnit.Degrees));
				menu.Add(CheckableMenuItem(CalcCommands.Rad, _engine.Angle == AngleUnit.Radians));
				menu.Add(CheckableMenuItem(CalcCommands.Grad, _engine.Angle == AngleUnit.Grads));
			}
			else {
				menu.Add(CheckableMenuItem(CalcCommands.Qword, _engine.Width == WordSize.Qword));
				menu.Add(CheckableMenuItem(CalcCommands.Dword, _engine.Width == WordSize.Dword));
				menu.Add(CheckableMenuItem(CalcCommands.Word, _engine.Width == WordSize.Word));
				menu.Add(CheckableMenuItem(CalcCommands.Byte, _engine.Width == WordSize.Byte));
			}
		}

		menu.Separator();
		menu.Add(CheckableMenuItem(CalcCommands.DigitGrouping, _engine.DigitGrouping));
		return menu;
	}

	internal void OnCalcPreviewKeyDown(KeyEventArgs e) {
		if (e.Handled)
			return;

		if (_calculation != null) {
			if (e.Key == Key.Escape) CancelCalculation();
			e.Handled = true;
			return;
		}

		// Ignore Alt-modified keys (menu mnemonics).
		if (e.AltKey)
			return;

		// Primary / Ctrl memory & clipboard shortcuts.
		if (e.ControlKey || e.MetaKey) {
			if (e.IsRepeat) { e.Handled = true; return; }
			if (OperatingSystem.IsMacOS() && e.MetaKey && !e.ControlKey && !e.ShiftKey) {
				switch (e.Key) {
					case Key.D9: RunAction(_engine.PressNegate); e.Handled = true; return;
					case Key.Backspace: RunAction(_engine.PressClearEntry); e.Handled = true; return;
				}
			}
			if (e.ControlKey && !e.MetaKey && !e.ShiftKey) {
				if (_engine.Mode == CalcMode.Scientific) {
					switch (e.Key) {
						case Key.I when OperatingSystem.IsMacOS(): RunAction(AddObservation); e.Handled = true; return;
						case Key.S: RunAction(OpenStatistics); e.Handled = true; return;
						case Key.A: RunAction(() => CalculateStatistic(Statistic.Average)); e.Handled = true; return;
						case Key.T: RunAction(() => CalculateStatistic(Statistic.Sum)); e.Handled = true; return;
						case Key.D: RunAction(() => CalculateStatistic(Statistic.Deviation)); e.Handled = true; return;
					}
				}
				switch (e.Key) {
					case Key.V: PasteFromClipboard(); e.Handled = true; return;
					case Key.C:
					case Key.Insert: CopyToClipboard(); e.Handled = true; return;
					case Key.M: RunAction(_engine.PressMemoryStore); e.Handled = true; return;
					case Key.P: RunAction(_engine.PressMemoryAdd); e.Handled = true; return;
					case Key.R: RunAction(_engine.PressMemoryRecall); e.Handled = true; return;
					case Key.L: RunAction(_engine.PressMemoryClear); e.Handled = true; return;
				}
			}
			return;
		}

		// D22: only allow held auto-repeat for digits and Backspace.
		bool isRepeatableKey = e.Key is Key.Backspace or (>= Key.NumPad0 and <= Key.NumPad9)
			|| e.KeySymbol is [>= '0' and <= '9'];
		if (e.IsRepeat && !isRepeatableKey) {
			e.Handled = true;
			return;
		}

		// Control keys (Enter, Esc, Backspace, Delete, F9).
		switch (e.Key) {
			case Key.Insert:
				if (e.ShiftKey) PasteFromClipboard();
				else if (_engine.Mode == CalcMode.Scientific) RunAction(AddObservation);
				e.Handled = true;
				return;
			case Key.Enter:
				RunAction(_engine.PressEquals);
				e.Handled = true;
				return;
			case Key.Escape:
				RunAction(_engine.PressClear);
				e.Handled = true;
				return;
			case Key.Backspace:
				RunAction(_engine.PressBackspace);
				e.Handled = true;
				return;
			case Key.Delete:
				RunAction(_engine.PressClearEntry);
				e.Handled = true;
				return;
			case Key.F9:
				RunAction(_engine.PressNegate);
				e.Handled = true;
				return;
			case Key.NumPad0: case Key.NumPad1: case Key.NumPad2: case Key.NumPad3: case Key.NumPad4:
			case Key.NumPad5: case Key.NumPad6: case Key.NumPad7: case Key.NumPad8: case Key.NumPad9:
				RunAction(() => _engine.PressDigit(e.Key - Key.NumPad0));
				e.Handled = true;
				return;
			case Key.Add:
				RunAction(() => _engine.PressBinaryOp(BinaryOp.Add));
				e.Handled = true;
				return;
			case Key.Subtract:
				RunAction(() => _engine.PressBinaryOp(BinaryOp.Subtract));
				e.Handled = true;
				return;
			case Key.Multiply:
				RunAction(() => _engine.PressBinaryOp(BinaryOp.Multiply));
				e.Handled = true;
				return;
			case Key.Divide:
				RunAction(() => _engine.PressBinaryOp(BinaryOp.Divide));
				e.Handled = true;
				return;
			case Key.Decimal:
				RunAction(_engine.PressDecimalPoint);
				e.Handled = true;
				return;
		}

		// Logical character shortcuts (spec/keyboard.md).
		string? sym = e.KeySymbol;
		if (string.IsNullOrEmpty(sym))
			return;
		char ch = sym[0];

		if (ch is >= '0' and <= '9') {
			RunAction(() => _engine.PressDigit(ch - '0'));
			e.Handled = true;
			return;
		}

		switch (ch) {
			case '.':
			case ',':
				RunAction(_engine.PressDecimalPoint);
				e.Handled = true;
				return;
			case '+':
				RunAction(() => _engine.PressBinaryOp(BinaryOp.Add));
				e.Handled = true;
				return;
			case '-':
				RunAction(() => _engine.PressBinaryOp(BinaryOp.Subtract));
				e.Handled = true;
				return;
			case '*':
				RunAction(() => _engine.PressBinaryOp(BinaryOp.Multiply));
				e.Handled = true;
				return;
			case '/':
				RunAction(() => _engine.PressBinaryOp(BinaryOp.Divide));
				e.Handled = true;
				return;
			case '=':
				RunAction(_engine.PressEquals);
				e.Handled = true;
				return;
			case 'r': case 'R':
				RunAction(_engine.PressReciprocal);
				e.Handled = true;
				return;
			case '@':
				RunAction(_engine.Mode == CalcMode.Standard ? _engine.PressSqrt : _engine.PressSquare);
				e.Handled = true;
				return;
			case '%':
				RunAction(_engine.Mode == CalcMode.Standard ? _engine.PressPercent : () => _engine.PressBinaryOp(BinaryOp.Mod));
				e.Handled = true;
				return;
			case 'x': case 'X':
				if (_engine.Base == NumberBase.Dec) {
					RunAction(_engine.PressExp);
					e.Handled = true;
				}
				return;
		}

		if (_engine.Mode != CalcMode.Scientific)
			return;

		// Scientific-only shortcuts.
		if (_engine.Base == NumberBase.Hex && ch is (>= 'a' and <= 'f') or (>= 'A' and <= 'F')) {
			int d = char.ToUpperInvariant(ch) - 'A' + 10;
			RunAction(() => _engine.PressDigit(d));
			e.Handled = true;
			return;
		}

		switch (ch) {
			case '(': RunAction(_engine.PressOpenParen); e.Handled = true; break;
			case ')': RunAction(_engine.PressCloseParen); e.Handled = true; break;
			case 'i': case 'I': RunAction(_engine.ToggleInv); e.Handled = true; break;
			case 'h': case 'H': RunAction(_engine.ToggleHyp); e.Handled = true; break;
			case 's': case 'S': RunAction(_engine.PressSin); e.Handled = true; break;
			case 'o': case 'O': RunAction(_engine.PressCos); e.Handled = true; break;
			case 't': case 'T': RunAction(_engine.PressTan); e.Handled = true; break;
			case 'n': case 'N': RunAction(_engine.PressLn); e.Handled = true; break;
			case 'l': case 'L': RunAction(_engine.PressLog); e.Handled = true; break;
			case 'p': case 'P': RunAction(_engine.PressPi); e.Handled = true; break;
			case 'm': case 'M': RunAction(_engine.PressDms); e.Handled = true; break;
			case 'v': case 'V': RunAction(_engine.ToggleFE); e.Handled = true; break;
			case 'y': case 'Y': RunAction(() => _engine.PressBinaryOp(BinaryOp.Pow)); e.Handled = true; break;
			case '#': RunAction(_engine.PressCube); e.Handled = true; break;
			case '!': RunAction(_engine.PressFactorial); e.Handled = true; break;
			case ';': RunAction(_engine.PressInt); e.Handled = true; break;
			case '&': RunAction(() => _engine.PressBinaryOp(BinaryOp.And)); e.Handled = true; break;
			case '|': RunAction(() => _engine.PressBinaryOp(BinaryOp.Or)); e.Handled = true; break;
			case '^': RunAction(() => _engine.PressBinaryOp(BinaryOp.Xor)); e.Handled = true; break;
			case '~': RunAction(_engine.PressNot); e.Handled = true; break;
			case '<': RunAction(() => _engine.PressBinaryOp(BinaryOp.Lsh)); e.Handled = true; break;
		}
	}

	private static MenuItem CheckableMenuItem(Command command, bool isChecked) =>
		new(command) { IsCheckable = true, IsChecked = isChecked };

	private Button DigitKey(int digit) {
		Button button = CalcButton(digit.ToString(), StyleBlue, () => _engine.PressDigit(digit));
		_digitButtons[digit] = button;
		return button;
	}

	private Button DecimalKey(string text, string style, Action action) {
		Button button = CalcButton(text, style, action);
		_decimalOnlyButtons.Add(button);
		return button;
	}

	private Button CalcButton(string text, string style, Action? action, bool enabled = true) {
		Button button = new Button {
			Width = ButtonWidth,
			Height = ButtonHeight,
			StyleName = style,
			IsEnabled = enabled
		}.Content(text);
		if (action is not null)
			button.Click += () => RunAction(action);
		return button;
	}

	private Button WideKey(string text, string style, Action action) {
		Button button = new Button {
			Height = ButtonHeight,
			StyleName = style
		}.Content(text);
		button.Click += () => RunAction(action);
		return button;
	}

	private static TextBlock IndicatorText() => new() {
		Text = string.Empty,
		FontSize = 11,
		TextAlignment = TextAlignment.Center,
		HorizontalAlignment = HorizontalAlignment.Center,
		VerticalAlignment = VerticalAlignment.Center
	};

	private static Border IndicatorBox(double width, double height, TextBlock label) =>
		new Border {
			Width = width,
			Height = height,
			BorderThickness = 1,
			CornerRadius = 4,
			Child = label
		}.WithTheme((t, b) => {
			b.Background = t.Palette.ControlBackground;
			b.BorderBrush = t.Palette.ControlBorder;
		});

	private static Border GroupBoxBorder(UIElement child) =>
		new Border {
			BorderThickness = 1,
			CornerRadius = 4,
			Padding = new Thickness(10, 4),
			Child = child
		}.WithTheme((t, b) => b.BorderBrush = t.Palette.ControlBorder);

	private static Grid BuildRadioRow(params RadioButton[] radios) {
		List<GridLength> cols = new(radios.Length * 2 - 1);
		for (int i = 0; i < radios.Length; i++) {
			if (i > 0)
				cols.Add(GridLength.Star);
			cols.Add(GridLength.Auto);
		}
		Grid grid = new Grid {
			AutoIndexing = false,
			VerticalAlignment = VerticalAlignment.Center
		}.Columns([.. cols]);
		for (int i = 0; i < radios.Length; i++) {
			radios[i].VerticalAlignment = VerticalAlignment.Center;
			Put(grid, radios[i], 0, i * 2);
		}
		return grid;
	}

	private static void Put(Grid grid, Element element, int row, int column) {
		Grid.SetRow(element, row);
		Grid.SetColumn(element, column);
		grid.Add(element);
	}
}
