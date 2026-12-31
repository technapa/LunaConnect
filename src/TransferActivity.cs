using System.Runtime.InteropServices;

namespace LunaConnect;

// Owned by ProcessSelection on the WinForms thread. Both requests are scoped
// to this batch, including verification. Neither changes the saved power plan.
internal sealed class TransferActivity : IDisposable
{
    const uint Continuous = 0x80000000, SystemRequired = 1;
    const uint MediaStreamingMode = 3;
    readonly Guid adapter;
    readonly ISystem system;
    uint previous;
    IntPtr client;
    bool streaming;
    internal bool StreamingEnabled => streaming;
    internal bool SleepBlocked => previous != 0;

    internal interface ISystem
    {
        uint ExecutionState(uint flags);
        IntPtr Open();
        bool Streaming(IntPtr handle, Guid adapter, bool enable);
        void Close(IntPtr handle);
    }

    internal TransferActivity(Guid adapter, ISystem? system = null)
    {
        this.adapter = adapter;
        this.system = system ?? new Windows();
        previous = this.system.ExecutionState(Continuous | SystemRequired);
        try {
            client = this.system.Open();
            if (client != IntPtr.Zero)
                streaming = this.system.Streaming(client, adapter, true);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) {
            // Optional Windows WLAN components may be absent.
        }
    }

    public void Dispose()
    {
        try {
            if (client != IntPtr.Zero) {
                var handle = client;
                client = IntPtr.Zero;
                try { if (streaming) system.Streaming(handle, adapter, false); }
                finally { system.Close(handle); }
            }
        }
        finally {
            if (previous != 0) {
                system.ExecutionState(Continuous | previous);
                previous = 0;
            }
        }
    }

    sealed class Windows : ISystem
    {
        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);
        [DllImport("wlanapi.dll")]
        static extern uint WlanOpenHandle(uint version, IntPtr reserved, out uint negotiated, out IntPtr handle);
        [DllImport("wlanapi.dll")]
        static extern uint WlanSetInterface(IntPtr handle, in Guid adapter, uint opcode, uint size, in int value, IntPtr reserved);
        [DllImport("wlanapi.dll")]
        static extern uint WlanCloseHandle(IntPtr handle, IntPtr reserved);

        public uint ExecutionState(uint flags) => SetThreadExecutionState(flags);
        public IntPtr Open() => WlanOpenHandle(2, IntPtr.Zero, out _, out var handle) == 0 ? handle : IntPtr.Zero;
        public bool Streaming(IntPtr handle, Guid adapter, bool enable)
        {
            int value = enable ? 1 : 0;
            return WlanSetInterface(handle, adapter, MediaStreamingMode, sizeof(int), value, IntPtr.Zero) == 0;
        }
        public void Close(IntPtr handle) => WlanCloseHandle(handle, IntPtr.Zero);
    }
}
