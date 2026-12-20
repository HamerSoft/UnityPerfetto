namespace Hamersoft.UnityPerfetto
{
    public enum PerfettoBackend
    {
        InProcess = 0,
        System = 1,
    }

    public enum PerfettoStatus
    {
        Ok = 0,
        NotInitialized = 1,
        AlreadyInitialized = 2,
        InvalidArgument = 3,
        NotSupported = 4,
        Internal = 5,
        NoSession = 6,
    }
}
