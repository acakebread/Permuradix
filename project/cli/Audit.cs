using System.Numerics;

// Generate the inputs independently of both ranking algorithms. The next
// lexicographic permutation skips repeated arrangements automatically.
internal static class Audit
{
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
        if (expected <= 24) Console.WriteLine("Arrangement        Permuradix     Hart");
        do
        {
            BigInteger p = space.Rank(items);
            BigInteger h = space.HartRank(items, false);
            Record(pr, p, "Permuradix");
            Record(hart, h, "Hart");
            if (expected <= 24) Console.WriteLine($"{Text(items),-18} {p,10} {h,8}");
            space.Unrank(p, copy);
            CheckInverse(items, copy);
            space.HartUnrank(h, copy, false);
            CheckInverse(items, copy);
            if (space.HartRank(items, true) != h) throw new InvalidOperationException("Complement mismatch.");
            space.HartUnrank(h, copy, true);
            CheckInverse(items, copy);
            count++;
        } while (Next(items));

        if (count != expected || pr.Contains(false) || hart.Contains(false))
            throw new InvalidOperationException("Missing IDs.");
        Console.WriteLine($"Both cover 0..{count - 1} once. No gaps, collisions, out-of-range IDs or inverse errors.");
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
