// Runs macro code step by step. It does nothing to the PC itself: that is asked of an IMacroWorld, so tests can use a pretend one.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MacroKit
{
    /// <summary>What code can see and do. The real one is Engine/CodeKey.cs.</summary>
    public interface IMacroWorld
    {
        /// <summary>One of MacroProgram.KnownNames, such as the time or the volume.</summary>
        object Look(string name);
        /// <summary>Does one command, such as "open" with the text "spotify".</summary>
        Task Do(string command, string text, CancellationToken stop);
        /// <summary>Runs a line of PowerShell. Gives back what it printed, or null if that is not wanted.</summary>
        Task<string> PowerShell(string script, IReadOnlyDictionary<string, object> values, bool wantAnswer, CancellationToken stop);
    }

    /// <summary>Runs the steps of one block.</summary>
    public class MacroRunner
    {
        readonly IMacroWorld world;
        readonly ConcurrentDictionary<string, object> values;   // what "set" and "read" have filled in, kept between presses
        readonly CancellationToken stop;

        public MacroRunner(IMacroWorld world, ConcurrentDictionary<string, object> values, CancellationToken stop)
        {
            this.world = world;
            this.values = values;
            this.stop = stop;
        }

        public object ValueOf(string name)
        {
            if (values.TryGetValue(name, out var value))
            {
                return value;
            }
            return Array.IndexOf(MacroProgram.KnownNames, name) >= 0 ? world.Look(name) : "";
        }

        /// <summary>Runs the steps one after the other. False = the code said "stop".</summary>
        public async Task<bool> Run(List<MacroStep> steps)
        {
            foreach (var step in steps)
            {
                stop.ThrowIfCancellationRequested();
                try
                {
                    if (!await RunStep(step))
                    {
                        return false;
                    }
                }
                catch (MacroError error) when (error.Line == 0)
                {
                    throw new MacroError(error.Message, step.Line);
                }
                catch (Exception error) when (error is not (MacroError or OperationCanceledException))
                {
                    throw new MacroError(error.Message, step.Line);
                }
            }
            return true;
        }

        async Task<bool> RunStep(MacroStep step)
        {
            switch (step.Command)
            {
                case "stop":
                    return false;
                case "set":
                    values[step.Name] = step.Value.Work(ValueOf);
                    return true;
                case "read":
                    values[step.Name] = (await world.PowerShell(step.Script, values, true, stop) ?? "").Trim();
                    return true;
                case "run":
                    await world.PowerShell(step.Script, values, false, stop);
                    return true;
                case "wait" when step.Value != null:
                    while (!MacroExpression.IsYes(step.Value.Work(ValueOf)))
                    {
                        await Task.Delay(200, stop);
                    }
                    return true;
                case "wait":
                    {
                        var text = step.Text.Fill(ValueOf);
                        await Task.Delay(MacroProgram.ReadTime(text) ?? throw new MacroError("\"" + text + "\" is not a time"), stop);
                        return true;
                    }
                case "if":
                    return await Run(MacroExpression.IsYes(step.Value.Work(ValueOf)) ? step.Inside : step.Otherwise);
                case "while":
                    while (MacroExpression.IsYes(step.Value.Work(ValueOf)))
                    {
                        if (!await RunRound(step))
                        {
                            return false;
                        }
                    }
                    return true;
                case "repeat":
                    {
                        double times = step.Value == null ? double.PositiveInfinity : MacroExpression.ToNumber(step.Value.Work(ValueOf));
                        for (double done = 0; done < times; done++)
                        {
                            if (!await RunRound(step))
                            {
                                return false;
                            }
                        }
                        return true;
                    }
                default:
                    await world.Do(step.Command, step.Text.Fill(ValueOf), stop);
                    return true;
            }
        }

        // once around a loop. The short pause keeps a loop without a "wait" from taking over the PC
        async Task<bool> RunRound(MacroStep step)
        {
            if (!await Run(step.Inside))
            {
                return false;
            }
            await Task.Delay(10, stop);
            return true;
        }
    }
}
