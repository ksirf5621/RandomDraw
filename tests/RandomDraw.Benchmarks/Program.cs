using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using RandomDraw.Core.Models;
using RandomDraw.Core.Random;

namespace RandomDraw.Benchmarks;

/// <summary>
/// Dependency-free microbenchmark harness for the random core. It measures single-threaded
/// call throughput and allocation only. It is not an app frame-rate or cold-start measurement.
/// </summary>
internal static class Program
{
    private static long s_sink;

    private static int Main(string[] args)
    {
        double scale = 1.0;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] is "--help" or "-h")
            {
                Console.WriteLine("Usage: RandomDraw.Benchmarks [--scale <positive-number>]");
                Console.WriteLine("  --scale  multiplies iteration counts (default 1.0). Warm-up stays at least 10 calls.");
                return 0;
            }

            if (args[i] == "--scale" && i + 1 < args.Length
                && double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
                && parsed > 0 && parsed <= 100)
            {
                scale = parsed;
            }
            else
            {
                Console.Error.WriteLine($"Invalid argument: {args[i]}");
                return 2;
            }
        }

        Console.WriteLine("RandomDraw core microbenchmark");
        Console.WriteLine($"Framework: {RuntimeInformation.FrameworkDescription} | OS: {RuntimeInformation.OSDescription} | CPU logical count: {Environment.ProcessorCount}");
        Console.WriteLine("Single-threaded, in-process, Release build. Results are core call costs, NOT UI FPS or end-to-end latency.");
        Console.WriteLine($"Iteration scale: {scale.ToString("0.##", CultureInfo.InvariantCulture)}");
        Console.WriteLine();

        var defaults = new DrawRequest(1, 44, 1, DrawMode.WithoutReplacement);
        var defaultSession = new RandomDrawSession();

        Measure(
            "default round: 44 single no-repeat draws + Reset",
            Scaled(5_000, scale),
            operationsPerIteration: 44,
            unit: "draw",
            body: _ =>
            {
                for (int draw = 0; draw < 44; draw++)
                {
                    DrawResult result = defaultSession.Draw(defaults);
                    s_sink += result.Values[0];
                }

                defaultSession.Reset();
            });

        var fullRange = new DrawRequest(1, 44, 44, DrawMode.WithoutReplacement);
        var fullRangeSession = new RandomDrawSession();
        Measure(
            "1..44 | one full-range no-repeat draw of 44 values",
            Scaled(2_000, scale),
            operationsPerIteration: 44,
            unit: "value",
            body: _ =>
            {
                DrawResult result = fullRangeSession.Draw(fullRange);
                s_sink += result.Values[0] + result.Values[43];
                fullRangeSession.Reset();
            });

        var oneMillionRange = new DrawRequest(1, 1_000_000, 10, DrawMode.WithoutReplacement);
        var oneMillionSession = new RandomDrawSession();
        Measure(
            "1..1,000,000 | no-repeat draw of 10 (fresh 4 MB pool each round)",
            Scaled(60, scale),
            operationsPerIteration: 10,
            unit: "value",
            body: _ =>
            {
                DrawResult result = oneMillionSession.Draw(oneMillionRange);
                s_sink += result.Values[0];
                oneMillionSession.Reset();
            });

        var repeatOne = new DrawRequest(1, 44, 1, DrawMode.AllowDuplicates);
        var repeatSession = new RandomDrawSession();
        Measure(
            "1..44 | repeat-allowed single draw (independent, stateless)",
            Scaled(300_000, scale),
            operationsPerIteration: 1,
            unit: "draw",
            body: _ =>
            {
                DrawResult result = repeatSession.Draw(repeatOne);
                s_sink += result.Values[0];
            });

        var repeatTenThousand = new DrawRequest(1, 44, 10_000, DrawMode.AllowDuplicates);
        var repeatLargeSession = new RandomDrawSession();
        Measure(
            "1..44 | repeat-allowed draw of 10,000 values",
            Scaled(50, scale),
            operationsPerIteration: 10_000,
            unit: "value",
            body: _ =>
            {
                DrawResult result = repeatLargeSession.Draw(repeatTenThousand);
                s_sink += result.Values[0] + result.Values[9_999];
            });

        Console.WriteLine();
        Console.WriteLine($"Diagnostic sink: {s_sink}");
        return 0;
    }

    private static int Scaled(int baseIterations, double scale)
    {
        return Math.Max(1, (int)Math.Ceiling(baseIterations * scale));
    }

    private static void Measure(
        string name,
        int iterations,
        int operationsPerIteration,
        string unit,
        Action<int> body)
    {
        // Warm up JIT, runtime RNG initialization, and tiered compilation before collecting.
        int warmup = Math.Max(10, Math.Min(iterations, iterations / 10));
        for (int i = 0; i < warmup; i++)
        {
            body(i);
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var stopwatch = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            body(i);
        }

        stopwatch.Stop();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
        double totalOperations = (double)iterations * operationsPerIteration;
        double microsecondsPerOperation = stopwatch.Elapsed.TotalMilliseconds * 1000.0 / totalOperations;
        double bytesPerOperation = (double)allocated / totalOperations;

        Console.WriteLine(
            string.Create(CultureInfo.InvariantCulture,
                $"{name}\n  iterations={iterations:N0}  {unit}s={totalOperations:N0}  {microsecondsPerOperation:F3} us/{unit}  allocated={bytesPerOperation:F1} B/{unit}"));
    }
}
