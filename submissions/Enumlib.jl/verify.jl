# Andrew Cakebread <acakebread@massivehadron.com>
# https://github.com/acakebread/Permuradix · https://massivehadron.com
# Run with the candidate as --project and a trusted upstream checkout as ARGS[1].
using Enumlib
using Random

length(ARGS) == 1 || error("Pass the upstream Enumlib.jl checkout as the only argument")
const base = abspath(ARGS[1])
const rev = readchomp(`git -C $base rev-parse HEAD`)
@assert rev == "9d4034229a8b18a6ef5835fa844e386297eb17a2"
@assert isempty(readchomp(`git -C $base status --porcelain -- src/algorithms`))
@assert realpath(pkgdir(Enumlib)) != realpath(base)
println("Comparing ", pathof(Enumlib), " to ", rev)

module Reference
    include(joinpath(Main.base, "src", "algorithms", "multinomial.jl"))
    include(joinpath(Main.base, "src", "algorithms", "multinomial_restricted.jl"))
end

function check_id(mults, id)
    expected = Reference.multinomial_unhash(id, mults)
    @assert Reference.multinomial_hash(expected, mults) == id
    @assert multinomial_unhash(id, mults) == expected
    @assert multinomial_hash(expected, mults) == id
end

function check_all()
    total = 0
    for mults in ([2,2], [3,2,1], [4,4], [8,8], [4,4,4], [4,20], [10,10],
                  [0,3,0,1,2], [2,68], [68,2], [0,70,0])
        n = Int(Reference.multinomial_count(mults))
        for id in 0:n-1
            check_id(mults, id)
        end
        total += n
    end
    println("Exhaustive ID comparisons: ", total)

    # Match the six input streams in bench/speedups/multinomial.jl.
    for mults in ([8,8], [15,17], [4,4,4], [6,6,6], [4,20], [10,10])
        rng = MersenneTwister(4416)
        original = Int8[i - 1 for i in eachindex(mults) for _ in 1:mults[i]]
        for _ in 1:4096
            word = shuffle(rng, original)
            id = Reference.multinomial_hash(word, mults)
            @assert multinomial_hash(word, mults) == id
            @assert multinomial_unhash(id, mults) == Reference.multinomial_unhash(id, mults) == word
        end
    end
    println("Matched all 24,576 benchmark inputs")

    # A reflection group with the same restriction at either end.
    for mults in ([3,2,1], [0,2,2,2], [4,4])
        n = sum(mults)
        group = [collect(1:n), collect(n:-1:1)]
        mask = trues(n, length(mults))
        mask[1, end] = mask[end, end] = false
        @assert Enumlib.getUniqueColorings_multinomial(group, mults) ==
                Reference.getUniqueColorings_multinomial(group, mults)
        @assert Enumlib.getUniqueColorings_multinomial_restricted(group, mults, mask) ==
                Reference.getUniqueColorings_multinomial_restricted(group, mults, mask)
    end
    println("Ordered survivors matched in all six crossing-out cases")
end

check_all()
