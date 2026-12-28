using System.Numerics;

/// <summary>A reusable, ordered multiset of up to 64 integer symbols.</summary>
public sealed partial class PermutationSpace
{
    // C(64,32) fits in ulong. Only the combined ID may need BigInteger.
    private static readonly ulong[,] Choose = BuildPascalTriangle();
    private readonly Dictionary<int, int> indices = new();
    private readonly Group[] groups;
    private readonly record struct Group(int Value, int Count, ulong Radix);

    public int Length { get; }
    public BigInteger Size { get; }
    public int Bits => (int)(Size - 1).GetBitLength();

    public PermutationSpace(ReadOnlySpan<int> inventory)
    {
        if (inventory.Length > 64) throw new ArgumentOutOfRangeException(nameof(inventory));
        Length = inventory.Length;
        var counts = new SortedDictionary<int, int>();
        foreach (int value in inventory) counts[value] = counts.GetValueOrDefault(value) + 1;

        groups = new Group[counts.Count];
        int slots = 0;
        Size = 1;
        foreach (var (value, count) in counts)
        {
            slots += count;
            ulong radix = Choose[slots, count];
            int index = indices.Count;
            indices.Add(value, index);
            groups[index] = new(value, count, radix);
            Size *= radix;
        }
    }

    public BigInteger Rank(ReadOnlySpan<int> sequence)
    {
        Span<ulong> masks = stackalloc ulong[groups.Length];
        FillMasks(sequence, masks);
        BigInteger id = 0;
        ulong available = AllSlots;
        for (int i = groups.Length - 1; i > 0; i--)
        {
            ulong mask = masks[i];
            id = id * groups[i].Radix + SubsetRank(mask, available);
            available &= ~mask;
        }
        return id;
    }

    private ulong AllSlots => Length == 0 ? 0 : ulong.MaxValue >> (64 - Length);

    private void FillMasks(ReadOnlySpan<int> sequence, Span<ulong> masks)
    {
        if (sequence.Length != Length) throw new ArgumentException("Wrong sequence length.");
        masks.Clear();
        for (int i = 0; i < Length; i++)
        {
            if (!indices.TryGetValue(sequence[i], out int index))
                throw new ArgumentException("Unknown symbol.");
            masks[index] |= 1UL << (Length - i - 1);
        }
        for (int i = 1; i < groups.Length; i++)
            if (BitOperations.PopCount(masks[i]) != groups[i].Count)
                throw new ArgumentException("Incorrect symbol counts.");
    }

    private static ulong SubsetRank(ulong mask, ulong available)
    {
        // The lowest bit represents the rightmost occurrence. Count
        // remaining slots below it without moving any array elements.
        ulong digit = 0;
        int occurrence = 0;
        for (ulong bits = mask; bits != 0; bits &= bits - 1)
        {
            ulong below = (bits ^ (bits - 1)) >> 1;
            digit += Choose[BitOperations.PopCount(below & available), ++occurrence];
        }
        return digit;
    }

    public void Unrank(BigInteger id, Span<int> output)
    {
        if (id < 0 || id >= Size) throw new ArgumentOutOfRangeException(nameof(id));
        if (output.Length != Length) throw new ArgumentException("Wrong output length.");
        Span<ulong> digits = stackalloc ulong[groups.Length];
        for (int i = 1; i < groups.Length; i++)
        {
            id = BigInteger.DivRem(id, groups[i].Radix, out var digit);
            digits[i] = (ulong)digit;
        }

        PlaceDigits(digits, output);
    }

    private void PlaceDigits(ReadOnlySpan<ulong> digits, Span<int> output)
    {
        if (Length == 0) return;
        output.Fill(groups[0].Value);
        ulong available = AllSlots;
        for (int i = groups.Length - 1; i > 0; i--)
        {
            ulong digit = digits[i];
            int left = groups[i].Count;
            int after = BitOperations.PopCount(available);
            for (ulong slots = available; left > 0; slots &= slots - 1)
            {
                ulong skip = Choose[--after, left];
                if (digit < skip) continue;
                digit -= skip;
                int position = BitOperations.TrailingZeroCount(slots);
                output[position] = groups[i].Value;
                available &= ~(1UL << position);
                left--;
            }
        }
    }

    private static ulong[,] BuildPascalTriangle()
    {
        var table = new ulong[65, 65];
        for (int n = 0; n <= 64; n++)
        {
            table[n, 0] = 1;
            for (int k = 1; k <= n; k++)
                table[n, k] = table[n - 1, k - 1] + table[n - 1, k];
        }
        return table;
    }
}
