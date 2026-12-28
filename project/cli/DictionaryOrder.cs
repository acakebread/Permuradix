using System.Numerics;

public sealed partial class PermutationSpace
{
    private static ulong LowestBit(ulong bits) => bits & ~(bits - 1);

    // Each live bit is a copy in the sorted bag. For AABC the blocks
    // (least significant bit first) represent AA, B and C respectively.
    // A block of c copies owns ways*c/remaining consecutive IDs.
    public BigInteger RankDictionary(ReadOnlySpan<int> sequence)
    {
        // With only two symbols the binary mask is already in dictionary order.
        if (groups.Length <= 2) return Rank(sequence);
        if (sequence.Length != Length) throw new ArgumentException("Wrong sequence length.");
        if (groups.Length == Length) return RankDistinct(sequence);
        return RankByCounts(sequence);
    }

    // This path works for every inventory, including the two special cases
    // above. The audit exercises it independently of the fast paths.
    internal BigInteger RankByCounts(ReadOnlySpan<int> sequence)
    {
        if (sequence.Length != Length) throw new ArgumentException("Wrong sequence length.");
        if (Size <= ulong.MaxValue / (ulong)Math.Max(1, Length))
            return RankPrefix(sequence, (ulong)Size);
        if (Size.GetBitLength() <= 122) return (BigInteger)RankPrefix(sequence, (UInt128)Size);
        return RankPrefix(sequence, Size);
    }

    // Distinct symbols have equal-sized blocks. Their Lehmer digits have
    // the same bases as our prepared chunks, read from largest to smallest.
    private BigInteger RankDistinct(ReadOnlySpan<int> sequence)
    {
        ulong live = AllSlots;
        BigInteger id = 0;
        int position = 0;
        for (int j = chunks.Length - 1; j >= 0; j--)
        {
            var chunk = chunks[j];
            ulong value = 0;
            for (int i = chunk.Last; i >= chunk.First; i--)
            {
                if (!indices.TryGetValue(sequence[position++], out int index) || (live & blocks[index]) == 0)
                    throw new ArgumentException("Invalid permutation.");
                value = value * groups[i].Radix + (ulong)BitOperations.PopCount(live & (blocks[index] - 1));
                live ^= blocks[index];
            }
            id = j == chunks.Length - 1 ? value : id * chunk.Radix + value;
        }
        if (sequence[position] != groups[BitOperations.TrailingZeroCount(live)].Value)
            throw new ArgumentException("Invalid last symbol.");
        return id;
    }

    private T RankPrefix<T>(ReadOnlySpan<int> sequence, T ways) where T : IBinaryInteger<T>
    {
        ulong live = AllSlots;
        T id = T.Zero;
        int remaining = Length;
        foreach (int value in sequence)
        {
            if (!indices.TryGetValue(value, out int index))
                throw new ArgumentException("Unknown symbol.");
            ulong copies = live & blocks[index];
            if (copies == 0) throw new ArgumentException("Incorrect symbol counts.");
            ulong first = LowestBit(copies);
            int smaller = BitOperations.PopCount(live & (first - 1));
            int count = BitOperations.PopCount(copies);
            T divisor = T.CreateChecked(remaining--);
            // Multiply before dividing. ways/remaining alone need not be integral.
            id += ways * T.CreateChecked(smaller) / divisor;
            ways = ways * T.CreateChecked(count) / divisor;
            live ^= first;
        }
        return id;
    }

    public void UnrankDictionary(BigInteger id, Span<int> output)
    {
        if (groups.Length <= 2)
        {
            Unrank(id, output);
            return;
        }
        if (id < 0 || id >= Size) throw new ArgumentOutOfRangeException(nameof(id));
        if (output.Length != Length) throw new ArgumentException("Wrong output length.");
        if (groups.Length == Length)
        {
            Span<ulong> digits = stackalloc ulong[Length];
            SplitDigits(id, digits);
            digits[0] = 0;
            ulong live = AllSlots;
            for (int i = 0; i < Length; i++)
            {
                ulong bit = SelectBit(live, (int)digits[Length - 1 - i]);
                output[i] = groups[BitOperations.TrailingZeroCount(bit)].Value;
                live ^= bit;
            }
        }
        else UnrankByCounts(id, output);
    }

    internal void UnrankByCounts(BigInteger id, Span<int> output)
    {
        if (id < 0 || id >= Size) throw new ArgumentOutOfRangeException(nameof(id));
        if (output.Length != Length) throw new ArgumentException("Wrong output length.");
        if (Size <= ulong.MaxValue / (ulong)Math.Max(1, Length))
            DecodePrefix((ulong)id, (ulong)Size, AllSlots, output);
        else
            DecodePrefix(id, Size, AllSlots, output);
    }

    private void DecodePrefix<T>(T id, T ways, ulong live, Span<int> output) where T : IBinaryInteger<T>
    {
        for (int i = 0; i < output.Length; i++)
        {
            // Once the entire product fits, finish with native integer arithmetic.
            int remaining = output.Length - i;
            if (typeof(T) == typeof(BigInteger) && ways.GetShortestBitLength() <= 122)
            {
                DecodePrefix(UInt128.CreateChecked(id), UInt128.CreateChecked(ways), live, output[i..]);
                return;
            }
            if (typeof(T) == typeof(UInt128) && ways.GetShortestBitLength() <= 58)
            {
                DecodePrefix(ulong.CreateChecked(id), ulong.CreateChecked(ways), live, output[i..]);
                return;
            }
            T divisor = T.CreateChecked(remaining);
            int ordinal = int.CreateChecked(id * divisor / ways);
            ulong bit = SelectBit(live, ordinal);
            int index = owner[BitOperations.TrailingZeroCount(bit)];
            output[i] = groups[index].Value;
            ulong copies = live & blocks[index];
            int smaller = BitOperations.PopCount(live & (LowestBit(copies) - 1));
            int count = BitOperations.PopCount(copies);
            id -= ways * T.CreateChecked(smaller) / divisor;
            ways = ways * T.CreateChecked(count) / divisor;
            live ^= bit;
        }
    }
}
