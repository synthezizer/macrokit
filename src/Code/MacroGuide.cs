// The help and the examples shown next to the code. Every example is checked by the tests, so it has to be real code.
namespace MacroKit
{
    /// <summary>Help for the code window.</summary>
    public static class MacroGuide
    {
        public static readonly (string title, string[] lines)[] Help =
        {
            ("do things", new[]
            {
                "open spotify|an app, file or website",
                "press ctrl+shift+m|a hotkey",
                "type hello\\n|\\n is enter",
                "volume 30|or +5, -5, mute, unmute",
                "mic mute|or unmute, toggle",
                "page main|show a page",
                "do lock pc|any action, by its name",
                "scene gameplay|a scene in obs",
                "do go live|or: record, save clip",
                "effect rain|the moving background",
                "brightness 50|10 to 100",
                "run <powershell>|any windows command",
            }),
            ("show on the key", new[]
            {
                "show {time}|big text",
                "note hours left|small text",
                "bar 40|a level, 0 to 100",
                "icon heart|names: see \"pick icon\"",
            }),
            ("decide and repeat", new[]
            {
                "wait 2s|500ms, 2s, 5m, 1h",
                "wait until app == \"spotify\"|",
                "if volume > 50|else if, else, end",
                "repeat 3|or: repeat forever, end",
                "while playing|end",
                "stop|ends the code",
            }),
            ("run by itself", new[]
            {
                "every 10s|end",
                "when app == \"discord\"|once, when it becomes true. end",
                "at start|when macrokit starts. end",
            }),
            ("remember", new[]
            {
                "set count = count + 1|",
                "read x from <powershell>|what the command prints",
                "show {count}|{ } puts a value in a text",
                "run echo $count|in powershell: $ and the name",
            }),
            ("values", new[]
            {
                "time date day|\"08:00\" \"2026-01-31\" \"monday\"",
                "hour minute second|",
                "app|the app in front, \"chrome\"",
                "volume muted mic_muted|",
                "cpu ram|0 to 100",
                "song artist playing|from spotify",
                "live recording scene|from obs",
                "random(1, 6) round(x)|also length(x), lower(x)",
                "== != < > contains|and, or, not, + - * / %",
            }),
        };

        public static readonly (string name, string code)[] Examples =
        {
            ("counter", """
                # counts your presses
                set count = count + 1
                show {count}
                note presses
                """),
            ("live cpu", """
                # shows the load, press for the task manager
                every 2s
                  show {cpu}%
                  note CPU
                  bar {cpu}
                end
                do task manager
                """),
            ("focus timer", """
                # 25 minutes. Press again to stop it
                set left = 25
                repeat 25
                  show {left}
                  note min left
                  wait 1m
                  set left = left - 1
                end
                show done
                note
                """),
            ("daily note", """
                # opens notepad and starts today's note
                open notepad
                wait until app == "notepad"
                wait 300ms
                type {day} {date}\n
                """),
            ("quiet for calls", """
                # turns the sound down when discord comes to the front
                when app == "discord"
                  set before = volume
                  volume 20
                end
                # press to put it back
                if before > 0
                  volume {before}
                end
                """),
            ("start stream", """
                # goes live and leaves the starting scene after 5 minutes
                # put in the names of your own scenes
                if live
                  show live already
                  stop
                end
                scene starting soon
                do go live
                set left = 5
                repeat 5
                  show {left}
                  note to start
                  wait 1m
                  set left = left - 1
                end
                scene gameplay
                show
                note
                """),
            ("free space", """
                # asks windows, once a minute
                every 1m
                  read free from [math]::Round((Get-PSDrive C).Free / 1GB)
                  show {free}
                  note GB free
                end
                """),
            ("dice", """
                repeat 8
                  show {random(1, 6)}
                  wait 80ms
                end
                """),
        };
    }
}
