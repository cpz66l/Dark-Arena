using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using Game.Enemies;
using UnityEditor;
using UnityEngine;

namespace Game.Inventory
{
    public static class ItemLootXlsxImporter
    {
        private const string Icons = "Assets/Game/Arts/Icons/";
        private const string Catalog = "Assets/Game/Configs/ItemLootCatalog.asset";

        // 导入 XLSX 文件的 XML 命名空间，参考 ECMA-376 规范。
        private static readonly XNamespace X =
            "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace R =
            "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        [MenuItem("Tools/Dark Arena/导入物品与掉落配置")]
        private static void ImportFromMenu()
        {
            string path = EditorUtility.OpenFilePanel("选择物品与掉落配置", "", "xlsx");
            if (path.Length == 0)
                return;

            try
            {
                ItemLootCatalog asset = Import(path);   //导入入口
                Selection.activeObject = asset;
                Debug.Log($"配置导入成功，物品 {asset.Items.Count} 条，掉落 {asset.Loot.Count} 条。", asset);
            }
            catch (Exception error)
            {
                Debug.LogError($"配置导入失败：{error.Message}");
            }
        }

        //导入主体逻辑，读取 XLSX 文件，解析 Items 和 Loot 两张表，并生成或更新 ItemLootCatalog 资产。
        internal static ItemLootCatalog Import(string path)
        {
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var book = new ZipArchive(file, ZipArchiveMode.Read);

            // 读取 XLSX 文件的核心 XML 部分，包括工作簿、关系和共享字符串。
            var workbook = Load(book, "xl/workbook.xml");
            var relations = Load(book, "xl/_rels/workbook.xml.rels");
            var shared = book.GetEntry("xl/sharedStrings.xml") == null
                ? Array.Empty<string>()
                : Load(book, "xl/sharedStrings.xml").Root.Elements(X + "si").Select(Text).ToArray();

            // 读取 Items 和 Loot 表的数据，检查 ID 唯一性和图标存在性，并生成 ItemLootCatalog 资产。
            var ids = new HashSet<string>();
            var items = new List<ItemLootCatalog.Item>();
            var loot = new List<ItemLootCatalog.LootRule>();

            //开始读取 Items 表
            foreach (var (row, value) in Rows("Items", 4))
            {
                // 检查 ID 是否为空或重复
                if (string.IsNullOrEmpty(value[0]) || !ids.Add(value[0]))
                    throw new InvalidDataException($"Items!A{row}：ID 为空或重复。");

                // 检查物品图标是否为空
                var icon = AssetDatabase.LoadAssetAtPath<Sprite>(Icons + value[2] + ".png");
                if (icon == null)
                    throw new InvalidDataException($"Items!C{row}：找不到图标 {value[2]}。");

                // 将物品信息添加到 items 列表中
                items.Add(new ItemLootCatalog.Item
                {
                    id = value[0],
                    displayName = value[1],
                    icon = icon,
                    stackLimit = Count(value[3], $"Items!D{row}") //将物品堆叠上限转换为int且为整数
                });
            }

            // 开始读取 Loot 表
            foreach (var (row, value) in Rows("Loot", 5))
            {
                var enemy = value[0] switch
                {
                    "Melee" => ArenaEnemy.EnemyKind.Melee,
                    "Ranged" => ArenaEnemy.EnemyKind.Ranged,
                    _ => throw new InvalidDataException($"Loot!A{row}：填写 Melee 或 Ranged。")
                };

                // 如果物品 ID 不存在于 items 中，则抛出异常
                if (!ids.Contains(value[1]))
                    throw new InvalidDataException($"Loot!B{row}：未知物品 ID {value[1]}。");

                if (!float.TryParse(value[2], NumberStyles.Float, CultureInfo.InvariantCulture,
                    out float chance) || !(chance >= 0f && chance <= 1f))
                    throw new InvalidDataException($"Loot!C{row}：概率应为 0% 到 100%。");

                int min = Count(value[3], $"Loot!D{row}");
                int max = Count(value[4], $"Loot!E{row}");
                if (min > max)
                    throw new InvalidDataException($"Loot 第 {row} 行：最小数量大于最大数量。");

                loot.Add(new ItemLootCatalog.LootRule
                {
                    enemy = enemy,
                    itemId = value[1],
                    chance = chance,
                    minQuantity = min,
                    maxQuantity = max
                });
            }

            // 两张表都读完才写入，重导复用现有资产。
            var asset = AssetDatabase.LoadAssetAtPath<ItemLootCatalog>(Catalog);
            bool create = asset == null;
            if (create)
                asset = ScriptableObject.CreateInstance<ItemLootCatalog>();//创建新资产

            asset.SetImportedData(items.ToArray(), loot.ToArray());

            if (create)
            {
                //看看是否存在 Configs 文件夹，如果不存在则创建
                if (!AssetDatabase.IsValidFolder("Assets/Game/Configs"))
                    AssetDatabase.CreateFolder("Assets/Game", "Configs");

                AssetDatabase.CreateAsset(asset, Catalog);//在指定路径创建新资产
            }
            else
            {
                //如果资产已存在，则标记为脏并保存更改
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
            }

            return asset;

            // 读取指定表的所有数据行，返回行号和每行的单元格值数组。
            IEnumerable<(int Row, string[] Values)> Rows(string name, int columnCount)
            {
                // 固定模板，第一行是表头，数据从第二行开始。
                var sheet = workbook.Descendants(X + "sheet")
                    .FirstOrDefault(s => (string)s.Attribute("name") == name);
                if (sheet == null)
                    throw new InvalidDataException($"工作簿缺少 {name} 表。");

                string relationId = (string)sheet.Attribute(R + "id");
                string target = (string)relations.Root.Elements()
                    .First(r => (string)r.Attribute("Id") == relationId).Attribute("Target");
                string part = target.StartsWith("/") ? target.Substring(1) : "xl/" + target;

                foreach (var row in Load(book, part).Descendants(X + "row"))
                {
                    int number = (int)row.Attribute("r");
                    if (number == 1)
                        continue;

                    var values = new string[columnCount];
                    foreach (var cell in row.Elements(X + "c"))
                    {
                        string address = (string)cell.Attribute("r");
                        int column = address[0] - 'A';
                        if (column < 0 || column >= columnCount || !char.IsDigit(address[1]))
                            continue;

                        string raw = (string)cell.Element(X + "v") ?? "";
                        values[column] = ((string)cell.Attribute("t") switch
                        {
                            "s" => shared[int.Parse(raw, CultureInfo.InvariantCulture)],
                            "inlineStr" => Text(cell),
                            _ => raw
                        }).Trim();
                    }

                    if (values.Any(v => !string.IsNullOrEmpty(v)))
                        yield return (number, values);
                }
            }
        }

        // 读取 XLSX 文件中的指定 XML 部分，返回 XDocument 对象。
        private static XDocument Load(ZipArchive book, string part)
        {
            using var stream = (book.GetEntry(part)
                ?? throw new InvalidDataException($"工作簿缺少 {part}。")).Open();
            return XDocument.Load(stream);
        }

        // 读取单元格的文本内容，拼接所有 <t> 元素的值。
        private static string Text(XElement cell) =>
            string.Concat(cell.Descendants(X + "t").Select(t => t.Value));

        // 将字符串转换为正整数，如果不符合要求则抛出异常。
        private static int Count(string value, string address)
        {
            if (!decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal count) ||
                count < 1 || count > int.MaxValue || decimal.Truncate(count) != count)
                throw new InvalidDataException($"{address}：填写正整数。");

            return (int)count;
        }
    }
}