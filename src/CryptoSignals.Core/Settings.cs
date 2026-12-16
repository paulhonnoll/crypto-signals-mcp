using System.ComponentModel.DataAnnotations;

namespace CryptoSignals.Core;

internal static class Settings
{
    /// <summary>Reject invalid settings at the call site, the same rules a host applies at startup.</summary>
    public static T EnsureValid<T>(T settings) where T : class
    {
        Validator.ValidateObject(settings, new ValidationContext(settings), validateAllProperties: true);
        return settings;
    }
}
