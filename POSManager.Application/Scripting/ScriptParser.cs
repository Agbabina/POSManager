using System.Globalization;
using System.Text;

namespace POSManager.Application.Scripting;

/// <summary>
/// Parser for PosScript, POSManager's own small language for describing a catalogue.
///
/// One command per line. Text with spaces goes in "double quotes". Comments start with # or //.
///
///   category "Drinks" "Cold and hot drinks"
///   product "Cola 50cl" barcode 5449000000996 plu 12 cost 220 price 300 stock 24 category "Drinks" quick
///   stock "Cola 50cl" in 12 note "Delivery from depot"
///   stock "Cola 50cl" set 30
///   price "Cola 50cl" 350 cost 240
///   quick "Cola 50cl" off
///   deactivate "Old item"
/// </summary>
public static class ScriptParser
{
    public const int MaxSourceLength = 20000;

    private const string DefaultCategory = "General";

    private static readonly string[] Commands =
        ["category", "product", "stock", "price", "quick", "deactivate"];

    public static ScriptParseResult Parse(string? source)
    {
        var diagnostics = new List<ScriptDiagnostic>();
        var statements = new List<ScriptStatement>();

        source ??= string.Empty;

        if (source.Length > MaxSourceLength)
        {
            diagnostics.Add(Error(1, 1, 1, $"The script is longer than {MaxSourceLength:N0} characters."));
            return new ScriptParseResult(statements, diagnostics);
        }

        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            var lineNumber = i + 1;
            var tokens = Tokenize(lines[i], lineNumber, diagnostics);
            if (tokens.Count == 0)
                continue;

            var statement = ParseStatement(lineNumber, tokens, diagnostics);
            if (statement is not null)
                statements.Add(statement);
        }

        if (statements.Count == 0 && diagnostics.Count == 0)
            diagnostics.Add(Warning(1, 1, 1, "The script is empty. Add a command such as: category \"Drinks\""));

        return new ScriptParseResult(statements, diagnostics);
    }

    // ------------------------------------------------------------------ lexer

    private sealed record Token(string Text, bool Quoted, int Column, int Length);

    private static List<Token> Tokenize(string line, int lineNumber, List<ScriptDiagnostic> diagnostics)
    {
        var tokens = new List<Token>();
        var i = 0;

        while (i < line.Length)
        {
            var c = line[i];

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (c == '#' || (c == '/' && i + 1 < line.Length && line[i + 1] == '/'))
                break;

            if (c == '"')
            {
                var start = i;
                var text = new StringBuilder();
                var closed = false;
                i++;

                while (i < line.Length)
                {
                    if (line[i] == '\\' && i + 1 < line.Length && (line[i + 1] == '"' || line[i + 1] == '\\'))
                    {
                        text.Append(line[i + 1]);
                        i += 2;
                        continue;
                    }

                    if (line[i] == '"')
                    {
                        closed = true;
                        i++;
                        break;
                    }

                    text.Append(line[i]);
                    i++;
                }

                if (!closed)
                    diagnostics.Add(Error(lineNumber, start + 1, line.Length - start, "Missing closing quote."));

                tokens.Add(new Token(text.ToString(), true, start + 1, i - start));
                continue;
            }

            var wordStart = i;
            while (i < line.Length && !char.IsWhiteSpace(line[i]) && line[i] != '"')
                i++;

            tokens.Add(new Token(line.Substring(wordStart, i - wordStart), false, wordStart + 1, i - wordStart));
        }

        return tokens;
    }

    // ----------------------------------------------------------------- parser

    private static ScriptStatement? ParseStatement(int line, List<Token> tokens, List<ScriptDiagnostic> diagnostics)
    {
        var keyword = tokens[0];
        var command = keyword.Quoted ? string.Empty : keyword.Text.ToLowerInvariant();

        return command switch
        {
            "category" => ParseCategory(line, tokens, diagnostics),
            "product" => ParseProduct(line, tokens, diagnostics),
            "stock" => ParseStock(line, tokens, diagnostics),
            "price" => ParsePrice(line, tokens, diagnostics),
            "quick" => ParseQuick(line, tokens, diagnostics),
            "deactivate" => ParseDeactivate(line, tokens, diagnostics),
            _ => Fail(diagnostics, line, keyword,
                $"Unknown command '{keyword.Text}'. Use one of: {string.Join(", ", Commands)}.")
        };
    }

    private static ScriptStatement? ParseCategory(int line, List<Token> t, List<ScriptDiagnostic> d)
    {
        if (t.Count < 2)
            return Fail(d, line, t[0], "Expected a category name, for example: category \"Drinks\"");
        if (t.Count > 3)
            return Fail(d, line, t[3], "Too many values. Use: category \"Name\" \"Optional description\"");
        if (string.IsNullOrWhiteSpace(t[1].Text))
            return Fail(d, line, t[1], "The category name cannot be empty.");

        return new CategoryStatement(line, t[1].Text.Trim(), t.Count == 3 ? Blank(t[2].Text) : null);
    }

    private static ScriptStatement? ParseProduct(int line, List<Token> t, List<ScriptDiagnostic> d)
    {
        if (t.Count < 2)
            return Fail(d, line, t[0], "Expected a product name, for example: product \"Cola 50cl\" price 300");
        if (string.IsNullOrWhiteSpace(t[1].Text))
            return Fail(d, line, t[1], "The product name cannot be empty.");

        string? barcode = null;
        string? plu = null;
        string? category = null;
        decimal? price = null;
        var cost = 0m;
        var stock = 0;
        var quick = false;
        var valid = true;
        var seen = new HashSet<string>();

        for (var i = 2; i < t.Count; i++)
        {
            var option = t[i];
            var key = option.Text.ToLowerInvariant();

            if (!seen.Add(key))
            {
                d.Add(Error(line, option.Column, option.Length, $"'{option.Text}' is given more than once."));
                valid = false;
            }

            if (key == "quick")
            {
                quick = true;
                continue;
            }

            if (i + 1 >= t.Count)
            {
                d.Add(Error(line, option.Column, option.Length, $"Missing a value after '{option.Text}'."));
                valid = false;
                break;
            }

            var value = t[++i];

            switch (key)
            {
                case "barcode":
                    barcode = Blank(value.Text);
                    break;
                case "plu":
                    plu = Blank(value.Text);
                    break;
                case "category":
                    category = Blank(value.Text);
                    break;
                case "price":
                {
                    if (TryAmount(value, line, d, out var parsed)) price = parsed;
                    else valid = false;
                    break;
                }
                case "cost":
                {
                    if (TryAmount(value, line, d, out var parsed)) cost = parsed;
                    else valid = false;
                    break;
                }
                case "stock":
                {
                    if (TryWhole(value, line, d, allowZero: true, out var parsed)) stock = parsed;
                    else valid = false;
                    break;
                }
                default:
                    d.Add(Error(line, option.Column, option.Length,
                        $"Unknown option '{option.Text}'. Use barcode, plu, cost, price, stock, category or quick."));
                    valid = false;
                    break;
            }
        }

        if (!valid)
            return null;

        if (price is null)
            return Fail(d, line, t[0], "A product needs a price, for example: price 300");

        if (category is null)
            d.Add(Warning(line, t[0].Column, t[0].Length, $"No category given. '{DefaultCategory}' will be used."));

        return new ProductStatement(line, t[1].Text.Trim(), barcode, plu, cost, price.Value, stock, category, quick);
    }

    private static ScriptStatement? ParseStock(int line, List<Token> t, List<ScriptDiagnostic> d)
    {
        const string usage = "Use: stock \"Product\" in|out|set <quantity> [note \"text\"]";

        if (t.Count < 4)
            return Fail(d, line, t[^1], usage);

        StockAction action;
        switch (t[2].Text.ToLowerInvariant())
        {
            case "in": action = StockAction.In; break;
            case "out": action = StockAction.Out; break;
            case "set": action = StockAction.Set; break;
            default:
                return Fail(d, line, t[2], $"'{t[2].Text}' is not valid here. Use in, out or set.");
        }

        if (!TryWhole(t[3], line, d, allowZero: action == StockAction.Set, out var quantity))
            return null;

        string? note = null;
        if (t.Count > 4)
        {
            if (t[4].Text.ToLowerInvariant() != "note" || t.Count != 6)
                return Fail(d, line, t[4], usage);
            note = Blank(t[5].Text);
        }

        return new StockStatement(line, t[1].Text.Trim(), action, quantity, note);
    }

    private static ScriptStatement? ParsePrice(int line, List<Token> t, List<ScriptDiagnostic> d)
    {
        const string usage = "Use: price \"Product\" <amount> [cost <amount>]";

        if (t.Count < 3)
            return Fail(d, line, t[^1], usage);

        if (!TryAmount(t[2], line, d, out var price))
            return null;

        decimal? cost = null;
        if (t.Count > 3)
        {
            if (t[3].Text.ToLowerInvariant() != "cost" || t.Count != 5)
                return Fail(d, line, t[3], usage);
            if (!TryAmount(t[4], line, d, out var parsedCost))
                return null;
            cost = parsedCost;
        }

        return new PriceStatement(line, t[1].Text.Trim(), price, cost);
    }

    private static ScriptStatement? ParseQuick(int line, List<Token> t, List<ScriptDiagnostic> d)
    {
        const string usage = "Use: quick \"Product\" on|off";

        if (t.Count != 3)
            return Fail(d, line, t[^1], usage);

        switch (t[2].Text.ToLowerInvariant())
        {
            case "on" or "yes" or "true":
                return new QuickStatement(line, t[1].Text.Trim(), true);
            case "off" or "no" or "false":
                return new QuickStatement(line, t[1].Text.Trim(), false);
            default:
                return Fail(d, line, t[2], $"'{t[2].Text}' is not valid here. Use on or off.");
        }
    }

    private static ScriptStatement? ParseDeactivate(int line, List<Token> t, List<ScriptDiagnostic> d)
    {
        if (t.Count != 2)
            return Fail(d, line, t[^1], "Use: deactivate \"Product\"");

        return new DeactivateStatement(line, t[1].Text.Trim());
    }

    // ---------------------------------------------------------------- helpers

    private static bool TryAmount(Token token, int line, List<ScriptDiagnostic> d, out decimal value)
    {
        if (decimal.TryParse(token.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value))
        {
            value = decimal.Round(value, 2);
            return true;
        }

        d.Add(Error(line, token.Column, token.Length,
            $"'{token.Text}' is not a valid amount. Use digits only, for example 250 or 249.50."));
        return false;
    }

    private static bool TryWhole(Token token, int line, List<ScriptDiagnostic> d, bool allowZero, out int value)
    {
        if (int.TryParse(token.Text, NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
            (allowZero || value > 0))
            return true;

        d.Add(Error(line, token.Column, token.Length,
            allowZero
                ? $"'{token.Text}' is not a valid quantity. Use a whole number such as 0 or 24."
                : $"'{token.Text}' is not a valid quantity. Use a whole number greater than zero."));
        return false;
    }

    private static string? Blank(string text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static ScriptStatement? Fail(List<ScriptDiagnostic> d, int line, Token token, string message)
    {
        d.Add(Error(line, token.Column, token.Length, message));
        return null;
    }

    private static ScriptDiagnostic Error(int line, int column, int length, string message) =>
        new(line, column, Math.Max(1, length), ScriptDiagnostic.ErrorSeverity, message);

    private static ScriptDiagnostic Warning(int line, int column, int length, string message) =>
        new(line, column, Math.Max(1, length), ScriptDiagnostic.WarningSeverity, message);
}
