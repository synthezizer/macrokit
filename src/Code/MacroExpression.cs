// Sums, comparisons and names in macro code, such as: count + 1   or   app == "discord" and hour > 17
using System;
using System.Collections.Generic;
using System.Globalization;

namespace MacroKit
{
    /// <summary>Something is wrong in the code. The message is meant for the person who wrote it.</summary>
    public class MacroError : Exception
    {
        public int Line;

        public MacroError(string message, int line = 0) : base(message)
        {
            Line = line;
        }

        public string Text => (Line > 0 ? "line " + Line + ": " : "") + Message;
    }

    /// <summary>One sum or comparison. A value is a number (double), a text (string) or yes/no (bool).</summary>
    public class MacroExpression
    {
        delegate object Part(Func<string, object> valueOf);

        /// <summary>All names used in it, so that typing mistakes are found before the code runs.</summary>
        public readonly List<string> Names = new();

        readonly string text;
        readonly Part whole;
        int position;

        public MacroExpression(string source)
        {
            text = source;
            if (text.Trim() == "")
            {
                throw new MacroError("something is missing here");
            }
            whole = ReadOr();
            SkipSpaces();
            if (position < text.Length)
            {
                throw new MacroError("can't read \"" + text[position..].Trim() + "\"");
            }
        }

        public object Work(Func<string, object> valueOf) => whole(valueOf);

        // ---- reading, from the loosest sign (or) to the tightest (a single value) ----
        Part ReadOr()
        {
            var left = ReadAnd();
            while (TakeWord("or"))
            {
                var first = left;
                var second = ReadAnd();
                left = valueOf => IsYes(first(valueOf)) || IsYes(second(valueOf));
            }
            return left;
        }

        Part ReadAnd()
        {
            var left = ReadNot();
            while (TakeWord("and"))
            {
                var first = left;
                var second = ReadNot();
                left = valueOf => IsYes(first(valueOf)) && IsYes(second(valueOf));
            }
            return left;
        }

        Part ReadNot()
        {
            if (TakeWord("not"))
            {
                if (++depth > 100)
                {
                    throw new MacroError("this is nested too deeply");
                }
                var value = ReadNot();
                depth--;
                return valueOf => !IsYes(value(valueOf));
            }
            return ReadComparison();
        }

        Part ReadComparison()
        {
            var left = ReadSum();
            foreach (var sign in new[] { "==", "!=", "<=", ">=", "<", ">", "=" })
            {
                if (Take(sign))
                {
                    var right = ReadSum();
                    return valueOf => Compare(left(valueOf), sign, right(valueOf));
                }
            }
            if (TakeWord("contains"))
            {
                var right = ReadSum();
                return valueOf => ToText(left(valueOf)).Contains(ToText(right(valueOf)), StringComparison.OrdinalIgnoreCase);
            }
            return left;
        }

        Part ReadSum()
        {
            var left = ReadProduct();
            while (true)
            {
                var first = left;
                if (Take("+"))
                {
                    var second = ReadProduct();
                    left = valueOf => Add(first(valueOf), second(valueOf));
                }
                else if (Take("-"))
                {
                    var second = ReadProduct();
                    left = valueOf => ToNumber(first(valueOf)) - ToNumber(second(valueOf));
                }
                else
                {
                    return left;
                }
            }
        }

        Part ReadProduct()
        {
            var left = ReadValue();
            while (true)
            {
                var first = left;
                if (Take("*"))
                {
                    var second = ReadValue();
                    left = valueOf => ToNumber(first(valueOf)) * ToNumber(second(valueOf));
                }
                else if (Take("/"))
                {
                    var second = ReadValue();
                    left = valueOf => ToNumber(first(valueOf)) / NotZero(ToNumber(second(valueOf)));
                }
                else if (Take("%"))
                {
                    var second = ReadValue();
                    left = valueOf => ToNumber(first(valueOf)) % NotZero(ToNumber(second(valueOf)));
                }
                else
                {
                    return left;
                }
            }
        }

        Part ReadValue()
        {
            if (++depth > 100)
            {
                throw new MacroError("this is nested too deeply");
            }
            try
            {
                return ReadSingleValue();
            }
            finally
            {
                depth--;
            }
        }

        int depth;

        Part ReadSingleValue()
        {
            SkipSpaces();
            if (position >= text.Length)
            {
                throw new MacroError("something is missing at the end");
            }
            if (Take("-"))
            {
                var value = ReadValue();
                return valueOf => -ToNumber(value(valueOf));
            }
            if (Take("("))
            {
                var inside = ReadOr();
                Need(")");
                return inside;
            }
            char letter = text[position];
            if (letter == '"')
            {
                int end = text.IndexOf('"', position + 1);
                if (end < 0)
                {
                    throw new MacroError("a text has no closing \"");
                }
                var words = text.Substring(position + 1, end - position - 1);
                position = end + 1;
                return _ => words;
            }
            int start = position;
            if (char.IsAsciiDigit(letter))
            {
                while (position < text.Length && (char.IsAsciiDigit(text[position]) || text[position] == '.'))
                {
                    position++;
                }
                if (!double.TryParse(text[start..position], NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
                {
                    throw new MacroError("\"" + text[start..position] + "\" is not a number");
                }
                return _ => number;
            }
            var name = ReadName();
            if (name == "")
            {
                throw new MacroError("can't read \"" + text[position..].Trim() + "\"");
            }
            if (name is "true" or "false")
            {
                return _ => name == "true";
            }
            if (Take("("))
            {
                return ReadFunction(name);
            }
            Names.Add(name);
            return valueOf => valueOf(name);
        }

        Part ReadFunction(string name)
        {
            var first = ReadOr();
            if (name == "random")
            {
                Need(",");
                var last = ReadOr();
                Need(")");
                return valueOf =>
                {
                    double from = Math.Ceiling(ToNumber(first(valueOf))), to = Math.Floor(ToNumber(last(valueOf)));
                    return from + Math.Floor(Random.Shared.NextDouble() * (Math.Max(from, to) - from + 1));
                };
            }
            Need(")");
            return name switch
            {
                "round" => valueOf => Math.Round(ToNumber(first(valueOf)), MidpointRounding.AwayFromZero),
                "length" => valueOf => (double)ToText(first(valueOf)).Length,
                "lower" => valueOf => ToText(first(valueOf)).ToLowerInvariant(),
                _ => throw new MacroError("there is no \"" + name + "( )\". There is random, round, length and lower")
            };
        }

        // ---- small reading helpers ----
        void SkipSpaces()
        {
            while (position < text.Length && char.IsWhiteSpace(text[position]))
            {
                position++;
            }
        }

        bool Take(string sign)
        {
            SkipSpaces();
            if (string.CompareOrdinal(text, position, sign, 0, sign.Length) != 0)
            {
                return false;
            }
            position += sign.Length;
            return true;
        }

        bool TakeWord(string word)
        {
            SkipSpaces();
            int start = position;
            if (ReadName() == word)
            {
                return true;
            }
            position = start;
            return false;
        }

        void Need(string sign)
        {
            if (!Take(sign))
            {
                throw new MacroError("a \"" + sign + "\" is missing");
            }
        }

        string ReadName()
        {
            int start = position;
            while (position < text.Length && (char.IsAsciiLetter(text[position]) || text[position] == '_' || position > start && char.IsAsciiDigit(text[position])))
            {
                position++;
            }
            return text[start..position].ToLowerInvariant();
        }

        // ---- working with values ----
        public static string ToText(object value) => value switch
        {
            null => "",
            bool yes => yes ? "true" : "false",
            double number => number.ToString("0.##", CultureInfo.InvariantCulture),
            _ => value.ToString()
        };

        /// <summary>A name that has no value yet counts as 0, so "count + 1" works the first time.</summary>
        public static double ToNumber(object value)
        {
            if (IsNumber(value, out double number))
            {
                return number;
            }
            var words = ToText(value);
            return words == "" ? 0 : throw new MacroError("\"" + (words.Length > 30 ? words[..30] + "..." : words) + "\" is not a number");
        }

        static bool IsNumber(object value, out double number)
        {
            number = value is double already ? already : 0;
            return value is double || value is string words && double.TryParse(words.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);
        }

        public static bool IsYes(object value) => value switch
        {
            bool yes => yes,
            double number => number != 0,
            _ => ToText(value) is not ("" or "0" or "false")
        };

        static double NotZero(double number) => number != 0 ? number : throw new MacroError("can't divide by 0");

        // numbers are added up, anything else is put one after the other
        static object Add(object first, object second)
        {
            bool numbers = (IsNumber(first, out _) || ToText(first) == "") && (IsNumber(second, out _) || ToText(second) == "");
            return numbers && (ToText(first) + ToText(second)) != "" ? ToNumber(first) + ToNumber(second) : ToText(first) + ToText(second);
        }

        static bool Compare(object first, string sign, object second)
        {
            int order = IsNumber(first, out double left) && IsNumber(second, out double right)
                ? left.CompareTo(right)
                : string.Compare(ToText(first), ToText(second), StringComparison.OrdinalIgnoreCase);
            return sign switch
            {
                "==" or "=" => order == 0,
                "!=" => order != 0,
                "<" => order < 0,
                ">" => order > 0,
                "<=" => order <= 0,
                _ => order >= 0
            };
        }
    }

    /// <summary>A text with values in it, such as: hello {name}</summary>
    public class MacroText
    {
        readonly List<object> pieces = new();   // string = as it is, MacroExpression = worked out when the code runs
        public readonly List<string> Names = new();
        public bool IsFixed => Names.Count == 0 && !pieces.Exists(piece => piece is MacroExpression);

        public MacroText(string source)
        {
            int position = 0;
            while (position < source.Length)
            {
                int open = source.IndexOf('{', position);
                if (open < 0)
                {
                    open = source.Length;
                }
                pieces.Add(source[position..open]);
                if (open == source.Length)
                {
                    break;
                }
                if (open + 1 < source.Length && source[open + 1] == '{')
                {
                    pieces.Add("{");
                    position = open + 2;
                    continue;
                }
                int close = source.IndexOf('}', open);
                if (close < 0)
                {
                    throw new MacroError("a { has no closing }. For a plain { write {{");
                }
                var value = new MacroExpression(source[(open + 1)..close]);
                pieces.Add(value);
                Names.AddRange(value.Names);
                position = close + 1;
            }
        }

        public string Fill(Func<string, object> valueOf) =>
            string.Concat(pieces.ConvertAll(piece => piece is MacroExpression value ? MacroExpression.ToText(value.Work(valueOf)) : (string)piece));
    }
}
