# Andrew Cakebread <acakebread@massivehadron.com>
# https://github.com/acakebread/Permuradix · https://massivehadron.com
# Time complete public round trips for an equal mix of six inventories.
# verify.jl checks the reference checkout and runs the ID comparisons first.
include("verify.jl")

function verify_batch(encode, decode, jobs)
    checked = 0
    for (counts, words) in jobs
        for word in words
            id = encode(word, counts)
            decoded = decode(id, counts)
            decoded == word || error("Round trip failed for $counts")
            checked += 1
        end
    end
    return checked
end

function time_batch(encode, decode, jobs)
    start = time_ns()
    checked = verify_batch(encode, decode, jobs)
    elapsed = time_ns() - start
    @assert checked == sum(length(words) for (_, words) in jobs)
    return elapsed / 1e6
end

function compare_batches(samples)
    jobs = map(([8,8], [15,17], [4,4,4], [6,6,6], [4,20], [10,10])) do counts
        rng = MersenneTwister(4416)
        original = Int8[i - 1 for i in eachindex(counts) for _ in 1:counts[i]]
        (counts, [shuffle(rng, original) for _ in 1:samples])
    end
    old() = time_batch(Reference.multinomial_hash, Reference.multinomial_unhash, jobs)
    newcodec() = time_batch(multinomial_hash, multinomial_unhash, jobs)
    old()
    newcodec()
    before, after = Float64[], Float64[]
    for r in 1:10
        if isodd(r)
            push!(before, old())
            push!(after, newcodec())
        else
            push!(after, newcodec())
            push!(before, old())
        end
    end
    middle(v) = sum(sort(v)[5:6]) / 2
    println(6 * samples, " round trips, median ms ", middle(before), " -> ", middle(after))
    println("base ", before)
    println("candidate ", after)
end

for samples in (256, 4096, 16384)
    compare_batches(samples)
end
