// Reads macro code: turns the lines someone typed into steps, and says in plain words what is wrong and where.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Input;

namespace MacroKit
{
    /// <summary>One line of code, together with the lines inside it for "if" and "repeat".</summary>
    public class MacroStep
    {
        public int Line;
        public string Command;
        public MacroText Text;               // what comes after the command
        public MacroExpression Value;        // for set, if, while, repeat and "wait until"
        public string Name;                  // for set and read: the name that gets the value
        public string Script;                // for run and read: the PowerShell line, exactly as typed
        public List<MacroStep> Inside = new(), Otherwise = new();
    }

    /// <summary>When a part of the code runs.</summary>
    public enum MacroMoment
    {
        Press, Start, Every, When
    }

    /// <summary>Steps that run together, at one moment.</summary>
    public class MacroBlock
    {
        public MacroMoment Moment;
        public TimeSpan Every;
        public MacroExpression When;
        public int Line;
        public List<MacroStep> Steps = new();
    }

    /// <summary>All the code of one key.</summary>
    public class MacroProgram
    {
        /// <summary>Things code can ask for at any time. What they mean is in Engine/CodeKey.cs.</summary>
        public static readonly string[] KnownNames =
        {
            "time", "date", "day", "hour", "minute", "second", "app", "volume", "muted", "mic_muted", "cpu", "ram", "song", "artist", "playing", "live", "recording", "scene"
        };

        // commands that are followed by a text
        static readonly string[] TextCommands = { "open", "press", "type", "page", "volume", "mic", "do", "scene", "effect", "brightness", "show", "note", "bar", "icon" };
        static readonly string[] AllCommands = TextCommands.Concat(new[]
        {
            "set", "read", "run", "wait", "if", "else", "repeat", "while", "stop", "end", "every", "when", "at"
        }).ToArray();

        /// <summary>What runs when the key is pressed: everything that is not inside every, when or at start.</summary>
        public readonly MacroBlock OnPress = new();
        /// <summary>The parts that run without a press.</summary>
        public readonly List<MacroBlock> ByItself = new();
        /// <summary>The names this code uses, so MacroKit only looks up what is needed.</summary>
        public readonly HashSet<string> Names = new();
        /// <summary>What is wrong with the code. Null = nothing.</summary>
        public readonly MacroError Error;

        readonly string[] lines;
        readonly HashSet<string> ownNames = new();
        readonly List<(string name, int line)> usedNames = new();
        int next;   // the line that is read next, counted from 0

        public MacroProgram(string code)
        {
            lines = (code ?? "").Replace("\r", "").Split('\n');
            try
            {
                while (next < lines.Length)
                {
                    ReadOutside();
                }
                foreach (var (name, line) in usedNames)
                {
                    if (!ownNames.Contains(name) && !KnownNames.Contains(name))
                    {
                        throw new MacroError("nothing is called \"" + name + "\"." + Suggest(name, KnownNames.Concat(ownNames)) + " A text needs \" around it", line);
                    }
                    Names.Add(name);
                }
            }
            catch (MacroError error)
            {
                Error = error.Line > 0 ? error : new MacroError(error.Message, next);
            }
        }

        // ---- lines ----
        // one line outside of any block
        void ReadOutside()
        {
            var (command, rest) = Split(lines[next]);
            int line = next + 1;
            var block = new MacroBlock { Line = line };
            switch (command)
            {
                case "every":
                    next++;
                    block.Moment = MacroMoment.Every;
                    block.Every = ReadTime(rest) ?? throw new MacroError("write a time, such as: every 10s", line);
                    if (block.Every < TimeSpan.FromSeconds(1))
                    {
                        throw new MacroError("\"every\" can't be shorter than 1s", line);
                    }
                    break;
                case "when":
                    next++;
                    block.Moment = MacroMoment.When;
                    block.When = Expression(rest, line);
                    break;
                case "at" when rest.Equals("start", StringComparison.OrdinalIgnoreCase):
                    next++;
                    block.Moment = MacroMoment.Start;
                    break;
                case "at":
                    throw new MacroError("there is only \"at start\". For a time of day: when time == \"08:00\"", line);
                case "end":
                    throw new MacroError("this \"end\" is one too many", line);
                default:
                    if (ReadStep(0) is { } step)
                    {
                        OnPress.Steps.Add(step);
                    }
                    return;
            }
            block.Steps = ReadUntilEnd(line, command, 0);
            ByItself.Add(block);
        }

        // the lines inside a block, up to and including its "end"
        List<MacroStep> ReadUntilEnd(int openLine, string opener, int depth)
        {
            var steps = new List<MacroStep>();
            while (next < lines.Length)
            {
                if (Split(lines[next]).command == "end")
                {
                    next++;
                    return steps;
                }
                if (ReadStep(depth + 1) is { } step)
                {
                    steps.Add(step);
                }
            }
            throw new MacroError("this \"" + opener + "\" has no \"end\"", openLine);
        }

        // one line and everything inside it. Null = an empty line or a remark
        MacroStep ReadStep(int depth)
        {
            var (command, rest) = Split(lines[next]);
            int line = ++next;
            if (command == "" || command[0] == '#')
            {
                return null;
            }
            if (depth > 30)
            {
                throw new MacroError("this is nested too deeply", line);
            }
            var step = new MacroStep { Line = line, Command = command };
            switch (command)
            {
                case "stop":
                    if (rest != "")
                    {
                        throw new MacroError("\"stop\" stands alone", line);
                    }
                    break;
                case "set":
                    {
                        var match = Regex.Match(rest, @"^([A-Za-z_][A-Za-z0-9_]*)\s*=(?!=)(.*)$");
                        if (!match.Success)
                        {
                            throw new MacroError("write it like this: set count = 5", line);
                        }
                        step.Name = OwnName(match.Groups[1].Value, line);
                        step.Value = Expression(match.Groups[2].Value, line);
                        break;
                    }
                case "read":
                    {
                        var match = Regex.Match(rest, @"^([A-Za-z_][A-Za-z0-9_]*)\s+from\s+(.+)$", RegexOptions.IgnoreCase);
                        if (!match.Success)
                        {
                            throw new MacroError("write it like this: read answer from Get-Date", line);
                        }
                        step.Name = OwnName(match.Groups[1].Value, line);
                        step.Script = match.Groups[2].Value;
                        break;
                    }
                case "run":
                    step.Script = rest != "" ? rest : throw new MacroError("write what to run after \"run\"", line);
                    break;
                case "wait":
                    if (Split(rest).command == "until")
                    {
                        step.Value = Expression(Split(rest).rest, line);
                        break;
                    }
                    step.Text = Text(rest, line);
                    if (rest == "" || step.Text.IsFixed && ReadTime(rest) == null)
                    {
                        throw new MacroError("write a time, such as: wait 2s  or  wait 500ms", line);
                    }
                    break;
                case "while":
                    step.Value = Expression(rest, line);
                    step.Inside = ReadUntilEnd(line, command, depth);
                    break;
                case "repeat":
                    if (!rest.Equals("forever", StringComparison.OrdinalIgnoreCase))
                    {
                        step.Value = Expression(rest, line);
                    }
                    step.Inside = ReadUntilEnd(line, command, depth);
                    break;
                case "if":
                    step.Value = Expression(rest, line);
                    ReadIf(step, depth);
                    break;
                case "else":
                    throw new MacroError("this \"else\" has no \"if\"", line);
                case "every" or "when" or "at":
                    throw new MacroError("\"" + command + "\" can't be inside another block. Is an \"end\" missing above?", line);
                default:
                    if (!TextCommands.Contains(command))
                    {
                        throw new MacroError("there is no command \"" + command + "\"." + Suggest(command, AllCommands), line);
                    }
                    step.Text = Text(rest, line);
                    if (step.Text.IsFixed)
                    {
                        CheckText(command, rest, line);
                    }
                    break;
            }
            return step;
        }

        // if ... else if ... else ... end, with one "end" for all of them
        void ReadIf(MacroStep step, int depth)
        {
            var steps = step.Inside;
            while (next < lines.Length)
            {
                var (command, rest) = Split(lines[next]);
                if (command == "end")
                {
                    next++;
                    return;
                }
                if (command == "else" && steps == step.Inside)
                {
                    var (word, condition) = Split(rest);
                    if (word == "if")
                    {
                        int line = ++next;
                        if (depth > 30)
                        {
                            throw new MacroError("too many \"else if\"", line);
                        }
                        var other = new MacroStep { Line = line, Command = "if", Value = Expression(condition, line) };
                        step.Otherwise.Add(other);
                        ReadIf(other, depth + 1);
                        return;
                    }
                    if (rest != "")
                    {
                        throw new MacroError("write \"else\" alone, or \"else if\"", next + 1);
                    }
                    next++;
                    steps = step.Otherwise;
                }
                else if (ReadStep(depth + 1) is { } inner)
                {
                    steps.Add(inner);
                }
            }
            throw new MacroError("this \"if\" has no \"end\"", step.Line);
        }

        // ---- pieces of a line ----
        static (string command, string rest) Split(string line)
        {
            var parts = line.Trim().Split((char[])null, 2, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 0 ? ("", "") : (parts[0].ToLowerInvariant(), parts.Length > 1 ? parts[1].Trim() : "");
        }

        MacroExpression Expression(string source, int line)
        {
            try
            {
                var value = new MacroExpression(source);
                usedNames.AddRange(value.Names.Select(name => (name, line)));
                return value;
            }
            catch (MacroError error)
            {
                throw new MacroError(error.Message, line);
            }
        }

        MacroText Text(string source, int line)
        {
            try
            {
                var text = new MacroText(source);
                usedNames.AddRange(text.Names.Select(name => (name, line)));
                return text;
            }
            catch (MacroError error)
            {
                throw new MacroError(error.Message, line);
            }
        }

        string OwnName(string name, int line)
        {
            name = name.ToLowerInvariant();
            if (KnownNames.Contains(name) || name is "true" or "false" or "and" or "or" or "not" or "contains")
            {
                throw new MacroError("\"" + name + "\" already means something, pick another name", line);
            }
            ownNames.Add(name);
            return name;
        }

        // mistakes that can be seen without running the code
        static void CheckText(string command, string text, int line)
        {
            if (text == "" && command is not ("show" or "note" or "bar" or "icon"))
            {
                throw new MacroError("something is missing after \"" + command + "\"", line);
            }
            if (command == "press" && Hotkey(text) == null)
            {
                throw new MacroError("\"" + text + "\" is not a key MacroKit knows. Write it like this: press ctrl+shift+m", line);
            }
            if (command == "do" && ActionNamed(text) == null)
            {
                throw new MacroError("there is no action \"" + text + "\"." + Suggest(text, ActionCatalog.All.Where(CanDo).Select(action => action.Name)), line);
            }
            if (command == "icon" && text != "" && !Draw.Names.Contains(text))
            {
                throw new MacroError("there is no icon \"" + text + "\"." + Suggest(text, Draw.Names), line);
            }
            if (command == "effect" && !Effects.Names.Contains(text))
            {
                throw new MacroError("there is no effect \"" + text + "\". There is " + string.Join(", ", Effects.Names), line);
            }
        }

        /// <summary>Reads "500ms", "2s", "5m" or "1h". A bare number is milliseconds. Null = not a time.</summary>
        public static TimeSpan? ReadTime(string text)
        {
            var match = Regex.Match(text.Trim(), @"^(\d{1,9}(?:\.\d{1,3})?)\s*(ms|s|m|h)?$", RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                return null;
            }
            double number = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            double milliseconds = number * match.Groups[2].Value.ToLowerInvariant() switch
            {
                "s" => 1000,
                "m" => 60_000,
                "h" => 3_600_000,
                _ => 1
            };
            return milliseconds <= TimeSpan.FromDays(7).TotalMilliseconds ? TimeSpan.FromMilliseconds(milliseconds) : null;
        }

        /// <summary>Turns "ctrl+1" or "esc" into the names Windows uses. Null = a key that does not exist.</summary>
        public static string Hotkey(string text)
        {
            var parts = text.Split('+', StringSplitOptions.TrimEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i].ToLowerInvariant();
                part = part switch
                {
                    "esc" => "Escape",
                    "del" => "Delete",
                    "ins" => "Insert",
                    "backspace" => "Back",
                    "control" => "ctrl",
                    "windows" => "win",
                    _ => part.Length == 1 && char.IsAsciiDigit(part[0]) ? "D" + part : part
                };
                bool known = part is "ctrl" or "shift" or "alt" or "win" || part != "" && !char.IsAsciiDigit(part[0]) && part[0] != '-' && !part.Contains(',')
                    && Enum.TryParse<Key>(part, true, out var key) && key != Key.None;
                if (!known)
                {
                    return null;
                }
                parts[i] = part;
            }
            return string.Join("+", parts);
        }

        /// <summary>Actions that need nothing filled in, so code can use them by name.</summary>
        public static bool CanDo(ActionInfo action) =>
            action.Category is not ("info" or "advanced") && action.Id is not ("none" or "obs.health") && action.Fields.All(field => field.Kind == "bool" || field.Default != "");

        public static ActionInfo ActionNamed(string name) =>
            ActionCatalog.All.FirstOrDefault(action => CanDo(action) && action.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

        // " Did you mean ...?" for the closest word, or nothing if none is close
        static string Suggest(string word, IEnumerable<string> known)
        {
            var best = known.Select(name => (name, distance: Distance(word.ToLowerInvariant(), name.ToLowerInvariant()))).OrderBy(pair => pair.distance).FirstOrDefault();
            return best.name != null && best.distance <= (word.Length < 4 ? 1 : 2) ? " Did you mean \"" + best.name + "\"?" : "";
        }

        // how many letters have to change to get from one word to the other
        static int Distance(string from, string to)
        {
            if (from.Length > 40)
            {
                return int.MaxValue;
            }
            var row = Enumerable.Range(0, to.Length + 1).ToArray();
            for (int i = 1; i <= from.Length; i++)
            {
                int corner = row[0];
                row[0] = i;
                for (int j = 1; j <= to.Length; j++)
                {
                    int above = row[j];
                    row[j] = Math.Min(Math.Min(row[j], row[j - 1]) + 1, corner + (from[i - 1] == to[j - 1] ? 0 : 1));
                    corner = above;
                }
            }
            return row[^1];
        }
    }
}
