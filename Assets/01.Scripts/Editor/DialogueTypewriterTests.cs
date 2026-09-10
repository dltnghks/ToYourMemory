using NUnit.Framework;

public sealed class DialogueTypewriterTests
{
    [Test]
    public void Tick_RevealsCharactersAtConfiguredSpeed()
    {
        DialogueTypewriter typewriter = new DialogueTypewriter();
        typewriter.Begin(5);

        typewriter.Tick(0.05f, 20f);

        Assert.AreEqual(1, typewriter.VisibleCharacterCount);
        Assert.IsTrue(typewriter.IsRevealing);
    }

    [Test]
    public void Complete_RevealsAllCharactersImmediately()
    {
        DialogueTypewriter typewriter = new DialogueTypewriter();
        typewriter.Begin(5);
        typewriter.Tick(0.01f, 20f);

        typewriter.Complete();

        Assert.AreEqual(5, typewriter.VisibleCharacterCount);
        Assert.IsFalse(typewriter.IsRevealing);
    }
}