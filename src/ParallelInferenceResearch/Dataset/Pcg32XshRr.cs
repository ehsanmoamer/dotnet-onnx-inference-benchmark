namespace ParallelInferenceResearch.Dataset;

/// <summary>
/// Approved PCG-XSH-RR 32 generator (64-bit state, 32-bit output).
/// Matches the standard <c>pcg32_srandom_r</c> / <c>pcg32_random_r</c> procedure.
/// Does not use <see cref="System.Random"/>.
/// </summary>
public struct Pcg32XshRr
{
    public const ulong Multiplier = 6364136223846793005UL;
    public const ulong ApprovedInitState = 20261127UL;
    public const ulong ApprovedInitSequence = 54UL;

    public const string AlgorithmId = "PCG-XSH-RR-32";

    private ulong _state;
    private ulong _increment;

    public ulong State => _state;
    public ulong Increment => _increment;

    /// <summary>
    /// Creates a generator with the approved research InitState / InitSequence.
    /// </summary>
    public static Pcg32XshRr CreateApproved() =>
        Create(ApprovedInitState, ApprovedInitSequence);

    /// <summary>
    /// Standard PCG initialization:
    /// state=0; increment=(initSequence&lt;&lt;1)|1; next(); state+=initState; next().
    /// </summary>
    public static Pcg32XshRr Create(ulong initState, ulong initSequence)
    {
        var rng = new Pcg32XshRr();
        unchecked
        {
            rng._state = 0UL;
            rng._increment = (initSequence << 1) | 1UL;
            rng.NextUInt32();
            rng._state += initState;
            rng.NextUInt32();
        }

        return rng;
    }

    /// <summary>Standard <c>pcg32_random_r</c> (XSH-RR) output step.</summary>
    public uint NextUInt32()
    {
        unchecked
        {
            var oldstate = _state;
            _state = oldstate * Multiplier + _increment;
            var xorshifted = (uint)(((oldstate >> 18) ^ oldstate) >> 27);
            var rot = (uint)(oldstate >> 59);
            return (xorshifted >> (int)rot) | (xorshifted << ((-(int)rot) & 31));
        }
    }
}
