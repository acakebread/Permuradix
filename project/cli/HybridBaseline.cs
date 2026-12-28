using System.Numerics;
using System.Runtime.Intrinsics.X86;

public sealed partial class PermutationSpace
{
    // v0.2.3 baseline, including its original BigInteger divisions.
    internal void UnrankHybrid(BigInteger id, Span<int> output)
    {
        if (id < 0 || id >= Size) throw new ArgumentOutOfRangeException(nameof(id));
        if (output.Length != Length) throw new ArgumentException("Wrong output length.");
        Span<ulong> digits = stackalloc ulong[groups.Length];
        for (int j = 0; j < chunks.Length; j++)
        {
            var chunk = chunks[j];
            BigInteger remainder = id;
            if (j + 1 < chunks.Length)
                id = BigInteger.DivRem(id, chunk.Radix, out remainder);
            ulong value = (ulong)remainder;
            for (int i = chunk.First; i < chunk.Last; i++)
                (value, digits[i]) = ulong.DivRem(value, groups[i].Radix);
            digits[chunk.Last] = value;
        }
        PlaceHybrid(digits, output);
    }

    // Invert sum C(x_j,j). x counts from the right, bit 0 from the left.
    // For each j choose the largest x with C(x,j) <= the residual.
    private static ulong UnrankSubset(ulong rank, int slots, int count)
    {
        ulong mask = 0;
        int last = slots - 1;
        while (count > 2)
        {
            int lo = count - 1, hi = slots;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) >> 1;
                if (Choose[mid, count] <= rank) lo = mid;
                else hi = mid;
            }
            mask |= 1UL << (last - lo);
            rank -= Choose[lo, count];
            slots = lo;
            count--;
        }
        if (count == 2)
        {
            // Solve x(x-1)/2 <= rank. Here rank is at most C(64,2)-1.
            int x = (1 + (int)Math.Sqrt(1 + 8 * rank)) >> 1;
            mask |= 1UL << (last - x);
            rank -= Choose[x, 2];
        }
        // C(x,1) = x. Singletons never need a search.
        return mask | (1UL << (last - (int)rank));
    }

    private void PlaceHybrid(ReadOnlySpan<ulong> digits, Span<int> output)
    {
        if (Length == 0) return;
        output.Fill(groups[0].Value);
        ulong available = AllSlots;
        for (int i = groups.Length - 1; i > 0; i--)
        {
            // A dense group costs at most eight probes per copy in total.
            // Reuse the cheap scan only when this bound holds.
            int slots = BitOperations.PopCount(available);
            if (slots <= 8 * groups[i].Count)
            {
                available = ScanGroup(available, groups[i], digits[i], output);
                continue;
            }
            ulong relative = UnrankSubset(digits[i], slots, groups[i].Count);
            // Deposit the entire group at once when supported.
            ulong mask = 0;
            if (Bmi2.X64.IsSupported)
                mask = Bmi2.X64.ParallelBitDeposit(relative, available);
            else
                for (; relative != 0; relative &= relative - 1)
                    mask |= SelectBit(available, BitOperations.TrailingZeroCount(relative));

            available ^= mask;
            for (; mask != 0; mask &= mask - 1)
                output[BitOperations.TrailingZeroCount(mask)] = groups[i].Value;
        }
    }
}
