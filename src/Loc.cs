using System.Collections.Generic;
using UnityEngine;

namespace WKConsolePlus
{
    internal static class Loc
    {
        static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>
        {
            // key -> { en, ru }
            ["title"] = new[] { "WKConsole++", "WKConsole++" },
            ["items"] = new[] { "Items", "Предметы" },
            ["perks"] = new[] { "Perks", "Перки" },
            ["entities"] = new[] { "Entities", "Сущности" },
            ["props"] = new[] { "Props", "Пропы" },
            ["hint_props"] = new[] { "LMB: spawn in front of you", "ЛКМ: заспавнить перед собой" },
            ["del_all"] = new[] { "Delete all loaded", "Удалить все загруженные" },
            ["del_manual"] = new[] { "Delete spawned manually", "Удалить заспавненные вручную" },
            ["deleted"] = new[] { "Deleted: ", "Удалено: " },
            ["search"] = new[] { "Search...", "Поиск..." },
            ["all"] = new[] { "All", "Все" },
            ["other"] = new[] { "Misc", "Прочее" },
            ["hint_items"] = new[] { "LMB: give 1   Shift+LMB: give 5   Ctrl+LMB: spawn in front of you", "ЛКМ: выдать 1   Shift+ЛКМ: выдать 5   Ctrl+ЛКМ: заспавнить перед собой" },
            ["hint_perks"] = new[] { "LMB: add   Shift+LMB: add 5   RMB: remove one stack", "ЛКМ: добавить   Shift+ЛКМ: добавить 5   ПКМ: убрать один стак" },
            ["hint_entities"] = new[] { "LMB: spawn in front of you", "ЛКМ: заспавнить перед собой" },
            ["cheat_title"] = new[] { "Enable cheats?", "Включить читы?" },
            ["cheat_text"] = new[] { "Spawning items and perks needs cheats.\nWhile cheats are on, saving of stats is disabled for this session.", "Для выдачи предметов и перков нужны читы.\nПока читы включены, сохранение статистики в этой сессии отключено." },
            ["yes"] = new[] { "Enable", "Включить" },
            ["no"] = new[] { "Cancel", "Отмена" },
            // perk categories
            ["pc_std"] = new[] { "Standard", "Обычные" }, ["pc_debuff"] = new[] { "Debuffs", "Дебафы" }, ["pc_unstable"] = new[] { "Experimental", "Экспериментальные" },
            ["pc_delta"] = new[] { "Delta", "Дельта" }, ["pc_rho"] = new[] { "Rho", "Ро" }, ["pc_chimney"] = new[] { "Chimney", "Дымоход" },
            ["pc_trinket"] = new[] { "Trinkets", "Талисманы" }, ["pc_bind"] = new[] { "Bindings", "Усложнения" }, ["pc_dev"] = new[] { "Dev", "Dev" },
            // item categories
            ["ic_weapons"] = new[] { "Weapons", "Оружие" }, ["ic_tools"] = new[] { "Tools", "Инструменты" }, ["ic_consumables"] = new[] { "Consumables", "Расходники" },
            ["ic_disks"] = new[] { "Disks", "Диски" }, ["ic_trinkets"] = new[] { "Trinkets", "Брелки" }, ["ic_artifacts"] = new[] { "Artifacts", "Артефакты" },
            ["ic_misc"] = new[] { "Misc", "Прочее" }, ["ic_dev"] = new[] { "Dev", "Dev" },
            // entity categories
            ["ec_periph"] = new[] { "Periphery", "Периферии" }, ["ec_mech"] = new[] { "Mechanisms", "Механизмы" },
            ["ec_lambda"] = new[] { "Lambda", "Лямбда" }, ["ec_zeta"] = new[] { "Zeta", "Зета" },
            ["ec_other"] = new[] { "Misc", "Прочее" },
        };

        static int Idx()
        {
            string l = Plugin.Language.Value;
            if (l == "ru") return 1;
            if (l == "en") return 0;
            return Application.systemLanguage == SystemLanguage.Russian ? 1 : 0;
        }

        public static string Get(string key) => T.TryGetValue(key, out var v) ? v[Idx()] : key;
    }
}
