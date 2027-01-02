using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace IslandDesk.Widgets.Calculator;

public sealed partial class CalculatorView : UserControl
{
    private string _expression = string.Empty;
    private double? _lastResult;
    private bool _justEvaluated;
    private bool _hasError;

    public CalculatorView()
    {
        InitializeComponent();
        UpdateDisplay();
    }

    public void FocusInput()
    {
        Focus(FocusState.Programmatic);
    }

    private void OnRootPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        Focus(FocusState.Pointer);
    }

    private void OnClearClick(object sender, RoutedEventArgs e) => Clear();

    private void OnBackspaceClick(object sender, RoutedEventArgs e) => Backspace();

    private void OnEqualsClick(object sender, RoutedEventArgs e) => EvaluateCurrent();

    private void OnTokenClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string token })
        {
            AppendToken(token);
        }
    }

    private void OnOperatorClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string op })
        {
            AppendOperator(op);
        }
    }

    private void OnRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
            .HasFlag(CoreVirtualKeyStates.Down);

        var handled = true;
        switch (e.Key)
        {
            case VirtualKey.Number0 when !shift:
            case VirtualKey.NumberPad0:
                AppendToken("0");
                break;
            case VirtualKey.Number1:
            case VirtualKey.NumberPad1:
                AppendToken("1");
                break;
            case VirtualKey.Number2:
            case VirtualKey.NumberPad2:
                AppendToken("2");
                break;
            case VirtualKey.Number3:
            case VirtualKey.NumberPad3:
                AppendToken("3");
                break;
            case VirtualKey.Number4:
            case VirtualKey.NumberPad4:
                AppendToken("4");
                break;
            case VirtualKey.Number5 when !shift:
            case VirtualKey.NumberPad5:
                AppendToken("5");
                break;
            case VirtualKey.Number5 when shift:
                AppendOperator("%");
                break;
            case VirtualKey.Number6:
            case VirtualKey.NumberPad6:
                AppendToken("6");
                break;
            case VirtualKey.Number7:
            case VirtualKey.NumberPad7:
                AppendToken("7");
                break;
            case VirtualKey.Number8 when !shift:
            case VirtualKey.NumberPad8:
                AppendToken("8");
                break;
            case VirtualKey.Number8 when shift:
            case VirtualKey.Multiply:
                AppendOperator("×");
                break;
            case VirtualKey.Number9 when !shift:
            case VirtualKey.NumberPad9:
                AppendToken("9");
                break;
            case VirtualKey.Number9 when shift:
                AppendToken("(");
                break;
            case VirtualKey.Number0 when shift:
                AppendToken(")");
                break;
            case VirtualKey.Add:
            case (VirtualKey)187 when shift: // '+'
                AppendOperator("+");
                break;
            case VirtualKey.Subtract:
            case (VirtualKey)189: // '-'
                AppendOperator("−");
                break;
            case VirtualKey.Divide:
            case (VirtualKey)191: // '/'
                AppendOperator("÷");
                break;
            case VirtualKey.Decimal:
            case (VirtualKey)190: // '.'
                AppendToken(".");
                break;
            case VirtualKey.Enter:
            case (VirtualKey)187 when !shift: // '='
                EvaluateCurrent();
                break;
            case VirtualKey.Back:
                Backspace();
                break;
            case VirtualKey.Escape:
            case VirtualKey.Delete:
                Clear();
                break;
            default:
                handled = false;
                break;
        }

        e.Handled = handled;
    }

    private void AppendToken(string token)
    {
        if (_hasError || _justEvaluated)
        {
            _expression = string.Empty;
            _justEvaluated = false;
            _hasError = false;
        }

        if (token == "." && string.IsNullOrEmpty(_expression))
        {
            _expression = "0.";
        }
        else
        {
            _expression += token;
        }

        UpdateDisplay();
    }

    private void AppendOperator(string op)
    {
        if (_hasError)
        {
            _expression = string.Empty;
            _hasError = false;
        }

        if (_justEvaluated && _lastResult.HasValue)
        {
            _expression = $"{ExpressionEvaluator.FormatResult(_lastResult.Value)} {op} ";
            _justEvaluated = false;
            UpdateDisplay();
            return;
        }

        if (string.IsNullOrWhiteSpace(_expression))
        {
            if (op == "−")
            {
                _expression = "−";
                UpdateDisplay();
            }
            return;
        }

        _expression += $" {op} ";
        UpdateDisplay();
    }

    private void Backspace()
    {
        if (_hasError)
        {
            Clear();
            return;
        }

        if (_justEvaluated)
        {
            _justEvaluated = false;
        }

        if (_expression.Length == 0)
        {
            return;
        }

        _expression = _expression.TrimEnd();
        if (_expression.Length > 0)
        {
            _expression = _expression[..^1].TrimEnd();
        }

        UpdateDisplay();
    }

    private void Clear()
    {
        _expression = string.Empty;
        _lastResult = null;
        _justEvaluated = false;
        _hasError = false;
        UpdateDisplay();
    }

    private void EvaluateCurrent()
    {
        if (string.IsNullOrWhiteSpace(_expression))
        {
            return;
        }

        if (ExpressionEvaluator.TryEvaluate(_expression, out var result, out _, _justEvaluated ? _lastResult : null))
        {
            ExpressionText.Text = $"{_expression.Trim()} =";
            ResultText.Text = ExpressionEvaluator.FormatResult(result);
            _lastResult = result;
            _justEvaluated = true;
            _hasError = false;
        }
        else
        {
            ExpressionText.Text = _expression.Trim();
            ResultText.Text = "Error";
            _lastResult = null;
            _justEvaluated = false;
            _hasError = true;
        }
    }

    private void UpdateDisplay()
    {
        if (string.IsNullOrWhiteSpace(_expression))
        {
            ExpressionText.Text = string.Empty;
            ResultText.Text = "0";
            return;
        }

        ExpressionText.Text = _expression;
        if (ExpressionEvaluator.TryEvaluate(_expression, out var preview, out _))
        {
            ResultText.Text = ExpressionEvaluator.FormatResult(preview);
        }
        else
        {
            ResultText.Text = _expression.Trim();
        }
    }
}
