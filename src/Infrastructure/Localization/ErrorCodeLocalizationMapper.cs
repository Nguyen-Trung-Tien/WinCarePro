using System;
using WinCarePro.Core.Models;
using WinCarePro.Services;

namespace WinCarePro.Infrastructure.Localization;

/// <summary>
/// Maps canonical <see cref="ErrorCodes"/> values 1:1 to localized strings
/// in <see cref="TranslationManager"/> across both vi-VN and en-US.
/// </summary>
public static class ErrorCodeLocalizationMapper
{
    /// <summary>
    /// Returns the canonical <see cref="TranslationManager"/> key (Err_*) for an error code.
    /// </summary>
    public static string GetLocalizationKey(string? errorCode)
        => ErrorCodes.ToI18nKey(errorCode);

    /// <summary>
    /// Resolves the localized user-facing message for an error code in the active or specified language.
    /// </summary>
    public static string ResolveMessage(string? errorCode, AppLanguage? language = null)
    {
        string key = ErrorCodes.ToI18nKey(errorCode);
        AppLanguage targetLang = language ?? TranslationManager.Instance.CurrentLanguage;
        return TranslationManager.Instance.GetTranslationForLanguage(key, targetLang);
    }

    /// <summary>
    /// Resolves the localized user-facing message for an <see cref="OperationResult"/>.
    /// </summary>
    public static string ResolveMessage(OperationResult result, AppLanguage? language = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        return ResolveMessage(result.ErrorCode, language);
    }

    /// <summary>
    /// Verifies that the given error code has non-empty distinct translations in both vi-VN and en-US.
    /// </summary>
    public static bool HasCompleteTranslations(string errorCode)
    {
        if (!ErrorCodes.IsKnownCode(errorCode))
        {
            return false;
        }

        string key = ErrorCodes.ToI18nKey(errorCode);
        string vi = TranslationManager.Instance.GetTranslationForLanguage(key, AppLanguage.Vietnamese);
        string en = TranslationManager.Instance.GetTranslationForLanguage(key, AppLanguage.English);

        return !string.IsNullOrWhiteSpace(vi)
            && !string.IsNullOrWhiteSpace(en)
            && !string.Equals(vi, key, StringComparison.Ordinal)
            && !string.Equals(en, key, StringComparison.Ordinal);
    }
}
