namespace {{ModuleId}}.Tests;

public class Native{{ModuleIdentifier}}Tests
{
    [Fact]
    public void TheNativePart_IsLoaded_AndAnswers()
    {
        // #<{{Mark.WIP}}> an example to replace, with the example it tests
        using var instance = new {{ModuleIdentifier}}();

        instance.Add(2).Should().Be(2);
        instance.Add(3).Should().Be(5);
    }

    [Fact]
    public void ADisposedInstance_IsNotUsed()
    {
        var instance = new {{ModuleIdentifier}}();
        instance.Dispose();
        instance.Dispose();

        instance.Invoking(it => it.Add(1)).Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void Instances_AreTheirOwn()
    {
        using var first = new {{ModuleIdentifier}}();
        using var second = new {{ModuleIdentifier}}();

        first.Add(1);
        second.Add(10).Should().Be(10);
    }
}
