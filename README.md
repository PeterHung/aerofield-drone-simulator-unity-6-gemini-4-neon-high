# AEROFIELD · Unity 無人多旋翼機基本級術科模擬器

以 **Unity 6 (`6000.0.28f1`, 相容 Unity 2022.3 LTS+)** 與 **C#** 重新改寫的繁體中文無人機術科訓練工作站，依循交通部民用航空局 **AC 107-005D《遙控無人機術科測驗規範》（發行 2025.2.15，勘誤 2026.1.21）附錄 4 無人多旋翼機基本級**。

## 特色與規範對齊

- **完整 A–G 基本級七科流程**：
  - **A. 飛行前檢查**：官方九類系統知識、八方向搖桿實測（馬達停止）、開關與逆時針 360° 繞機檢查。
  - **B. 定點起降及四面停懸**：H 點 1–2 m 五段 5 秒以上停懸、四次順時針 90° 轉向（防逆轉檢核）、朝外定點降落 H 且起落架不超線。
  - **C. 8 字水平圓**：H 朝外 5 秒停懸 → 左圓逆時針（P4→P1→P2→P3→P4）→ 右圓順時針（P4→P5→P6→P7→P4）→ 後退返航 H 懸停。
  - **D. 側面懸停及前進、後退**：機頭朝左／朝右共八段 5 秒以上停懸，I/II/III 級後退距離 12／18／24 m。
  - **E. 高度保持五邊飛行**：H 點朝外 1–2 m 停懸 5 秒以上 → 原地轉向頂風 → 沿 P3–P7 延伸線迎風爬升至約 20 m → 等高繞飛五邊 → 下降回 H 朝外懸停待命 F。
  - **F. 緊急處置程序（2025/2026 修訂版）**：五邊待命接獲口令後口誦確認並立即原處懸停，合理下滑角穩定進場至較近一側八字內圈（不限機頭方向、免 5 秒懸停），調整下降率精準降落內圈。
  - **G. 飛行後檢查**：停機斷電、逆時針 360° 繞機與紀錄。
- **30 分鐘飛行測驗時限（第（二十二）點）**：自動排除 A 飛行前檢查與 G 飛行後檢查，僅累計 B–F 飛行科目。
- **零外部相依、全程式建構**：場景 3D 考場、四旋翼機、動態風袋、2D 戰術俯視雷達、uGUI 介面、虛擬雙搖桿與程式合成音效皆於執行時動態建構，開啟 `Assets/Scenes/Main.unity` 按 Play 即可直接起飛。
- **固定 120 Hz 物理步進**：`TimeManager.asset` 設為 `0.008333334`，完整支援定位模式（註記）與姿態模式（一般測驗）。

## 開啟與測試

1. 使用 **Unity Hub** 開啟資料夾 `aerofield-drone-simulator-unity`（建議 Unity 6 LTS 或 Unity 2022.3 LTS 以上）。
2. 開啟場景 `Assets/Scenes/Main.unity` 並點擊 **Play**。
3. 可透過 Unity **Test Runner (EditMode)** 執行 `Assets/Tests/EditMode/FlightEngineTests.cs` 驗證全部基本級規則與物理飛行測試。

## 專案結構

- `Assets/Scripts/Core/TrainingSpec.cs`：AC 107-005D 基本級科目、場地幾何、檢查表與航線產生
- `Assets/Scripts/Core/FlightEngine.cs`：純 C# 120 Hz 飛行物理、偏差統計、重大違失與 JSON 匯出
- `Assets/Scripts/Input/FlightInput.cs`：鍵盤／虛擬雙搖桿與置中保護
- `Assets/Scripts/Scene/AirfieldScene.cs`：程式化 3D 考場、四旋翼機、風袋與四視角相機
- `Assets/Scripts/UI/AerofieldHUD.cs`、`MinimapRenderer.cs`、`VirtualStickUI.cs`：uGUI 工作站、2D 雷達與虛擬搖桿
- `Assets/Scripts/Audio/FlightAudio.cs`：程式合成旋翼聲與操作音效
- `Assets/Scripts/AerofieldApp.cs`：主控入口與本機自動存檔
- `Assets/Tests/EditMode/FlightEngineTests.cs`：NUnit 自動化單元與完整七科飛行測試
