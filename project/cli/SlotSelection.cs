using System.Numerics;
using System.Runtime.Intrinsics.X86;

public sealed partial class PermutationSpace
{
    // Given an ordinal among available slots, return a single-bit mask.
    // On machines without PDEP, split the word in half six times.
    private static ulong SelectBit(ulong available, int ordinal)
    {
        if (Bmi2.X64.IsSupported)
            return Bmi2.X64.ParallelBitDeposit(1UL << ordinal, available);
        int offset = 0;
        for (int half = 32; half != 0; half >>= 1)
        {
            int lower = BitOperations.PopCount(available & ((1UL << half) - 1));
            if (ordinal < lower) continue;
            ordinal -= lower;
            offset += half;
            available >>= half;
        }
        return 1UL << offset;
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

    private void PlaceDigits(ReadOnlySpan<ulong> digits, Span<int> output)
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
