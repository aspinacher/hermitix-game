# Craft 静态反查 DLL enum 结果（2026-12-10）

> 承接 `MesenCore枚举实测-20261210.md`。本轮用 Craft Anything 对 `MesenCore.dll` 做静态字符串/函数反查，试图确定旧版 MemoryType enum→名称映射。

## 1. Craft 证据

- 打开 DLL：`core_target_open` → PE（Windows program），sha256 `65f69a7bdb25c35fdca77c9c73e71ef3e8ec233380204d94cfc0179933048c74`；evidence `ev_d57839f22b72e8ef92021b4c26cae63d17eab3ab4bbaa328fe792406f0d1d28f`（0 个 NesInternalRam 字符串）。
- `native_strings_find`：
  - `NesInternalRam`：**0 个精确字符串**（enum 名称不在原生 DLL 的字符串表中）；
  - `InternalRam`：4 个（`_internalRam` @0x1805b54d8 引用自 `sub_1801a8fd0`、`_internalRam` @0x1805e1558、`InternalRamHandler` RTTI×2）；
  - `NametableRam`：`_nametableRam` @0x1805b5288 引用自 `sub_180191d30`；
  - `GetMemoryValues` @0x18067fddd（导出字符串）。
- ⇒ enum 名称到序号的映射**不在原生层字符串中**，而在托管 UI 层（`.tmp/mesen_src/UI/Interop/DebugApi.cs`）与 C++ enum 定义中；旧版 DLL 2.1.1 的 enum 无法从现有源码静态确定（源码是新版）。

## 2. 结论与停止

- **静态反查 enum 在本轮不可得**；唯一可靠方法仍是「实测 enum」（已做，但标题画面下 `$0360` 世界地图表未生成）。
- 按止损停止；保留 Craft 证据供后续若继续逆向（如反汇编 `sub_1801a8fd0` 追 `_internalRam` 的类型分发）使用。
- 若要闭合 `$0360`/世界地图 tile 数据源，需要：跑一次到世界地图场景的多 enum dump（用户上次授权的是「最小探针」，这属于较重操作，需再次确认），或长期投入 DLL 逆向。
- 不改工程代码/数据。

---

*本文为静态反查结果记录，不宣称 enum 定案。*