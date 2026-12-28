using System.Numerics;

// Generate the inputs independently of both ranking algorithms. The next
// lexicographic permutation skips repeated arrangements automatically.
internal static class Audit
{
    // Hit both ends of each leading-bit interval and straddle every
    // binomial threshold. The reference decoder only knows the slot scan.
    public static void CheckBoundaries()
    {
        int tests = 0;
        int[] expected = new int[64], actual = new int[64];
        for (int j = 2; j <= 32; j++)
        {
            var space = new PermutationSpace(Enumerable.Range(0, 64).Select(i => i < j ? 1 : 0).ToArray());
            ulong size = (ulong)space.Size;
            void Check(ulong id)
            {
                space.UnrankByScan(id, expected);
                space.Unrank(id, actual);
                CheckInverse(expected, actual);
                space.UnrankGreedy(id, actual);
                CheckInverse(expected, actual);
                if (space.Rank(actual) != id) throw new InvalidOperationException("Boundary rank mismatch.");
                tests++;
            }
            ulong width = 1;
            for (ulong first = 0; first < size; first += width)
            {
                if (first == 64 * width) width *= 2;
                Check(first);
                Check(Math.Min(first + width, size) - 1);
            }
            BigInteger threshold = 1;
            for (int x = j; x < 64; x++)
            {
                Check((ulong)threshold - 1);
                Check((ulong)threshold);
                threshold = threshold * (x + 1) / (x + 1 - j);
            }
        }
        Console.WriteLine($"Verified {tests:N0} inverse boundary checks against the slot scan.");
    }

    // Exercise large ranks, sparse subsets, machine-word boundaries and
    // repeated symbols without constructing the full permutation space.
    public static void CheckWide()
    {
        var random = new Random(497);
        int tests = 0;
        for (int n = 3; n <= 64; n++)
        foreach (int kinds in new[] { 2, 3, 7, 13, n - 1, n })
        {
            var items = Enumerable.Range(0, n).Select(i => 13 * (i % kinds) - 31).ToArray();
            var space = new PermutationSpace(items);
            var copy = new int[n];
            for (int iteration = 0; iteration < 12; iteration++)
            {
                if (iteration == 0) Array.Sort(items);
                else if (iteration == 1) Array.Reverse(items);
                else random.Shuffle(items);
                var original = space.Rank(items);
                space.UnrankByScan(original, copy);
                CheckInverse(items, copy);
                space.Unrank(original, copy);
                CheckInverse(items, copy);
                space.UnrankGreedy(original, copy);
                CheckInverse(items, copy);
                var hart = space.HartReferenceRank(items);
                CheckHart(space, items, hart, copy);
                var lex = space.RankDictionary(items);
                if (space.RankByCounts(items) != lex) throw new InvalidOperationException("Count-based rank mismatch.");
                space.UnrankByCounts(lex, copy);
                CheckInverse(items, copy);
                space.UnrankDictionary(lex, copy);
                CheckInverse(items, copy);
                if (iteration == 0 && (!lex.IsZero || !original.IsZero) ||
                    iteration == 1 && (lex != space.Size - 1 || original != space.Size - 1))
                    throw new InvalidOperationException("Incorrect endpoints.");
                if (Next(copy))
                {
                    if (space.RankDictionary(copy) != lex + 1) throw new InvalidOperationException("Wrong successor.");
                    var successor = new int[n];
                    space.UnrankDictionary(lex + 1, successor);
                    CheckInverse(copy, successor);
                }
                tests++;
            }
        }
        Console.WriteLine($"Verified {tests:N0} additional cases through 64 slots, including dictionary successors.");
    }

    public static void Run(int[] items)
    {
        Array.Sort(items);
        var space = new PermutationSpace(items);
        var expected = Factorial(items.Length);
        foreach (var group in items.GroupBy(x => x)) expected /= Factorial(group.Count());
        if (expected != space.Size) throw new InvalidOperationException("Incorrect space size.");
        if (expected > 1_000_000) throw new ArgumentException("Exhaustive audit limited to 1,000,000 arrangements.");

        var pr = new bool[(int)expected];
        var hart = new bool[(int)expected];
        int[] copy = new int[items.Length];
        int count = 0;
        Console.WriteLine($"Inventory {Text(items)}  |  {expected:N0} arrangements");
        if (expected <= 24) Console.WriteLine("Arrangement        Cakebread     Hart   Dictionary");
        do
        {
            BigInteger p = space.Rank(items);
            BigInteger h = space.HartReferenceRank(items);
            Record(pr, p, "Permuradix");
            Record(hart, h, "Hart");
            if (space.RankDictionary(items) != count || space.RankByCounts(items) != count)
                throw new InvalidOperationException($"Wrong dictionary rank at {count}.");
            space.UnrankByCounts(count, copy);
            CheckInverse(items, copy);
            space.UnrankDictionary(count, copy);
            CheckInverse(items, copy);
            if (expected <= 24) Console.WriteLine($"{Text(items),-18} {p,10} {h,8} {count,12}");
            space.UnrankByScan(p, copy);
            CheckInverse(items, copy);
            space.Unrank(p, copy);
            CheckInverse(items, copy);
            space.UnrankGreedy(p, copy);
            CheckInverse(items, copy);
            CheckHart(space, items, h, copy);
            count++;
        } while (Next(items));

        if (count != expected || pr.Contains(false) || hart.Contains(false))
            throw new InvalidOperationException("Missing IDs.");
        Console.WriteLine($"All three cover 0..{count - 1} once. Count-only dictionary order and inverses verified.");
    }

    internal static void CheckHart(PermutationSpace space, int[] items, BigInteger hart, int[] copy)
    {
        if (space.RankHartWide(items) != hart || space.RankHartDirect(items) != hart ||
            space.RankHart(items) != hart || space.RankHartAdaptive(items) != hart)
            throw new InvalidOperationException("Wrong packed Hart ID.");
        space.HartReferenceUnrank(hart, copy);
        CheckInverse(items, copy);
        space.UnrankHartDirect(hart, copy);
        CheckInverse(items, copy);
        space.UnrankHart(hart, copy);
        CheckInverse(items, copy);
    }

    private static void Record(bool[] seen, BigInteger id, string name)
    {
        if (id < 0 || id >= seen.Length) throw new InvalidOperationException($"{name} ID {id} out of range.");
        if (seen[(int)id]) throw new InvalidOperationException($"{name} collision at {id}.");
        seen[(int)id] = true;
    }

    private static void CheckInverse(int[] expected, int[] actual)
    {
        if (!expected.AsSpan().SequenceEqual(actual)) throw new InvalidOperationException("Wrong inverse.");
    }

    private static string Text(int[] items) => string.Concat(items.Select(char.ConvertFromUtf32));

    private static BigInteger Factorial(int n)
    {
        BigInteger total = 1;
        for (int i = 2; i <= n; i++) total *= i;
        return total;
    }

    private static bool Next(int[] a)
    {
        int i = a.Length - 2;
        while (i >= 0 && a[i] >= a[i + 1]) i--;
        if (i < 0) return false;
        int j = a.Length - 1;
        while (a[j] <= a[i]) j--;
        (a[i], a[j]) = (a[j], a[i]);
        Array.Reverse(a, i + 1, a.Length - i - 1);
        return true;
    }
}
