using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamShared.Dream;

namespace Content.Tests;

/// <summary>
/// Formatting characters are stripped from text, even when the client and server do it at the same time
/// </summary>
[TestFixture]
public sealed class StringFormatDecoderTests {
    private const char Formatting = (char)0xFF01; // Any 0xFFxx character is one

    [Test]
    public void FormattingIsRemoved() {
        Assert.That(StringFormatDecoder.RemoveFormatting($"{Formatting}the {Formatting}wrench{Formatting}"),
            Is.EqualTo("the wrench"));
        Assert.That(StringFormatDecoder.RemoveFormatting($"{Formatting}{Formatting}"), Is.Empty);
    }

    [Test]
    public void PlainTextIsReturnedAsItIs() {
        const string text = "plain text";

        Assert.That(StringFormatDecoder.RemoveFormatting(text), Is.SameAs(text));
    }

    [Test]
    public void ThreadsDoNotMixTheirText() {
        var expected = Enumerable.Range(0, 64).Select(n => new string((char)('a' + n % 26), 200 + n)).ToArray();
        var inputs = expected.Select(text => string.Join(Formatting, text.ToCharArray())).ToArray();
        var results = new string[inputs.Length];

        Parallel.For(0, inputs.Length * 50, new ParallelOptions { MaxDegreeOfParallelism = 8 }, n => {
            var i = n % inputs.Length;
            var result = StringFormatDecoder.RemoveFormatting(inputs[i]);
            if (result != expected[i])
                results[i] = result;
        });

        Assert.That(results, Is.All.Null, "A result had another thread's text in it");
    }
}
