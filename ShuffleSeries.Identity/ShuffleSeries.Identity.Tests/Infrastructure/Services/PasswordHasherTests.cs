using ShuffleSeries.Identity.Infrastructure.Services;

namespace ShuffleSeries.Identity.Tests.Infrastructure.Services;

public class PasswordHasherTests
{
    // Salt [1..16], 32 bayt çıktı; Python argon2-cffi ile bağımsız hesaplandı.
    private const string VectorPassword = "TestVectorPassword123!";
    private const string CurrentHash = "$argon2id$v=19$m=19456,t=2,p=1$AQIDBAUGBwgJCgsMDQ4PEA$D6tFILs+CyO1ZK8IDRWx5HTmzvvz+TlAmeEppWpIbIY";
    private const string CheaperHash = "$argon2id$v=19$m=8192,t=1,p=1$AQIDBAUGBwgJCgsMDQ4PEA$Abus1T+q6P3mxkTlN98dLpLkqtp3j+Vc8/SNZRWDPlQ";

    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void HashPassword_ShouldUseTheOwaspArgon2idCost_AndARandomSalt()
    {
        // Act
        var hash = _hasher.HashPassword("MySecretP@ssw0rd");

        // Assert
        hash.Should().StartWith("$argon2id$v=19$m=19456,t=2,p=1$");
        hash.Should().NotBe(_hasher.HashPassword("MySecretP@ssw0rd"));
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
    [InlineData(CurrentHash)]
    [InlineData(CheaperHash)]
    public void VerifyPassword_WithIndependentArgon2idVector_ShouldUseTheStoredCost(string knownHash)
    {
        _hasher.VerifyPassword(VectorPassword, knownHash).Should().BeTrue();
        _hasher.VerifyPassword("WrongPassword", knownHash).Should().BeFalse();
    }

    [Theory]
    [InlineData("not-a-hash")]
    [InlineData("AQIDBAUGBwgJCgsMDQ4PEA==:ti06sjaXeqguZRogVkA/CtarTvJNHrjB3YWOWwR+1C0=")] // eski PBKDF2 biçimi
    [InlineData("$argon2i$v=19$m=19456,t=2,p=1$AQIDBAUGBwgJCgsMDQ4PEA$D6tFILs+CyO1ZK8IDRWx5HTmzvvz+TlAmeEppWpIbIY")]
    [InlineData("$argon2id$v=19$m=0,t=0,p=1$AQIDBAUGBwgJCgsMDQ4PEA$D6tFILs+CyO1ZK8IDRWx5HTmzvvz+TlAmeEppWpIbIY")]
    [InlineData("$argon2id$v=19$m=19456,t=2,p=1$AQID$D6tFILs+CyO1ZK8IDRWx5HTmzvvz+TlAmeEppWpIbIY")]
    [InlineData("$argon2id$v=19$m=19456,t=2,p=1$A$A")]
    public void VerifyPassword_WithMalformedOrUnsupportedHash_ShouldReturnFalse(string malformedHash)
    {
        _hasher.VerifyPassword(VectorPassword, malformedHash).Should().BeFalse();
    }

    [Fact]
    public void NeedsRehash_ShouldBeTrueOnlyWhenTheCostDiffers()
    {
        _hasher.NeedsRehash(CheaperHash).Should().BeTrue();
        _hasher.NeedsRehash(CurrentHash).Should().BeFalse();
        _hasher.NeedsRehash(_hasher.HashPassword(VectorPassword)).Should().BeFalse();
    }

    [Fact]
    public void DummyPasswordHash_ShouldCostTheSameAsARealHash_AndMatchNothing()
    {
        _hasher.NeedsRehash(_hasher.DummyPasswordHash).Should().BeFalse("yoksa süre hesabın var olmadığını gösterir");
        _hasher.VerifyPassword(VectorPassword, _hasher.DummyPasswordHash).Should().BeFalse();
    }
}
