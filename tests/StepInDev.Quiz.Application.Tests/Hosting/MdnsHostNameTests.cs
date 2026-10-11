using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Application.Tests.Hosting;

[TestFixture]
public sealed class MdnsHostNameTests
{
    [Test]
    public void TryFormatFromHostName_ValidLabel_ReturnsLocalHost()
    {
        var ok = MdnsHostName.TryFormatFromHostName("Teacher-PC.lan", out var host);

        Assert.That(ok, Is.True);
        Assert.That(host, Is.EqualTo("teacher-pc.local"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void TryFormatFromHostName_Empty_ReturnsFalse(string? hostName)
    {
        Assert.That(MdnsHostName.TryFormatFromHostName(hostName, out _), Is.False);
    }

    [Test]
    public void TryFormatFromHostName_TooLong_ReturnsFalse()
    {
        var label = new string('a', 64);

        Assert.That(MdnsHostName.TryFormatFromHostName(label, out _), Is.False);
    }

    [TestCase("-bad")]
    [TestCase("bad-")]
    [TestCase("bad_name")]
    [TestCase("bad name")]
    public void TryFormatFromHostName_InvalidLabel_ReturnsFalse(string hostName)
    {
        Assert.That(MdnsHostName.TryFormatFromHostName(hostName, out _), Is.False);
    }
}
