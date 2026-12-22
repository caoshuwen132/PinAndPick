# Pin & Pick · 悬浮卡片增强

[下载安装包 / Download](https://github.com/caoshuwen132/PinAndPick/releases/latest/download/PinHover.zip) · [宣传短片 / Demo](Workshop/Pin-and-Pick.mp4)

<img src="Workshop/cover.jpg" width="360" alt="Pin & Pick">

《缺氧》原版需要反复点击同一格，按顺序切换堆在一起的物体。用 Pin & Pick 双击右键固定卡片后，点一次目标卡片就能打开详情。

In Oxygen Not Included, clicking a crowded tile cycles through its contents. Pin the cards with a double right-click, then select the object you want with one left-click.

## 操作 / Controls

| 操作 | 效果 | Controls |
| --- | --- | --- |
| 双击右键 | 固定当前格的悬浮卡片 | Double right-click to pin the cards. |
| 悬停 | 白框提示可点击区域 | Hover for a white outline. |
| 单击左键 | 选中物体，显示橙框和原版详情 | Click a card to select it and open its details. |
| 右键拖动、滚轮缩放 | 卡片跟随地图移动和缩放 | Drag with the right button or scroll to pan and zoom. |
| 单击右键 | 收起卡片，再点一次关闭详情 | Right-click to dismiss the cards, then again to close details. |

固定卡片每帧刷新。支持 Better Info Cards 的扩展卡片布局。宣传片使用截图演示操作。

Pinned cards refresh every frame. Better Info Cards is optional. The demo illustrates the controls using game screenshots.

## 安装 / Installation

退出游戏，将压缩包里的 PinHover 文件夹解压到以下目录，再启动游戏，在模组菜单中启用 Pin & Pick。

Exit the game and extract the PinHover folder into the following directory. Restart the game and enable Pin & Pick in Mods.

    Documents\Klei\OxygenNotIncluded\mods\Local\

最低游戏版本 / Minimum game build 766861 · Mod API 2

## 编译 / Build

在 Windows PowerShell 中指定游戏的 Managed 目录。添加 -Install 可同时安装到本地模组目录。

Run in Windows PowerShell with your game assembly directory. Add -Install to install the build locally.

    .\build.ps1 -Managed "D:\SteamLibrary\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed"
