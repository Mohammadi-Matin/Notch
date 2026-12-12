using System;
using System.Windows;
using System.Windows.Controls;
using SLIDE.Services;

namespace SLIDE.Views.Pages;

public partial class CalculatorPage : NotchPage
{
    private readonly CalculatorEngine _calc = new();

    public CalculatorPage()
    {
        InitializeComponent();
        string[] keys =
        {
            "C", "⌫", "%", "÷",
            "7", "8", "9", "×",
            "4", "5", "6", "−",
            "1", "2", "3", "+",
            "±", "0", ".", "="
        };
        foreach (var k in keys)
        {
            bool op = k is "÷" or "×" or "−" or "+" or "=";
            var b = new Button
            {
                Content = k, Margin = new Thickness(2), Tag = k, FontSize = 14,
                Style = (Style)FindResource(op ? "ChipAccent" : "Chip")
            };
            b.Click += Key_Click;
            Keys.Children.Add(b);
        }
    }

    private void Key_Click(object s, RoutedEventArgs e)
    {
        string k = (string)((Button)s).Tag;
        switch (k)
        {
            case "C": _calc.Clear(); break;
            case "⌫": _calc.Back(); break;
            case "%": _calc.Percent(); break;
            case "±": _calc.Negate(); break;
            case ".": _calc.Dot(); break;
            case "=": _calc.Equals(); break;
            case "÷": _calc.Op('/'); break;
            case "×": _calc.Op('*'); break;
            case "−": _calc.Op('-'); break;
            case "+": _calc.Op('+'); break;
            default: _calc.Digit(k[0]); break;
        }
        DisplayText.Text = _calc.Display;
        ExprText.Text = _calc.Expression.Replace('/', '÷').Replace('*', '×').Replace('-', '−');
        DisplayText.FontSize = _calc.Display.Length > 11 ? 20 : _calc.Display.Length > 8 ? 25 : 30;
    }
}
