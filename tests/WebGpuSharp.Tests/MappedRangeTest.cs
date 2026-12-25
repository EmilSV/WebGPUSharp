using WebGpuSharp.FFI;

namespace WebGpuSharp.Tests;

// https://github.com/EmilSV/WebGPUSharp/issues/3
// Typed mapped ranges take the offset in bytes and the size in elements.
// Needs a working GPU adapter.
public class MappedRangeTest
{
    // (offset in bytes, size in elements, expected content) for a buffer holding the uints 0..7.
    public static TheoryData<nuint, nuint, uint[]> Ranges => new()
    {
        { 0, 8, [0, 1, 2, 3, 4, 5, 6, 7] },
        { 8, 2, [2, 3] },
        { 16, 4, [4, 5, 6, 7] },
        { 0, WebGPU_FFI.WHOLE_MAP_SIZE, [0, 1, 2, 3, 4, 5, 6, 7] },
        { 8, WebGPU_FFI.WHOLE_MAP_SIZE, [2, 3, 4, 5, 6, 7] },
        // Out of range
        { 16, 8, [] },
        { 64, WebGPU_FFI.WHOLE_MAP_SIZE, [] },
    };

    private static Buffer CreateMappedBuffer()
    {
        var instance = WebGPU.CreateInstance()!;
        var adapter = instance.RequestAdapterSync(new RequestAdapterOptions { CompatibleSurface = null! })!;
        var device = adapter.RequestDeviceSync(new DeviceDescriptor());
        var buffer = device.CreateBuffer(new BufferDescriptor
        {
            Size = 8 * sizeof(uint),
            Usage = BufferUsage.CopySrc | BufferUsage.CopyDst,
            MappedAtCreation = true,
        })!;
        buffer.GetMappedRange<uint>(span =>
        {
            for (int i = 0; i < span.Length; i++)
            {
                span[i] = (uint)i;
            }
        });
        return buffer;
    }

    [Theory]
    [MemberData(nameof(Ranges))]
    public void Buffer_AllTypedOverloads(nuint offset, nuint size, uint[] expected)
    {
        var buffer = CreateMappedBuffer();

        uint[]? result = null;
        buffer.GetConstMappedRange<uint>(offset, size, span => result = span.ToArray());
        Assert.Equal(expected, result);
        result = null;
        buffer.GetConstMappedRange<uint, int>(offset, size, (span, _) => result = span.ToArray(), 0);
        Assert.Equal(expected, result);
        Assert.Equal(expected, buffer.GetConstMappedRange<uint[], uint>(offset, size, span => span.ToArray()));
        Assert.Equal(expected, buffer.GetConstMappedRange<uint[], uint, int>(offset, size, (span, _) => span.ToArray(), 0));

        result = null;
        buffer.GetMappedRange<uint>(offset, size, span => result = span.ToArray());
        Assert.Equal(expected, result);
        result = null;
        buffer.GetMappedRange<uint, int>(offset, size, (span, _) => result = span.ToArray(), 0);
        Assert.Equal(expected, result);
        Assert.Equal(expected, buffer.GetMappedRange<uint[], uint>(offset, size, span => span.ToArray()));
        Assert.Equal(expected, buffer.GetMappedRange<uint[], uint, int>(offset, size, (span, _) => span.ToArray(), 0));
    }

    [Theory]
    [MemberData(nameof(Ranges))]
    public void BufferReadWriteContext_MatchesBuffer(nuint offset, nuint size, uint[] expected)
    {
        var buffer = CreateMappedBuffer();

        Buffer.DoReadWriteOperation([buffer], context =>
        {
            Assert.Equal(expected, context.GetConstMappedRange<uint>(buffer, offset, size).ToArray());
            Assert.Equal(expected, context.GetMappedRange<uint>(buffer, offset, size).ToArray());
        });
    }

    [Fact]
    public void WholeMapSize_Bytes()
    {
        var buffer = CreateMappedBuffer();

        Assert.Equal(24, buffer.GetConstMappedRange<int, byte>(8, WebGPU_FFI.WHOLE_MAP_SIZE, span => span.Length));
    }

    [Fact]
    public void WholeMapSize_LeavesOutPartialTrailingElement()
    {
        var buffer = CreateMappedBuffer();

        // 32 bytes only fit two 12 byte elements.
        Assert.Equal(2, buffer.GetConstMappedRange<int, (uint, uint, uint)>(0, WebGPU_FFI.WHOLE_MAP_SIZE, span => span.Length));
    }
}
