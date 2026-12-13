using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class ConfigImporter
{
    private const string CsvFolder = "Assets/Config/CSV";
    private const string AssetFolder = "Assets/Resources/Config";
    private const string AssetPath = AssetFolder + "/GameConfig.asset";

    private static readonly Dictionary<string, string> IconPaths = new Dictionary<string, string>
    {
        { "shengtie", "Assets/Arts/ui/icon_cailiao_shengtie.png" },
        { "mutou", "Assets/Arts/ui/icon_cailiao_mutou.png" },
        { "yumao", "Assets/Arts/ui/icon_cailiao_yumao.png" }
    };

    private static readonly string[] ItemColumns = { "item_id", "name", "icon_key", "max_stack" };
    private static readonly string[] EnemyColumns = { "enemy_id", "drop_chance" };
    private static readonly string[] DropColumns = { "enemy_id", "item_id", "weight", "min_quantity", "max_quantity" };

    private sealed class Row
    {
        public int Line;
        public string[] Cells;
    }

    [MenuItem("Tools/BattleArena/Import Config")]
    public static void Import()
    {
        List<string> errors = new List<string>();
        List<ItemDefinition> items = ParseItems(errors);
        List<EnemyDefinition> enemies = ParseEnemies(errors);
        List<DropEntry> drops = ParseDrops(errors, enemies, items);

        if (errors.Count > 0)
        {
            foreach (string error in errors) Debug.LogError(error);
            Debug.LogError($"配置导入失败，共 {errors.Count} 个错误；未生成或修改运行时资产。");
            return;
        }

        Save(items, enemies, drops);
        Debug.Log($"配置导入成功：物品 {items.Count}、敌人 {enemies.Count}、掉落 {drops.Count}。");
    }

    private static List<ItemDefinition> ParseItems(List<string> errors)
    {
        List<ItemDefinition> items = new List<ItemDefinition>();
        List<Row> rows = ReadRows("Items.csv", ItemColumns, errors, out Dictionary<string, int> header);
        if (rows == null || header == null) return items;

        HashSet<string> ids = new HashSet<string>();
        foreach (Row row in rows)
        {
            if (row.Cells.Length != header.Count)
            {
                errors.Add($"Items.csv 第 {row.Line} 行: 列数 {row.Cells.Length} 与表头 {header.Count} 不一致。");
                continue;
            }

            string id = GetCell(row, header, "item_id");
            string name = GetCell(row, header, "name");
            string iconKey = GetCell(row, header, "icon_key");
            string stackText = GetCell(row, header, "max_stack");

            if (string.IsNullOrEmpty(id)) { errors.Add($"Items.csv 第 {row.Line} 行 字段 item_id: 不能为空。"); continue; }
            if (!ids.Add(id)) errors.Add($"Items.csv 第 {row.Line} 行 字段 item_id: ID `{id}` 重复。");
            if (string.IsNullOrEmpty(name)) errors.Add($"Items.csv 第 {row.Line} 行 字段 name: 不能为空。");

            if (string.IsNullOrEmpty(iconKey)) errors.Add($"Items.csv 第 {row.Line} 行 字段 icon_key: 不能为空。");
            else if (!IconPaths.ContainsKey(iconKey)) errors.Add($"Items.csv 第 {row.Line} 行 字段 icon_key: 未知图标 `{iconKey}`。");
            else if (ResolveIcon(iconKey) == null) errors.Add($"Items.csv 第 {row.Line} 行 字段 icon_key: 找不到图标资源 `{IconPaths[iconKey]}`。");

            int maxStack;
            if (!int.TryParse(stackText, NumberStyles.Integer, CultureInfo.InvariantCulture, out maxStack) || maxStack < 1)
                errors.Add($"Items.csv 第 {row.Line} 行 字段 max_stack: 必须为正整数，当前 `{stackText}`。");

            items.Add(new ItemDefinition { Id = id, Name = name, IconKey = iconKey, Icon = ResolveIcon(iconKey), MaxStack = maxStack });
        }
        return items;
    }

    private static List<EnemyDefinition> ParseEnemies(List<string> errors)
    {
        List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        List<Row> rows = ReadRows("Enemies.csv", EnemyColumns, errors, out Dictionary<string, int> header);
        if (rows == null || header == null) return enemies;

        HashSet<string> ids = new HashSet<string>();
        foreach (Row row in rows)
        {
            if (row.Cells.Length != header.Count)
            {
                errors.Add($"Enemies.csv 第 {row.Line} 行: 列数 {row.Cells.Length} 与表头 {header.Count} 不一致。");
                continue;
            }

            string id = GetCell(row, header, "enemy_id");
            string chanceText = GetCell(row, header, "drop_chance");

            if (string.IsNullOrEmpty(id)) { errors.Add($"Enemies.csv 第 {row.Line} 行 字段 enemy_id: 不能为空。"); continue; }
            if (!ids.Add(id)) errors.Add($"Enemies.csv 第 {row.Line} 行 字段 enemy_id: ID `{id}` 重复。");

            float chance;
            if (!float.TryParse(chanceText, NumberStyles.Float, CultureInfo.InvariantCulture, out chance) || chance < 0f || chance > 1f)
                errors.Add($"Enemies.csv 第 {row.Line} 行 字段 drop_chance: 必须在 0 到 1 之间，当前 `{chanceText}`。");

            enemies.Add(new EnemyDefinition { Id = id, DropChance = chance });
        }
        return enemies;
    }

    private static List<DropEntry> ParseDrops(List<string> errors, List<EnemyDefinition> enemies, List<ItemDefinition> items)
    {
        List<DropEntry> drops = new List<DropEntry>();
        List<Row> rows = ReadRows("Drops.csv", DropColumns, errors, out Dictionary<string, int> header);
        if (rows == null || header == null) return drops;

        HashSet<string> enemyIds = new HashSet<string>();
        HashSet<string> itemIds = new HashSet<string>();
        foreach (EnemyDefinition enemy in enemies) enemyIds.Add(enemy.Id);
        foreach (ItemDefinition item in items) itemIds.Add(item.Id);

        Dictionary<string, int> positiveWeights = new Dictionary<string, int>();
        HashSet<string> pairs = new HashSet<string>();

        foreach (Row row in rows)
        {
            if (row.Cells.Length != header.Count)
            {
                errors.Add($"Drops.csv 第 {row.Line} 行: 列数 {row.Cells.Length} 与表头 {header.Count} 不一致。");
                continue;
            }

            string enemyId = GetCell(row, header, "enemy_id");
            string itemId = GetCell(row, header, "item_id");
            string weightText = GetCell(row, header, "weight");
            string minText = GetCell(row, header, "min_quantity");
            string maxText = GetCell(row, header, "max_quantity");

            if (string.IsNullOrEmpty(enemyId)) errors.Add($"Drops.csv 第 {row.Line} 行 字段 enemy_id: 不能为空。");
            else if (!enemyIds.Contains(enemyId)) errors.Add($"Drops.csv 第 {row.Line} 行 字段 enemy_id: 引用了不存在的敌人 `{enemyId}`。");

            if (string.IsNullOrEmpty(itemId)) errors.Add($"Drops.csv 第 {row.Line} 行 字段 item_id: 不能为空。");
            else if (!itemIds.Contains(itemId)) errors.Add($"Drops.csv 第 {row.Line} 行 字段 item_id: 引用了不存在的物品 `{itemId}`。");

            int weight = 0;
            if (!int.TryParse(weightText, NumberStyles.Integer, CultureInfo.InvariantCulture, out weight) || weight < 0)
                errors.Add($"Drops.csv 第 {row.Line} 行 字段 weight: 必须为非负整数，当前 `{weightText}`。");

            int minQuantity = 0;
            int maxQuantity = 0;
            bool minValid = int.TryParse(minText, NumberStyles.Integer, CultureInfo.InvariantCulture, out minQuantity) && minQuantity >= 1;
            bool maxValid = int.TryParse(maxText, NumberStyles.Integer, CultureInfo.InvariantCulture, out maxQuantity) && maxQuantity >= 1;
            if (!minValid) errors.Add($"Drops.csv 第 {row.Line} 行 字段 min_quantity: 必须为正整数，当前 `{minText}`。");
            if (!maxValid) errors.Add($"Drops.csv 第 {row.Line} 行 字段 max_quantity: 必须为正整数，当前 `{maxText}`。");
            if (minValid && maxValid && minQuantity > maxQuantity)
                errors.Add($"Drops.csv 第 {row.Line} 行: min_quantity 不能大于 max_quantity。");

            if (!string.IsNullOrEmpty(enemyId) && !string.IsNullOrEmpty(itemId) && !pairs.Add(enemyId + "|" + itemId))
                errors.Add($"Drops.csv 第 {row.Line} 行: 敌人 `{enemyId}` 与物品 `{itemId}` 的组合重复。");

            if (weight > 0 && enemyIds.Contains(enemyId))
            {
                int current;
                positiveWeights.TryGetValue(enemyId, out current);
                positiveWeights[enemyId] = current + weight;
            }

            drops.Add(new DropEntry { EnemyId = enemyId, ItemId = itemId, Weight = weight, MinQuantity = minQuantity, MaxQuantity = maxQuantity });
        }

        foreach (EnemyDefinition enemy in enemies)
        {
            int total;
            if (!positiveWeights.TryGetValue(enemy.Id, out total) || total <= 0)
                errors.Add($"Drops.csv: 敌人 `{enemy.Id}` 没有任何权重大于 0 的掉落记录。");
        }
        return drops;
    }

    private static List<Row> ReadRows(string fileName, string[] requiredColumns, List<string> errors, out Dictionary<string, int> header)
    {
        header = null;
        string path = ProjectPath(Path.Combine(CsvFolder, fileName));
        if (!File.Exists(path))
        {
            errors.Add($"{fileName}: 文件不存在（{path}）。");
            return null;
        }

        string text = File.ReadAllText(path, Encoding.UTF8);
        if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
        string[] lines = text.Split('\n');
        List<Row> rows = new List<Row>();

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Trim().Length == 0) continue;

            string[] cells = SplitLine(line);
            if (header == null)
            {
                header = new Dictionary<string, int>();
                for (int c = 0; c < cells.Length; c++) header[cells[c].Trim()] = c;

                foreach (string column in requiredColumns)
                {
                    if (!header.ContainsKey(column)) errors.Add($"{fileName}: 缺少列 `{column}`。");
                }
                foreach (string column in header.Keys)
                {
                    if (Array.IndexOf(requiredColumns, column) < 0) errors.Add($"{fileName}: 存在未定义的列 `{column}`。");
                }
                continue;
            }

            rows.Add(new Row { Line = i + 1, Cells = cells });
        }

        if (header == null) errors.Add($"{fileName}: 缺少表头。");
        return rows;
    }

    private static string[] SplitLine(string line)
    {
        List<string> cells = new List<string>();
        StringBuilder current = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                else inQuotes = !inQuotes;
            }
            else if (c == ',' && !inQuotes)
            {
                cells.Add(current.ToString());
                current.Clear();
            }
            else current.Append(c);
        }

        cells.Add(current.ToString());
        return cells.ToArray();
    }

    private static string GetCell(Row row, Dictionary<string, int> header, string column)
    {
        if (!header.TryGetValue(column, out int index) || index >= row.Cells.Length) return string.Empty;
        return row.Cells[index].Trim();
    }

    private static Sprite ResolveIcon(string iconKey)
    {
        return iconKey != null && IconPaths.TryGetValue(iconKey, out string path) ? AssetDatabase.LoadAssetAtPath<Sprite>(path) : null;
    }

    private static void Save(List<ItemDefinition> items, List<EnemyDefinition> enemies, List<DropEntry> drops)
    {
        EnsureFolder("Assets/Resources");
        EnsureFolder(AssetFolder);

        GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(AssetPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<GameConfig>();
            AssetDatabase.CreateAsset(config, AssetPath);
        }

        config.Items = items;
        config.Enemies = enemies;
        config.Drops = drops;
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        string name = Path.GetFileName(folder);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static string ProjectPath(string relative)
    {
        return Path.Combine(Path.GetDirectoryName(Application.dataPath), relative);
    }
}
