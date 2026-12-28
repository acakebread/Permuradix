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

    // Keep the bit length and the leading six bits. Ranks below 64 are exact.
    private static int Bucket(ulong r)
    {
        int shift = Math.Max(0, BitOperations.Log2(r) - 5);
        return (shift << 5) + (int)(r >> shift);
    }

    // Each entry is the largest x possible anywhere in its bucket.
    // For j >= 2 consecutive positive thresholds grow by at least
    // 64/62, whereas numbers in the same bucket differ by a factor < 33/32.
    private static byte[][] BuildInverse()
    {
        var rows = new byte[33][];
        for (int j = 2; j <= 32; j++)
        {
            var row = rows[j] = new byte[Bucket(Choose[64, j] - 1) + 1];
            int x = j - 1;
            for (int b = 0; b < row.Length; b++)
            {
                if (x < 63 && Bucket(Choose[x + 1, j]) == b) x++;
                row[b] = (byte)x;
            }
        }
        return rows;
    }

    // Bit zero is the leftmost slot. Once the residual vanishes the
    // remaining copies occupy the rightmost positions as a single run.
    private static ulong DirectSubset(ulong rank, int slots, int count)
    {
        ulong mask = 0;
        while (count > 1)
        {
            if (rank == 0) return mask | (((1UL << count) - 1) << (slots - count));
            int x = Inverse[count][Bucket(rank)];
            if (Choose[x, count] > rank) x--;
            mask |= 1UL << (slots - 1 - x);
            rank -= Choose[x, count--];
        }
        return mask | (1UL << (slots - 1 - (int)rank));
    }

    // Reference combinadic unranking. This is the direct mathematical
    // specification: choose the greatest x with C(x,count) <= rank.
    // It deliberately scans thresholds so the optimized lookup path can be
    // checked independently of its bucket table.
    private static ulong GreedySubset(ulong rank, int slots, int count)
    {
        ulong mask = 0;
        int upper = slots - 1;
        while (count > 1)
        {
            if (rank == 0)
                return mask | (((1UL << count) - 1) << (slots - count));

            int x = count - 1;
            while (x < upper && Choose[x + 1, count] <= rank)
                x++;

            mask |= 1UL << (slots - 1 - x);
            rank -= Choose[x, count];
            upper = x - 1;
            count--;
        }
        return mask | (1UL << (slots - 1 - (int)rank));
    }

    private static readonly byte[] BytePositions = BuildBytePositions();

    private static byte[] BuildBytePositions()
    {
        var positions = new byte[256 * 8];
        for (int mask = 1; mask < 256; mask++)
        {
            int index = mask * 8;
            for (int b = mask; b != 0; b &= b - 1)
                positions[index++] = (byte)BitOperations.TrailingZeroCount(b);
        }
        return positions;
    }

    // Find the byte containing an ordinal by comparing all eight cumulative
    // counts at once. Each byte holds at most 64, leaving its top bit free.
    private static ulong SelectPosition(ulong free, int ordinal)
    {
        const ulong ones = 0x0101010101010101, top = ones << 7;
        ulong n = free - ((free >> 1) & 0x5555555555555555);
        n = (n & 0x3333333333333333) + ((n >> 2) & 0x3333333333333333);
        ulong prefix = ((n + (n >> 4)) & 0x0f0f0f0f0f0f0f0f) * ones;
        ulong matches = ((prefix | top) - ones * (ulong)(ordinal + 1)) & top;
        int shift = BitOperations.TrailingZeroCount(matches) - 7;
        int before = (byte)((prefix << 8) >> shift);
        int bit = BytePositions[8 * (byte)(free >> shift) + ordinal - before];
        return 1UL << (shift + bit);
    }

    private static ulong Deposit(ulong relative, ulong available)
    {
        if (BitOperations.IsPow2(relative))
            return SelectPosition(available, BitOperations.TrailingZeroCount(relative));
        if (Bmi2.X64.IsSupported)
            return Bmi2.X64.ParallelBitDeposit(relative, available);
        ulong mask = 0;
        for (; relative != 0; relative &= relative - 1)
            mask |= SelectPosition(available, BitOperations.TrailingZeroCount(relative));
        return mask;
    }

    private void PlaceDigits(ReadOnlySpan<ulong> digits, Span<int> output)
    {
        if (Length == 0) return;
        output.Fill(groups[0].Value);
        ulong available = AllSlots;
        int slots = Length;
        for (int i = groups.Length - 1; i > 0; i--)
        {
            var group = groups[i];
            // Flipping every eligible bit reverses the fixed-weight order.
            // Recover the holes instead when there are fewer of them.
            bool holes = 2 * group.Count > slots;
            int count = holes ? slots - group.Count : group.Count;
            ulong rank = holes ? group.Radix - 1 - digits[i] : digits[i];
            ulong mask = DirectSubset(rank, slots, count);
            if (slots != Length) mask = Deposit(mask, available);
            if (holes) mask ^= available;
            available ^= mask;
            slots -= group.Count;
            for (; mask != 0; mask &= mask - 1)
                output[BitOperations.TrailingZeroCount(mask)] = group.Value;
        }
    }

    // Independent reference placement using the literal greedy inverse.
    internal void PlaceDigitsGreedy(ReadOnlySpan<ulong> digits, Span<int> output)
    {
        if (Length == 0) return;
        output.Fill(groups[0].Value);
        ulong available = AllSlots;
        int slots = Length;
        for (int i = groups.Length - 1; i > 0; i--)
        {
            var group = groups[i];
            bool holes = 2 * group.Count > slots;
            int count = holes ? slots - group.Count : group.Count;
            ulong rank = holes ? group.Radix - 1 - digits[i] : digits[i];
            ulong mask = GreedySubset(rank, slots, count);
            if (slots != Length) mask = Deposit(mask, available);
            if (holes) mask ^= available;
            available ^= mask;
            slots -= group.Count;
            for (; mask != 0; mask &= mask - 1)
                output[BitOperations.TrailingZeroCount(mask)] = group.Value;
        }
    }
}
