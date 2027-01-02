using System.Runtime.CompilerServices;
using UnityEngine;

/// <summary>
/// Central logging switch and error context. Errors always include source context.
/// </summary>
public static class GameLogger
{
    public static bool Verbose { get; set; } = true;

    public static void Info(
        string message,
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int line = 0,
        [CallerMemberName] string memberName = "")
    {
        if (!Verbose)
        {
            return;
        }

        Debug.Log($"[M1] {message}");
    }

    public static void Warning(
        string message,
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int line = 0,
        [CallerMemberName] string memberName = "")
    {
        if (!Verbose)
        {
            return;
        }

        Debug.LogWarning(WithContext(message, filePath, line, memberName));
    }

    public static void Error(
        string message,
        [CallerFilePath] string filePath = "",
        [CallerLineNumber] int line = 0,
        [CallerMemberName] string memberName = "")
    {
        Debug.LogError(WithContext(message, filePath, line, memberName));
    }

    private static string WithContext(string message, string filePath, int line, string memberName)
    {
        return $"[M1] {message} | {filePath}:{line} | {memberName}";
    }
}
