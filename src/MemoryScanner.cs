using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SkyrimCheatMenu
{
    public enum ScanValueType
    {
        Int32 = 0,
        Float = 1
    }

    public sealed class FrozenEntry
    {
        public IntPtr Address { get; set; }
        public ScanValueType ValueType { get; set; }
        public int IntVal { get; set; }
        public float FloatVal { get; set; }
        public string Label { get; set; }
        public bool Enabled { get; set; }
    }

    public sealed class MemoryScanner
    {
        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_PRIVATE = 0x20000;
        private const uint PAGE_READWRITE = 0x04;
        private const int MaxResultsCap = 250000;
        private const int ChunkSize = 2 * 1024 * 1024; // 2 MB

        private readonly List<IntPtr> _results = new List<IntPtr>();
        private readonly List<FrozenEntry> _frozen = new List<FrozenEntry>();

        public int ResultCount { get { return _results.Count; } }
        public List<IntPtr> Results { get { return _results; } }
        public List<FrozenEntry> FrozenEntries { get { return _frozen; } }

        public void Reset()
        {
            _results.Clear();
        }

        public static bool TryParseScanValue(ScanValueType type, string text, out int intVal, out float floatVal)
        {
            intVal = 0;
            floatVal = 0f;
            if (text == null)
            {
                return false;
            }
            string clean = text.Trim().Replace(',', '.');
            if (type == ScanValueType.Int32)
            {
                return int.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal);
            }
            return float.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out floatVal);
        }

        public int FirstScan(SkyrimMemory mem, ScanValueType type, string valueText, Action<int> onProgress)
        {
            _results.Clear();
            if (mem == null || !mem.IsAttached)
            {
                return 0;
            }

            int targetInt;
            float targetFloat;
            if (!TryParseScanValue(type, valueText, out targetInt, out targetFloat))
            {
                return -1;
            }

            byte[] needle = (type == ScanValueType.Int32)
                ? BitConverter.GetBytes(targetInt)
                : BitConverter.GetBytes(targetFloat);

            long addr = 0x10000L;
            long maxAddr = 0x7FFFFFFFFFFFL;
            uint mbiSize = (uint)Marshal.SizeOf(typeof(SkyrimMemory.MEMORY_BASIC_INFORMATION));
            byte[] buffer = new byte[ChunkSize];

            int regionsScanned = 0;
            while (addr < maxAddr && _results.Count < MaxResultsCap)
            {
                SkyrimMemory.MEMORY_BASIC_INFORMATION mbi;
                IntPtr q = SkyrimMemory.VirtualQueryEx(mem.ProcessHandle, new IntPtr(addr), out mbi, mbiSize);
                if (q == IntPtr.Zero)
                {
                    break;
                }

                long regionBase = mbi.BaseAddress.ToInt64();
                long regionSize = mbi.RegionSize.ToInt64();
                long nextAddr = regionBase + regionSize;
                if (nextAddr <= addr)
                {
                    break;
                }
                addr = nextAddr;

                bool readableWritable = (mbi.State == MEM_COMMIT) &&
                                        (mbi.Type == MEM_PRIVATE) &&
                                        ((mbi.Protect & PAGE_READWRITE) != 0);

                if (!readableWritable || regionSize <= 0 || regionSize > 256L * 1024L * 1024L)
                {
                    continue;
                }

                regionsScanned++;
                if (onProgress != null && (regionsScanned % 32 == 0))
                {
                    onProgress(_results.Count);
                }

                long offset = 0;
                while (offset < regionSize && _results.Count < MaxResultsCap)
                {
                    int toRead = (int)Math.Min(ChunkSize, regionSize - offset);
                    byte[] readBuf = (toRead == ChunkSize) ? buffer : new byte[toRead];
                    IntPtr chunkAddr = new IntPtr(regionBase + offset);
                    if (mem.ReadBytes(chunkAddr, readBuf))
                    {
                        if (type == ScanValueType.Int32)
                        {
                            byte b0 = needle[0], b1 = needle[1], b2 = needle[2], b3 = needle[3];
                            for (int i = 0; i <= toRead - 4; i += 4)
                            {
                                if (readBuf[i] == b0 && readBuf[i + 1] == b1 && readBuf[i + 2] == b2 && readBuf[i + 3] == b3)
                                {
                                    _results.Add(new IntPtr(regionBase + offset + i));
                                    if (_results.Count >= MaxResultsCap)
                                    {
                                        break;
                                    }
                                }
                            }
                        }
                        else
                        {
                            for (int i = 0; i <= toRead - 4; i += 4)
                            {
                                float val = BitConverter.ToSingle(readBuf, i);
                                if (!float.IsNaN(val) && Math.Abs(val - targetFloat) < 0.01f)
                                {
                                    _results.Add(new IntPtr(regionBase + offset + i));
                                    if (_results.Count >= MaxResultsCap)
                                    {
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    offset += toRead;
                }
            }

            return _results.Count;
        }

        public int NextScan(SkyrimMemory mem, ScanValueType type, string valueText)
        {
            if (mem == null || !mem.IsAttached)
            {
                return 0;
            }

            int targetInt;
            float targetFloat;
            if (!TryParseScanValue(type, valueText, out targetInt, out targetFloat))
            {
                return -1;
            }

            List<IntPtr> narrowed = new List<IntPtr>();
            byte[] buf = new byte[4];
            for (int i = 0; i < _results.Count; i++)
            {
                IntPtr a = _results[i];
                if (!mem.ReadBytes(a, buf))
                {
                    continue;
                }

                if (type == ScanValueType.Int32)
                {
                    if (BitConverter.ToInt32(buf, 0) == targetInt)
                    {
                        narrowed.Add(a);
                    }
                }
                else
                {
                    float v = BitConverter.ToSingle(buf, 0);
                    if (!float.IsNaN(v) && Math.Abs(v - targetFloat) < 0.01f)
                    {
                        narrowed.Add(a);
                    }
                }
            }

            _results.Clear();
            _results.AddRange(narrowed);
            return _results.Count;
        }

        public void ApplyFrozen(SkyrimMemory mem)
        {
            if (mem == null || !mem.IsAttached)
            {
                return;
            }
            for (int i = 0; i < _frozen.Count; i++)
            {
                FrozenEntry f = _frozen[i];
                if (!f.Enabled)
                {
                    continue;
                }
                if (f.ValueType == ScanValueType.Int32)
                {
                    mem.WriteInt32(f.Address, f.IntVal);
                }
                else
                {
                    mem.WriteFloat(f.Address, f.FloatVal);
                }
            }
        }
    }
}
