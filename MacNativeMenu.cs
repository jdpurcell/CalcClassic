using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Aprillz.MewUI;
using Aprillz.MewUI.Controls;

namespace CalcClassic;

/// <summary>
/// A top-level menu in the macOS application menu bar, backed by a MewUI <see cref="Menu"/>.
/// Pass a static <see cref="Menu"/> or a dynamic provider evaluated each time the menu opens.
/// </summary>
public sealed class MacTopMenu {
	public string Title { get; }
	public Func<Menu> MenuProvider { get; }

	public MacTopMenu(string title, Menu menu) {
		Title = title;
		MenuProvider = () => menu;
	}

	public MacTopMenu(string title, Func<Menu> menuProvider) {
		Title = title;
		MenuProvider = menuProvider;
	}
}

/// <summary>
/// Reusable, NativeAOT-safe AppKit main menu bar host driven directly by MewUI's
/// <see cref="Menu"/>, <see cref="MenuItem"/>, <see cref="Command"/>, <see cref="CommandRouter"/>,
/// and <see cref="InputMap"/> types.
/// </summary>
[SupportedOSPlatform("macos")]
public static unsafe partial class MacNativeMenu {
	private const string ObjC = "/usr/lib/libobjc.A.dylib";

	private const ulong ModNone = 0;
	private const ulong ModShift = 1UL << 17;
	private const ulong ModControl = 1UL << 18;
	private const ulong ModOption = 1UL << 19;
	private const ulong ModCommand = 1UL << 20;

	/// <summary>
	/// Sentinel command recognized by <see cref="MacNativeMenu"/> to wire a <see cref="MenuItem"/>
	/// directly to AppKit's <c>NSApplication.terminate:</c> selector.
	/// </summary>
	public static readonly Command QuitCommand = new("mac.app.quit", "Quit");

	private static nint _bridgeInstance;
	private static nint _mainMenuHandle;
	private static nint _nsAppHandle;
	private static readonly Dictionary<nint, Action> ItemActions = [];
	private static readonly Dictionary<nint, Func<Menu>> MenuProviders = [];
	private static readonly Dictionary<nint, List<nint>> OwnedItemHandles = [];

	/// <summary>
	/// Creates a MewUI <see cref="MenuItem"/> that invokes macOS's native Quit (<c>terminate:</c>) action.
	/// </summary>
	public static MenuItem QuitItem(string title) => new(title) { Command = QuitCommand };

	public static void Install(
		MacTopMenu[] menus,
		bool allowFullScreenMenuItem = true,
		bool allowAutomaticWindowTabbing = false)
	{
		_nsAppHandle = MsgSend(GetClass("NSApplication"), Sel("sharedApplication"));
		if (_nsAppHandle == 0)
			return;

		nint bridge = EnsureBridge();
		if (bridge == 0)
			return;

		if (!allowFullScreenMenuItem) {
			nint defaults = MsgSend(GetClass("NSUserDefaults"), Sel("standardUserDefaults"));
			if (defaults != 0)
				MsgSendVoidBoolNint(defaults, Sel("setBool:forKey:"), false, NsString("NSFullScreenMenuItemEverywhere"));
		}

		if (!allowAutomaticWindowTabbing) {
			nint nsWindow = GetClass("NSWindow");
			if (nsWindow != 0)
				MsgSendVoidBool(nsWindow, Sel("setAllowsAutomaticWindowTabbing:"), false);
		}

		ItemActions.Clear();
		MenuProviders.Clear();
		OwnedItemHandles.Clear();

		_mainMenuHandle = MsgSend(MsgSend(GetClass("NSMenu"), Sel("alloc")), Sel("init"));

		foreach (MacTopMenu topMenu in menus) {
			string title = StripMnemonic(topMenu.Title);
			nint topItem = NewMenuItem(title, 0, "");
			nint submenu = NewMenu(title);
			MsgSendVoidBool(submenu, Sel("setAutoenablesItems:"), false);
			MsgSendVoid(submenu, Sel("setDelegate:"), bridge);

			MenuProviders[submenu] = topMenu.MenuProvider;
			SyncSubmenu(submenu, topMenu.MenuProvider());

			MsgSendVoid(topItem, Sel("setSubmenu:"), submenu);
			MsgSendVoid(_mainMenuHandle, Sel("addItem:"), topItem);
		}

		MsgSendVoid(_nsAppHandle, Sel("setMainMenu:"), _mainMenuHandle);
	}

	public static void Quit() {
		nint nsApp = MsgSend(GetClass("NSApplication"), Sel("sharedApplication"));
		if (nsApp != 0)
			MsgSendVoid(nsApp, Sel("terminate:"), 0);
	}

	private static void SyncSubmenu(nint nsMenu, Menu mewMenu) {
		if (OwnedItemHandles.TryGetValue(nsMenu, out List<nint>? previous)) {
			foreach (nint oldHandle in previous)
				ItemActions.Remove(oldHandle);
			previous.Clear();
		}
		else {
			previous = [];
			OwnedItemHandles[nsMenu] = previous;
		}

		MsgSendVoidNoArg(nsMenu, Sel("removeAllItems"));

		Window? activeWindow = ResolveActiveWindow();
		CommandRouter? router = activeWindow?.CommandRouter
			?? (Application.IsRunning ? Application.Current.CommandRouter : null);

		PopulateMenu(nsMenu, mewMenu, activeWindow, router, previous);
	}

	private static void PopulateMenu(
		nint nsMenu,
		Menu mewMenu,
		Window? activeWindow,
		CommandRouter? router,
		List<nint> trackedHandles)
	{
		nint selAddItem = Sel("addItem:");
		nint selSetEnabled = Sel("setEnabled:");
		nint selSetState = Sel("setState:");
		nint selSetTarget = Sel("setTarget:");
		nint selSetSubmenu = Sel("setSubmenu:");

		foreach (MenuEntry entry in mewMenu.Items) {
			if (entry is MenuSeparator) {
				nint sep = MsgSend(GetClass("NSMenuItem"), Sel("separatorItem"));
				MsgSendVoid(nsMenu, selAddItem, sep);
				continue;
			}

			if (entry is not MenuItem item)
				continue;

			if (ReferenceEquals(item.Command, QuitCommand)) {
				string quitTitle = !string.IsNullOrEmpty(item.Text) ? StripMnemonic(item.Text) : "Quit";
				nint quitItem = NewMenuItem(quitTitle, Sel("terminate:"), "q");
				MsgSendVoid(quitItem, selSetTarget, _nsAppHandle);
				MsgSendVoidBool(quitItem, selSetEnabled, true);
				MsgSendVoid(nsMenu, selAddItem, quitItem);
				continue;
			}

			string title = !string.IsNullOrEmpty(item.Text)
				? StripMnemonic(item.Text)
				: (item.Command?.Text ?? item.Command?.Id ?? string.Empty);

			if (item.SubMenu is not null) {
				nint parentItem = NewMenuItem(title, 0, "");
				nint childMenu = NewMenu(title);
				MsgSendVoidBool(childMenu, Sel("setAutoenablesItems:"), false);
				PopulateMenu(childMenu, item.SubMenu, activeWindow, router, trackedHandles);
				MsgSendVoidBool(parentItem, selSetEnabled, item.IsEnabled);
				MsgSendVoid(parentItem, selSetSubmenu, childMenu);
				MsgSendVoid(nsMenu, selAddItem, parentItem);
				continue;
			}

			nint nsItem = NewMenuItem(title, Sel("onMenuItem:"), "");
			MsgSendVoid(nsItem, selSetTarget, _bridgeInstance);

			bool enabled = false;
			if (item.Command is { } command) {
				enabled = item.IsEnabled && router?.CanExecute(command) == true;
				ApplyCommandShortcut(nsItem, command, activeWindow);
				ItemActions[nsItem] = () => _ = ResolveActiveRouter()?.ExecuteAsync(command);
			}

			trackedHandles.Add(nsItem);
			MsgSendVoidBool(nsItem, selSetEnabled, enabled);
			MsgSendVoidLong(nsItem, selSetState, (item.IsCheckable && item.IsChecked) ? 1 : 0);
			MsgSendVoid(nsMenu, selAddItem, nsItem);
		}
	}

	private static Window? ResolveActiveWindow() {
		if (!Application.IsRunning)
			return null;
		IReadOnlyList<Window> windows = Application.Current.AllWindows;
		for (int i = 0; i < windows.Count; i++) {
			if (windows[i].IsActive)
				return windows[i];
		}
		return windows.Count > 0 ? windows[^1] : null;
	}

	private static CommandRouter? ResolveActiveRouter() {
		if (!Application.IsRunning)
			return null;
		return ResolveActiveWindow()?.CommandRouter ?? Application.Current.CommandRouter;
	}

	private static void ApplyCommandShortcut(nint item, Command command, Window? activeWindow) {
		KeyGesture gesture = default;
		bool found = activeWindow?.InputMap.TryGetPrimaryGesture(command, out gesture) == true
			|| (Application.IsRunning && Application.Current.InputMap.TryGetPrimaryGesture(command, out gesture));

		if (found && TryMapKeyGesture(gesture, out string keyEquivalent, out ulong modifierMask)) {
			MsgSendVoid(item, Sel("setKeyEquivalent:"), NsString(keyEquivalent));
			MsgSendVoidUlong(item, Sel("setKeyEquivalentModifierMask:"), modifierMask);
		}
	}

	private static bool TryMapKeyGesture(KeyGesture gesture, out string keyEquivalent, out ulong modifierMask) {
		keyEquivalent = gesture.Key switch {
			>= Key.A and <= Key.Z => ((char)('a' + (gesture.Key - Key.A))).ToString(),
			>= Key.D0 and <= Key.D9 => ((char)('0' + (gesture.Key - Key.D0))).ToString(),
			>= Key.F1 and <= Key.F12 => ((char)(0xF704 + (gesture.Key - Key.F1))).ToString(),
			Key.Enter => "\r",
			Key.Tab => "\t",
			Key.Escape => "\u001B",
			Key.Space => " ",
			Key.Backspace => "\u0008",
			Key.Delete => "\uF728",
			Key.Up => "\uF700",
			Key.Down => "\uF701",
			Key.Left => "\uF702",
			Key.Right => "\uF703",
			Key.Home => "\uF729",
			Key.End => "\uF72B",
			Key.PageUp => "\uF72C",
			Key.PageDown => "\uF72D",
			Key.Equal => "=",
			Key.Minus => "-",
			Key.Comma => ",",
			Key.Period => ".",
			Key.Slash => "/",
			Key.BracketLeft => "[",
			Key.BracketRight => "]",
			Key.Backslash => "\\",
			Key.Semicolon => ";",
			Key.Quote => "'",
			Key.Backquote => "`",
			_ => ""
		};

		if (string.IsNullOrEmpty(keyEquivalent)) {
			modifierMask = ModNone;
			return false;
		}

		ulong mask = ModNone;
		if ((gesture.Modifiers & (ModifierKeys.Primary | ModifierKeys.Meta)) != 0)
			mask |= ModCommand;
		if ((gesture.Modifiers & ModifierKeys.Control) != 0)
			mask |= ModControl;
		if ((gesture.Modifiers & ModifierKeys.Alt) != 0)
			mask |= ModOption;
		if ((gesture.Modifiers & ModifierKeys.Shift) != 0)
			mask |= ModShift;

		modifierMask = mask;
		return true;
	}

	private static string StripMnemonic(string text) {
		if (string.IsNullOrEmpty(text) || !text.Contains('_'))
			return text;

		StringBuilder sb = new(text.Length);
		for (int i = 0; i < text.Length; i++) {
			if (text[i] == '_' && i + 1 < text.Length) {
				if (text[i + 1] == '_') {
					sb.Append('_');
					i++;
				}
				continue;
			}
			sb.Append(text[i]);
		}
		return sb.ToString();
	}

	private static nint EnsureBridge() {
		if (_bridgeInstance != 0)
			return _bridgeInstance;

		nint cls = GetClass("MewUIMacMenuBridge");
		if (cls == 0) {
			nint nsObject = GetClass("NSObject");
			cls = AllocateClassPair(nsObject, "MewUIMacMenuBridge", 0);
			if (cls == 0)
				return 0;

			nint onItemImp = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnMenuItem;
			nint needsUpdateImp = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnMenuNeedsUpdate;
			AddMethod(cls, Sel("onMenuItem:"), onItemImp, "v@:@");
			AddMethod(cls, Sel("menuNeedsUpdate:"), needsUpdateImp, "v@:@");
			RegisterClassPair(cls);
		}

		_bridgeInstance = MsgSend(MsgSend(cls, Sel("alloc")), Sel("init"));
		return _bridgeInstance;
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static void OnMenuItem(nint self, nint cmd, nint sender) {
		if (!ItemActions.TryGetValue(sender, out Action? action))
			return;
		IDispatcher? dispatcher = Application.IsRunning ? Application.Current.Dispatcher : null;
		if (dispatcher is not null)
			dispatcher.BeginInvoke(action);
		else
			action();
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static void OnMenuNeedsUpdate(nint self, nint cmd, nint menu) {
		if (MenuProviders.TryGetValue(menu, out Func<Menu>? provider))
			SyncSubmenu(menu, provider());
	}

	private static nint NewMenu(string title) =>
		MsgSend(MsgSend(GetClass("NSMenu"), Sel("alloc")), Sel("initWithTitle:"), NsString(title));

	private static nint NewMenuItem(string title, nint action, string keyEquivalent) =>
		MsgSend(MsgSend(GetClass("NSMenuItem"), Sel("alloc")),
			Sel("initWithTitle:action:keyEquivalent:"),
			NsString(title), action, NsString(keyEquivalent));

	private static nint NsString(string value) =>
		MsgSend(GetClass("NSString"), Sel("stringWithUTF8String:"), value);

	[LibraryImport(ObjC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8)]
	private static partial nint GetClass(string name);

	[LibraryImport(ObjC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
	private static partial nint Sel(string name);

	[LibraryImport(ObjC, EntryPoint = "objc_allocateClassPair", StringMarshalling = StringMarshalling.Utf8)]
	private static partial nint AllocateClassPair(nint superclass, string name, nuint extraBytes);

	[LibraryImport(ObjC, EntryPoint = "objc_registerClassPair")]
	private static partial void RegisterClassPair(nint cls);

	[LibraryImport(ObjC, EntryPoint = "class_addMethod", StringMarshalling = StringMarshalling.Utf8)]
	[return: MarshalAs(UnmanagedType.U1)]
	private static partial bool AddMethod(nint cls, nint selector, nint imp, string types);

	[LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
	private static partial nint MsgSend(nint receiver, nint selector);

	[LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
	private static partial nint MsgSend(nint receiver, nint selector, nint arg1);

	[LibraryImport(ObjC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
	private static partial nint MsgSend(nint receiver, nint selector, string arg1);

	[LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
	private static partial nint MsgSend(nint receiver, nint selector, nint arg1, nint arg2, nint arg3);

	[LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
	private static partial void MsgSendVoidNoArg(nint receiver, nint selector);

	[LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
	private static partial void MsgSendVoid(nint receiver, nint selector, nint arg1);

	[LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
	private static partial void MsgSendVoidBool(nint receiver, nint selector, [MarshalAs(UnmanagedType.U1)] bool arg1);

	[LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
	private static partial void MsgSendVoidBoolNint(nint receiver, nint selector, [MarshalAs(UnmanagedType.U1)] bool arg1, nint arg2);

	[LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
	private static partial void MsgSendVoidLong(nint receiver, nint selector, long arg1);

	[LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
	private static partial void MsgSendVoidUlong(nint receiver, nint selector, ulong arg1);
}
