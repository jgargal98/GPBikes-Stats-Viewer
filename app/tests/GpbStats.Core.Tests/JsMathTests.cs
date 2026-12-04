namespace GpbStats.Core.Tests;

public sealed class JsMathTests
{
    [Theory]
    [InlineData(2.5, 3)]
    [InlineData(-2.5, -2)]
    [InlineData(65.536, 66)]
    public void Round_takes_halves_up(double value, double expected) => Assert.Equal(expected, JsMath.Round(value));

    [Theory]
    [InlineData("", 0)]
    [InlineData("  ", 0)]
    [InlineData(" 12.5 ", 12.5)]
    [InlineData("-3", -3)]
    [InlineData("1e3", 1000)]
    public void ParseNumber_reads_like_JavaScript(string text, double expected) =>
        Assert.Equal(expected, JsMath.ParseNumber(text));

    [Fact]
    public void ParseNumber_gives_NaN_for_text() => Assert.True(double.IsNaN(JsMath.ParseNumber("abc")));

    [Theory]
    [InlineData(78.682129, 78.682)]
    [InlineData(0.125, 0.13)] // exactly half: up, as toFixed does
    [InlineData(1.0005, 1.0)] // stored just below 1.0005
    [InlineData(1.0015, 1.002)] // stored just above 1.0015
    public void RoundToDecimals_rounds_the_stored_value(double value, double expected)
    {
        var digits = value == 0.125 ? 2 : 3;
        Assert.Equal(expected, JsMath.RoundToDecimals(value, digits));
    }

    [Fact]
    public void UpperMedian_takes_the_upper_middle_of_an_even_count()
    {
        Assert.Equal(3, JsMath.UpperMedian([4, 1, 3, 2]));
        Assert.Equal(2, JsMath.UpperMedian([3, 2, 1]));
        Assert.True(double.IsNaN(JsMath.UpperMedian([])));
    }
}
