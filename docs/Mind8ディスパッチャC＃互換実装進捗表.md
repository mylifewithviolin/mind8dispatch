# Mind8ディスパッチャ C#互換実装進捗表

更新日: 2026-12-26

## 集計

console版の中間コード `0x0010`〜`0x02F6` の743命令番号を、[基本サンプル完走までの修正案v2にある全命令一覧](./Mind8ディスパッチャC＃互換実装基本サンプル完走までの修正案v2.md)の各行と照合して集計した。別名と末尾の予約ダミーも命令番号ごとに数える。分類基準は同資料の「全console命令の母集団と分類基準」に従う。

| 分類 | 件数 | 全743件に対する割合 |
| --- | ---: | ---: |
| 未実装 | **18** | 2.42% |
| 実装済未検証 | **161** | 21.67% |
| 実装済検証済 | **564** | 75.91% |
| 合計 | **743** | **100.00%** |

| 命令番号帯 | 未実装 | 実装済未検証 | 実装済検証済 | 合計 |
| --- | ---: | ---: | ---: | ---: |
| `0x0010`〜`0x00FF` | 0 | 112 | 128 | 240 |
| `0x0100`〜`0x01FF` | 0 | 18 | 238 | 256 |
| `0x0200`〜`0x02F6` | 18 | 31 | 198 | 247 |
| 合計 | **18** | **161** | **564** | **743** |

個々の中間コード番号、正規C関数名、C#実装へのリンク、分類と判定根拠は、上記の全命令一覧に743件すべて記載している。

区切り4-3〜4-50で、未登録だった文字列境界・Xvar・余白操作、寄せ・情報設定、大文字変換、文字列削除・切出し・単語切出し・文字数と選択・検索・比較・文字種判定・サイズ操作・文字変換・Svar操作、環境変数検索、制御信号・時刻関数、動的メモリ確保・解放、標準入力、カレントディレクトリとerrno、ファイル作成・open/close・seek・read/write、ファイル情報・時刻・ディレクトリ操作、Windows process spawn、UTC/local時刻変換、directory enumeration、CPU clock/sleep、UCRT chmodを実装し、期待値テストを通過した。区切り4-51/52ではWindows定数、registry lookup、浮動小数点剰余、予約dummyの処理を追加した。区切り4-53はprocess IDとWindows C runtime wait、区切り4-54はanonymous pipeとdescriptor複製、区切り4-55はWinsock群、区切り4-56はWindowsエラー文字列、区切り4-57はWindows handleと拡張I/O、区切り4-58はWindows process handle、区切り4-59はevent/mutex/wait、区切り4-60はconsole入力検査を実装した。最新回帰は135/135成功した。先行区切りでは既存の例外スタブ15件の実処理化、数値・表示・配列・構造体系63件、浮動小数点演算・関数27件、整数演算・ビット操作・変換43件も実装済み。既存の実行制御・case系12件はテスト根拠と登録を照合し、一覧の誤分類を訂正した。C#登録は725件、未登録は18件。

## 検証状況

直近の全体実行は**135/135成功**だった。`c_chmod`、CPU clock/sleep、registry、terminal opcode、process ID/wait、pipe/descriptor、socket loopback、Windowsエラー文字列、Windows拡張I/O、process handle、event/mutex/waitの期待値テストとconsole入力集計の単体テストを含み、5 fixtureもすべて成功した。

```powershell
dotnet run --no-restore --project tests\McodeLoaderTests.csproj
```

`c_chmod`、CPU clock/sleep、registry lookup、terminal constants/dummy、famari、process ID/wait、pipe/descriptor操作は個別期待値テスト済み。

実装済検証済の件数は、成功した命令単位の期待値照合で確認した中間コード番号を分類した数であり、テスト件数とは異なる。サンプルMCOの完走だけ、または失敗サンプルの停止前に通過しただけの命令は、実装済検証済に数えていない。

「実装済検証済」は該当するテストケースで確認できたことを示し、全入力・全分岐・全OSでの完全互換を保証しない。
