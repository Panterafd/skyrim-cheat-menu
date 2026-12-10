using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SkyrimCheatMenu
{
    public sealed class ItemStatsSnapshot
    {
        public IntPtr FormPtr { get; set; }
        public uint FormId { get; set; }
        public byte FormType { get; set; }
        public string Name { get; set; }
        public int Value { get; set; }
        public float Weight { get; set; }
        public ushort Damage { get; set; }
        public ushort CritDamage { get; set; }
        public float Speed { get; set; }
        public float Reach { get; set; }
        public float Stagger { get; set; }
        public float ArmorRating { get; set; }
        public float AmmoDamage { get; set; }
    }

    public sealed class SkyrimMemory : IDisposable
    {
        // Verified RVAs for SkyrimSE.exe v1.7.104.0
        public const int RVA_GodMode = 0x3244C86;
        public const int RVA_ImmortalMode = 0x3244C87;
        public const int RVA_ProcessListsPtr = 0x219E570;
        public const int RVA_CombatAI = 0x20B3EF8;
        public const int RVA_UiPtr = 0x219E5C0;
        public const int RVA_TimeMult1 = 0x20CCAC8;
        public const int RVA_TimeMult2 = 0x20CCACC;
        public const int RVA_ThePlayer = 0x3230778;
        public const int RVA_DataHandlerPtr = 0x219DED8;
        public const int RVA_AlwaysActive = 0x20B58C0;

        // Struct offsets inside ProcessLists / UI / PlayerCharacter
        public const int OFF_ProcessLists_RunDetection = 0x01;
        public const int OFF_ProcessLists_RunProcessing = 0x1E4;
        public const int OFF_UI_ShowMenus = 0x1C0;

        public const int OFF_DataHandler_SpellsData = 0x220;
        public const int OFF_DataHandler_SpellsSize = 0x230;
        public const int OFF_DataHandler_PerksData = 0x8B0;
        public const int OFF_DataHandler_PerksSize = 0x8C0;
        public const int OFF_DataHandler_WordsData = 0xB20;
        public const int OFF_DataHandler_WordsSize = 0xB30;
        public const int OFF_DataHandler_ShoutsData = 0xB38;
        public const int OFF_DataHandler_ShoutsSize = 0xB48;
        public const byte FORMTYPE_PERK = 0x5C;
        public const int OFF_Perk_FullNameStr = 0x28;
        public const int OFF_Perk_Playable = 0x53;
        public const int OFF_Perk_Hidden = 0x54;

        public const int OFF_Player_PosX = 0x54;
        public const int OFF_Player_PosY = 0x58;
        public const int OFF_Player_PosZ = 0x5C;

        public const int OFF_Player_BaseObj = 0x40;
        public const int OFF_Npc_Level = 0x40;
        public const int OFF_Npc_FullNameSubobj = 0xD8;
        public const int OFF_Npc_FullNameStr = 0xE0;
        public const int OFF_Player_Skills = 0x9C0;
        public const int OFF_Player_PerkCount = 0xB11;

        public const int OFF_Player_AvBaseKeys = 0x208;
        public const int OFF_Player_AvBaseVals = 0x210;

        // Equipped items (MiddleHighProcessData) & TESForm / Item stats
        public const int OFF_Player_CurrentProcess = 0xF8;
        public const int OFF_Process_MiddleHigh = 0x08;
        public const int OFF_MiddleHigh_LeftHand = 0x220;
        public const int OFF_MiddleHigh_RightHand = 0x260;
        public const int OFF_MiddleHigh_Ammo = 0x268;

        public const int OFF_TESForm_FormId = 0x14;
        public const int OFF_TESForm_FormType = 0x1A;
        public const int OFF_TESForm_FullName = 0x38;

        public const byte FORMTYPE_ARMO = 0x1A;
        public const byte FORMTYPE_WEAP = 0x29;
        public const byte FORMTYPE_AMMO = 0x2A;

        public const int OFF_WEAP_Value = 0xA8;
        public const int OFF_WEAP_Weight = 0xB8;
        public const int OFF_WEAP_Damage = 0xC8;
        public const int OFF_WEAP_Speed = 0x184;
        public const int OFF_WEAP_Reach = 0x188;
        public const int OFF_WEAP_Stagger = 0x1A0;
        public const int OFF_WEAP_CritDamage = 0x1B0;

        public const int OFF_ARMO_Value = 0x70;
        public const int OFF_ARMO_Weight = 0x80;
        public const int OFF_ARMO_ArmorRating = 0x200;

        public const int OFF_AMMO_Value = 0xA8;
        public const int OFF_AMMO_Weight = 0xB8;
        public const int OFF_AMMO_Damage = 0x11C;

        // ActorValueStorage::modifiers ({ float permanent, float temp, float damage })
        public const int OFF_Player_HealthMod = 0x230;
        public const int OFF_Player_MagickaMod = 0x23C;
        public const int OFF_Player_StaminaMod = 0x248;
        public const int OFF_Player_VoiceMod = 0x254;

        // GameSetting RVAs (.data)
        public const int RVA_fJumpHeightMin = 0x20A8960;
        public const int RVA_fJumpFallHeightMin = 0x20A8870;
        public const int RVA_fJumpFallHeightMult = 0x20A88A0;
        public const int RVA_fMoveCharRunBase = 0x20AA4A8;
        public const int RVA_fMoveSprintMult = 0x20AA4C0;
        public const int RVA_fMoveEncumEffect = 0x20AA418;
        public const int RVA_fSprintStaminaDrainMult = 0x20A8B70;
        public const int RVA_fPickPocketMaxChance = 0x20A1288;
        public const int RVA_fPlayerMaxResistance = 0x20A9AE8;
        public const int RVA_fArrowSpeedMult = 0x20A7310;
        public const int RVA_fArrowGravityBase = 0x20A7388;
        public const int RVA_fBarterMax = 0x20A8C60;
        public const int RVA_fBarterMin = 0x20A8C48;
        public const int RVA_fBarterSellMax = 0x20A8C90;
        public const int RVA_fBarterBuyMin = 0x20A8C78;

        public static readonly int[] OutgoingDamageRvas = new int[]
        {
            0x20AA610, 0x20AA628, 0x20AA640, 0x20AA658, 0x20AA670, 0x20AA688
        };

        public static readonly int[] IncomingDamageRvas = new int[]
        {
            0x20AA580, 0x20AA598, 0x20AA5B0, 0x20AA5C8, 0x20AA5E0, 0x20AA5F8
        };

        public static readonly int[] LockpickBreakRvas = new int[]
        {
            0x20AA958, 0x20AA970, 0x20AA988, 0x20AA9A0, 0x20AA9B8
        };

        private const uint PROCESS_VM_READ = 0x0010;
        private const uint PROCESS_VM_WRITE = 0x0020;
        private const uint PROCESS_VM_OPERATION = 0x0008;
        private const uint PROCESS_QUERY_INFORMATION = 0x0400;

        public const int WM_HOTKEY = 0x0312;
        private const uint WM_NCLBUTTONDOWN = 0x00A1;
        private const int HTCAPTION = 2;

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORY_BASIC_INFORMATION
        {
            public IntPtr BaseAddress;
            public IntPtr AllocationBase;
            public uint AllocationProtect;
            public IntPtr RegionSize;
            public uint State;
            public uint Protect;
            public uint Type;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(
            IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int dwSize, out IntPtr lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteProcessMemory(
            IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int dwSize, out IntPtr lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr VirtualQueryEx(
            IntPtr hProcess, IntPtr lpAddress, out MEMORY_BASIC_INFORMATION lpBuffer, uint dwLength);

        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        private IntPtr _hProcess;
        private int _pid;
        private IntPtr _baseAddress;
        private string _gameVersion;
        private string _lastError;

        public bool IsAttached
        {
            get
            {
                if (_hProcess == IntPtr.Zero)
                {
                    return false;
                }
                try
                {
                    Process p = Process.GetProcessById(_pid);
                    if (p == null || p.HasExited)
                    {
                        Detach();
                        return false;
                    }
                    return true;
                }
                catch
                {
                    Detach();
                    return false;
                }
            }
        }

        public IntPtr ProcessHandle { get { return _hProcess; } }
        public IntPtr BaseAddress { get { return _baseAddress; } }
        public string GameVersion { get { return _gameVersion ?? ""; } }
        public string LastError { get { return _lastError ?? ""; } }
        public int ProcessId { get { return _pid; } }

        public static void DragWindow(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero)
            {
                ReleaseCapture();
                SendMessage(hwnd, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
            }
        }

        public static void VerifyOffsets()
        {
            if (IntPtr.Size != 8)
            {
                throw new InvalidOperationException("SkyrimCheatMenu must run as 64-bit x64 process.");
            }
            if (RVA_GodMode <= 0 || RVA_ThePlayer <= 0 || SkyrimData.GameSettings.Count < 25)
            {
                throw new InvalidOperationException("Invalid memory offsets table.");
            }
            int mbiSize = Marshal.SizeOf(typeof(MEMORY_BASIC_INFORMATION));
            if (mbiSize != 48)
            {
                throw new InvalidOperationException("Unexpected x64 MEMORY_BASIC_INFORMATION size: " + mbiSize.ToString());
            }
        }

        public bool Attach()
        {
            if (IsAttached)
            {
                return true;
            }

            Detach();
            _lastError = "";

            Process[] procs = Process.GetProcessesByName("SkyrimSE");
            if (procs == null || procs.Length == 0)
            {
                _lastError = "Процесс SkyrimSE.exe не найден.";
                return false;
            }

            Process target = procs[0];
            uint access = PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION;
            IntPtr hProc = OpenProcess(access, false, target.Id);
            if (hProc == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                if (err == 5)
                {
                    _lastError = "Отказано в доступе (Error 5). Запустите меню от имени администратора.";
                }
                else
                {
                    _lastError = "Не удалось открыть процесс SkyrimSE.exe (Win32 Error " + err.ToString() + ").";
                }
                return false;
            }

            try
            {
                ProcessModule mod = target.MainModule;
                _baseAddress = mod.BaseAddress;
                try
                {
                    _gameVersion = mod.FileVersionInfo.FileVersion ?? "unknown";
                }
                catch
                {
                    _gameVersion = "unknown";
                }
            }
            catch (Exception ex)
            {
                CloseHandle(hProc);
                _lastError = "Ошибка чтения модулей игры: " + ex.Message;
                return false;
            }

            _hProcess = hProc;
            _pid = target.Id;
            return true;
        }

        public void Detach()
        {
            if (_hProcess != IntPtr.Zero)
            {
                CloseHandle(_hProcess);
                _hProcess = IntPtr.Zero;
            }
            _pid = 0;
            _baseAddress = IntPtr.Zero;
            _gameVersion = "";
        }

        public void Dispose()
        {
            Detach();
        }

        public IntPtr Rva(int rva)
        {
            return new IntPtr(_baseAddress.ToInt64() + rva);
        }

        public bool ReadBytes(IntPtr addr, byte[] buffer)
        {
            if (_hProcess == IntPtr.Zero || addr == IntPtr.Zero || buffer == null)
            {
                return false;
            }
            IntPtr read;
            return ReadProcessMemory(_hProcess, addr, buffer, buffer.Length, out read) && read.ToInt32() == buffer.Length;
        }

        public bool WriteBytes(IntPtr addr, byte[] buffer)
        {
            if (_hProcess == IntPtr.Zero || addr == IntPtr.Zero || buffer == null)
            {
                return false;
            }
            IntPtr written;
            return WriteProcessMemory(_hProcess, addr, buffer, buffer.Length, out written) && written.ToInt32() == buffer.Length;
        }

        public bool ReadByte(IntPtr addr, out byte value)
        {
            byte[] buf = new byte[1];
            if (ReadBytes(addr, buf))
            {
                value = buf[0];
                return true;
            }
            value = 0;
            return false;
        }

        public bool WriteByte(IntPtr addr, byte value)
        {
            return WriteBytes(addr, new byte[] { value });
        }

        public bool ReadInt32(IntPtr addr, out int value)
        {
            byte[] buf = new byte[4];
            if (ReadBytes(addr, buf))
            {
                value = BitConverter.ToInt32(buf, 0);
                return true;
            }
            value = 0;
            return false;
        }

        public bool WriteInt32(IntPtr addr, int value)
        {
            return WriteBytes(addr, BitConverter.GetBytes(value));
        }

        public bool ReadUInt16(IntPtr addr, out ushort value)
        {
            byte[] buf = new byte[2];
            if (ReadBytes(addr, buf))
            {
                value = BitConverter.ToUInt16(buf, 0);
                return true;
            }
            value = 0;
            return false;
        }

        public bool WriteUInt16(IntPtr addr, ushort value)
        {
            return WriteBytes(addr, BitConverter.GetBytes(value));
        }

        public bool ReadUInt32(IntPtr addr, out uint value)
        {
            byte[] buf = new byte[4];
            if (ReadBytes(addr, buf))
            {
                value = BitConverter.ToUInt32(buf, 0);
                return true;
            }
            value = 0;
            return false;
        }

        public bool WriteUInt32(IntPtr addr, uint value)
        {
            return WriteBytes(addr, BitConverter.GetBytes(value));
        }

        public string ReadCString(IntPtr strPtr, int maxLen)
        {
            if (strPtr == IntPtr.Zero || maxLen <= 0) return "";
            byte[] buf = new byte[maxLen];
            if (!ReadBytes(strPtr, buf))
            {
                buf = new byte[Math.Min(32, maxLen)];
                if (!ReadBytes(strPtr, buf)) return "";
            }
            int len = 0;
            while (len < buf.Length && buf[len] != 0) len++;
            if (len == 0) return "";
            return Encoding.UTF8.GetString(buf, 0, len);
        }

        public bool ReadFloat(IntPtr addr, out float value)
        {
            byte[] buf = new byte[4];
            if (ReadBytes(addr, buf))
            {
                value = BitConverter.ToSingle(buf, 0);
                return true;
            }
            value = 0f;
            return false;
        }

        public bool WriteFloat(IntPtr addr, float value)
        {
            return WriteBytes(addr, BitConverter.GetBytes(value));
        }

        public bool ReadIntPtr(IntPtr addr, out IntPtr value)
        {
            byte[] buf = new byte[8];
            if (ReadBytes(addr, buf))
            {
                long v = BitConverter.ToInt64(buf, 0);
                value = new IntPtr(v);
                return true;
            }
            value = IntPtr.Zero;
            return false;
        }

        // ==================== HIGH-LEVEL ENGINE FLAGS ====================
        public bool TryGetGodMode(out bool enabled)
        {
            byte v;
            if (ReadByte(Rva(RVA_GodMode), out v))
            {
                enabled = (v != 0);
                return true;
            }
            enabled = false;
            return false;
        }

        public bool SetGodMode(bool enabled)
        {
            return WriteByte(Rva(RVA_GodMode), (byte)(enabled ? 1 : 0));
        }

        public bool TryGetImmortalMode(out bool enabled)
        {
            byte v;
            if (ReadByte(Rva(RVA_ImmortalMode), out v))
            {
                enabled = (v != 0);
                return true;
            }
            enabled = false;
            return false;
        }

        public bool SetImmortalMode(bool enabled)
        {
            return WriteByte(Rva(RVA_ImmortalMode), (byte)(enabled ? 1 : 0));
        }

        public bool TryGetDetectionDisabled(out bool disabled)
        {
            IntPtr pl;
            byte v;
            if (ReadIntPtr(Rva(RVA_ProcessListsPtr), out pl) && pl != IntPtr.Zero &&
                ReadByte(new IntPtr(pl.ToInt64() + OFF_ProcessLists_RunDetection), out v))
            {
                disabled = (v == 0);
                return true;
            }
            disabled = false;
            return false;
        }

        public bool SetDetectionDisabled(bool disabled)
        {
            IntPtr pl;
            if (ReadIntPtr(Rva(RVA_ProcessListsPtr), out pl) && pl != IntPtr.Zero)
            {
                return WriteByte(new IntPtr(pl.ToInt64() + OFF_ProcessLists_RunDetection), (byte)(disabled ? 0 : 1));
            }
            return false;
        }

        public bool TryGetAiFrozen(out bool frozen)
        {
            IntPtr pl;
            byte v;
            if (ReadIntPtr(Rva(RVA_ProcessListsPtr), out pl) && pl != IntPtr.Zero &&
                ReadByte(new IntPtr(pl.ToInt64() + OFF_ProcessLists_RunProcessing), out v))
            {
                frozen = (v == 0);
                return true;
            }
            frozen = false;
            return false;
        }

        public bool SetAiFrozen(bool frozen)
        {
            IntPtr pl;
            if (ReadIntPtr(Rva(RVA_ProcessListsPtr), out pl) && pl != IntPtr.Zero)
            {
                return WriteByte(new IntPtr(pl.ToInt64() + OFF_ProcessLists_RunProcessing), (byte)(frozen ? 0 : 1));
            }
            return false;
        }

        public bool TryGetCombatAiDisabled(out bool disabled)
        {
            byte v;
            if (ReadByte(Rva(RVA_CombatAI), out v))
            {
                disabled = (v == 0);
                return true;
            }
            disabled = false;
            return false;
        }

        public bool SetCombatAiDisabled(bool disabled)
        {
            return WriteByte(Rva(RVA_CombatAI), (byte)(disabled ? 0 : 1));
        }

        public bool TryGetHudHidden(out bool hidden)
        {
            IntPtr ui;
            byte v;
            if (ReadIntPtr(Rva(RVA_UiPtr), out ui) && ui != IntPtr.Zero &&
                ReadByte(new IntPtr(ui.ToInt64() + OFF_UI_ShowMenus), out v))
            {
                hidden = (v == 0);
                return true;
            }
            hidden = false;
            return false;
        }

        public bool SetHudHidden(bool hidden)
        {
            IntPtr ui;
            if (ReadIntPtr(Rva(RVA_UiPtr), out ui) && ui != IntPtr.Zero)
            {
                return WriteByte(new IntPtr(ui.ToInt64() + OFF_UI_ShowMenus), (byte)(hidden ? 0 : 1));
            }
            return false;
        }

        public bool TryGetTimeScale(out float scale)
        {
            return ReadFloat(Rva(RVA_TimeMult1), out scale);
        }

        public bool SetTimeScale(float scale)
        {
            bool a = WriteFloat(Rva(RVA_TimeMult1), scale);
            bool b = WriteFloat(Rva(RVA_TimeMult2), scale);
            return a && b;
        }

        // ==================== GAMESETTING HELPERS ====================
        public bool ResetAllGameSettings()
        {
            bool allOk = true;
            for (int i = 0; i < SkyrimData.GameSettings.Count; i++)
            {
                GameSettingDef gs = SkyrimData.GameSettings[i];
                if (!WriteFloat(Rva(gs.ValueRva), gs.DefaultValue))
                {
                    allOk = false;
                }
            }
            return allOk;
        }

        // ==================== PLAYER CHARACTER ====================
        public IntPtr GetPlayerPtr()
        {
            IntPtr ptr;
            if (ReadIntPtr(Rva(RVA_ThePlayer), out ptr))
            {
                return ptr;
            }
            return IntPtr.Zero;
        }

        public bool ReadPlayerPos(out float x, out float y, out float z)
        {
            x = 0f;
            y = 0f;
            z = 0f;
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero)
            {
                return false;
            }
            byte[] buf = new byte[12];
            if (!ReadBytes(new IntPtr(player.ToInt64() + OFF_Player_PosX), buf))
            {
                return false;
            }
            x = BitConverter.ToSingle(buf, 0);
            y = BitConverter.ToSingle(buf, 4);
            z = BitConverter.ToSingle(buf, 8);
            return true;
        }

        public bool WritePlayerPos(float x, float y, float z)
        {
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero)
            {
                return false;
            }
            byte[] buf = new byte[12];
            Buffer.BlockCopy(BitConverter.GetBytes(x), 0, buf, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(y), 0, buf, 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(z), 0, buf, 8, 4);
            return WriteBytes(new IntPtr(player.ToInt64() + OFF_Player_PosX), buf);
        }

        public bool ReadVitalBlock(int modOffset, out float perm, out float temp, out float dmg)
        {
            perm = 0f;
            temp = 0f;
            dmg = 0f;
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero)
            {
                return false;
            }
            byte[] buf = new byte[12];
            if (!ReadBytes(new IntPtr(player.ToInt64() + modOffset), buf))
            {
                return false;
            }
            perm = BitConverter.ToSingle(buf, 0);
            temp = BitConverter.ToSingle(buf, 4);
            dmg = BitConverter.ToSingle(buf, 8);
            return true;
        }

        public bool ClearVitalDamage(int modOffset)
        {
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero)
            {
                return false;
            }
            return WriteFloat(new IntPtr(player.ToInt64() + modOffset + 8), 0.0f);
        }

        public bool WriteVitalPerm(int modOffset, float value)
        {
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero)
            {
                return false;
            }
            return WriteFloat(new IntPtr(player.ToInt64() + modOffset), value);
        }

        // ==================== ACTOR VALUE STORAGE (BaseValues) ====================
        private int FindActorValueIndex(int avId, out IntPtr valsPtr)
        {
            valsPtr = IntPtr.Zero;
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero)
            {
                return -1;
            }

            IntPtr keysPtr;
            if (!ReadIntPtr(new IntPtr(player.ToInt64() + OFF_Player_AvBaseKeys), out keysPtr) || keysPtr == IntPtr.Zero)
            {
                return -1;
            }
            if (!ReadIntPtr(new IntPtr(player.ToInt64() + OFF_Player_AvBaseVals), out valsPtr) || valsPtr == IntPtr.Zero)
            {
                return -1;
            }

            byte targetKey = (byte)(avId + 1);
            byte[] keys = new byte[200];
            if (!ReadBytes(keysPtr, keys))
            {
                return -1;
            }

            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] == 0)
                {
                    break;
                }
                if (keys[i] == targetKey)
                {
                    return i;
                }
            }
            return -1;
        }

        public bool TryReadBaseActorValue(int avId, out float value)
        {
            value = 0f;
            IntPtr valsPtr;
            int idx = FindActorValueIndex(avId, out valsPtr);
            if (idx < 0)
            {
                return false;
            }
            return ReadFloat(new IntPtr(valsPtr.ToInt64() + idx * 4L), out value);
        }

        public bool TryWriteBaseActorValue(int avId, float value)
        {
            IntPtr valsPtr;
            int idx = FindActorValueIndex(avId, out valsPtr);
            if (idx < 0)
            {
                return false;
            }
            return WriteFloat(new IntPtr(valsPtr.ToInt64() + idx * 4L), value);
        }

        // ==================== LEVEL, XP & PERK POINTS ====================
        public bool ReadPlayerLevel(out ushort level)
        {
            level = 0;
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero) return false;
            IntPtr npcPtr;
            if (!ReadIntPtr(new IntPtr(player.ToInt64() + OFF_Player_BaseObj), out npcPtr) || npcPtr == IntPtr.Zero)
            {
                return false;
            }
            byte[] buf = new byte[2];
            if (!ReadBytes(new IntPtr(npcPtr.ToInt64() + OFF_Npc_Level), buf))
            {
                return false;
            }
            level = BitConverter.ToUInt16(buf, 0);
            return true;
        }

        public bool ReadPlayerName(out string name)
        {
            name = "";
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero) return false;
            IntPtr npcPtr;
            if (!ReadIntPtr(new IntPtr(player.ToInt64() + OFF_Player_BaseObj), out npcPtr) || npcPtr == IntPtr.Zero)
            {
                return false;
            }
            IntPtr strPtr;
            if (!ReadIntPtr(new IntPtr(npcPtr.ToInt64() + OFF_Npc_FullNameStr), out strPtr) || strPtr == IntPtr.Zero)
            {
                return false;
            }
            name = ReadCString(strPtr, 128);
            return name.Length > 0;
        }

        public bool ReadPlayerXp(out float xp, out float threshold)
        {
            xp = 0f;
            threshold = 0f;
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero) return false;
            IntPtr skillsPtr;
            if (!ReadIntPtr(new IntPtr(player.ToInt64() + OFF_Player_Skills), out skillsPtr) || skillsPtr == IntPtr.Zero)
            {
                return false;
            }
            IntPtr dataPtr;
            if (!ReadIntPtr(skillsPtr, out dataPtr) || dataPtr == IntPtr.Zero)
            {
                return false;
            }
            byte[] buf = new byte[8];
            if (!ReadBytes(dataPtr, buf))
            {
                return false;
            }
            xp = BitConverter.ToSingle(buf, 0);
            threshold = BitConverter.ToSingle(buf, 4);
            return true;
        }

        public bool TriggerNativeLevelUp()
        {
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero) return false;
            IntPtr skillsPtr;
            if (!ReadIntPtr(new IntPtr(player.ToInt64() + OFF_Player_Skills), out skillsPtr) || skillsPtr == IntPtr.Zero)
            {
                return false;
            }
            IntPtr dataPtr;
            if (!ReadIntPtr(skillsPtr, out dataPtr) || dataPtr == IntPtr.Zero)
            {
                return false;
            }
            float threshold;
            if (!ReadFloat(new IntPtr(dataPtr.ToInt64() + 4), out threshold))
            {
                return false;
            }
            return WriteFloat(dataPtr, threshold + 1.0f);
        }

        public bool ReadPerkPoints(out byte perks)
        {
            perks = 0;
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero) return false;
            return ReadByte(new IntPtr(player.ToInt64() + OFF_Player_PerkCount), out perks);
        }

        public bool WritePerkPoints(byte perks)
        {
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero) return false;
            return WriteByte(new IntPtr(player.ToInt64() + OFF_Player_PerkCount), perks);
        }

        // ==================== ITEM STAT EDITOR ====================
        public IntPtr GetEquippedFormPtr(int middleHighSlotOffset)
        {
            IntPtr player = GetPlayerPtr();
            if (player == IntPtr.Zero) return IntPtr.Zero;

            IntPtr curProc;
            if (!ReadIntPtr(new IntPtr(player.ToInt64() + OFF_Player_CurrentProcess), out curProc) || curProc == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }
            IntPtr midHigh;
            if (!ReadIntPtr(new IntPtr(curProc.ToInt64() + OFF_Process_MiddleHigh), out midHigh) || midHigh == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }
            IntPtr invEntry;
            if (!ReadIntPtr(new IntPtr(midHigh.ToInt64() + middleHighSlotOffset), out invEntry) || invEntry == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }
            IntPtr formPtr;
            if (!ReadIntPtr(invEntry, out formPtr))
            {
                return IntPtr.Zero;
            }
            return formPtr;
        }

        public bool ReadItemStats(IntPtr formPtr, out ItemStatsSnapshot stats)
        {
            stats = null;
            if (formPtr == IntPtr.Zero) return false;

            uint fid;
            byte ftype;
            if (!ReadUInt32(new IntPtr(formPtr.ToInt64() + OFF_TESForm_FormId), out fid) ||
                !ReadByte(new IntPtr(formPtr.ToInt64() + OFF_TESForm_FormType), out ftype))
            {
                return false;
            }

            IntPtr namePtr;
            string name = "";
            if (ReadIntPtr(new IntPtr(formPtr.ToInt64() + OFF_TESForm_FullName), out namePtr) && namePtr != IntPtr.Zero)
            {
                name = ReadCString(namePtr, 128);
            }
            if (name.Length == 0)
            {
                name = string.Format("Предмет {0:X8}", fid);
            }

            ItemStatsSnapshot s = new ItemStatsSnapshot();
            s.FormPtr = formPtr;
            s.FormId = fid;
            s.FormType = ftype;
            s.Name = name;

            long baseAddr = formPtr.ToInt64();
            if (ftype == FORMTYPE_WEAP)
            {
                int val;
                float wt, spd, rch, stg;
                ushort dmg, crit;
                ReadInt32(new IntPtr(baseAddr + OFF_WEAP_Value), out val);
                ReadFloat(new IntPtr(baseAddr + OFF_WEAP_Weight), out wt);
                ReadUInt16(new IntPtr(baseAddr + OFF_WEAP_Damage), out dmg);
                ReadFloat(new IntPtr(baseAddr + OFF_WEAP_Speed), out spd);
                ReadFloat(new IntPtr(baseAddr + OFF_WEAP_Reach), out rch);
                ReadFloat(new IntPtr(baseAddr + OFF_WEAP_Stagger), out stg);
                ReadUInt16(new IntPtr(baseAddr + OFF_WEAP_CritDamage), out crit);
                s.Value = val;
                s.Weight = wt;
                s.Damage = dmg;
                s.Speed = spd;
                s.Reach = rch;
                s.Stagger = stg;
                s.CritDamage = crit;
            }
            else if (ftype == FORMTYPE_ARMO)
            {
                int val;
                float wt;
                uint ratingRaw;
                ReadInt32(new IntPtr(baseAddr + OFF_ARMO_Value), out val);
                ReadFloat(new IntPtr(baseAddr + OFF_ARMO_Weight), out wt);
                ReadUInt32(new IntPtr(baseAddr + OFF_ARMO_ArmorRating), out ratingRaw);
                s.Value = val;
                s.Weight = wt;
                s.ArmorRating = ratingRaw / 100.0f;
            }
            else if (ftype == FORMTYPE_AMMO)
            {
                int val;
                float wt, dmg;
                ReadInt32(new IntPtr(baseAddr + OFF_AMMO_Value), out val);
                ReadFloat(new IntPtr(baseAddr + OFF_AMMO_Weight), out wt);
                ReadFloat(new IntPtr(baseAddr + OFF_AMMO_Damage), out dmg);
                s.Value = val;
                s.Weight = wt;
                s.AmmoDamage = dmg;
            }

            stats = s;
            return true;
        }

        public bool WriteItemStats(ItemStatsSnapshot s)
        {
            if (s == null || s.FormPtr == IntPtr.Zero) return false;
            long baseAddr = s.FormPtr.ToInt64();
            if (s.FormType == FORMTYPE_WEAP)
            {
                bool ok = true;
                ok &= WriteInt32(new IntPtr(baseAddr + OFF_WEAP_Value), s.Value);
                ok &= WriteFloat(new IntPtr(baseAddr + OFF_WEAP_Weight), s.Weight);
                ok &= WriteUInt16(new IntPtr(baseAddr + OFF_WEAP_Damage), s.Damage);
                ok &= WriteFloat(new IntPtr(baseAddr + OFF_WEAP_Speed), s.Speed);
                ok &= WriteFloat(new IntPtr(baseAddr + OFF_WEAP_Reach), s.Reach);
                ok &= WriteFloat(new IntPtr(baseAddr + OFF_WEAP_Stagger), s.Stagger);
                ok &= WriteUInt16(new IntPtr(baseAddr + OFF_WEAP_CritDamage), s.CritDamage);
                return ok;
            }
            if (s.FormType == FORMTYPE_ARMO)
            {
                bool ok = true;
                ok &= WriteInt32(new IntPtr(baseAddr + OFF_ARMO_Value), s.Value);
                ok &= WriteFloat(new IntPtr(baseAddr + OFF_ARMO_Weight), s.Weight);
                uint rawRating = (uint)Math.Max(0, Math.Round(s.ArmorRating * 100.0f));
                ok &= WriteUInt32(new IntPtr(baseAddr + OFF_ARMO_ArmorRating), rawRating);
                return ok;
            }
            if (s.FormType == FORMTYPE_AMMO)
            {
                bool ok = true;
                ok &= WriteInt32(new IntPtr(baseAddr + OFF_AMMO_Value), s.Value);
                ok &= WriteFloat(new IntPtr(baseAddr + OFF_AMMO_Weight), s.Weight);
                ok &= WriteFloat(new IntPtr(baseAddr + OFF_AMMO_Damage), s.AmmoDamage);
                return ok;
            }
            return false;
        }

        // ==================== PERK ENUMERATION ====================
        public bool CollectPlayablePerkPointers(out List<IntPtr> perkPtrs, out string error)
        {
            perkPtrs = new List<IntPtr>();
            error = "";

            IntPtr dhPtr;
            if (!ReadIntPtr(Rva(RVA_DataHandlerPtr), out dhPtr) || dhPtr == IntPtr.Zero)
            {
                error = "TESDataHandler не инициализирован (загрузите сохранение).";
                return false;
            }

            IntPtr dataPtr;
            uint count;
            if (!ReadIntPtr(new IntPtr(dhPtr.ToInt64() + OFF_DataHandler_PerksData), out dataPtr) ||
                dataPtr == IntPtr.Zero ||
                !ReadUInt32(new IntPtr(dhPtr.ToInt64() + OFF_DataHandler_PerksSize), out count))
            {
                error = "Не удалось прочитать список перков из TESDataHandler.";
                return false;
            }

            if (count == 0 || count > 20000)
            {
                error = "Некорректный размер списка перков: " + count.ToString();
                return false;
            }

            byte[] ptrBuf = new byte[count * 8];
            if (!ReadBytes(dataPtr, ptrBuf))
            {
                error = "Не удалось прочитать массив указателей BGSPerk.";
                return false;
            }

            byte[] header = new byte[0x58];
            for (uint i = 0; i < count; i++)
            {
                long rawPtr = BitConverter.ToInt64(ptrBuf, (int)(i * 8));
                if (rawPtr == 0) continue;

                IntPtr p = new IntPtr(rawPtr);
                if (!ReadBytes(p, header)) continue;

                if (header[OFF_TESForm_FormType] != FORMTYPE_PERK) continue;
                if (header[OFF_Perk_Playable] != 1) continue;
                if (header[OFF_Perk_Hidden] != 0) continue;

                long nameAddr = BitConverter.ToInt64(header, OFF_Perk_FullNameStr);
                if (nameAddr == 0) continue;

                string name = ReadCString(new IntPtr(nameAddr), 128);
                if (name.Length == 0) continue;

                perkPtrs.Add(p);
            }

            return true;
        }

        public bool CollectDataHandlerFormPointers(int dataOffset, int sizeOffset, out List<IntPtr> ptrs, out string error)
        {
            ptrs = new List<IntPtr>();
            error = "";

            IntPtr dhPtr;
            if (!ReadIntPtr(Rva(RVA_DataHandlerPtr), out dhPtr) || dhPtr == IntPtr.Zero)
            {
                error = "TESDataHandler не инициализирован (загрузите сохранение).";
                return false;
            }

            IntPtr dataPtr;
            uint count;
            if (!ReadIntPtr(new IntPtr(dhPtr.ToInt64() + dataOffset), out dataPtr) ||
                dataPtr == IntPtr.Zero ||
                !ReadUInt32(new IntPtr(dhPtr.ToInt64() + sizeOffset), out count))
            {
                error = "Не удалось прочитать список объектов из TESDataHandler.";
                return false;
            }

            if (count == 0 || count > 50000)
            {
                error = "Некорректный размер списка объектов: " + count.ToString();
                return false;
            }

            byte[] ptrBuf = new byte[count * 8];
            if (!ReadBytes(dataPtr, ptrBuf))
            {
                error = "Не удалось прочитать массив указателей из памяти игры.";
                return false;
            }

            for (uint i = 0; i < count; i++)
            {
                long rawPtr = BitConverter.ToInt64(ptrBuf, (int)(i * 8));
                if (rawPtr != 0)
                {
                    ptrs.Add(new IntPtr(rawPtr));
                }
            }

            return true;
        }
    }
}
