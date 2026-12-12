using System;
using System.Globalization;

namespace SLIDE.Services;

/// <summary>Classic four-function calculator state machine.</summary>
public sealed class CalculatorEngine
{
    private double? _acc;
    private char? _op;
    private string _entry = "0";
    private bool _fresh = true;
    private bool _error;

    public string Display => _error ? "Error" : _entry;
    public string Expression { get; private set; } = "";

    public void Clear() { _acc = null; _op = null; _entry = "0"; _fresh = true; _error = false; Expression = ""; }

    public void Digit(char c)
    {
        if (_error) Clear();
        if (_fresh) { _entry = c.ToString(); _fresh = false; }
        else if (_entry == "0") _entry = c.ToString();
        else if (_entry.Replace("-", "").Replace(".", "").Length < 14) _entry += c;
    }

    public void Dot()
    {
        if (_error) Clear();
        if (_fresh) { _entry = "0."; _fresh = false; }
        else if (!_entry.Contains('.')) _entry += ".";
    }

    public void Back()
    {
        if (_error || _fresh) return;
        _entry = _entry.Length <= 1 || (_entry.Length == 2 && _entry[0] == '-') ? "0" : _entry[..^1];
    }

    public void Negate()
    {
        if (_error || _entry == "0") return;
        _entry = _entry.StartsWith('-') ? _entry[1..] : "-" + _entry;
    }

    public void Percent()
    {
        if (_error) return;
        double v = Parse(_entry);
        v = _acc.HasValue && _op.HasValue ? _acc.Value * v / 100 : v / 100;
        _entry = Fmt(v); _fresh = true;
    }

    public void Op(char op)
    {
        if (_error) return;
        if (_op.HasValue && !_fresh) Evaluate(); else _acc = Parse(_entry);
        if (_error) return;
        _op = op;
        Expression = $"{Fmt(_acc ?? 0)} {op}";
        _fresh = true;
    }

    public void Equals()
    {
        if (_error || !_op.HasValue) return;
        double b = Parse(_entry), a = _acc ?? 0;
        Expression = $"{Fmt(a)} {_op} {Fmt(b)} =";
        Set(Apply(a, _op.Value, b));
        _op = null; _acc = null; _fresh = true;
    }

    private void Evaluate()
    {
        double b = Parse(_entry);
        Set(Apply(_acc ?? 0, _op!.Value, b));
        _acc = _error ? null : Parse(_entry);
    }

    private void Set(double r)
    {
        if (double.IsNaN(r) || double.IsInfinity(r)) { _error = true; return; }
        _entry = Fmt(r);
    }

    private static double Apply(double a, char op, double b) => op switch
    {
        '+' => a + b, '-' or '−' => a - b, '*' or '×' => a * b,
        '/' or '÷' => b == 0 ? double.NaN : a / b, _ => b
    };

    private static double Parse(string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

    private static string Fmt(double v) => v.ToString("G12", CultureInfo.InvariantCulture);
}
