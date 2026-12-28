using System.Numerics;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
try
{
    if (args is ["bench"] or ["bench", "paired" or "hart" or "decode"])
    {
        Comparison.Run(args.Length == 2 ? args[1] : "");
        return 0;
    }
    if (args is ["audit", _])
    {
        Audit.Run(Symbols(args[1]));
        return 0;
    }
    if (args is ["check"])
    {
        Check();
        return 0;
    }
    if (args is ["rank" or "lexrank", _] or ["unrank" or "lexunrank", _, _])
    {
        var items = Symbols(args[1]);
        var space = new PermutationSpace(items);
        bool dictionary = args[0] is "lexrank" or "lexunrank";
        var id = args.Length == 3 ? BigInteger.Parse(args[2])
            : dictionary ? space.RankDictionary(items) : space.Rank(items);
        if (dictionary) space.UnrankDictionary(id, items);
        else space.Unrank(id, items);
        Console.WriteLine(string.Concat(items.Select(char.ConvertFromUtf32)));
        Console.WriteLine($"ID {id} of 0..{space.Size - 1} ({space.Bits} bits)");
        return 0;
    }
    Console.Error.WriteLine("Usage: Permuradix [lex]rank SEQUENCE | [lex]unrank INVENTORY ID | audit INVENTORY | check | bench [paired|hart|decode]");
    return 2;
}
catch (Exception error) when (error is ArgumentException or FormatException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static int[] Symbols(string text) => text.EnumerateRunes().Select(rune => rune.Value).ToArray();

static void Check()
{
    foreach (var (sequence, expected) in new[] {
        ("", "0"), ("BABA", "4"), ("ABCDABCDABCD", "104625"),
        ("rnbqkbnrpppppppp" + new string('.', 32) + "PPPPPPPPRNBQKBNR",
         "4620839511914818760709017600001322828458081")
    })
    {
        var original = Symbols(sequence);
        var space = new PermutationSpace(original);
        var copy = new int[original.Length];
        var id = space.Rank(original);
        space.Unrank(id, copy);
        if (id != BigInteger.Parse(expected) || !copy.SequenceEqual(original))
            throw new InvalidOperationException("Fixture failed.");
        if (original.Length == 64 && space.RankDictionary(original) !=
            BigInteger.Parse("4610844211644381023620362946112015648756148"))
            throw new InvalidOperationException("Dictionary chess fixture failed.");
    }

    int[] figure4 = [0, 2, 1, 2]; // green, red, blue, red (red first, then blue)
    var colours = new PermutationSpace(figure4);
    if (colours.HartReferenceRank(figure4) != 10 || colours.RankHart(figure4) != 10 || colours.Rank(figure4) != 2)
        throw new InvalidOperationException("Paper example mismatch.");
    foreach (string text in new[] { "", "XXXX", "AABB", "AABC", "ABCD", "BANANA", "MISSISSIPPI",
        new string('A', 63) + "B", new string('B', 63) + "A", "AAABBBCCCDDD" })
        Audit.Run(Symbols(text));
    Audit.CheckWide();
    Audit.CheckBoundaries();
}
