using System.Globalization;

namespace IslandDesk.Widgets.Calculator;

/// <summary>
/// Pure C# mathematical expression evaluator supporting +, -, *, /, %, parentheses,
/// decimals, unary minus/plus, and operator chaining from a previous result.
/// </summary>
public static class ExpressionEvaluator
{
    public static double Evaluate(string expression, double? previousResult = null)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            throw new FormatException("Expression is empty.");
        }

        var normalized = NormalizeExpression(expression, previousResult);
        var tokens = Tokenize(normalized);
        if (tokens.Count == 0)
        {
            throw new FormatException("Expression is empty.");
        }

        var parser = new Parser(tokens);
        var result = parser.ParseExpression();
        if (!parser.IsAtEnd)
        {
            throw new FormatException($"Unexpected token '{parser.Current.Text}'.");
        }

        if (double.IsNaN(result) || double.IsInfinity(result))
        {
            throw new DivideByZeroException("Result is undefined.");
        }

        return result == 0 ? 0 : result;
    }

    public static bool TryEvaluate(
        string expression,
        out double result,
        out string? error,
        double? previousResult = null)
    {
        try
        {
            result = Evaluate(expression, previousResult);
            error = null;
            return true;
        }
        catch (DivideByZeroException ex)
        {
            result = 0;
            error = ex.Message;
            return false;
        }
        catch (FormatException ex)
        {
            result = 0;
            error = ex.Message;
            return false;
        }
    }

    public static string FormatResult(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return "Error";
        }

        var clean = value == 0 ? 0 : value;
        return clean.ToString("G12", CultureInfo.InvariantCulture);
    }

    private static string NormalizeExpression(string expression, double? previousResult)
    {
        var normalized = expression
            .Replace('×', '*')
            .Replace('÷', '/')
            .Replace('−', '-')
            .Trim();

        if (previousResult.HasValue && normalized.Length > 0 && IsBinaryOperator(normalized[0]))
        {
            var prev = previousResult.Value.ToString("G17", CultureInfo.InvariantCulture);
            normalized = $"{prev} {normalized}";
        }

        return normalized;
    }

    private static bool IsBinaryOperator(char c) =>
        c is '+' or '-' or '*' or '/' or '%';

    private static List<Token> Tokenize(string input)
    {
        var tokens = new List<Token>();
        var i = 0;

        while (i < input.Length)
        {
            var c = input[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (char.IsDigit(c) || c == '.')
            {
                var start = i;
                var hasDot = false;
                while (i < input.Length && (char.IsDigit(input[i]) || input[i] == '.'))
                {
                    if (input[i] == '.')
                    {
                        if (hasDot)
                        {
                            throw new FormatException("Invalid number format.");
                        }
                        hasDot = true;
                    }
                    i++;
                }

                var text = input[start..i];
                if (text == "." || !double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                {
                    throw new FormatException($"Invalid number '{text}'.");
                }

                tokens.Add(new Token(TokenKind.Number, text, number));
                continue;
            }

            var kind = c switch
            {
                '+' => TokenKind.Plus,
                '-' => TokenKind.Minus,
                '*' => TokenKind.Multiply,
                '/' => TokenKind.Divide,
                '%' => TokenKind.Modulo,
                '(' => TokenKind.LeftParen,
                ')' => TokenKind.RightParen,
                _ => throw new FormatException($"Unexpected character '{c}'.")
            };

            tokens.Add(new Token(kind, c.ToString(), 0));
            i++;
        }

        return tokens;
    }

    private enum TokenKind
    {
        Number,
        Plus,
        Minus,
        Multiply,
        Divide,
        Modulo,
        LeftParen,
        RightParen
    }

    private readonly record struct Token(TokenKind Kind, string Text, double Value);

    private sealed class Parser
    {
        private readonly List<Token> _tokens;
        private int _index;

        public Parser(List<Token> tokens)
        {
            _tokens = tokens;
        }

        public bool IsAtEnd => _index >= _tokens.Count;
        public Token Current => _tokens[_index];

        public double ParseExpression()
        {
            var left = ParseTerm();
            while (!IsAtEnd && (Current.Kind == TokenKind.Plus || Current.Kind == TokenKind.Minus))
            {
                var op = Current.Kind;
                _index++;
                var right = ParseTerm();
                left = op == TokenKind.Plus ? left + right : left - right;
            }
            return left;
        }

        private double ParseTerm()
        {
            var left = ParseUnary();
            while (!IsAtEnd && Current.Kind is TokenKind.Multiply or TokenKind.Divide or TokenKind.Modulo)
            {
                var op = Current.Kind;
                _index++;
                var right = ParseUnary();

                if ((op == TokenKind.Divide || op == TokenKind.Modulo) && right == 0)
                {
                    throw new DivideByZeroException("Cannot divide by zero.");
                }

                left = op switch
                {
                    TokenKind.Multiply => left * right,
                    TokenKind.Divide => left / right,
                    TokenKind.Modulo => left % right,
                    _ => left
                };
            }
            return left;
        }

        private double ParseUnary()
        {
            if (!IsAtEnd && Current.Kind is TokenKind.Plus or TokenKind.Minus)
            {
                var op = Current.Kind;
                _index++;
                var value = ParseUnary();
                return op == TokenKind.Minus ? -value : value;
            }
            return ParsePrimary();
        }

        private double ParsePrimary()
        {
            if (IsAtEnd)
            {
                throw new FormatException("Unexpected end of expression.");
            }

            if (Current.Kind == TokenKind.Number)
            {
                var val = Current.Value;
                _index++;
                return val;
            }

            if (Current.Kind == TokenKind.LeftParen)
            {
                _index++;
                var inner = ParseExpression();
                if (IsAtEnd || Current.Kind != TokenKind.RightParen)
                {
                    throw new FormatException("Missing closing parenthesis.");
                }
                _index++;
                return inner;
            }

            throw new FormatException($"Unexpected token '{Current.Text}'.");
        }
    }
}
