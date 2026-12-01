namespace {{ModuleId}}.Tests;

/// <summary>
/// The native part through the wrapper the SDK picked: both wrappers pass the same tests.
/// </summary>
public class NativeCounterTests
{
    [Fact]
    public void TheNativePart_IsLoaded_AndAnswers()
    {
        // #<{{Mark.WIP}}> an example to replace, with the example it tests
        using var instance = new Counter();

        instance.Add(2).Should().Be(2);
        instance.Add(3).Should().Be(5);
        instance.Total.Should().Be(5);
    }

    [Fact]
    public void ADisposedInstance_IsNotUsed()
    {
        var instance = new Counter();
        instance.Dispose();
        instance.Dispose();

        instance.Invoking(it => it.Add(1)).Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void Instances_AreTheirOwn()
    {
        using var first = new Counter();
        using var second = new Counter();

        first.Add(1);
        second.Add(10).Should().Be(10);
    }
}
