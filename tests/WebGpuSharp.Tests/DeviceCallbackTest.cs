using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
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
            UncapturedErrorCallback = (_, type, message) =>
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
        Device? receivedDevice = null;
        DeviceLostReason? receivedReason = null;
        var device = adapter.RequestDeviceSync(new DeviceDescriptor
        {
            DeviceLostCallback = (lostDevice, reason, message) =>
            {
                receivedDevice = lostDevice;
                receivedReason = reason;
                Interlocked.Increment(ref count);
            },
        });

        WebGPUMarshal.GetHandle(device).Destroy();
        PumpUntil(instance, () => Volatile.Read(ref count) >= 1);

        Assert.Equal(1, Volatile.Read(ref count));
        Assert.Equal(DeviceLostReason.Destroyed, receivedReason);
        Assert.True(device == receivedDevice);
        GC.KeepAlive(device);
    }

    [Fact]
    public void SharedUncapturedErrorCallback_ReceivesTheDeviceThatFailed()
    {
        // An adapter can only create one device, so each device gets its own
        var (instance, adapterA) = CreateAdapter();
        var adapterB = instance.RequestAdapterSync(new RequestAdapterOptions { CompatibleSurface = null! })!;
        var received = new ConcurrentQueue<Device>();
        Action<Device, ErrorType, ReadOnlySpan<byte>> callback = (device, _, _) => received.Enqueue(device);
        var deviceA = adapterA.RequestDeviceSync(new DeviceDescriptor { UncapturedErrorCallback = callback });
        var deviceB = adapterB.RequestDeviceSync(new DeviceDescriptor { UncapturedErrorCallback = callback });
        Assert.False(deviceA == deviceB);

        CauseValidationError(deviceB);
        PumpUntil(instance, () => received.Count >= 1);
        CauseValidationError(deviceA);
        PumpUntil(instance, () => received.Count >= 2);

        var devices = received.ToArray();
        Assert.Equal(2, devices.Length);
        Assert.True(devices[0] == deviceB);
        Assert.True(devices[1] == deviceA);
    }

    [Fact]
    public void ReceivedDevice_StaysUsableAfterTheCallback()
    {
        var (instance, adapter) = CreateAdapter();
        Device? received = null;
        RequestAndDropDevice(adapter, new DeviceDescriptor
        {
            UncapturedErrorCallback = (device, _, _) => Volatile.Write(ref received, device),
        }, causeError: true);
        PumpUntil(instance, () => Volatile.Read(ref received) != null);

        CollectGarbage();

        // The original wrapper is gone, so only the reference taken for the callback keeps the device alive
        Assert.NotNull(received);
        Assert.NotNull(received.CreateBuffer(new BufferDescriptor { Size = 16, Usage = BufferUsage.CopyDst }));
        GC.KeepAlive(received);
    }

    [Fact]
    public void CollectingTheReceivedDevice_DoesNotReleaseTheOriginal()
    {
        var (instance, adapter) = CreateAdapter();
        int errorCount = 0;
        int lostCount = 0;
        var device = adapter.RequestDeviceSync(new DeviceDescriptor
        {
            UncapturedErrorCallback = (_, _, _) => Interlocked.Increment(ref errorCount),
            DeviceLostCallback = (_, _, _) => Interlocked.Increment(ref lostCount),
        });

        CauseValidationError(device);
        PumpUntil(instance, () => Volatile.Read(ref errorCount) >= 1);
        Assert.Equal(1, Volatile.Read(ref errorCount));

        // Without its own reference, the wrapper given to the callback would release the original device here
        for (int i = 0; i < 5; i++)
        {
            CollectGarbage();
            Thread.Sleep(20);
        }

        Assert.Equal(0, Volatile.Read(ref lostCount));
        GC.KeepAlive(device);
    }

    [Fact]
    public void DeviceLostCallback_IsSafeWhenLastReferenceIsReleased()
    {
        var (instance, adapter) = CreateAdapter();
        int count = 0;
        Device? receivedDevice = null;
        DeviceLostReason? receivedReason = null;
        RequestAndDropDevice(adapter, new DeviceDescriptor
        {
            DeviceLostCallback = (device, reason, _) =>
            {
                receivedDevice = device;
                receivedReason = reason;
                Interlocked.Increment(ref count);
            },
        }, causeError: false);

        CollectGarbage();
        PumpUntil(instance, () => Volatile.Read(ref count) >= 1);

        Assert.Equal(1, Volatile.Read(ref count));
        Assert.Equal(DeviceLostReason.Destroyed, receivedReason);
        Assert.Null(receivedDevice);
    }

    [Fact]
    public void DeviceLostCallback_ReceivesNullWhenCreationFails()
    {
        var (instance, adapter) = CreateAdapter();
        int count = 0;
        Device? receivedDevice = null;
        DeviceLostReason? receivedReason = null;
        Assert.Throws<WebGPUException>(() => adapter.RequestDeviceSync(new DeviceDescriptor
        {
            RequiredLimits = new Limits { MaxTextureDimension2D = 100_000_000 },
            DeviceLostCallback = (device, reason, _) =>
            {
                receivedDevice = device;
                receivedReason = reason;
                Interlocked.Increment(ref count);
            },
        }));
        PumpUntil(instance, () => Volatile.Read(ref count) >= 1);

        Assert.Equal(1, Volatile.Read(ref count));
        Assert.Equal(DeviceLostReason.FailedCreation, receivedReason);
        Assert.Null(receivedDevice);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RequestAndDropDevice(Adapter adapter, in DeviceDescriptor descriptor, bool causeError)
    {
        var device = adapter.RequestDeviceSync(descriptor);
        if (causeError)
        {
            CauseValidationError(device);
        }
    }

    private static void CollectGarbage()
    {
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    [Fact]
    public void ThrowingCallback_DoesNotCrashProcess()
    {
        var (instance, adapter) = CreateAdapter();
        int count = 0;
        var device = adapter.RequestDeviceSync(new DeviceDescriptor
        {
            UncapturedErrorCallback = (_, type, message) =>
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
