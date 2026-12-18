using Aprillz.MewUI.Platform;

sealed class TestClipboard(string text) : IClipboardService {
	public string? Copied { get; private set; }
	public bool HasText() => text.Length > 0;
	public bool TryGetText(out string value) {
		value = text;
		return HasText();
	}
	public bool TrySetText(string value) {
		Copied = text = value;
		return true;
	}
}
