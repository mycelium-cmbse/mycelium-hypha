// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;

    // A container engine for the tests: this assembly's own executable, copied as podman or docker. It logs
    // each command line, keeps the images it has "pulled" in a file, and runs the hypha this solution built
    // for "run", so that the launcher can be tested as a process without a real engine.
    internal static class FakeEngine
    {
        public const string StateVariable = "FAKE_ENGINE_STATE";

        // An error the fake gives instead of pulling.
        public const string RefusalVariable = "FAKE_ENGINE_REFUSAL";

        // An error the fake gives instead of running a container, as an engine does that starts but refuses it.
        public const string RunRefusalVariable = "FAKE_ENGINE_RUN_REFUSAL";

        // What the fake does slowly, as an engine in trouble does: "image", "pull" or "run", never answering,
        // or "pull" followed by the seconds it takes.
        public const string StallVariable = "FAKE_ENGINE_STALL";

        // An image the fake never answers about, and one it refuses to pull without a word.
        public const string Hanging = "hanging";
        public const string Silent = "silent";

        public static int Main(string[] args)
        {
            if (args[^1] == Hanging)
            {
                Thread.Sleep(Timeout.Infinite);
            }

            if (args[^1] == Silent)
            {
                return 3;
            }

            var state = Environment.GetEnvironmentVariable(StateVariable)!;
            var images = Path.Combine(state, "images");
            File.AppendAllLines(Path.Combine(state, "log"), [string.Join(' ', args)]);

            var stall = (Environment.GetEnvironmentVariable(StallVariable) ?? string.Empty).Split(' ');
            if (stall[0] == args[0])
            {
                Thread.Sleep(stall.Length == 2 ? TimeSpan.FromSeconds(int.Parse(stall[1], CultureInfo.InvariantCulture)) : Timeout.InfiniteTimeSpan);
            }

            switch (args)
            {
                case ["image", "inspect", var image]:
                    return File.Exists(images) && File.ReadAllLines(images).Contains(image) ? 0 : 125;

                case ["pull", "--quiet", var image]:
                    if (Environment.GetEnvironmentVariable(RefusalVariable) is { Length: > 0 } refusal)
                    {
                        Console.Error.WriteLine($"Trying to pull...\n{refusal}");

                        return 125;
                    }

                    File.AppendAllLines(images, [image]);

                    // A pull writes the image's id, which must not reach the launcher's client.
                    Console.WriteLine("0123456789ab");

                    return 0;

                case ["run", ..] when Environment.GetEnvironmentVariable(RunRefusalVariable) is { Length: > 0 } reason:
                    Console.Error.WriteLine(reason);

                    return 126;

                case ["run", ..]:
                    var start = new ProcessStartInfo(TestHypha.Executable().FullName, args.SkipWhile(argument => argument != "serve"));
                    start.Environment["HYPHA_HOME"] = state;

                    // As a real engine does: the container sees only the variables it is given, by name with
                    // this machine's value, or with a value of their own.
                    start.Environment.Remove("HYPHA_SKILLS");
                    foreach (var variable in args.Where(argument => argument.StartsWith("HYPHA_", StringComparison.Ordinal)))
                    {
                        var parts = variable.Split('=', 2);
                        start.Environment[parts[0]] = parts.Length == 2 ? parts[1] : Environment.GetEnvironmentVariable(parts[0]);
                    }

                    using (var hypha = Process.Start(start)!)
                    {
                        hypha.WaitForExit();

                        return hypha.ExitCode;
                    }

                default:
                    return 64;
            }
        }

        // The executable, as podman, in the one folder where it finds its own assembly. Copied once for all
        // tests: Linux refuses to write to a program that is still ending.
        public static FileInfo Podman => Installed.Value;

        private static readonly Lazy<FileInfo> Installed = new(() =>
        {
            var extension = OperatingSystem.IsWindows() ? ".exe" : string.Empty;

            return new FileInfo(Path.Combine(AppContext.BaseDirectory, $"Hypha.Launcher.Tests{extension}"))
                .CopyTo(Path.Combine(AppContext.BaseDirectory, "podman" + extension), overwrite: true);
        });

        public static IReadOnlyList<string> Log(DirectoryInfo state) => File.ReadAllLines(Path.Combine(state.FullName, "log"));
    }
}
