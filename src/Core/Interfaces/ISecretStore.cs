using WinCarePro.Core.Models;

namespace WinCarePro.Core.Interfaces;

/// <summary>
/// OS-native secret storage port for encrypting and decrypting sensitive tokens and credentials.
/// Implementations MUST never persist or return plaintext secrets on failure.
/// </summary>
public interface ISecretStore
{
    OperationResult<string> Protect(string plainText);
    OperationResult<string> Unprotect(string protectedPayload);
}
