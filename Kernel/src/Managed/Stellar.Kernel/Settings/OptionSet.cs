using System.Collections.Generic;

namespace Stellar.Kernel.Settings;

/// <summary>
/// A set of options: properties marked <see cref="OptionAttribute"/>, filled by a reader of options from a source of
/// settings (<see cref="ISettingsSource"/>).
/// </summary>
/// <remarks>
/// <para>The set only says what it holds. Where the values come from is the business of the source, how they are read
/// the business of the reader (<c>Stellar.Core.Settings.OptionReader</c>).</para>
/// <para>An option that cannot be read keeps its fallback (the initial value of the property) and is told in
/// <see cref="Problems"/>. A section is an <see cref="OptionSet"/> itself; its problems are told by the set it belongs
/// to, as <c>Section:Name</c>.</para>
/// </remarks>
public abstract class OptionSet
    : IOptionTarget
{
    private readonly List<string> _problems = [];

    /// <summary>
    /// Gets the options that could not be read, one line each.
    /// </summary>
    public IReadOnlyList<string> Problems => _problems;

    /// <summary>
    /// Called once every option is filled: the place for what one option says about another.
    /// </summary>
    protected virtual void OnRead()
    {
    }

    /// <summary>
    /// Tells a problem found in <see cref="OnRead"/>.
    /// </summary>
    protected void AddProblem(string problem)
    {
        _problems.Add(problem);
    }

    void IOptionTarget.AddProblem(string problem)
    {
        _problems.Add(problem);
    }

    void IOptionTarget.OnFilled()
    {
        OnRead();
    }
}
