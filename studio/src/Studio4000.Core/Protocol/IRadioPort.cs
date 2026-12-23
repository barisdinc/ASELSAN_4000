namespace Studio4000.Core.Protocol;

// gerçek port da simülatör de bunun arkasında
public interface IRadioPort : IAsyncDisposable
{
    bool IsSimulator { get; }

    string DisplayName { get; }

    Action<byte>? OnByte { get; set; }

    Task WriteAsync(byte[] bytes);

    Task SleepAsync(int ms);

    // veri gelirse erken döner
    Task WaitDataAsync(int ms);

    double Now { get; }
}
