using System.Text;
using WebGpuSharp.Marshalling;

namespace WebGpuSharp.Tests;

/// <summary>These tests need a working GPU adapter.</summary>
public class DeviceCallbackTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static (Instance Instance, Adapter Adapter) CreateAdapter()
    {
        var instance = WebGPU.CreateInstance()!;
        var adapter = instance.RequestAdapterSync(new RequestAdapterOptions { CompatibleSurface = null! });
        Assert.NotNull(adapter);
        return (instance, adapter);
    }

    private static void PumpUntil(Instance instance, Func<bool> condition)
    {
        var handle = WebGPUMarshal.GetHandle(instance);
        SpinWait.SpinUntil(() =>
        {
            handle.ProcessEvents();
            Thread.Sleep(10);
            return condition();
        }, Timeout);
    }

    // Invalid: MapRead may only be combined with CopyDst.
    private static void CauseValidationError(Device device) =>
        device.CreateBuffer(new BufferDescriptor
        {
            Size = 16,
            Usage = BufferUsage.MapRead | BufferUsage.Storage,
        });

    [Fact]
    public void UncapturedErrorCallback_IsInvokedForEveryError()
    {
        var (instance, adapter) = CreateAdapter();
        int count = 0;
        ErrorType? receivedType = null;
        string? receivedMessage = null;
        var device = adapter.RequestDeviceSync(new DeviceDescriptor
        {
            UncapturedErrorCallback = (type, message) =>
            {
                receivedType = type;
                receivedMessage = Encoding.UTF8.GetString(message);
                Interlocked.Increment(ref count);
            },
        });

        CauseValidationError(device);
        PumpUntil(instance, () => Volatile.Read(ref count) >= 1);
        Assert.Equal(1, Volatile.Read(ref count));
        Assert.Equal(ErrorType.Validation, receivedType);
        Assert.False(string.IsNullOrEmpty(receivedMessage));

        CauseValidationError(device);
        PumpUntil(instance, () => Volatile.Read(ref count) >= 2);
        Assert.Equal(2, Volatile.Read(ref count));
        GC.KeepAlive(device);
    }

    [Fact]
    public void DeviceLostCallback_IsInvokedWhenDeviceIsDestroyed()
    {
        var (instance, adapter) = CreateAdapter();
        int count = 0;
        DeviceLostReason? receivedReason = null;
        var device = adapter.RequestDeviceSync(new DeviceDescriptor
        {
            DeviceLostCallback = (reason, message) =>
            {
                receivedReason = reason;
                Interlocked.Increment(ref count);
            },
        });

        WebGPUMarshal.GetHandle(device).Destroy();
        PumpUntil(instance, () => Volatile.Read(ref count) >= 1);

        Assert.Equal(1, Volatile.Read(ref count));
        Assert.Equal(DeviceLostReason.Destroyed, receivedReason);
        GC.KeepAlive(device);
    }

    [Fact]
    public void ThrowingCallback_DoesNotCrashProcess()
    {
        var (instance, adapter) = CreateAdapter();
        int count = 0;
        var device = adapter.RequestDeviceSync(new DeviceDescriptor
        {
            UncapturedErrorCallback = (type, message) =>
            {
                Interlocked.Increment(ref count);
                throw new InvalidOperationException("Thrown on purpose by a test");
            },
        });

        CauseValidationError(device);
        PumpUntil(instance, () => Volatile.Read(ref count) >= 1);
        CauseValidationError(device);
        PumpUntil(instance, () => Volatile.Read(ref count) >= 2);

        Assert.Equal(2, Volatile.Read(ref count));
        GC.KeepAlive(device);
    }
}
