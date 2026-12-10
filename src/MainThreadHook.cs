using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace SkyrimCheatMenu
{
    public sealed class MainThreadHook
    {
        public const int RVA_LookupById = 0x1E5860;
        public const int RVA_AddObjectToContainer = 0x68BA50;
        public const int RVA_PlayerSkills_SetLevel = 0x78E1A0;
        public const int RVA_HasPerk = 0x69F920;
        public const int RVA_AddPerk = 0x75BB70;
        public const int RVA_SetFullName = 0x36DD20;
        public const int RVA_AddSpell = 0x6D3D60;
        public const int RVA_AddShout = 0x7583E0;
        public const int RVA_UnlockWord = 0x758450;
        public const int RVA_SetWordKnown = 0x1E6150;
        public const int RVA_MainUpdate = 0x658870;

        private const int OFF_Data_ReqType = 0x00;
        private const int OFF_Data_Status = 0x04;
        private const int OFF_Data_Arg1 = 0x08;
        private const int OFF_Data_Arg2 = 0x0C;
        private const int OFF_Data_FnLookup = 0x10;
        private const int OFF_Data_FnAddObj = 0x18;
        private const int OFF_Data_FnSetLvl = 0x20;
        private const int OFF_Data_ReturnAddr = 0x28;
        private const int OFF_Data_ResultPtr = 0x30;
        private const int OFF_Data_AddedCount = 0x38;
        private const int OFF_Data_FnHasPerk = 0x40;
        private const int OFF_Data_FnAddPerk = 0x48;
        private const int OFF_Data_FnSetFullName = 0x50;
        private const int OFF_Data_ThePlayerPtr = 0x58;
        private const int OFF_Data_FnAddSpell = 0x60;
        private const int OFF_Data_FnAddShout = 0x68;
        private const int OFF_Data_FnUnlockWord = 0x70;
        private const int OFF_Data_FnSetWordKnown = 0x78;
        private const int CODE_OFFSET = 0x80;
        private const int PERK_BUFFER_OFFSET = 0x400;
        private const int NAME_BUFFER_OFFSET = 0x400;
        private const int MAX_PERKS_PER_BATCH = 384;

        // Exact 19-byte non-RIP-relative prologue of Main::Update (RVA 0x658870)
        private static readonly byte[] OriginalPrologue = new byte[]
        {
            0x48, 0x8B, 0xC4, 0x55, 0x41, 0x54, 0x41, 0x55,
            0x41, 0x56, 0x41, 0x57, 0x48, 0x81, 0xEC, 0x30,
            0x01, 0x00, 0x00
        };

        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RESERVE = 0x2000;
        private const uint MEM_RELEASE = 0x8000;
        private const uint PAGE_EXECUTE_READWRITE = 0x40;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr VirtualAllocEx(
            IntPtr hProcess, IntPtr lpAddress, UIntPtr dwSize, uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualFreeEx(
            IntPtr hProcess, IntPtr lpAddress, UIntPtr dwSize, uint dwFreeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualProtectEx(
            IntPtr hProcess, IntPtr lpAddress, UIntPtr dwSize, uint flNewProtect, out uint lpflOldProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FlushInstructionCache(
            IntPtr hProcess, IntPtr lpBaseAddress, UIntPtr dwSize);

        private IntPtr _hookPage;
        private bool _installed;
        private int _attachedPid;

        public bool IsInstalled { get { return _installed && _hookPage != IntPtr.Zero; } }

        private sealed class CodeBuilder
        {
            private readonly List<byte> _buf = new List<byte>();
            private readonly Dictionary<string, int> _labels = new Dictionary<string, int>();
            private readonly List<PatchEntry> _relPatches = new List<PatchEntry>();

            private sealed class PatchEntry
            {
                public int DispOffset;
                public int NextInstrOffset;
                public string TargetLabel;
                public int FixedTargetOffset;
                public bool UseFixedTarget;
            }

            public int Position { get { return _buf.Count; } }

            public void ReserveTo(int offset)
            {
                while (_buf.Count < offset)
                {
                    _buf.Add(0);
                }
            }

            public void Emit(params byte[] bytes)
            {
                for (int i = 0; i < bytes.Length; i++)
                {
                    _buf.Add(bytes[i]);
                }
            }

            public void WriteUInt64At(int offset, ulong value)
            {
                byte[] b = BitConverter.GetBytes(value);
                for (int i = 0; i < 8; i++)
                {
                    _buf[offset + i] = b[i];
                }
            }

            public void MarkLabel(string name)
            {
                _labels[name] = _buf.Count;
            }

            public void EmitRipRel32ToFixed(int targetOffset, int trailingBytesAfterDisp)
            {
                int dispPos = _buf.Count;
                Emit(0, 0, 0, 0);
                PatchEntry p = new PatchEntry();
                p.DispOffset = dispPos;
                p.NextInstrOffset = dispPos + 4 + trailingBytesAfterDisp;
                p.FixedTargetOffset = targetOffset;
                p.UseFixedTarget = true;
                _relPatches.Add(p);
            }

            public void EmitRel32Branch(string targetLabel)
            {
                int dispPos = _buf.Count;
                Emit(0, 0, 0, 0);
                PatchEntry p = new PatchEntry();
                p.DispOffset = dispPos;
                p.NextInstrOffset = dispPos + 4;
                p.TargetLabel = targetLabel;
                p.UseFixedTarget = false;
                _relPatches.Add(p);
            }

            public byte[] FinalizeBytes()
            {
                for (int i = 0; i < _relPatches.Count; i++)
                {
                    PatchEntry p = _relPatches[i];
                    int target = p.UseFixedTarget ? p.FixedTargetOffset : _labels[p.TargetLabel];
                    int disp = target - p.NextInstrOffset;
                    byte[] b = BitConverter.GetBytes(disp);
                    for (int j = 0; j < 4; j++)
                    {
                        _buf[p.DispOffset + j] = b[j];
                    }
                }
                return _buf.ToArray();
            }
        }

        public static byte[] BuildStubBytes(ulong gameBase)
        {
            CodeBuilder cb = new CodeBuilder();
            cb.ReserveTo(CODE_OFFSET);

            cb.WriteUInt64At(OFF_Data_FnLookup, gameBase + (ulong)RVA_LookupById);
            cb.WriteUInt64At(OFF_Data_FnAddObj, gameBase + (ulong)RVA_AddObjectToContainer);
            cb.WriteUInt64At(OFF_Data_FnSetLvl, gameBase + (ulong)RVA_PlayerSkills_SetLevel);
            cb.WriteUInt64At(OFF_Data_ReturnAddr, gameBase + (ulong)(RVA_MainUpdate + OriginalPrologue.Length));
            cb.WriteUInt64At(OFF_Data_FnHasPerk, gameBase + (ulong)RVA_HasPerk);
            cb.WriteUInt64At(OFF_Data_FnAddPerk, gameBase + (ulong)RVA_AddPerk);
            cb.WriteUInt64At(OFF_Data_FnSetFullName, gameBase + (ulong)RVA_SetFullName);
            cb.WriteUInt64At(OFF_Data_ThePlayerPtr, gameBase + (ulong)SkyrimMemory.RVA_ThePlayer);
            cb.WriteUInt64At(OFF_Data_FnAddSpell, gameBase + (ulong)RVA_AddSpell);
            cb.WriteUInt64At(OFF_Data_FnAddShout, gameBase + (ulong)RVA_AddShout);
            cb.WriteUInt64At(OFF_Data_FnUnlockWord, gameBase + (ulong)RVA_UnlockWord);
            cb.WriteUInt64At(OFF_Data_FnSetWordKnown, gameBase + (ulong)RVA_SetWordKnown);

            // Fast check: cmp dword ptr [rip + disp_to_0x00], 0
            cb.Emit(0x83, 0x3D);
            cb.EmitRipRel32ToFixed(OFF_Data_ReqType, 1);
            cb.Emit(0x00);

            // je fast_resume
            cb.Emit(0x0F, 0x84);
            cb.EmitRel32Branch("fast_resume");

            // Slow path: save volatile + rbx + rbp + rsi + rdi (10 pushes -> rsp % 16 == 8)
            cb.Emit(0x51);             // push rcx
            cb.Emit(0x52);             // push rdx
            cb.Emit(0x41, 0x50);       // push r8
            cb.Emit(0x41, 0x51);       // push r9
            cb.Emit(0x41, 0x52);       // push r10
            cb.Emit(0x41, 0x53);       // push r11
            cb.Emit(0x53);             // push rbx
            cb.Emit(0x55);             // push rbp
            cb.Emit(0x56);             // push rsi
            cb.Emit(0x57);             // push rdi
            cb.Emit(0x48, 0x83, 0xEC, 0x78); // sub rsp, 0x78 (now rsp % 16 == 0)

            // Save xmm0..xmm3
            cb.Emit(0x0F, 0x29, 0x44, 0x24, 0x30); // movaps [rsp+0x30], xmm0
            cb.Emit(0x0F, 0x29, 0x4C, 0x24, 0x40); // movaps [rsp+0x40], xmm1
            cb.Emit(0x0F, 0x29, 0x54, 0x24, 0x50); // movaps [rsp+0x50], xmm2
            cb.Emit(0x0F, 0x29, 0x5C, 0x24, 0x60); // movaps [rsp+0x60], xmm3

            cb.Emit(0x48, 0x8D, 0x2D);             // lea rbp, [rip + disp_to_0x00]
            cb.EmitRipRel32ToFixed(OFF_Data_ReqType, 0);

            cb.Emit(0x8B, 0x55, OFF_Data_ReqType); // mov edx, [rbp+0x00]
            cb.Emit(0xC7, 0x45, OFF_Data_ReqType, 0x00, 0x00, 0x00, 0x00); // mov dword [rbp+0], 0

            cb.Emit(0x48, 0x8B, 0x45, OFF_Data_ThePlayerPtr); // mov rax, [rbp+0x58] (&g_thePlayer)
            cb.Emit(0x48, 0x8B, 0x18); // mov rbx, [rax] (PlayerCharacter*)
            cb.Emit(0x48, 0x85, 0xDB); // test rbx, rbx
            cb.Emit(0x0F, 0x85);       // jnz player_ok
            cb.EmitRel32Branch("player_ok");

            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x03, 0x00, 0x00, 0x00); // status = 3 (no player)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            cb.MarkLabel("player_ok");
            cb.Emit(0x89, 0xD0); // mov eax, edx (reqType)

            // if (eax == 1) -> AddItem
            cb.Emit(0x83, 0xF8, 0x01); // cmp eax, 1
            cb.Emit(0x0F, 0x85);       // jne check_set_level
            cb.EmitRel32Branch("check_set_level");

            cb.Emit(0x8B, 0x4D, OFF_Data_Arg1);    // mov ecx, [rbp+0x08] (formId)
            cb.Emit(0xFF, 0x55, OFF_Data_FnLookup);// call qword [rbp+0x10] (LookupByID)
            cb.Emit(0x48, 0x85, 0xC0);             // test rax, rax
            cb.Emit(0x0F, 0x85);                   // jnz form_found
            cb.EmitRel32Branch("form_found");

            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x02, 0x00, 0x00, 0x00); // status = 2 (not found)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            cb.MarkLabel("form_found");
            cb.Emit(0x48, 0x89, 0x44, 0x24, 0x28); // mov [rsp+0x28], rax
            cb.Emit(0x48, 0x89, 0xC1);             // mov rcx, rax
            cb.Emit(0x48, 0x8B, 0x00);             // mov rax, [rax]
            cb.Emit(0xFF, 0x90, 0x38, 0x01, 0x00, 0x00); // call qword [rax+0x138] (IsBoundObject)
            cb.Emit(0x84, 0xC0);                   // test al, al
            cb.Emit(0x0F, 0x85);                   // jnz is_bound_ok
            cb.EmitRel32Branch("is_bound_ok");

            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x04, 0x00, 0x00, 0x00); // status = 4 (not bound object)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            cb.MarkLabel("is_bound_ok");
            cb.Emit(0x48, 0x89, 0xD9);             // mov rcx, rbx (PlayerCharacter*)
            cb.Emit(0x48, 0x8B, 0x54, 0x24, 0x28); // mov rdx, [rsp+0x28] (TESBoundObject*)
            cb.Emit(0x4D, 0x31, 0xC0);             // xor r8, r8 (ExtraDataList* = null)
            cb.Emit(0x44, 0x8B, 0x4D, OFF_Data_Arg2); // mov r9d, [rbp+0x0C] (count)
            cb.Emit(0x48, 0xC7, 0x44, 0x24, 0x20, 0x00, 0x00, 0x00, 0x00); // mov qword [rsp+0x20], 0
            cb.Emit(0xFF, 0x55, OFF_Data_FnAddObj);// call qword [rbp+0x18] (AddObjectToContainer)
            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x01, 0x00, 0x00, 0x00); // status = 1 (OK)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            // if (eax == 2) -> SetLevel
            cb.MarkLabel("check_set_level");
            cb.Emit(0x83, 0xF8, 0x02); // cmp eax, 2
            cb.Emit(0x0F, 0x85);       // jne check_lookup
            cb.EmitRel32Branch("check_lookup");

            cb.Emit(0x48, 0x8B, 0x8B, 0xC0, 0x09, 0x00, 0x00); // mov rcx, [rbx+0x9C0] (PlayerSkills*)
            cb.Emit(0x48, 0x85, 0xC9); // test rcx, rcx
            cb.Emit(0x0F, 0x85);       // jnz skills_ok
            cb.EmitRel32Branch("skills_ok");

            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x03, 0x00, 0x00, 0x00); // status = 3 (null skills)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            cb.MarkLabel("skills_ok");
            cb.Emit(0x8B, 0x55, OFF_Data_Arg1);    // mov edx, [rbp+0x08] (newLevel)
            cb.Emit(0xFF, 0x55, OFF_Data_FnSetLvl);// call qword [rbp+0x20] (PlayerSkills::SetLevel)
            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x01, 0x00, 0x00, 0x00); // status = 1 (OK)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            // if (eax == 3) -> LookupByID
            cb.MarkLabel("check_lookup");
            cb.Emit(0x83, 0xF8, 0x03); // cmp eax, 3
            cb.Emit(0x0F, 0x85);       // jne check_unlock_perks
            cb.EmitRel32Branch("check_unlock_perks");

            cb.Emit(0x8B, 0x4D, OFF_Data_Arg1);    // mov ecx, [rbp+0x08] (formId)
            cb.Emit(0xFF, 0x55, OFF_Data_FnLookup);// call qword [rbp+0x10] (LookupByID)
            cb.Emit(0x48, 0x89, 0x45, OFF_Data_ResultPtr); // mov [rbp+0x30], rax
            cb.Emit(0x48, 0x85, 0xC0);             // test rax, rax
            cb.Emit(0x0F, 0x85);                   // jnz lookup_ok
            cb.EmitRel32Branch("lookup_ok");

            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x02, 0x00, 0x00, 0x00); // status = 2 (not found)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            cb.MarkLabel("lookup_ok");
            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x01, 0x00, 0x00, 0x00); // status = 1 (OK)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            // if (eax == 4) -> UnlockPerksBatch
            cb.MarkLabel("check_unlock_perks");
            cb.Emit(0x83, 0xF8, 0x04); // cmp eax, 4
            cb.Emit(0x0F, 0x85);       // jne check_set_name
            cb.EmitRel32Branch("check_set_name");

            cb.Emit(0x8B, 0x7D, OFF_Data_Arg2); // mov edi, [rbp+0x0C] (batch count)
            cb.Emit(0xC7, 0x45, OFF_Data_AddedCount, 0x00, 0x00, 0x00, 0x00); // added = 0
            cb.Emit(0x85, 0xFF);       // test edi, edi
            cb.Emit(0x0F, 0x8E);       // jle perks_done
            cb.EmitRel32Branch("perks_done");
            cb.Emit(0x48, 0x8D, 0xB5, 0x00, 0x04, 0x00, 0x00); // lea rsi, [rbp+0x400]

            cb.MarkLabel("perk_loop");
            cb.Emit(0x48, 0x8B, 0x16); // mov rdx, [rsi]
            cb.Emit(0x48, 0x85, 0xD2); // test rdx, rdx
            cb.Emit(0x0F, 0x84);       // jz perk_next
            cb.EmitRel32Branch("perk_next");
            cb.Emit(0x48, 0x89, 0x54, 0x24, 0x28); // mov [rsp+0x28], rdx
            cb.Emit(0x48, 0x89, 0xD9);             // mov rcx, rbx (PlayerCharacter*)
            cb.Emit(0xFF, 0x55, OFF_Data_FnHasPerk); // call Actor::HasPerk
            cb.Emit(0x84, 0xC0);       // test al, al
            cb.Emit(0x0F, 0x85);       // jnz perk_next
            cb.EmitRel32Branch("perk_next");

            cb.Emit(0x48, 0x89, 0xD9);             // mov rcx, rbx
            cb.Emit(0x48, 0x8B, 0x54, 0x24, 0x28); // mov rdx, [rsp+0x28]
            cb.Emit(0x45, 0x31, 0xC0);             // xor r8d, r8d
            cb.Emit(0xFF, 0x55, OFF_Data_FnAddPerk); // call PlayerCharacter::AddPerk
            cb.Emit(0xFF, 0x45, OFF_Data_AddedCount); // inc dword ptr [rbp+0x38]

            cb.MarkLabel("perk_next");
            cb.Emit(0x48, 0x83, 0xC6, 0x08); // add rsi, 8
            cb.Emit(0xFF, 0xCF);       // dec edi
            cb.Emit(0x0F, 0x85);       // jnz perk_loop
            cb.EmitRel32Branch("perk_loop");

            cb.MarkLabel("perks_done");
            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x01, 0x00, 0x00, 0x00); // status = 1 (OK)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            // if (eax == 5) -> SetFullName + AddChange(0x20)
            cb.MarkLabel("check_set_name");
            cb.Emit(0x83, 0xF8, 0x05); // cmp eax, 5
            cb.Emit(0x0F, 0x85);       // jne check_add_spells
            cb.EmitRel32Branch("check_add_spells");

            cb.Emit(0x48, 0x8B, 0x73, 0x40); // mov rsi, [rbx+0x40] (TESNPC*)
            cb.Emit(0x48, 0x85, 0xF6);       // test rsi, rsi
            cb.Emit(0x0F, 0x85);             // jnz npc_ok
            cb.EmitRel32Branch("npc_ok");

            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x03, 0x00, 0x00, 0x00); // status = 3 (null npc)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            cb.MarkLabel("npc_ok");
            cb.Emit(0x48, 0x8D, 0x8E, 0xD8, 0x00, 0x00, 0x00); // lea rcx, [rsi+0xD8] (TESFullName*)
            cb.Emit(0x48, 0x8D, 0x95, 0x00, 0x04, 0x00, 0x00); // lea rdx, [rbp+0x400] (UTF-8 name)
            cb.Emit(0xFF, 0x55, OFF_Data_FnSetFullName);       // call TESFullName::SetFullName
            cb.Emit(0x48, 0x89, 0xF1);                         // mov rcx, rsi (TESNPC*)
            cb.Emit(0xBA, 0x20, 0x00, 0x00, 0x00);             // mov edx, 0x20 (kNPCFullName)
            cb.Emit(0x48, 0x8B, 0x06);                         // mov rax, [rsi]
            cb.Emit(0xFF, 0x50, 0x50);                         // call qword [rax+0x50] (TESForm::AddChange)
            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x01, 0x00, 0x00, 0x00); // status = 1 (OK)
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            // if (eax == 6) -> AddSpellsBatch
            cb.MarkLabel("check_add_spells");
            cb.Emit(0x83, 0xF8, 0x06); // cmp eax, 6
            cb.Emit(0x0F, 0x85);       // jne check_add_shouts
            cb.EmitRel32Branch("check_add_shouts");

            cb.Emit(0x8B, 0x7D, OFF_Data_Arg2); // mov edi, [rbp+0x0C]
            cb.Emit(0xC7, 0x45, OFF_Data_AddedCount, 0x00, 0x00, 0x00, 0x00);
            cb.Emit(0x85, 0xFF);
            cb.Emit(0x0F, 0x8E);
            cb.EmitRel32Branch("spells_done");
            cb.Emit(0x48, 0x8D, 0xB5, 0x00, 0x04, 0x00, 0x00); // lea rsi, [rbp+0x400]

            cb.MarkLabel("spell_loop");
            cb.Emit(0x48, 0x8B, 0x0E); // mov rcx, [rsi]
            cb.Emit(0x48, 0x85, 0xC9); // test rcx, rcx
            cb.Emit(0x0F, 0x84);
            cb.EmitRel32Branch("spell_next");
            cb.Emit(0x48, 0x89, 0x4C, 0x24, 0x28); // mov [rsp+0x28], rcx
            cb.Emit(0x48, 0x8B, 0x01);             // mov rax, [rcx]
            cb.Emit(0xFF, 0x90, 0x98, 0x02, 0x00, 0x00); // call [rax+0x298] (GetSpellType)
            cb.Emit(0xA9, 0xFC, 0xFF, 0xFF, 0xFF); // test eax, 0xFFFFFFFC
            cb.Emit(0x0F, 0x85);
            cb.EmitRel32Branch("spell_next");
            cb.Emit(0x83, 0xF8, 0x01); // cmp eax, 1 (Disease)
            cb.Emit(0x0F, 0x84);
            cb.EmitRel32Branch("spell_next");

            cb.Emit(0x48, 0x89, 0xD9);             // mov rcx, rbx
            cb.Emit(0x48, 0x8B, 0x54, 0x24, 0x28); // mov rdx, [rsp+0x28]
            cb.Emit(0xFF, 0x55, OFF_Data_FnAddSpell); // call PlayerCharacter::AddSpell
            cb.Emit(0x84, 0xC0);       // test al, al
            cb.Emit(0x0F, 0x84);
            cb.EmitRel32Branch("spell_next");
            cb.Emit(0xFF, 0x45, OFF_Data_AddedCount);

            cb.MarkLabel("spell_next");
            cb.Emit(0x48, 0x83, 0xC6, 0x08);
            cb.Emit(0xFF, 0xCF);
            cb.Emit(0x0F, 0x85);
            cb.EmitRel32Branch("spell_loop");

            cb.MarkLabel("spells_done");
            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x01, 0x00, 0x00, 0x00);
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            // if (eax == 7) -> AddShoutsBatch
            cb.MarkLabel("check_add_shouts");
            cb.Emit(0x83, 0xF8, 0x07); // cmp eax, 7
            cb.Emit(0x0F, 0x85);       // jne check_unlock_words
            cb.EmitRel32Branch("check_unlock_words");

            cb.Emit(0x8B, 0x7D, OFF_Data_Arg2);
            cb.Emit(0xC7, 0x45, OFF_Data_AddedCount, 0x00, 0x00, 0x00, 0x00);
            cb.Emit(0x85, 0xFF);
            cb.Emit(0x0F, 0x8E);
            cb.EmitRel32Branch("shouts_done");
            cb.Emit(0x48, 0x8D, 0xB5, 0x00, 0x04, 0x00, 0x00);

            cb.MarkLabel("shout_loop");
            cb.Emit(0x48, 0x8B, 0x16); // mov rdx, [rsi]
            cb.Emit(0x48, 0x85, 0xD2);
            cb.Emit(0x0F, 0x84);
            cb.EmitRel32Branch("shout_next");
            cb.Emit(0x48, 0x89, 0xD9); // mov rcx, rbx
            cb.Emit(0xFF, 0x55, OFF_Data_FnAddShout);
            cb.Emit(0x84, 0xC0);
            cb.Emit(0x0F, 0x84);
            cb.EmitRel32Branch("shout_next");
            cb.Emit(0xFF, 0x45, OFF_Data_AddedCount);

            cb.MarkLabel("shout_next");
            cb.Emit(0x48, 0x83, 0xC6, 0x08);
            cb.Emit(0xFF, 0xCF);
            cb.Emit(0x0F, 0x85);
            cb.EmitRel32Branch("shout_loop");

            cb.MarkLabel("shouts_done");
            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x01, 0x00, 0x00, 0x00);
            cb.Emit(0xE9);
            cb.EmitRel32Branch("done_req");

            // if (eax == 8) -> UnlockWordsBatch
            cb.MarkLabel("check_unlock_words");
            cb.Emit(0x83, 0xF8, 0x08); // cmp eax, 8
            cb.Emit(0x0F, 0x85);       // jne done_req
            cb.EmitRel32Branch("done_req");

            cb.Emit(0x8B, 0x7D, OFF_Data_Arg2);
            cb.Emit(0xC7, 0x45, OFF_Data_AddedCount, 0x00, 0x00, 0x00, 0x00);
            cb.Emit(0x85, 0xFF);
            cb.Emit(0x0F, 0x8E);
            cb.EmitRel32Branch("words_done");
            cb.Emit(0x48, 0x8D, 0xB5, 0x00, 0x04, 0x00, 0x00);

            cb.MarkLabel("word_loop");
            cb.Emit(0x48, 0x8B, 0x0E); // mov rcx, [rsi] (TESWordOfPower*)
            cb.Emit(0x48, 0x85, 0xC9);
            cb.Emit(0x0F, 0x84);
            cb.EmitRel32Branch("word_next");
            cb.Emit(0x48, 0x89, 0x4C, 0x24, 0x28); // mov [rsp+0x28], rcx
            cb.Emit(0xB2, 0x01);       // mov dl, 1
            cb.Emit(0xFF, 0x55, OFF_Data_FnSetWordKnown);
            cb.Emit(0x48, 0x89, 0xD9);             // mov rcx, rbx
            cb.Emit(0x48, 0x8B, 0x54, 0x24, 0x28); // mov rdx, [rsp+0x28]
            cb.Emit(0xFF, 0x55, OFF_Data_FnUnlockWord);
            cb.Emit(0xFF, 0x45, OFF_Data_AddedCount);

            cb.MarkLabel("word_next");
            cb.Emit(0x48, 0x83, 0xC6, 0x08);
            cb.Emit(0xFF, 0xCF);
            cb.Emit(0x0F, 0x85);
            cb.EmitRel32Branch("word_loop");

            cb.MarkLabel("words_done");
            cb.Emit(0xC7, 0x45, OFF_Data_Status, 0x01, 0x00, 0x00, 0x00);

            cb.MarkLabel("done_req");
            cb.Emit(0x0F, 0x28, 0x5C, 0x24, 0x60); // movaps xmm3, [rsp+0x60]
            cb.Emit(0x0F, 0x28, 0x54, 0x24, 0x50); // movaps xmm2, [rsp+0x50]
            cb.Emit(0x0F, 0x28, 0x4C, 0x24, 0x40); // movaps xmm1, [rsp+0x40]
            cb.Emit(0x0F, 0x28, 0x44, 0x24, 0x30); // movaps xmm0, [rsp+0x30]
            cb.Emit(0x48, 0x83, 0xC4, 0x78);       // add rsp, 0x78
            cb.Emit(0x5F);       // pop rdi
            cb.Emit(0x5E);       // pop rsi
            cb.Emit(0x5D);       // pop rbp
            cb.Emit(0x5B);       // pop rbx
            cb.Emit(0x41, 0x5B); // pop r11
            cb.Emit(0x41, 0x5A); // pop r10
            cb.Emit(0x41, 0x59); // pop r9
            cb.Emit(0x41, 0x58); // pop r8
            cb.Emit(0x5A);       // pop rdx
            cb.Emit(0x59);       // pop rcx

            cb.MarkLabel("fast_resume");
            cb.Emit(OriginalPrologue);
            cb.Emit(0xFF, 0x25); // jmp qword ptr [rip + disp_to_0x28]
            cb.EmitRipRel32ToFixed(OFF_Data_ReturnAddr, 0);

            return cb.FinalizeBytes();
        }

        public static void SelfTestStub()
        {
            ulong fakeBase = 0x140000000UL;
            byte[] stub = BuildStubBytes(fakeBase);
            if (stub.Length <= CODE_OFFSET + 120 || stub.Length >= PERK_BUFFER_OFFSET)
            {
                throw new InvalidOperationException("Unexpected stub length: " + stub.Length.ToString());
            }
            if (BitConverter.ToUInt64(stub, OFF_Data_FnLookup) != fakeBase + (ulong)RVA_LookupById)
            {
                throw new InvalidOperationException("Stub LookupByID mismatch.");
            }
            if (BitConverter.ToUInt64(stub, OFF_Data_FnHasPerk) != fakeBase + (ulong)RVA_HasPerk ||
                BitConverter.ToUInt64(stub, OFF_Data_FnAddPerk) != fakeBase + (ulong)RVA_AddPerk)
            {
                throw new InvalidOperationException("Stub HasPerk/AddPerk mismatch.");
            }
            if (BitConverter.ToUInt64(stub, OFF_Data_FnSetFullName) != fakeBase + (ulong)RVA_SetFullName)
            {
                throw new InvalidOperationException("Stub SetFullName mismatch.");
            }
            if (BitConverter.ToUInt64(stub, OFF_Data_ThePlayerPtr) != fakeBase + (ulong)SkyrimMemory.RVA_ThePlayer)
            {
                throw new InvalidOperationException("Stub ThePlayer mismatch.");
            }
            if (BitConverter.ToUInt64(stub, OFF_Data_FnAddSpell) != fakeBase + (ulong)RVA_AddSpell ||
                BitConverter.ToUInt64(stub, OFF_Data_FnAddShout) != fakeBase + (ulong)RVA_AddShout ||
                BitConverter.ToUInt64(stub, OFF_Data_FnUnlockWord) != fakeBase + (ulong)RVA_UnlockWord ||
                BitConverter.ToUInt64(stub, OFF_Data_FnSetWordKnown) != fakeBase + (ulong)RVA_SetWordKnown)
            {
                throw new InvalidOperationException("Stub Spell/Shout pointer mismatch.");
            }
            if (BitConverter.ToUInt64(stub, OFF_Data_ReturnAddr) != fakeBase + (ulong)(RVA_MainUpdate + OriginalPrologue.Length))
            {
                throw new InvalidOperationException("Stub return address mismatch.");
            }
        }

        public bool EnsureInstalled(SkyrimMemory mem, out string error)
        {
            error = "";
            if (mem == null || !mem.IsAttached)
            {
                error = "Игра не подключена.";
                return false;
            }
            if (_installed && _hookPage != IntPtr.Zero && _attachedPid == mem.ProcessId)
            {
                return true;
            }

            IntPtr targetAddr = mem.Rva(RVA_MainUpdate);
            byte[] cur = new byte[OriginalPrologue.Length];
            if (!mem.ReadBytes(targetAddr, cur))
            {
                error = "Не удалось прочитать память Main::Update.";
                return false;
            }

            for (int i = 0; i < OriginalPrologue.Length; i++)
            {
                if (cur[i] != OriginalPrologue[i])
                {
                    error = "Пролог Main::Update не совпадает (возможно, установлен SKSE-мод с хуком или другая версия игры).";
                    return false;
                }
            }

            IntPtr page = VirtualAllocEx(
                mem.ProcessHandle, IntPtr.Zero, (UIntPtr)4096, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
            if (page == IntPtr.Zero)
            {
                error = "VirtualAllocEx не удался (Win32 " + Marshal.GetLastWin32Error().ToString() + ").";
                return false;
            }

            byte[] stub = BuildStubBytes((ulong)mem.BaseAddress.ToInt64());
            if (!mem.WriteBytes(page, stub))
            {
                VirtualFreeEx(mem.ProcessHandle, page, UIntPtr.Zero, MEM_RELEASE);
                error = "Не удалось записать код хука в память игры.";
                return false;
            }

            byte[] jmpPatch = new byte[OriginalPrologue.Length];
            jmpPatch[0] = 0xFF;
            jmpPatch[1] = 0x25;
            jmpPatch[2] = 0x00;
            jmpPatch[3] = 0x00;
            jmpPatch[4] = 0x00;
            jmpPatch[5] = 0x00;
            ulong codeStart = (ulong)page.ToInt64() + (ulong)CODE_OFFSET;
            Buffer.BlockCopy(BitConverter.GetBytes(codeStart), 0, jmpPatch, 6, 8);
            for (int i = 14; i < jmpPatch.Length; i++)
            {
                jmpPatch[i] = 0x90;
            }

            uint oldProt;
            if (!VirtualProtectEx(mem.ProcessHandle, targetAddr, (UIntPtr)OriginalPrologue.Length, PAGE_EXECUTE_READWRITE, out oldProt))
            {
                VirtualFreeEx(mem.ProcessHandle, page, UIntPtr.Zero, MEM_RELEASE);
                error = "VirtualProtectEx не удался.";
                return false;
            }

            bool ok = mem.WriteBytes(targetAddr, jmpPatch);
            uint dummy;
            VirtualProtectEx(mem.ProcessHandle, targetAddr, (UIntPtr)OriginalPrologue.Length, oldProt, out dummy);
            FlushInstructionCache(mem.ProcessHandle, targetAddr, (UIntPtr)OriginalPrologue.Length);

            if (!ok)
            {
                VirtualFreeEx(mem.ProcessHandle, page, UIntPtr.Zero, MEM_RELEASE);
                error = "Не удалось установить переход в Main::Update.";
                return false;
            }

            _hookPage = page;
            _installed = true;
            _attachedPid = mem.ProcessId;
            return true;
        }

        public void Uninstall(SkyrimMemory mem)
        {
            if (!_installed || _hookPage == IntPtr.Zero)
            {
                _installed = false;
                _hookPage = IntPtr.Zero;
                return;
            }

            if (mem != null && mem.IsAttached && mem.ProcessId == _attachedPid)
            {
                IntPtr targetAddr = mem.Rva(RVA_MainUpdate);
                uint oldProt;
                if (VirtualProtectEx(mem.ProcessHandle, targetAddr, (UIntPtr)OriginalPrologue.Length, PAGE_EXECUTE_READWRITE, out oldProt))
                {
                    mem.WriteBytes(targetAddr, OriginalPrologue);
                    uint dummy;
                    VirtualProtectEx(mem.ProcessHandle, targetAddr, (UIntPtr)OriginalPrologue.Length, oldProt, out dummy);
                    FlushInstructionCache(mem.ProcessHandle, targetAddr, (UIntPtr)OriginalPrologue.Length);
                }
                Thread.Sleep(60);
                VirtualFreeEx(mem.ProcessHandle, _hookPage, UIntPtr.Zero, MEM_RELEASE);
            }

            _installed = false;
            _hookPage = IntPtr.Zero;
            _attachedPid = 0;
        }

        private bool DispatchRequest(SkyrimMemory mem, int reqType, uint arg1, int arg2, out int status, out string error)
        {
            status = 0;
            if (!EnsureInstalled(mem, out error))
            {
                return false;
            }

            IntPtr pAlwaysActive = mem.Rva(SkyrimMemory.RVA_AlwaysActive);
            byte prevAlwaysActive;
            bool readActive = mem.ReadByte(pAlwaysActive, out prevAlwaysActive);
            bool forcedActive = readActive && (prevAlwaysActive == 0);
            if (forcedActive)
            {
                mem.WriteByte(pAlwaysActive, 1);
            }

            try
            {
                IntPtr pReq = new IntPtr(_hookPage.ToInt64() + OFF_Data_ReqType);
                IntPtr pStatus = new IntPtr(_hookPage.ToInt64() + OFF_Data_Status);
                IntPtr pArg1 = new IntPtr(_hookPage.ToInt64() + OFF_Data_Arg1);
                IntPtr pArg2 = new IntPtr(_hookPage.ToInt64() + OFF_Data_Arg2);

                mem.WriteInt32(pStatus, 0);
                mem.WriteInt32(pArg1, unchecked((int)arg1));
                mem.WriteInt32(pArg2, arg2);
                mem.WriteInt32(pReq, reqType);

                for (int i = 0; i < 150; i++)
                {
                    Thread.Sleep(10);
                    int st;
                    if (mem.ReadInt32(pStatus, out st) && st != 0)
                    {
                        status = st;
                        return true;
                    }
                }

                mem.WriteInt32(pReq, 0);
                error = "Таймаут: загрузите сохранение в игре и повторите.";
                return false;
            }
            finally
            {
                if (forcedActive)
                {
                    mem.WriteByte(pAlwaysActive, 0);
                }
            }
        }

        public bool AddItem(SkyrimMemory mem, uint formId, int count, out string message)
        {
            if (count <= 0) count = 1;
            int status;
            string err;
            if (!DispatchRequest(mem, 1, formId, count, out status, out err))
            {
                message = err;
                return false;
            }

            if (status == 1)
            {
                message = string.Format("Добавлен предмет FormID {0:X8} (x{1}).", formId, count);
                return true;
            }
            if (status == 2)
            {
                message = string.Format("FormID {0:X8} не найден в игре.", formId);
                return false;
            }
            if (status == 4)
            {
                message = string.Format("Объект {0:X8} не является инвентарным предметом.", formId);
                return false;
            }
            message = "Неизвестный статус выдачи: " + status.ToString();
            return false;
        }

        public bool SetLevel(SkyrimMemory mem, int level, out string message)
        {
            if (level < 1) level = 1;
            if (level > 999) level = 999;

            int status;
            string err;
            if (!DispatchRequest(mem, 2, (uint)level, 0, out status, out err))
            {
                message = err;
                return false;
            }

            if (status == 1)
            {
                message = "Уровень персонажа установлен на " + level.ToString() + ".";
                return true;
            }
            if (status == 3)
            {
                message = "Структура PlayerSkills не инициализирована (загрузите сохранение).";
                return false;
            }
            message = "Неизвестный статус SetLevel: " + status.ToString();
            return false;
        }

        public bool LookupForm(SkyrimMemory mem, uint formId, out IntPtr formPtr, out string message)
        {
            formPtr = IntPtr.Zero;
            int status;
            string err;
            if (!DispatchRequest(mem, 3, formId, 0, out status, out err))
            {
                message = err;
                return false;
            }

            if (status == 1)
            {
                IntPtr pRes = new IntPtr(_hookPage.ToInt64() + OFF_Data_ResultPtr);
                if (mem.ReadIntPtr(pRes, out formPtr) && formPtr != IntPtr.Zero)
                {
                    message = string.Format("Найден объект {0:X8} -> 0x{1:X}", formId, formPtr.ToInt64());
                    return true;
                }
            }

            if (status == 2)
            {
                message = string.Format("FormID {0:X8} не найден в игре.", formId);
                return false;
            }

            message = "Не удалось получить указатель на предмет.";
            return false;
        }

        public bool UnlockAllPlayablePerks(SkyrimMemory mem, out int addedTotal, out int totalPlayable, out string message)
        {
            addedTotal = 0;
            totalPlayable = 0;

            List<IntPtr> perks;
            string collectErr;
            if (!mem.CollectPlayablePerkPointers(out perks, out collectErr))
            {
                message = collectErr;
                return false;
            }

            totalPlayable = perks.Count;
            if (totalPlayable == 0)
            {
                message = "Не найдено доступных перков в загруженных плагинах.";
                return false;
            }

            string hookErr;
            if (!EnsureInstalled(mem, out hookErr))
            {
                message = hookErr;
                return false;
            }

            int offset = 0;
            while (offset < totalPlayable)
            {
                int batchCount = Math.Min(MAX_PERKS_PER_BATCH, totalPlayable - offset);
                byte[] ptrBytes = new byte[batchCount * 8];
                for (int i = 0; i < batchCount; i++)
                {
                    Buffer.BlockCopy(BitConverter.GetBytes(perks[offset + i].ToInt64()), 0, ptrBytes, i * 8, 8);
                }

                IntPtr pBuf = new IntPtr(_hookPage.ToInt64() + PERK_BUFFER_OFFSET);
                if (!mem.WriteBytes(pBuf, ptrBytes))
                {
                    message = "Не удалось записать буфер перков в память игры.";
                    return false;
                }

                int status;
                string err;
                if (!DispatchRequest(mem, 4, 0, batchCount, out status, out err))
                {
                    message = err;
                    return false;
                }

                int batchAdded;
                if (mem.ReadInt32(new IntPtr(_hookPage.ToInt64() + OFF_Data_AddedCount), out batchAdded))
                {
                    addedTotal += batchAdded;
                }

                offset += batchCount;
            }

            message = string.Format("Открыто новых перков: {0} (всего игровых перков проверено: {1}).", addedTotal, totalPlayable);
            return true;
        }

        public bool SetPlayerName(SkyrimMemory mem, string newName, out string message)
        {
            if (newName == null) newName = "";
            newName = newName.Trim();
            if (newName.Length == 0)
            {
                message = "Введите новое имя персонажа.";
                return false;
            }

            byte[] utf8 = Encoding.UTF8.GetBytes(newName);
            int copyLen = Math.Min(utf8.Length, 120);
            byte[] buf = new byte[copyLen + 1];
            Buffer.BlockCopy(utf8, 0, buf, 0, copyLen);
            buf[copyLen] = 0;

            string hookErr;
            if (!EnsureInstalled(mem, out hookErr))
            {
                message = hookErr;
                return false;
            }

            IntPtr pNameBuf = new IntPtr(_hookPage.ToInt64() + NAME_BUFFER_OFFSET);
            if (!mem.WriteBytes(pNameBuf, buf))
            {
                message = "Не удалось записать новое имя в память игры.";
                return false;
            }

            int status;
            string err;
            if (!DispatchRequest(mem, 5, 0, 0, out status, out err))
            {
                message = err;
                return false;
            }

            if (status == 1)
            {
                message = "Имя персонажа изменено на «" + newName + "» (сохраняется в сейвах).";
                return true;
            }
            if (status == 3)
            {
                message = "Базовый объект персонажа (TESNPC) не найден (загрузите сохранение).";
                return false;
            }

            message = "Неизвестный статус смены имени: " + status.ToString();
            return false;
        }

        private bool RunPointerBatches(SkyrimMemory mem, int reqType, List<IntPtr> ptrs, out int totalCount, out string error)
        {
            totalCount = 0;
            error = "";
            if (!EnsureInstalled(mem, out error))
            {
                return false;
            }

            int offset = 0;
            while (offset < ptrs.Count)
            {
                int batchCount = Math.Min(MAX_PERKS_PER_BATCH, ptrs.Count - offset);
                byte[] ptrBytes = new byte[batchCount * 8];
                for (int i = 0; i < batchCount; i++)
                {
                    Buffer.BlockCopy(BitConverter.GetBytes(ptrs[offset + i].ToInt64()), 0, ptrBytes, i * 8, 8);
                }

                IntPtr pBuf = new IntPtr(_hookPage.ToInt64() + PERK_BUFFER_OFFSET);
                if (!mem.WriteBytes(pBuf, ptrBytes))
                {
                    error = "Не удалось записать буфер указателей в память игры.";
                    return false;
                }

                int status;
                if (!DispatchRequest(mem, reqType, 0, batchCount, out status, out error))
                {
                    return false;
                }

                int batchAdded;
                if (mem.ReadInt32(new IntPtr(_hookPage.ToInt64() + OFF_Data_AddedCount), out batchAdded))
                {
                    totalCount += batchAdded;
                }
                offset += batchCount;
            }
            return true;
        }

        public bool UnlockAllSpells(SkyrimMemory mem, out int addedTotal, out int totalChecked, out string message)
        {
            addedTotal = 0;
            totalChecked = 0;
            List<IntPtr> spells;
            string err;
            if (!mem.CollectDataHandlerFormPointers(
                SkyrimMemory.OFF_DataHandler_SpellsData,
                SkyrimMemory.OFF_DataHandler_SpellsSize,
                out spells,
                out err))
            {
                message = err;
                return false;
            }

            totalChecked = spells.Count;
            if (!RunPointerBatches(mem, 6, spells, out addedTotal, out err))
            {
                message = err;
                return false;
            }

            message = string.Format("Добавлено новых заклинаний и талантов: {0} (проверено: {1}).", addedTotal, totalChecked);
            return true;
        }

        public bool UnlockAllShoutsAndWords(SkyrimMemory mem, out int shoutsAdded, out int wordsUnlocked, out string message)
        {
            shoutsAdded = 0;
            wordsUnlocked = 0;

            List<IntPtr> shouts;
            string err;
            if (!mem.CollectDataHandlerFormPointers(
                SkyrimMemory.OFF_DataHandler_ShoutsData,
                SkyrimMemory.OFF_DataHandler_ShoutsSize,
                out shouts,
                out err))
            {
                message = err;
                return false;
            }

            List<IntPtr> words;
            if (!mem.CollectDataHandlerFormPointers(
                SkyrimMemory.OFF_DataHandler_WordsData,
                SkyrimMemory.OFF_DataHandler_WordsSize,
                out words,
                out err))
            {
                message = err;
                return false;
            }

            if (!RunPointerBatches(mem, 7, shouts, out shoutsAdded, out err))
            {
                message = err;
                return false;
            }

            if (!RunPointerBatches(mem, 8, words, out wordsUnlocked, out err))
            {
                message = err;
                return false;
            }

            message = string.Format("Открыто криков: {0} (всего в игре: {1}), изучено и разблокировано слов силы: {2}.", shoutsAdded, shouts.Count, wordsUnlocked);
            return true;
        }
    }
}
