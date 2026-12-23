namespace WebGpuSharp;

/// <inheritdoc cref="FFI.DeviceDescriptorFFI"/>
public ref partial struct DeviceDescriptor
{
    public DeviceDescriptor() { }

    /// <inheritdoc cref="FFI.DeviceDescriptorFFI.Label"/>
    public WGPURefText Label;
    /// <inheritdoc cref="FFI.DeviceDescriptorFFI.RequiredFeatures"/>
    public Span<FeatureName> RequiredFeatures;
    /// <inheritdoc cref="FFI.DeviceDescriptorFFI.RequiredLimits"/>
    public Limits? RequiredLimits;
    /// <inheritdoc cref="FFI.DeviceDescriptorFFI.DefaultQueue"/>
    public QueueDescriptor DefaultQueue;

    /// <inheritdoc cref="FFI.DeviceDescriptorFFI.DeviceLostCallbackInfo"/>
    /// <remarks>
    /// The device is null when there is no usable device, for example when it failed to be created.
    /// Otherwise it is a new wrapper around the lost device: compare it with <c>==</c>, not by reference.
    /// The callback runs on a thread pool thread.
    /// </remarks>
    public Action<Device?, DeviceLostReason, ReadOnlySpan<byte>>? DeviceLostCallback;
    /// <inheritdoc cref="FFI.DeviceDescriptorFFI.UncapturedErrorCallbackInfo"/>
    /// <remarks>
    /// The device is a new wrapper around the device that caused the error: compare it with <c>==</c>, not by reference.
    /// The callback runs on a thread pool thread.
    /// </remarks>
    public Action<Device, ErrorType, ReadOnlySpan<byte>>? UncapturedErrorCallback;
}