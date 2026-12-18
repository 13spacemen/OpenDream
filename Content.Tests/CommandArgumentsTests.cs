using NUnit.Framework;
using OpenDreamShared.Dream;

namespace Content.Tests;

/// <summary>
/// Reading the arguments of a typed or macro command. The expected values are what BYOND 516.1690 gives.
/// </summary>
[TestFixture]
public sealed class CommandArgumentsTests {
    private const DreamValueType Text = DreamValueType.Text;
    private const DreamValueType Num = DreamValueType.Num;

    private static object?[]? Parse(string text, bool requireQuotes, params DreamValueType[] types) {
        var args = new VerbSystem.VerbArg[types.Length];
        for (int i = 0; i < types.Length; i++)
            args[i] = new() { Name = "arg", Types = types[i] };

        return CommandArguments.TryParse(text, args, requireQuotes, out var values, out _) ? values.ToArray() : null;
    }

    [TestCase("\"hello", "hello")]
    [TestCase("\"hello\"", "hello")]
    [TestCase("\"hello\" ", "hello")]
    [TestCase("\"hello ", "hello ")]
    [TestCase("  \" hello", " hello")]
    [TestCase("\"", "")]
    [TestCase("\"\"", "")]
    [TestCase("\"don't", "don't")]
    // A quote only closes before a space or the end
    [TestCase("\"a \"b\" c\"", "a \"b\" c")]
    [TestCase("\"a \"b\" c", "a \"b\" c")]
    [TestCase("\"a\"b", "a\"b")]
    [TestCase("\"a\"b c\"d", "a\"b c\"d")]
    [TestCase("\"a\"\"b\"", "a\"\"b\"")]
    [TestCase("\"he said \"hi\"\"", "he said \"hi\"\"")]
    [TestCase("\"a \\\"b\\\" c\"", "a \"b\" c")]
    [TestCase("\"a\\\"", "a\"")]
    [TestCase("\"a\\nb", "a\nb")]
    [TestCase("\"a\\\\b", "a\\b")]
    [TestCase("\"a\\xb\\", "a\\xb\\")]
    public void QuotedText(string text, string expected) {
        Assert.That(Parse(text, false, Text), Is.EqualTo(new object[] { expected }));
        Assert.That(Parse(text, true, Text), Is.EqualTo(new object[] { expected }));
        Assert.That(Parse(text, true, DreamValueType.Message | DreamValueType.Null), Is.EqualTo(new object[] { expected }));
    }

    [TestCase("hello", "hello")]
    [TestCase("  hello world  ", "hello world  ")]
    [TestCase("hel\"lo\"", "hel\"lo\"")]
    [TestCase("'hello", "'hello")]
    [TestCase("macro-Any \"Tab\"", "macro-Any \"Tab\"")]
    public void TextWithoutQuotes(string text, string expected) {
        Assert.That(Parse(text, false, Text), Is.EqualTo(new object[] { expected }));
        Assert.That(Parse(text, true, Text), Is.Null);
    }

    [Test]
    public void SeveralArguments() {
        Assert.That(Parse("\"a\" \"b", true, Text, Text), Is.EqualTo(new object[] { "a", "b" }));
        Assert.That(Parse("\"a \"b\" c\"  \"d\"", true, Text, Text), Is.EqualTo(new object[] { "a \"b\" c", "d" }));
        Assert.That(Parse("\"a\" x y", false, Text, Text), Is.EqualTo(new object[] { "a", "x y" }));
        Assert.That(Parse("\"hi\" 5", true, Text, Num), Is.EqualTo(new object[] { "hi", 5f }));
        Assert.That(Parse("8  -1.5 ", true, Num, Num), Is.EqualTo(new object[] { 8f, -1.5f }));
        Assert.That(Parse("5 hi there", false, Num, Text), Is.EqualTo(new object[] { 5f, "hi there" }));
        Assert.That(Parse("  \"a\" b ", true, DreamValueType.CommandText), Is.EqualTo(new object[] { "  \"a\" b " }));
    }

    [Test]
    public void MissingArguments() { // The player is asked for these
        Assert.That(Parse("\"a b", true, Text, Text), Is.EqualTo(new object[] { "a b" }));
        Assert.That(Parse("5", true, Num, Text), Is.EqualTo(new object[] { 5f }));
        Assert.That(Parse("\"hi 5", true, Text, Num), Is.EqualTo(new object[] { "hi 5" }));
    }

    [Test]
    public void MissingOptionalArguments() { // The player is only asked for these if a required one comes after them
        const DreamValueType optional = Text | DreamValueType.Null;

        Assert.That(Parse("", true, optional), Is.EqualTo(new object?[] { null }));
        Assert.That(Parse("", true, optional, Num | DreamValueType.Null), Is.EqualTo(new object?[] { null, null }));
        Assert.That(Parse("\"a\" ", true, Text, optional), Is.EqualTo(new object?[] { "a", null }));
        Assert.That(Parse("", true, DreamValueType.CommandText | DreamValueType.Null), Is.EqualTo(new object?[] { null }));
        Assert.That(Parse("", true, Text, optional), Is.Empty);
        Assert.That(Parse("", true, optional, Text), Is.Empty);
        Assert.That(Parse("\"a\"", true, Text, optional, Text), Is.EqualTo(new object[] { "a" }));
    }

    [TestCase("\"a\" b", "b", Text)]
    [TestCase("\"a\" \"b\"", "\"b\"", Text)]
    [TestCase("a b", "a", Text, Text)]
    [TestCase("hi 5", "hi", Text, Num)]
    [TestCase("x", "x", Num)]
    [TestCase("\"5\"", "\"5\"", Num)]
    [TestCase("5 6", "6", Num)]
    [TestCase("5x6", "5x6", Num, Text)]
    [TestCase("x", "x")]
    public void Invalid(string text, string expected, params DreamValueType[] types) {
        var args = new VerbSystem.VerbArg[types.Length];
        for (int i = 0; i < types.Length; i++)
            args[i] = new() { Types = types[i] };

        Assert.That(CommandArguments.TryParse(text, args, false, out _, out var invalid), Is.False);
        Assert.That(invalid, Is.EqualTo(expected));
    }

    [Test]
    public void Usage() {
        var verb = new VerbSystem.VerbInfo {
            Name = "Big Verb",
            Arguments = [new() { Types = Num }, new() { Types = Text | DreamValueType.Null }, new() { Types = DreamValueType.Mob }]
        };

        Assert.That(CommandArguments.GetUsage(verb), Is.EqualTo("big-verb number [\"text\"] parameter"));
    }
}
