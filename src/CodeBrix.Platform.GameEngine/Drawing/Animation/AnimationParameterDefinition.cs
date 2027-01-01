namespace CodeBrix.Platform.GameEngine.Drawing.Animation; //was previously: Gondwana.Drawing.Animation;

/// <summary>
/// The kinds of input a state machine can have.
/// </summary>
public enum AnimationParameterKind
{
    /// <summary>A yes or no that stays as it was set. It starts as no.</summary>
    Boolean,

    /// <summary>A number that stays as it was set. It starts as 0.</summary>
    Number,

    /// <summary>A request that stands until a transition has used it.</summary>
    Trigger
}

/// <summary>
/// An input of a state machine. Every sprite has its own value for it.
/// </summary>
public sealed class AnimationParameterDefinition
{
    /// <summary>
    /// Gets or sets the name of the input, unique in its state machine without regard to upper and lower case.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the kind of the input.
    /// </summary>
    public AnimationParameterKind Kind { get; set; }
}

/// <summary>
/// The ways an input can be compared in a condition.
/// </summary>
public enum AnimationComparison
{
    /// <summary>The <see cref="AnimationParameterKind.Boolean"/> is yes.</summary>
    IsTrue,

    /// <summary>The <see cref="AnimationParameterKind.Boolean"/> is no.</summary>
    IsFalse,

    /// <summary>The <see cref="AnimationParameterKind.Trigger"/> was set and not used yet.</summary>
    Triggered,

    /// <summary>The number equals the value.</summary>
    Equal,

    /// <summary>The number does not equal the value.</summary>
    NotEqual,

    /// <summary>The number is less than the value.</summary>
    Less,

    /// <summary>The number is less than or equal to the value.</summary>
    LessOrEqual,

    /// <summary>The number is greater than the value.</summary>
    Greater,

    /// <summary>The number is greater than or equal to the value.</summary>
    GreaterOrEqual
}

/// <summary>
/// A condition of a transition. All conditions of the transition must be met.
/// </summary>
public sealed class AnimationConditionDefinition
{
    /// <summary>
    /// Gets or sets the name of the input that is compared.
    /// </summary>
    public string Parameter { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the comparison. It must fit the kind of the input.
    /// </summary>
    public AnimationComparison Comparison { get; set; }

    /// <summary>
    /// Gets or sets the finite value a number is compared with. The other kinds of input take none.
    /// </summary>
    public double? Value { get; set; }

    internal AnimationParameterKind RequiredKind => Comparison switch
    {
        AnimationComparison.IsTrue or AnimationComparison.IsFalse => AnimationParameterKind.Boolean,
        AnimationComparison.Triggered => AnimationParameterKind.Trigger,
        _ => AnimationParameterKind.Number
    };
}
