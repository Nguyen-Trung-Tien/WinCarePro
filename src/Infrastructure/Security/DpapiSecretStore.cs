using System;
using System.Security.Cryptography;
using WinCarePro.Core.Interfaces;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.Infrastructure.Security;

/// <summary>
/// Windows DPAPI-backed implementation of <see cref="ISecretStore"/> (with AES-256-GCM fallback via <see cref="CryptoHelper"/>).
/// </summary>
public sealed class DpapiSecretStore : ISecretStore
{
    public OperationResult<string> Protect(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return OperationResult<string>.FailCode(ErrorCodes.ValidationInvalidInput, "Secret plaintext cannot be null or empty.");
        }

        try
        {
            string cipher = CryptoHelper.ProtectString(plainText);
            return OperationResult<string>.Ok(cipher);
        }
        catch (CryptographicException ex)
        {
            CrashLogger.LogException("DpapiSecretStore.Protect", ex);
            return OperationResult<string>.FailCode(ErrorCodes.InternalUnexpected, ex.Message, ex);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DpapiSecretStore.Protect", ex);
            return OperationResult<string>.FailCode(ErrorCodes.InternalUnexpected, ex.Message, ex);
        }
    }

    public OperationResult<string> Unprotect(string protectedPayload)
    {
        if (string.IsNullOrWhiteSpace(protectedPayload))
        {
            return OperationResult<string>.FailCode(ErrorCodes.ValidationInvalidInput, "Protected payload cannot be null or empty.");
        }

        try
        {
            string plain = CryptoHelper.UnprotectString(protectedPayload);
            if (string.IsNullOrEmpty(plain))
            {
                return OperationResult<string>.FailCode(ErrorCodes.SecSignatureInvalid, "Failed to decrypt protected payload.");
            }
            return OperationResult<string>.Ok(plain);
        }
        catch (CryptographicException ex)
        {
            CrashLogger.LogException("DpapiSecretStore.Unprotect", ex);
            return OperationResult<string>.FailCode(ErrorCodes.SecSignatureInvalid, ex.Message, ex);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DpapiSecretStore.Unprotect", ex);
            return OperationResult<string>.FailCode(ErrorCodes.InternalUnexpected, ex.Message, ex);
        }
    }
}
