using System.Diagnostics;
using System.Numerics;

internal static class Comparison
{
    public static void Run()
    {
        const int samples = 8192, rounds = 9;
        var random = new Random(4416);
        string pieces = "rnbqkbnrppppppppPPPPPPPPRNBQKBNR";
        Console.WriteLine($".NET {Environment.Version}, median ns/op, {rounds} rounds of {samples} shuffles");
        Console.WriteLine($"PDEP hardware = {System.Runtime.Intrinsics.X86.Bmi2.X64.IsSupported}");
        Console.WriteLine("                              Encode                             Decode");
        Console.Write("                     PR     Hart   Hart*     Lex    Scan      PR    Hart   Hart*     Lex");
#if PROTOTYPE
        Console.Write("    Original enc/dec");
#endif
        Console.WriteLine();
        foreach (var (label, inventory) in new[] {
            ("AABB", "AABB"), ("Tiles", "AAABBBCCCDDD"),
            ("4 B / 60 A", "BBBB" + new string('A', 60)),
            ("60 B / 4 A", "AAAA" + new string('B', 60)),
            ("32 B / 32 A", new string('A', 32) + new string('B', 32)),
            ("Chess . last", pieces + new string('.', 32)),
            ("Chess ~ first", pieces + new string('~', 32)),
#if !PROTOTYPE
            ("64 distinct", new string(Enumerable.Range(33, 64).Select(c => (char)c).ToArray()))
#endif
        })
        {
            int[] items = inventory.Select(c => (int)c).ToArray();
            var space = new PermutationSpace(items);
            var boards = new int[samples][];
            var pr = new BigInteger[samples];
            var hart = new BigInteger[samples];
            var lex = new BigInteger[samples];
            var result = new BigInteger[samples];
            var buffer = new int[items.Length];
            for (int i = 0; i < samples; i++)
            {
                var board = boards[i] = items.ToArray();
                random.Shuffle(board);
                pr[i] = space.Rank(board);
#if PROTOTYPE
                if (i < 512)
                {
                    if (PermuradicSystem.ToPermuradic(board) != pr[i]) throw new InvalidOperationException();
                    Validate(board, PermuradicSystem.FromPermuradic(items, pr[i]));
                }
#endif
                hart[i] = space.HartRank(board, false);
                lex[i] = space.RankDictionary(board);
                if (hart[i] != space.HartRank(board, true)) throw new InvalidOperationException();
                space.UnrankDictionary(lex[i], buffer);
                Validate(board, buffer);
                space.UnrankByScan(pr[i], buffer);
                Validate(board, buffer);
                space.Unrank(pr[i], buffer);
                Validate(board, buffer);
                space.HartUnrank(hart[i], buffer, false);
                Validate(board, buffer);
                space.HartUnrank(hart[i], buffer, true);
                Validate(board, buffer);
            }
            Action[] runs = [
                () => { for (int i = 0; i < samples; i++) result[i] = space.Rank(boards[i]); },
                () => { for (int i = 0; i < samples; i++) result[i] = space.HartRank(boards[i], false); },
                () => { for (int i = 0; i < samples; i++) result[i] = space.HartRank(boards[i], true); },
                () => { for (int i = 0; i < samples; i++) result[i] = space.RankDictionary(boards[i]); },
                () => { for (int i = 0; i < samples; i++) space.UnrankByScan(pr[i], buffer); },
                () => { for (int i = 0; i < samples; i++) space.Unrank(pr[i], buffer); },
                () => { for (int i = 0; i < samples; i++) space.HartUnrank(hart[i], buffer, false); },
                () => { for (int i = 0; i < samples; i++) space.HartUnrank(hart[i], buffer, true); },
                () => { for (int i = 0; i < samples; i++) space.UnrankDictionary(lex[i], buffer); },
#if PROTOTYPE
                () => { for (int i = 0; i < samples; i++) result[i] = PermuradicSystem.ToPermuradic(boards[i]); },
                () => { for (int i = 0; i < samples; i++) buffer = PermuradicSystem.FromPermuradic(items, pr[i]); },
#endif
            ];
            var times = runs.Select(_ => new double[rounds]).ToArray();
            foreach (var run in runs) run();
            for (int r = 0; r < rounds; r++)
            for (int k = 0; k < runs.Length; k++)
            {
                int j = (r + k) % runs.Length;
                long start = Stopwatch.GetTimestamp();
                runs[j]();
                times[j][r] = Stopwatch.GetElapsedTime(start).TotalNanoseconds / samples;
            }
            Console.Write($"{label,-16}");
            foreach (var series in times) Console.Write($"{series.Order().ElementAt(rounds / 2),8:F0}");
            Console.WriteLine();
        }
        Console.WriteLine("PR = Cakebread order, Lex = dictionary order, Scan = v0.1 Cakebread decoder.");
        Console.WriteLine("Hart* uses complementary digits to produce the same IDs as Hart.");
    }

    private static void Validate(int[] expected, int[] actual)
    {
        if (!actual.AsSpan().SequenceEqual(expected)) throw new InvalidOperationException("Round trip failed.");
    }
}
