using System.Runtime.Versioning;
using Aprillz.MewUI;
using Aprillz.MewUI.Controls;

namespace CalcClassic;

static class Program {
	[STAThread]
	public static void Main() {
		if (OperatingSystem.IsWindows()) {
			Win32Platform.Register();
			Direct2DBackend.Register();
		}
		else if (OperatingSystem.IsMacOS()) {
			MacOSPlatform.Register();
			MewVGMacOSBackend.Register();
		}
		else {
			throw new PlatformNotSupportedException("CalcClassic supports Windows and macOS.");
		}

		ThemeManager.Default = ThemeVariant.System;

		Application.Run(new MainWindow(), () => {
			RegisterAppCommands();

			if (OperatingSystem.IsMacOS()) {
				InstallMacMenu();
			}
		});
	}

	private static void RegisterAppCommands() {
		Application app = Application.Current;
		app.Commands.Register(CalcCommands.About, () => _ = MainWindow.ShowAbout(ActiveWindow()));

		app.InputMap.Map(CalcCommands.Hex, CalcCommands.ViewShortcut(Key.F5, Key.D5));
		app.InputMap.Map(CalcCommands.Dec, CalcCommands.ViewShortcut(Key.F6, Key.D6));
		app.InputMap.Map(CalcCommands.Oct, CalcCommands.ViewShortcut(Key.F7, Key.D7));
		app.InputMap.Map(CalcCommands.Bin, CalcCommands.ViewShortcut(Key.F8, Key.D8));
		app.InputMap.Map(CalcCommands.Qword, CalcCommands.ViewShortcut(Key.F12, Key.D1));

		if (OperatingSystem.IsMacOS()) {
			app.Commands.Register(CalcCommands.NewWindow, () => new MainWindow().Show());
			app.Commands.Register(CalcCommands.Quit, MacNativeMenu.Quit);
			app.InputMap.Map(CalcCommands.NewWindow, new KeyGesture(Key.N, ModifierKeys.Primary));
			app.InputMap.Map(CalcCommands.CloseWindow, new KeyGesture(Key.W, ModifierKeys.Primary));
			app.InputMap.Map(CalcCommands.Quit, new KeyGesture(Key.Q, ModifierKeys.Primary));
		}
	}

	private static MainWindow? ActiveWindow() {
		if (!Application.IsRunning)
			return null;
		MainWindow? fallback = null;
		foreach (Window w in Application.Current.AllWindows) {
			if (w is MainWindow calc) {
				if (calc.IsActive)
					return calc;
				fallback ??= calc;
			}
		}
		foreach (Window w in Application.Current.AllWindows) {
			if (w.IsActive && w is not MainWindow)
				return w is StatisticsWindow stats ? stats.OwnerMain : null;
		}
		return fallback;
	}

	// Work around MewUI 0.23.0 on macOS not activating a remaining window when one closes.
	internal static void ActivateNextWindowOnMacOS(Window? preferred = null) {
		if (!OperatingSystem.IsMacOS() || !Application.IsRunning)
			return;
		Application.Current.Dispatcher?.BeginInvoke(() => {
			if (!Application.IsRunning)
				return;
			IReadOnlyList<Window> windows = Application.Current.AllWindows;
			if (windows.Count == 0)
				return;
			for (int i = 0; i < windows.Count; i++) {
				if (windows[i].IsActive)
					return;
			}
			if (preferred is not null) {
				for (int i = 0; i < windows.Count; i++) {
					if (ReferenceEquals(windows[i], preferred)) {
						preferred.Activate();
						return;
					}
				}
			}
			windows[^1].Activate();
		});
	}

	[SupportedOSPlatform("macos")]
	private static void InstallMacMenu() {
		MacNativeMenu.Install([
			new MacTopMenu("CalcClassic", new Menu()
				.Item(CalcCommands.About)
				.Separator()
				.Add(MacNativeMenu.QuitItem("Quit CalcClassic"))),

			new MacTopMenu("File", new Menu()
				.Item(CalcCommands.NewWindow)
				.Item(CalcCommands.CloseWindow)),

			new MacTopMenu("Edit", MainWindow.BuildEditMenu()),

			new MacTopMenu("View", () => ActiveWindow()?.BuildViewMenu() ?? MainWindow.BuildWindowlessViewMenu()),
		], allowFullScreenMenuItem: false);
	}
}
