using System.Diagnostics;
using System.Numerics;

internal static class Comparison
{
    public static void Run(string mode)
    {
        bool paired = mode == "paired", hartStudy = mode == "hart", decode = mode == "decode";
        const int samples = 8192;
        int rounds = decode ? 15 : hartStudy ? 11 : 9;
        var random = new Random(4416);
        string pieces = "rnbqkbnrppppppppPPPPPPPPRNBQKBNR";
        Console.WriteLine($".NET {Environment.Version}, {samples} shuffles per batch");
        Console.WriteLine($"PDEP hardware = {System.Runtime.Intrinsics.X86.Bmi2.X64.IsSupported}");
        if (decode)
        {
            Console.WriteLine($"Median ns/decode, {rounds} rounds. Same arrangements for both ID orders.");
            Console.WriteLine("                    Permuradix/Cakebread             Hart ID adapter");
            Console.WriteLine("                    Scan  Hybrid  Direct  Greedy     Ref  Packed  Direct");
        }
        else if (hartStudy)
        {
            Console.WriteLine($"Median ns/op, {rounds} rounds. All Hart methods preserve identical IDs.");
            Console.WriteLine("                                     Encode                                    Decode");
            Console.WriteLine("                     Ref    Wide   Zeros    Ones   Small      PR     Ref   Zeros    Ones      PR");
        }
        else if (paired)
        {
            Console.WriteLine("Cakebread time / Hart time, 20 alternating pairs. Median [middle 50%].");
            Console.WriteLine("                       Encode                Decode");
        }
        else
        {
            Console.WriteLine($"Median ns/op, {rounds} rounds");
            Console.WriteLine("                              Encode                             Decode");
            Console.Write("                     PR     Ref    Hart      Lex    Scan      PR     Ref    Hart     Lex");
#if PROTOTYPE
            Console.Write("    Original enc/dec");
#endif
            Console.WriteLine();
        }
        foreach (var (label, inventory) in new[] {
            ("AABB", "AABB"), ("Tiles", "AAABBBCCCDDD"),
            ("4 B / 60 A", "BBBB" + new string('A', 60)),
            ("60 B / 4 A", "AAAA" + new string('B', 60)),
            ("32 B / 32 A", new string('A', 32) + new string('B', 32)),
            ("Chess . last", pieces + new string('.', 32)),
            ("Chess ~ first", pieces + new string('~', 32)),
#if !PROTOTYPE
            ("64 distinct", new string(Enumerable.Range(33, 64).Select(c => (char)c).ToArray())),
#endif
            ("15 B / 17 A", new string('A', 17) + new string('B', 15))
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
                space.Unrank(pr[i], buffer);
                Validate(board, buffer);
                hart[i] = space.HartReferenceRank(board);
                Audit.CheckHart(space, board, hart[i], buffer);
                if (decode)
                {
                    space.UnrankHybrid(pr[i], buffer);
                    Validate(board, buffer);
                    space.UnrankByScan(pr[i], buffer);
                    Validate(board, buffer);
                    space.UnrankGreedy(pr[i], buffer);
                    Validate(board, buffer);
                    continue;
                }
                if (hartStudy) continue;
                lex[i] = space.RankDictionary(board);
                space.UnrankDictionary(lex[i], buffer);
                Validate(board, buffer);
                space.UnrankByScan(pr[i], buffer);
                Validate(board, buffer);
            }
            void EncodeCakebread() { for (int i = 0; i < samples; i++) result[i] = space.Rank(boards[i]); }
            void EncodeHart() { for (int i = 0; i < samples; i++) result[i] = space.RankHart(boards[i]); }
            void DecodeCakebread() { for (int i = 0; i < samples; i++) space.Unrank(pr[i], buffer); }
            void DecodeHart() { for (int i = 0; i < samples; i++) space.UnrankHart(hart[i], buffer); }
            void DecodeGreedy() { for (int i = 0; i < samples; i++) space.UnrankGreedy(pr[i], buffer); }
            if (paired)
            {
                Console.WriteLine($"{label,-16}{Pair(EncodeCakebread, EncodeHart)}  {Pair(DecodeCakebread, DecodeHart)}");
                if (inventory.Distinct().Count() == 2)
                {
                    void EncodeDictionary() { for (int i = 0; i < samples; i++) result[i] = space.RankDictionary(boards[i]); }
                    void DecodeDictionary() { for (int i = 0; i < samples; i++) space.UnrankDictionary(lex[i], buffer); }
                    Console.WriteLine($"  PR / wrapper  {Pair(EncodeCakebread, EncodeDictionary)}  {Pair(DecodeCakebread, DecodeDictionary)}");
                }
                continue;
            }
            void EncodeReference() { for (int i = 0; i < samples; i++) result[i] = space.HartReferenceRank(boards[i]); }
            void DecodeReference() { for (int i = 0; i < samples; i++) space.HartReferenceUnrank(hart[i], buffer); }
            Action[] runs = decode ? [
                () => { for (int i = 0; i < samples; i++) space.UnrankByScan(pr[i], buffer); },
                () => { for (int i = 0; i < samples; i++) space.UnrankHybrid(pr[i], buffer); },
                DecodeCakebread,
                DecodeGreedy,
                DecodeReference,
                () => { for (int i = 0; i < samples; i++) space.UnrankHartDirect(hart[i], buffer); },
                DecodeHart
            ] : hartStudy ? [
                EncodeReference,
                () => { for (int i = 0; i < samples; i++) result[i] = space.RankHartWide(boards[i]); },
                () => { for (int i = 0; i < samples; i++) result[i] = space.RankHartDirect(boards[i]); },
                EncodeHart,
                () => { for (int i = 0; i < samples; i++) result[i] = space.RankHartAdaptive(boards[i]); },
                EncodeCakebread,
                DecodeReference,
                () => { for (int i = 0; i < samples; i++) space.UnrankHartDirect(hart[i], buffer); },
                DecodeHart,
                DecodeCakebread
            ] : [
                EncodeCakebread,
                EncodeReference,
                EncodeHart,
                () => { for (int i = 0; i < samples; i++) result[i] = space.RankDictionary(boards[i]); },
                () => { for (int i = 0; i < samples; i++) space.UnrankByScan(pr[i], buffer); },
                DecodeCakebread,
                DecodeReference,
                DecodeHart,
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
        if (paired || decode) return;
        if (hartStudy)
        {
            Console.WriteLine("Ref = direct formula. Wide = fused direct. Zeros = packed direct.");
            Console.WriteLine("Ones = packed complementary with direct subset decode.");
            Console.WriteLine("Small = rank the less frequent bit. PR = Cakebread order for context.");
            return;
        }
        Console.WriteLine("PR = Cakebread order, Lex = dictionary order, Scan = v0.1 Cakebread decoder.");
        Console.WriteLine("Hart = packed Hart IDs with the same optimisations as PR. Ref = direct paper formula.");
    }

    private static string Pair(Action cakebread, Action hart)
    {
        static double Measure(Action run)
        {
            long start = Stopwatch.GetTimestamp();
            run();
            return Stopwatch.GetTimestamp() - start;
        }
        cakebread();
        hart();
        var ratios = new double[20];
        for (int i = 0; i < ratios.Length; i += 2)
        {
            ratios[i] = Measure(cakebread) / Measure(hart);
            double hartFirst = Measure(hart);
            ratios[i + 1] = Measure(cakebread) / hartFirst;
        }
        Array.Sort(ratios);
        double Midpoint(int i) => (ratios[i - 1] + ratios[i]) / 2;
        return $"{Midpoint(10):F3} [{Midpoint(5):F3}, {Midpoint(15):F3}]";
    }

    private static void Validate(int[] expected, int[] actual)
    {
        if (!actual.AsSpan().SequenceEqual(expected)) throw new InvalidOperationException("Round trip failed.");
    }
}
