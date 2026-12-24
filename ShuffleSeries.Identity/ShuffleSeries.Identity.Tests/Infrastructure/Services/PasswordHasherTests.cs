using System.Diagnostics;
using ShuffleSeries.Identity.Infrastructure.Services;

namespace ShuffleSeries.Identity.Tests.Infrastructure.Services;

public class PasswordHasherTests
{
    // PBKDF2-HMAC-SHA512, salt [1..16], 32 bayt çıktı; Python hashlib ile bağımsız hesaplandı.
    private const string VectorPassword = "TestVectorPassword123!";
    private const string LegacyHash = "AQIDBAUGBwgJCgsMDQ4PEA==:ti06sjaXeqguZRogVkA/CtarTvJNHrjB3YWOWwR+1C0="; // 100.000
    private const string CurrentHash = "220000:AQIDBAUGBwgJCgsMDQ4PEA==:AI05Fcuh9QtC1VM4YwFWxjlW/AVDCHMKgd9SUMc5cAc=";

    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void HashPassword_ShouldStoreIterationCountSaltAndHash()
    {
        // Act
        var hash = _hasher.HashPassword("MySecretP@ssw0rd");

        // Assert
        hash.Should().StartWith("220000:");
        hash.Split(':').Should().HaveCount(3);
    }

    [Fact]
    public void VerifyPassword_WithCorrectPassword_ShouldReturnTrue()
    {
        // Arrange
        const string password = "ValidPassword123!";
        var hash = _hasher.HashPassword(password);

        // Act
        var isValid = _hasher.VerifyPassword(password, hash);

        // Assert
        isValid.Should().BeTrue();
    }

    [Fact]
    public void VerifyPassword_WithWrongPassword_ShouldReturnFalse()
    {
        // Arrange
        var hash = _hasher.HashPassword("CorrectPassword");

        // Act
        var isValid = _hasher.VerifyPassword("WrongPassword", hash);

        // Assert
        isValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(LegacyHash)]
    [InlineData(CurrentHash)]
    public void VerifyPassword_WithKnownPbkdf2HmacSha512Vector_ShouldUseStoredIterationCount(string knownHash)
    {
        _hasher.VerifyPassword(VectorPassword, knownHash).Should().BeTrue();
        _hasher.VerifyPassword("WrongPassword", knownHash).Should().BeFalse();
    }

    [Theory]
    [InlineData("not-a-hash")]
    [InlineData("0:AQIDBAUGBwgJCgsMDQ4PEA==:AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=")]
    [InlineData("-5:AQIDBAUGBwgJCgsMDQ4PEA==:AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=")]
    [InlineData("abc:AQIDBAUGBwgJCgsMDQ4PEA==:AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=")]
    [InlineData("220000:***:***")]
    [InlineData("1:2:3:4")]
    public void VerifyPassword_WithMalformedHash_ShouldReturnFalse(string malformedHash)
    {
        _hasher.VerifyPassword(VectorPassword, malformedHash).Should().BeFalse();
    }

    [Fact]
    public void NeedsRehash_ShouldBeTrueOnlyForCheaperHashes()
    {
        _hasher.NeedsRehash(LegacyHash).Should().BeTrue();
        _hasher.NeedsRehash(CurrentHash).Should().BeFalse();
        _hasher.NeedsRehash(_hasher.HashPassword(VectorPassword)).Should().BeFalse();
        _hasher.NeedsRehash(_hasher.DummyPasswordHash).Should().BeFalse("sahte hash gerçek hash kadar sürmelidir");
    }

    [Fact]
    public void VerifyPassword_WhenRejected_ShouldCostTheSameForLegacyCurrentAndDummyHash()
    {
        var current = MeasureRejection(CurrentHash);

        // Tamamlama olmadan eski hash'in oranı 100/220 = 0,45 olur. En kısa ölçüm, paralel testlerin gürültüsünü eler.
        (MeasureRejection(LegacyHash) / current).Should().BeInRange(0.7, 1.4);
        (MeasureRejection(_hasher.DummyPasswordHash) / current).Should().BeInRange(0.7, 1.4);
    }

    private double MeasureRejection(string hash) =>
        Enumerable.Range(0, 7).Min(_ =>
        {
            var start = Stopwatch.GetTimestamp();
            _hasher.VerifyPassword("WrongPassword", hash).Should().BeFalse();
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        });
}
