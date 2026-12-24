namespace ShuffleSeries.Identity.Application.Common.Interfaces;

public interface IPasswordHasher
{
    /// <summary>Hiçbir parolayla eşleşmeyen, doğrulaması yeni bir hash kadar süren hash (hesap varlığı süreden anlaşılmasın diye).</summary>
    string DummyPasswordHash { get; }

    string HashPassword(string password);
    bool VerifyPassword(string password, string passwordHash);

    /// <summary>Hash güncel maliyetle üretilmediyse true.</summary>
    bool NeedsRehash(string passwordHash);
}
