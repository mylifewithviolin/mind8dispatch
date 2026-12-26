# Mind8ディスパッチャ C#互換実装の実装済未検証161件 検証完了レポート

開始日: 2026-12-26
完了日: 2026-12-27

## 区切り0: 対象と基準の確認

- 元レポートの最終集計は未実装0・実装済未検証161・実装済検証済582、合計743命令。
- 全命令一覧の未検証161行を確認した。機能群は実行制御・ポインター・変数・数値即値・文字列状態・OS末尾に分かれる。
- `dotnet run --no-build --no-restore --project tests\McodeLoaderTests.csproj` — **138/138成功**、5 fixtureを含む。これは既存ビルドの確認であり、今後変更したソースの検証はビルド付きで行う。
- 個別の期待値が確認できた命令だけ検証済みに移す。単なる登録、サンプル通過、未対応環境の拒否だけでは昇格しない。共有環境のconsole入力や他者のプロセスは変更しない。

## 区切り1: 既存のOS末尾テストの再照合

状態: **24命令の期待値確認済み**

- `TestTailOpcodes`で`0x02A2`、`0x02D0`〜`0x02D5`、`0x02E6`〜`0x02ED`の15命令について定数値と2ワード結果を確認した。
- `0x02EF`は正負の浮動小数点剰余、`0x02F0`〜`0x02F6`は正規Cの予約no-opとデータスタック保持を確認した。
- `TestRegistryValue`で`0x02EE`の一時HKCUキーの文字列・binary・未存在値を確認した。一時キーは既存テストのfinallyで解放される。
- これら24行には既存テストへのリンクがありながら未検証分類が残っていた。新規の定数テストを重複追加せず、上記の今回成功した期待値テストを根拠に分類を訂正する。
- 残る未検証は137、検証済み606。元の161件のうち24件を確認した。

## 区切り2: 実行制御の期待値テスト追加

状態: **27命令の期待値確認済み**

- reserve7命令、固定exit7命令、条件exit6命令、相対/indexedジャンプ2命令、IF/NOTIF2命令、動的実行・終了・no-op3命令の計27命令を対象とする。
- 正規Cの`jikkou`は、指定opcodeと`0x0010`をリターンスタックの1個の32ビットワードへ格納する。C#側の3ワード化とスタックindexをMコードoffsetとして扱う不整合を修正し、タグ付きリターンスタックから命令をfetchする。
- `zzEndExecute`の戻り先切捨てを修正し、32ビット戻り先と2ワードのフレーム解放を確認するテストを追加した。
- 条件値0・1・負値bit pattern、前後の相対ジャンプ、即値の消費長、固定reserve/exitのフレーム長を期待値と照合する。
- ポインター群の次区切りに向け、`zzPointNull`がデータ先頭を書き潰していた不整合も修正した。検証は次区切りで行う。
- ビルド付き回帰は**140/141成功**。今回の3テストと5 fixtureはすべて成功した。既存の`TestWindowsNativeProcess`は作成した子プロセスが10秒以内に終了しないため失敗した。全体成功とは記録せず、最終回帰で再確認する。
- 元161件のうち累計51件を確認。未検証110・検証済633へ更新する。

## 区切り3: ポインター・変数63命令

状態: **63命令の期待値確認済み**

- ポインター18命令: null/別名、データ/Mコード領域、サイズ付き参照、局所byte offsetとフレーム移動後のアドレス保持を確認する。
- scalar変数19命令: 1/2/4/8バイト幅、整数/浮動小数点/文字列情報のワード順、スタック消費、隣接byte保持を確認する。
- 変数変更26命令: clear、inc/dec、set、add/subについて0・1・最大値からの桁あふれ、64ビットcarry/borrowと隣接領域保持を確認する。
- 正規Cの直接read/writeはAccessPointerを変更しない。C#の対象10命令の副作用を除去し、別のAccessPointer位置を保持するテストを追加した。
- `TestPointerSetup`、`TestScalarVariableContracts`、`TestVariableMutations`はすべて成功した。元161件のうち累計114件を確認し、未検証47・検証済696へ更新する。
- 全体回帰は**146/149成功**、5 fixture成功。前区切りの既存Windows子プロセステストは今回は成功した。新規テストのdrop、OS DACL、専用console確保の3失敗は次区切りで修正・再確認する。

## 区切り4: 即値・整数・文字列状態38命令

状態: **38命令の期待値確認済み**

- 即値17命令: 小定数の2ワード結果、16/32/64ビット即値、fraction/integer順、文字列のodd/even paddingと空文字列を確認する。
- 整数12命令: low wordだけの更新、high word保持、桁あふれ、signed比較、equality、1個/2個/2番目のdropを確認する。
- 文字列状態9命令: 空/非空判定、descriptor分解・合成、既定実体の採用/保持、Jvar/Xvar clear、size変更、Shift-JIS表示を確認する。
- `TestLiteralContracts`、`TestRemainingIntegerContracts`、`TestRemainingStringState`の成功確認後に個別分類を更新する。
- 初回の即値・文字列状態テストは成功した。整数テストでは`0x0123`が保持すべきlow wordを誤った位置へ書き込む不具合を検出した。ワード別の既存setterでCの`WRITE_Q`に合わせて修正し、全12整数命令を再確認する。
- 修正後、上記3テストはすべて成功した。元161件のうち累計152件を確認し、この区切り時点では未検証9・検証済734となる。

## 区切り5: 診断出力2命令・OS末尾7命令

状態: **9命令すべての期待値確認済み**

- `0x0083/0x0084`は正規Cの日本語診断行・16桁hex・5桁小数を期待値にした。`push_quad`のlow16ビット化は正規Cにも存在するため、互換動作として保持する。
- filenameはShift-JIS ASCIZとサイズword0、binary/textは定数と2ワード結果を確認する。
- setmodeはこのテストで作成したCRT descriptorだけを切り替え、native `_setmode`で変更後の値を読み返す。共有stdin/stdoutのmodeは変更しない。
- low/high securityは状態フラグだけでなく、このテストの匿名eventのDACLをOSから取得し、null/default DACLの切替えを確認する。取得したdescriptorとeventは解放する。
- console入力は`CreateNoWindow`で開始した専用子プロセスが新しく`AllocConsole`した自分のconsoleだけを使用する。空、key-down、key-up/非key、CRを合成し、命令結果とpeek後のrecord数を確認する。共有consoleをflush/writeしない。
- 成功確認後に個別分類を更新する。
- 初回の診断出力、filename、file modeの期待値は通過した。DACL検査は期待と一致せず、OSから得たdescriptorを追加照合中。console子プロセスは既にconsoleへ接続されており`AllocConsole`がerror 5で失敗した。子自身だけを`FreeConsole`で切り離してから新しいconsoleを確保するよう修正した。親や共有consoleの入力は変更しない。
- DACLの追加照合で、lowは「present=trueのnull DACL」、この環境のOS defaultは「present=false・DACL pointer=null」と判明した。pointerのnull/non-nullだけでhighを判定するテストが誤っていた。lowの明示的null DACLと、highのOS default control eventとのpresence/ACL byte一致を確認するテストへ修正した。製品側のsecurity実装の変更は不要だった。
- 上記3件を修正し、149テストのビルド付き回帰を再実行中。成功確認まで残47件の分類を維持する。
- 再回帰は**148/149成功**、5 fixture成功。整数dropとDACLは通過し、診断出力2命令・OS末尾6命令を確認した。元161件のうち累計160件を確認し、未検証1・検証済742へ更新する。
- console確保は成功したが、子プロセスのredirect指定により標準入力ハンドルが新consoleへ更新されず、flushで失敗した。新たに確保したconsoleの`CONIN$`を開き、子自身の`SetStdHandle`で標準入力へ設定するよう修正した。親の標準ハンドルは変更しない。入力ハンドルとconsoleをfinallyで解放する。
- この1命令を含む149テストのビルド付き回帰を再実行中。命令単位の成功を確認するまで未検証として残す。
- 次の回帰も148/149成功。専用consoleのopen・標準入力設定・命令結果は通過したが、record総数の固定値比較で失敗した。consoleにはOS由来の非key recordも入り得るため、合成したkey-down/key-up/CRの内容を命令の前後にnative peekで取得し、完全一致で非消費を検証するよう改めた。入力recordのrepeat count、virtual key、非key recordのsizeも有効な値へ設定した。最新回帰を実行中。
- 最新のビルド付き回帰は**149/149成功**、5 fixture成功。専用consoleで空・key-down・key-up/非key・CRの結果と、合成key recordの前後一致を確認した。`0x02C4`を検証済みに更新し、元161件すべての検証を完了した。

## 区切り6: 最終受入れ

状態: **元161件の検証完了**

| 区切り | 今回確認した命令数 | 元161件の累計 | 残件 |
| --- | ---: | ---: | ---: |
| 1: 既存OS末尾テスト再照合 | 24 | 24 | 137 |
| 2: 実行制御 | 27 | 51 | 110 |
| 3: ポインター・変数 | 63 | 114 | 47 |
| 4: 即値・整数・文字列状態 | 38 | 152 | 9 |
| 5: 診断出力・OS末尾 | 9 | 161 | 0 |

| 全console命令の分類 | 最終件数 |
| --- | ---: |
| 未実装 | 0 |
| 実装済未検証 | 0 |
| 実装済検証済 | 743 |
| 合計 | 743 |

- 実行した回帰: `dotnet run --no-restore --project tests\McodeLoaderTests.csproj -p:UseSharedCompilation=false` — **149/149成功**。
- 5 fixtureはすべて成功。hello/variablesは参照byteと一致し、探索・整列3件は既存の正規C CRLF期待値と一致した。MCOと参照ファイルは変更していない。
- 全件登録照合: `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs`。743対743、未登録・名称不一致・重複なし。
- 機械集計は743行・743個の一意な命令番号・検証済743を確認した。差分検査`git -c core.whitespace=cr-at-eol diff --check`も成功した。
- 個別の743行と番号帯・全体集計は[全命令一覧](./Mind8ディスパッチャC＃互換実装基本サンプル完走までの修正案v2.md)と[進捗表](./Mind8ディスパッチャC＃互換実装進捗表.md)へ反映した。
- 検証で判明した関連不具合を修正した: END_EXECUTEの戻り先切捨て、動的実行のフレーム/命令fetch、POINT_NULLの書込み、直接scalar read/writeのAccessPointer副作用、2番目のdropのワード位置、診断出力の書式。
- 専用console、CRT descriptor、event、security descriptorはテストが所有するものだけを使用し、解放した。他者のプロセスや共有consoleの入力・modeを変更していない。

### 検証範囲と残る制約

- 「実装済検証済」は、記載した期待値ケースで確認済みという意味であり、全入力・全分岐・全OSの完全互換を保証しない。今回の161件について未検証の命令番号は残っていない。
- 任意DLL関数呼出しは従来どおり、ユーザーが選択した64ビット型付き方式の限定APIのみ対応する。未定義APIは明示的に拒否する。任意DLLのC版完全互換とは異なる。
- DLL登録ID枯渇時の資源解放経路など、元の743件の分類では網羅を保証していない経路は今回も未実行。これらを検証成功として追加計上していない。
- 途中の140/141、146/149、148/149の失敗は上記区切りに履歴として残した。最終149/149の成功で置き換えて履歴を隠していない。
