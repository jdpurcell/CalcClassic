using System.Globalization;
using System.Text;

namespace CalcClassic.Engine;

public sealed record NumberFormatProfile(
	string DecimalSeparator,
	string GroupSeparator,
	int[] GroupSizes,
	bool GroupingEnabled)
{
	public static readonly NumberFormatProfile Plain = new(".", ",", [], false);
	public static readonly NumberFormatProfile Us = new(".", ",", [3], true);
	public static readonly NumberFormatProfile Eu = new(",", ".", [3], true);
	public static readonly NumberFormatProfile India = new(".", ",", [3, 2], true);

	public static NumberFormatProfile FromCulture(CultureInfo culture, bool groupingEnabled) {
		NumberFormatInfo nfi = culture.NumberFormat;
		return new NumberFormatProfile(
			nfi.NumberDecimalSeparator,
			nfi.NumberGroupSeparator,
			nfi.NumberGroupSizes,
			groupingEnabled);
	}

	public static NumberFormatProfile FromCurrentCulture(bool groupingEnabled) =>
		FromCulture(CultureInfo.CurrentCulture, groupingEnabled);

	public string GroupIntegerDigits(string digits) {
		if (!GroupingEnabled || GroupSizes.Length == 0 || digits.Length <= 1)
			return digits;

		int sizeIndex = 0;
		int currentSize = GroupSizes[0];
		if (currentSize <= 0)
			return digits;

		StringBuilder sb = new(digits.Length + digits.Length / 3);
		int countInGroup = 0;
		for (int i = digits.Length - 1; i >= 0; i--) {
			if (countInGroup == currentSize) {
				for (int j = GroupSeparator.Length - 1; j >= 0; j--)
					sb.Append(GroupSeparator[j]);
				countInGroup = 0;
				if (sizeIndex + 1 < GroupSizes.Length) {
					sizeIndex++;
					int next = GroupSizes[sizeIndex];
					if (next == 0) {
						// 0 in .NET NumberGroupSizes means don't group remaining digits.
						for (int k = i; k >= 0; k--)
							sb.Append(digits[k]);
						break;
					}
					currentSize = next;
				}
			}
			sb.Append(digits[i]);
			countInGroup++;
		}

		// Reverse in place.
		for (int l = 0, r = sb.Length - 1; l < r; l++, r--)
			(sb[l], sb[r]) = (sb[r], sb[l]);
		return sb.ToString();
	}
}
