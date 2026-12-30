# 外部依存と配布範囲

| 依存先 | 使い方 |
|---|---|
| [Quizo 版 QTTabBar](https://qttabbar-ja.wikidot.com/) | 実行ホスト。利用者が別途導入します。 |
| [QTPluginLib](https://qttabbar.wdfiles.com/local--files/documents/plugin.html) | インストール済みライブラリを参照し IPluginClient を実装します。 |
| [Microsoft .NET Framework](https://learn.microsoft.com/ja-jp/dotnet/framework/install/on-windows-and-server) | Windows 側のコンパイラと実行環境。System、System.Core、System.Windows.Forms、Microsoft.CSharp、Accessibility、mscorlib を参照します。 |
| [Windows API](https://learn.microsoft.com/ja-jp/windows/win32/api/winuser/nf-winuser-setwindowshookexw) | user32、kernel32、oleacc の関数と Shell の COM オブジェクトを利用します。 |

この配布物は本体、開発キット、外部 DLL、公式サンプル、他のプラグイン、アイコンを含みません。各製品の権利と利用条件はそれぞれの権利者に帰属します。名称は互換性の説明用です。PinTabs のライセンスが別製品に及ぶことはありません。
