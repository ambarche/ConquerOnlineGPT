using System;

// First-party startup lifecycle: cleanup is completed before reporting failure.
internal static class StartupLifecycle
{
    internal static bool Run(Func<bool> startup, Action cleanup, Action<Exception> reportFailure)
    {
        try
        {
            try { return startup(); }
            finally { cleanup(); }
        }
        catch (Exception error)
        {
            reportFailure(error);
            return false;
        }
    }
}
