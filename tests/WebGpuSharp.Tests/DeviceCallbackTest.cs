using WebGpuSharp.Marshalling;

namespace WebGpuSharp.Tests;

public class DeviceCallbackTest
{
    // https://github.com/EmilSV/WebGPUSharp/issues/2
    // Needs a working GPU adapter.
    [Fact]
    public void UncapturedErrorAndDeviceLostCallbacks_AreInvoked()
    {
        var instance = WebGPU.CreateInstance()!;
        var adapter = instance.RequestAdapterSync(new RequestAdapterOptions { CompatibleSurface = null! })!;
        using var errorReceived = new ManualResetEventSlim();
        using var lostReceived = new ManualResetEventSlim();
        Device? errorDevice = null;
        Device? lostDevice = null;
        var device = adapter.RequestDeviceSync(new DeviceDescriptor
        {
            UncapturedErrorCallback = (device, type, message) =>
            {
                errorDevice = device;
                errorReceived.Set();
            },
            DeviceLostCallback = (device, reason, message) =>
            {
                lostDevice = device;
                lostReceived.Set();
            },
        });

        // Invalid: MapRead may only be combined with CopyDst
        device.CreateBuffer(new BufferDescriptor { Size = 16, Usage = BufferUsage.MapRead | BufferUsage.Storage });
        WebGPUMarshal.GetHandle(instance).ProcessEvents();
        Assert.True(errorReceived.Wait(TimeSpan.FromSeconds(5)));
        Assert.True(device == errorDevice);

        WebGPUMarshal.GetHandle(device).Destroy();
        WebGPUMarshal.GetHandle(instance).ProcessEvents();
        Assert.True(lostReceived.Wait(TimeSpan.FromSeconds(5)));
        Assert.True(device == lostDevice);
    }
}
