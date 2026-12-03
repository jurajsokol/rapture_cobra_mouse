namespace Rapture.Core;

public interface IInputReportConnection : IDisposable
{
    /// <summary>Reads one input report. Null means idle timeout; zero means disconnected.</summary>
    int? Read(byte[] report);
}
