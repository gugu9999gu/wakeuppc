namespace WakeUpPc.Tests;

internal static class AssertEx
{
    public static void Equal<T>(T expected, T actual, string? detail = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Expected '{expected}' but got '{actual}'. {detail}");
        }
    }

    public static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string? detail = null)
    {
        if (!expected.SequenceEqual(actual))
        {
            throw new InvalidOperationException($"Sequence mismatch. {detail}");
        }
    }

    public static void True(bool condition, string message = "Expected true.")
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static void False(bool condition, string message = "Expected false.")
    {
        if (condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static void Null(object? value, string message = "Expected null.")
    {
        if (value is not null)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static void NotNull(object? value, string message = "Expected non-null.")
    {
        if (value is null)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static void Throws<TException>(Action action) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException($"Expected exception {typeof(TException).Name} was not thrown.");
    }
}
