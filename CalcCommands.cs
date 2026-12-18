using Aprillz.MewUI;

namespace CalcClassic;

static class CalcCommands {
	public static KeyGesture ViewShortcut(Key functionKey, Key digit) =>
		OperatingSystem.IsMacOS() ? new KeyGesture(digit, ModifierKeys.Primary) : new KeyGesture(functionKey);

	public static readonly Command NewWindow = new("calc.file.newWindow", "_New Window");
	public static readonly Command CloseWindow = new("calc.file.closeWindow", "_Close Window");
	public static readonly Command Quit = new("calc.app.quit", "_Quit");

	public static readonly Command Copy = StandardCommands.Copy;
	public static readonly Command Paste = StandardCommands.Paste;

	public static readonly Command Standard = new("calc.view.standard", "_Standard");
	public static readonly Command Scientific = new("calc.view.scientific", "S_cientific");
	public static readonly Command Hex = new("calc.view.hex", "_Hex");
	public static readonly Command Dec = new("calc.view.dec", "_Decimal");
	public static readonly Command Oct = new("calc.view.oct", "_Octal");
	public static readonly Command Bin = new("calc.view.bin", "_Binary");
	public static readonly Command Deg = new("calc.view.deg", "D_egrees");
	public static readonly Command Rad = new("calc.view.rad", "_Radians");
	public static readonly Command Grad = new("calc.view.grad", "_Grads");
	public static readonly Command Qword = new("calc.view.qword", "_Qword");
	public static readonly Command Dword = new("calc.view.dword", "D_word");
	public static readonly Command Word = new("calc.view.word", "_Word");
	public static readonly Command Byte = new("calc.view.byte", "B_yte");
	public static readonly Command DigitGrouping = new("calc.view.grouping", "Digit _grouping");

	public static readonly Command About = new("calc.help.about", "_About CalcClassic");
}
