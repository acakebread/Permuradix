# Andrew Cakebread <acakebread@massivehadron.com>
# https://github.com/acakebread/Permuradix · https://massivehadron.com
# Run once against each checkout. Keep default algorithm and resource checks.
using Enumlib

function signature(result)
    # Same ordered fields and FNV-1a constants as test/test_output_checksums.jl.
    mix(h, x) = (h ⊻ UInt64(x)) * UInt64(1099511628211)
    h = UInt64(14695981039346656037)
    for structure in result
        h = mix(h, structure.supercell_id)
        h = mix(h, structure.orbit_size)
        for x in structure.labeling
            h = mix(h, x)
        end
    end
    return (length(result), string(h, base=16))
end

function run_batch()
    println("Julia ", VERSION, ", ", Sys.CPU_NAME, ", threads = ", Threads.nthreads())
    println(pathof(Enumlib))
    fcc = ParentLattice([0.0 0.5 0.5; 0.5 0.0 0.5; 0.5 0.5 0.0])
    # Fixed binary workloads from Enumlib bench/runbench.jl sections 2 and 6,
    # plus two equiatomic ternaries. One call per case per batch.
    jobs = [(2,4), (2,8), (2,12), (2,14), (2,16), (2,18), (3,9), (3,12)]
    cases = [(Sites(fcc, collect(0:k-1)), VolumeRange(n:n), Concentration(fill(1//k, k)))
             for (k,n) in jobs]
    solve((sites,cells,conc)) = enumerate_structures(fcc, sites; supercells=cells, concentration=conc)
    expected = [signature(solve(c)) for c in cases]
    times = zeros(length(cases), 5)
    for r in axes(times, 2)
        for i in eachindex(cases)
            c = cases[i]
            start = time_ns()
            result = solve(c)
            times[i,r] = (time_ns() - start) / 1e6
            @assert signature(result) == expected[i]
        end
    end
    report(t) = println(" median ms ", round(sort(collect(t))[3], digits=3),
                        " samples ", round.(collect(t), digits=3))
    for i in eachindex(jobs)
        print(jobs[i], " ", expected[i])
        report(times[i,:])
    end
    print("Batch")
    report(vec(sum(times, dims=1)))
end

run_batch()
