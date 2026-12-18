using Aprillz.MewUI;
using Aprillz.MewUI.Controls;
using CalcClassic.Engine;

namespace CalcClassic;

sealed class StatisticsWindow : Window {
	private readonly CalculatorEngine _engine;
	private readonly ListBox _list = new();
	private readonly Button _loadButton;
	private readonly Button _deleteButton;
	private readonly Button _clearAllButton;
	private readonly TextBlock _count = new() {
		HorizontalAlignment = HorizontalAlignment.Center,
		TextAlignment = TextAlignment.Center
	};
	private bool _updating;

	internal MainWindow OwnerMain { get; }

	public StatisticsWindow(MainWindow main, CalculatorEngine engine) {
		OwnerMain = main;
		_engine = engine;
		Title = "Statistics Box";
		Icon = main.Icon;
		WindowSize = WindowSize.Resizable(width: 280, height: 220, minWidth: 240, minHeight: 180);
		StartupLocation = WindowStartupLocation.CenterOwner;
		CanMaximize = false;
		Padding = new Thickness(10);

		if (OperatingSystem.IsMacOS()) {
			Commands.Register(CalcCommands.CloseWindow, Close);
			Closed += () => Program.ActivateNextWindowOnMacOS(OwnerMain);
		}

		Button MakeButton(string name, Action action) {
			Button button = new Button {
				Padding = new Thickness(6, 4)
			}.Content(name);
			button.Click += action;
			return button;
		}

		_loadButton = MakeButton("Load", main.LoadObservation);
		_deleteButton = MakeButton("Delete", () => { engine.DeleteObservation(); RefreshRows(); });
		_clearAllButton = MakeButton("Clear All", () => { engine.ClearObservations(); RefreshRows(); });

		_list.OnSelectionChanged(_ => {
			if (!_updating) {
				engine.SelectObservation(_list.SelectedIndex);
				UpdateButtonStates();
			}
		});
		_list.OnMouseDoubleClick(_ => main.LoadObservation());

		Grid buttons = new Grid { AutoIndexing = false, Spacing = 6 }.Columns("*,*,*");
		Put(buttons, _loadButton, 0, 0);
		Put(buttons, _deleteButton, 0, 1);
		Put(buttons, _clearAllButton, 0, 2);

		Grid root = new Grid { AutoIndexing = false, Spacing = 8 }.Rows("*,Auto,Auto");
		Put(root, _list, 0, 0);
		Put(root, buttons, 1, 0);
		Put(root, _count, 2, 0);
		Content = root;
		RefreshRows();
	}

	public void RefreshRows() {
		_updating = true;
		NumberFormatProfile profile = _engine.FormatProfile with { GroupingEnabled = _engine.DigitGrouping };
		_list.ItemsSource(ItemsView.Create(_engine.Observations.Select(n => n.FormatDecimal(profile)).ToArray()));
		_list.SelectedIndex = _engine.SelectedObservation;
		_count.Text = $"n = {_engine.Observations.Count}";
		_updating = false;
		UpdateButtonStates();
	}

	private void UpdateButtonStates() {
		bool hasSelection = _engine.SelectedObservation >= 0;
		_loadButton.IsEnabled = hasSelection;
		_deleteButton.IsEnabled = hasSelection;
		_clearAllButton.IsEnabled = _engine.Observations.Count > 0;
	}

	private static void Put(Grid grid, Element element, int row, int column) {
		Grid.SetRow(element, row);
		Grid.SetColumn(element, column);
		grid.Add(element);
	}
}
