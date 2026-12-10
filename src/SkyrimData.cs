using System;
using System.Collections.Generic;

namespace SkyrimCheatMenu
{
    public sealed class SkyrimItemDef
    {
        public string Name { get; private set; }
        public string Category { get; private set; }
        public string FormIdHex { get; private set; }
        public uint FormIdUInt { get; private set; }
        public int DefaultCount { get; private set; }

        public SkyrimItemDef(string name, string category, string formIdHex, uint formIdUInt, int defaultCount)
        {
            Name = name;
            Category = category;
            FormIdHex = formIdHex;
            FormIdUInt = formIdUInt;
            DefaultCount = defaultCount;
        }
    }

    public sealed class SkyrimSkillDef
    {
        public string RuName { get; private set; }
        public int ActorValueId { get; private set; }

        public SkyrimSkillDef(string ruName, int actorValueId)
        {
            RuName = ruName;
            ActorValueId = actorValueId;
        }
    }

    public sealed class ActorValueDef
    {
        public string RuName { get; private set; }
        public string CodeName { get; private set; }
        public int ActorValueId { get; private set; }
        public float SuggestedValue { get; private set; }

        public ActorValueDef(string ruName, string codeName, int actorValueId, float suggestedValue)
        {
            RuName = ruName;
            CodeName = codeName;
            ActorValueId = actorValueId;
            SuggestedValue = suggestedValue;
        }
    }

    public sealed class GameSettingDef
    {
        public string Name { get; private set; }
        public int ValueRva { get; private set; }
        public float DefaultValue { get; private set; }

        public GameSettingDef(string name, int valueRva, float defaultValue)
        {
            Name = name;
            ValueRva = valueRva;
            DefaultValue = defaultValue;
        }
    }

    public static class SkyrimData
    {
        public const string DefaultSkyrimDir = @"C:\Program Files (x86)\Steam\steamapps\common\Skyrim Special Edition";

        public static readonly List<SkyrimItemDef> Items = new List<SkyrimItemDef>
        {
            // Ресурсы
            new SkyrimItemDef("Золото (Септимы)", "Ресурсы", "0000000F", 0x0000000Fu, 10000),
            new SkyrimItemDef("Отмычки", "Ресурсы", "0000000A", 0x0000000Au, 100),
            new SkyrimItemDef("Чёрный камень душ (заполн.)", "Ресурсы", "0002E504", 0x0002E504u, 10),
            new SkyrimItemDef("Чёрный камень душ (пустой)", "Ресурсы", "0002E500", 0x0002E500u, 10),
            new SkyrimItemDef("Сердце даэдра", "Ресурсы", "0003AD5B", 0x0003AD5Bu, 10),
            new SkyrimItemDef("Эбонитовый слиток", "Ресурсы", "0005AD9D", 0x0005AD9Du, 20),
            new SkyrimItemDef("Драконья кость", "Ресурсы", "0003ADA4", 0x0003ADA4u, 20),
            new SkyrimItemDef("Драконья чешуя", "Ресурсы", "0003ADA3", 0x0003ADA3u, 20),
            new SkyrimItemDef("Слиток стали", "Ресурсы", "0005ACE5", 0x0005ACE5u, 20),
            new SkyrimItemDef("Слиток железа", "Ресурсы", "0005ACE4", 0x0005ACE4u, 20),
            new SkyrimItemDef("Золотой слиток", "Ресурсы", "0005AD9E", 0x0005AD9Eu, 20),
            new SkyrimItemDef("Кожа", "Ресурсы", "000DB5D2", 0x000DB5D2u, 20),

            // Зелья
            new SkyrimItemDef("Зелье абсолютного исцеления", "Зелья", "00039BE5", 0x00039BE5u, 10),
            new SkyrimItemDef("Зелье абсолютной магии", "Зелья", "00039BE7", 0x00039BE7u, 10),
            new SkyrimItemDef("Зелье абсолютного запаса сил", "Зелья", "00039CF3", 0x00039CF3u, 10),

            // Даэдрическая броня
            new SkyrimItemDef("Даэдрическая кираса", "Даэдрическая броня", "0001396B", 0x0001396Bu, 1),
            new SkyrimItemDef("Даэдрический шлем", "Даэдрическая броня", "0001396D", 0x0001396Du, 1),
            new SkyrimItemDef("Даэдрические перчатки", "Даэдрическая броня", "0001396C", 0x0001396Cu, 1),
            new SkyrimItemDef("Даэдрические сапоги", "Даэдрическая броня", "0001396A", 0x0001396Au, 1),
            new SkyrimItemDef("Даэдрический щит", "Даэдрическая броня", "0001396E", 0x0001396Eu, 1),

            // Даэдрическое оружие и особое
            new SkyrimItemDef("Даэдрический меч", "Даэдрическое оружие", "000139B9", 0x000139B9u, 1),
            new SkyrimItemDef("Даэдрический двуручный меч", "Даэдрическое оружие", "000139B7", 0x000139B7u, 1),
            new SkyrimItemDef("Даэдрический лук", "Даэдрическое оружие", "000139B5", 0x000139B5u, 1),
            new SkyrimItemDef("Даэдрические стрелы", "Даэдрическое оружие", "000139C0", 0x000139C0u, 100),
            new SkyrimItemDef("Даэдрический кинжал", "Даэдрическое оружие", "000139B6", 0x000139B6u, 1),
            new SkyrimItemDef("Скелетный ключ (нелом. отмычка)", "Особое", "0003A070", 0x0003A070u, 1)
        };

        // All 18 Skyrim skills (ActorValue IDs 6..23)
        public static readonly List<SkyrimSkillDef> Skills = new List<SkyrimSkillDef>
        {
            new SkyrimSkillDef("Одноручное оружие", 6),
            new SkyrimSkillDef("Двуручное оружие", 7),
            new SkyrimSkillDef("Стрельба", 8),
            new SkyrimSkillDef("Блокирование", 9),
            new SkyrimSkillDef("Кузнечное дело", 10),
            new SkyrimSkillDef("Тяжёлая броня", 11),
            new SkyrimSkillDef("Лёгкая броня", 12),
            new SkyrimSkillDef("Карманные кражи", 13),
            new SkyrimSkillDef("Взлом", 14),
            new SkyrimSkillDef("Скрытность", 15),
            new SkyrimSkillDef("Алхимия", 16),
            new SkyrimSkillDef("Красноречие", 17),
            new SkyrimSkillDef("Изменение", 18),
            new SkyrimSkillDef("Колдовство", 19),
            new SkyrimSkillDef("Разрушение", 20),
            new SkyrimSkillDef("Иллюзия", 21),
            new SkyrimSkillDef("Восстановление", 22),
            new SkyrimSkillDef("Зачарование", 23)
        };

        public static readonly List<ActorValueDef> ExtraActorValues = new List<ActorValueDef>
        {
            new ActorValueDef("Грузоподъёмность", "CarryWeight", 32, 5000f),
            new ActorValueDef("Скорость бега (%)", "SpeedMult", 30, 150f),
            new ActorValueDef("Души драконов", "DragonSouls", 133, 25f),
            new ActorValueDef("Множ. отката криков", "ShoutRecoveryMult", 86, 0.05f),
            new ActorValueDef("Базовое здоровье", "Health", 24, 500f),
            new ActorValueDef("Базовая магия", "Magicka", 25, 500f),
            new ActorValueDef("Базовый запас сил", "Stamina", 26, 500f)
        };

        // Verified GameSettings in SkyrimSE.exe v1.7.104.0 (.data value RVAs)
        public static readonly List<GameSettingDef> GameSettings = new List<GameSettingDef>
        {
            new GameSettingDef("fJumpHeightMin", 0x20A8960, 64.0f),
            new GameSettingDef("fJumpFallHeightMin", 0x20A8870, 600.0f),
            new GameSettingDef("fJumpFallHeightMult", 0x20A88A0, 0.1f),
            new GameSettingDef("fMoveCharRunBase", 0x20AA4A8, 370.0f),
            new GameSettingDef("fMoveSprintMult", 0x20AA4C0, 1.3f),
            new GameSettingDef("fMoveEncumEffect", 0x20AA418, 0.4f),
            new GameSettingDef("fSprintStaminaDrainMult", 0x20A8B70, 15.0f),
            new GameSettingDef("fPickPocketMaxChance", 0x20A1288, 95.0f),
            new GameSettingDef("fPlayerMaxResistance", 0x20A9AE8, 85.0f),
            new GameSettingDef("fArrowSpeedMult", 0x20A7310, 1500.0f),
            new GameSettingDef("fArrowGravityBase", 0x20A7388, 0.3f),
            new GameSettingDef("fBarterMax", 0x20A8C60, 2.4f),
            new GameSettingDef("fBarterMin", 0x20A8C48, 1.4f),
            new GameSettingDef("fBarterSellMax", 0x20A8C90, 0.95f),
            new GameSettingDef("fBarterBuyMin", 0x20A8C78, 1.05f),

            // Outgoing damage multipliers (all 6 difficulties)
            new GameSettingDef("fDiffMultHPByPCVE", 0x20AA610, 2.0f),
            new GameSettingDef("fDiffMultHPByPCE", 0x20AA628, 1.5f),
            new GameSettingDef("fDiffMultHPByPCN", 0x20AA640, 1.0f),
            new GameSettingDef("fDiffMultHPByPCH", 0x20AA658, 0.75f),
            new GameSettingDef("fDiffMultHPByPCVH", 0x20AA670, 0.5f),
            new GameSettingDef("fDiffMultHPByPCL", 0x20AA688, 0.25f),

            // Incoming damage multipliers (all 6 difficulties)
            new GameSettingDef("fDiffMultHPToPCVE", 0x20AA580, 0.5f),
            new GameSettingDef("fDiffMultHPToPCE", 0x20AA598, 0.75f),
            new GameSettingDef("fDiffMultHPToPCN", 0x20AA5B0, 1.0f),
            new GameSettingDef("fDiffMultHPToPCH", 0x20AA5C8, 1.5f),
            new GameSettingDef("fDiffMultHPToPCVH", 0x20AA5E0, 2.0f),
            new GameSettingDef("fDiffMultHPToPCL", 0x20AA5F8, 2.5f),

            // Lockpick durability multipliers (5 lock tiers)
            new GameSettingDef("fLockpickBreakNovice", 0x20AA958, 2.0f),
            new GameSettingDef("fLockpickBreakApprentice", 0x20AA970, 1.0f),
            new GameSettingDef("fLockpickBreakAdept", 0x20AA988, 0.75f),
            new GameSettingDef("fLockpickBreakExpert", 0x20AA9A0, 0.5f),
            new GameSettingDef("fLockpickBreakMaster", 0x20AA9B8, 0.25f)
        };
    }
}
