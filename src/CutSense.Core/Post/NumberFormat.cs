// WHAT: Number pattern of the gcode output (gcode-postprocessor.md, Options - Number Format): `0` is
// a digit that is always written, `#` a digit written only when needed, e.g. `0.####` or `#.#0`.
// HOW: Values are rounded half away from zero to the pattern's decimals, so two values that round
// equal produce the same text; that equality is what suppresses repeated coordinates. Negative zero
// is written as 0.
using System.Globalization;

namespace CutSense.Core.Post;

public sealed class NumberFormat
{
    private readonly int _minInteger;
    private readonly int _minDecimals;
    private readonly int _maxDecimals;

    public NumberFormat(string pattern)
    {
        var dot = pattern.IndexOf('.');
        var whole = dot < 0 ? pattern : pattern[..dot];
        var fraction = dot < 0 ? "" : pattern[(dot + 1)..];
        _minInteger = whole.Count(c => c == '0');
        _minDecimals = fraction.Count(c => c == '0');
        _maxDecimals = fraction.Count(c => c is '0' or '#');
    }

    public string Format(double value)
    {
        var rounded = Math.Round(value, _maxDecimals, MidpointRounding.AwayFromZero);
        var text = Math.Abs(rounded).ToString("F" + _maxDecimals, CultureInfo.InvariantCulture);
        var dot = text.IndexOf('.');
        var whole = dot < 0 ? text : text[..dot];
        var fraction = dot < 0 ? "" : text[(dot + 1)..];
        while (fraction.Length > _minDecimals && fraction.EndsWith('0')) fraction = fraction[..^1];
        if (whole == "0" && _minInteger == 0 && fraction.Length > 0) whole = "";
        whole = whole.PadLeft(_minInteger, '0');
        var result = fraction.Length > 0 ? $"{whole}.{fraction}" : whole;
        if (result.Length == 0) result = "0";
        return rounded < 0 ? "-" + result : result;
    }
}
