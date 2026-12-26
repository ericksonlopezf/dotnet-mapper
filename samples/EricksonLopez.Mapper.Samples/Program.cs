// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Samples.Levels;

namespace EricksonLopez.Mapper.Samples;

public static class Program
{
    private static readonly ILevel[] Levels =
    [
        new Level00_ConceptualFoundation(),
        new Level01_QuickStart(),
        new Level02_CompleteConfiguration(),
        new Level03_RealWorldScenarios(),
        new Level04_AdvancedPipelinesAndTooling(),
        new Level05_ExecutionMechanicsAndConcurrency(),
        new Level06_FaultModelsAndRecovery(),
        new Level07_HighThroughputAndScalability(),
        new Level08_CustomExtensibility(),
        new Level09_SatelliteAdapters(),
        new Level10_EnterpriseArchitecture(),
        new Level11_ComprehensiveApiCoverage()
    ];

    public static async Task<int> Main(string[] args)
    {
        bool runAll = args.Any(a =>
            a.Equals("--all", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("-a", StringComparison.OrdinalIgnoreCase));

        if (runAll || Console.IsInputRedirected)
        {
            return await RunAllLevelsAsync().ConfigureAwait(false);
        }

        return await RunInteractiveMenuAsync().ConfigureAwait(false);
    }

    private static async Task<int> RunAllLevelsAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  EricksonLopez.Mapper - Executable Showcase (Levels 00-11)");
        Console.WriteLine("========================================================================");
        Console.WriteLine();

        var totalWatch = Stopwatch.StartNew();
        foreach (ILevel level in Levels.OrderBy(l => l.LevelNumber))
        {
            var levelWatch = Stopwatch.StartNew();
            try
            {
                await level.RunAsync().ConfigureAwait(false);
                levelWatch.Stop();
                Console.WriteLine($"  [PASS] Level {level.LevelNumber:00} ({level.Title}) completed in {levelWatch.ElapsedMilliseconds} ms.");
                Console.WriteLine();
            }
            catch (Exception ex)
            {
                levelWatch.Stop();
                Console.Error.WriteLine($"  [FAIL] Level {level.LevelNumber:00} ({level.Title}) failed: {ex}");
                return 1;
            }
        }

        totalWatch.Stop();
        Console.WriteLine("========================================================================");
        Console.WriteLine($"  All {Levels.Length} levels passed in {totalWatch.ElapsedMilliseconds} ms.");
        Console.WriteLine("========================================================================");
        return 0;
    }

    private static async Task<int> RunInteractiveMenuAsync()
    {
        while (true)
        {
            if (!Console.IsOutputRedirected)
            {
                Console.Clear();
            }

            Console.WriteLine("EricksonLopez.Mapper Interactive Showcase");
            Console.WriteLine("-----------------------------------------");
            foreach (ILevel level in Levels)
            {
                Console.WriteLine($"  {level.LevelNumber,2}. {level.Title}");
            }
            Console.WriteLine("   A. Run all levels");
            Console.WriteLine("   Q. Quit");
            Console.Write("\nSelect option: ");

            string? input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input) || input.Equals("Q", StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            if (input.Equals("A", StringComparison.OrdinalIgnoreCase))
            {
                int exitCode = await RunAllLevelsAsync().ConfigureAwait(false);
                if (exitCode != 0)
                {
                    return exitCode;
                }
                Console.Write("Press Enter to continue...");
                Console.ReadLine();
                continue;
            }

            if (int.TryParse(input, out int number))
            {
                ILevel? match = Levels.FirstOrDefault(l => l.LevelNumber == number);
                if (match is not null)
                {
                    try
                    {
                        await match.RunAsync().ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"Level {number:00} failed: {ex}");
                        return 1;
                    }
                    Console.Write("Press Enter to continue...");
                    Console.ReadLine();
                }
            }
        }
    }
}
