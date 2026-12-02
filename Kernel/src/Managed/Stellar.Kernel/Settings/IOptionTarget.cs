namespace Stellar.Kernel.Settings;

/// <summary>
/// What a reader of options tells the set it fills. <see cref="OptionSet"/> implements it explicitly: code that uses
/// the set does not see it.
/// </summary>
public interface IOptionTarget
{
    /// <summary>
    /// Tells an option that could not be read.
    /// </summary>
    /// <param name="problem">One line: the name, the text, what was expected.</param>
    void AddProblem(string problem);

    /// <summary>
    /// Tells the set that every option is filled.
    /// </summary>
    void OnFilled();
}
