# Excel 配置与导入说明

## 文件

- 源表：`Assets/Config/Excel/BattleArenaConfig.xlsx`，三个工作表：Items、Enemies、Drops。
- 导出：`Assets/Config/CSV/Items.csv`、`Enemies.csv`、`Drops.csv`，UTF-8。
- 运行时资产：`Assets/Resources/Config/GameConfig.asset`，由导入器生成，不要手改。

## 表结构

Items：item_id、name、icon_key、max_stack。

Enemies：enemy_id、drop_chance。

Drops：enemy_id、item_id、weight、min_quantity、max_quantity。

## 初始数据

Items：iron / 生铁 / 99，wood / 木头 / 20，feather / 羽毛 / 1。

Enemies：melee 0.35，ranged 0.25。

Drops：两个敌人各有 iron 65、wood 25、feather 10，数量 1–1。

## 导入

1. 改 xlsx。
2. 每个工作表另存为「CSV UTF-8（逗号分隔）」，覆盖 `Assets/Config/CSV/` 下的同名文件。
3. Unity 菜单 `Tools > BattleArena > Import Config`。
4. 成功时 Console 输出物品、敌人、掉落数量，生成 `GameConfig.asset`；失败时只打错误，不改资产。

## 校验

- 列名必须齐全，不能有未定义的列。
- 必填值不能为空。
- item_id、enemy_id 不能重复。
- Drops 里的 enemy_id、item_id 必须存在。
- drop_chance 在 0–1。
- weight 非负，每个敌人至少一条权重大于 0。
- min_quantity、max_quantity 是正整数，且 min ≤ max。
- max_stack 是正整数。
- icon_key 必须能映射到图标，且图标文件存在。

错误信息带文件名、行号和字段，例如 `Items.csv 第 3 行 字段 max_stack: 必须为正整数`。有任何错误都不会生成部分数据。

## 图标映射

shengtie → `Assets/Arts/ui/icon_cailiao_shengtie.png`

mutou → `Assets/Arts/ui/icon_cailiao_mutou.png`

yumao → `Assets/Arts/ui/icon_cailiao_yumao.png`

## 运行时

`GameConfigProvider.Config` 从 `Resources/Config/GameConfig` 读取，客户端不解析 Excel 或 CSV。

## 重新生成

按上面的“导入”步骤从源表重新导出、导入即可。`GameConfig.asset` 会被更新，GUID 不变，场景里的引用不会断。
