# Mind8ディスパッチャ C#互換実装の未実装残531件解消案 完了レポート

## 区切り0: 命令表の照合と登録基盤

状態: **完了（登録基盤・初期照合）**

### 実施内容

- C#関数配列の長さを `1 + 0x02CE` から `1 + 0x02F6` へ拡張し、console表の最終opcode `0x02F6` まで登録可能にした。
- [C/C#関数表照合ツール](../tools/compare-c-function-table.js)に、C関数名とC#ハンドラー名が異なる既存の4対応（`0x0296`〜`0x0298`, `0x02CE`）を明示し、同名でなくても既知の対応として照合できるようにした。
- 正規console表とC#登録の照合結果を確認した。

### 結果

| 項目 | 結果 |
| --- | ---: |
| 正規console表 | 743件（`0x0010`〜`0x02F6`） |
| C#登録 | 227件 |
| 登録なし | 516件 |
| C/C#名の不一致 | 0件 |
| 重複番号 | 0件 |
| C#側だけの番号 | 0件 |

登録なし516件は今回解消の対象として残っている。15件の既存例外スタブもこの段階では未実装のままであり、分類数は **未実装531・実装済未検証135・実装済検証済77** から変わっていない。

### 検証

- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。743件の番号表に重複・余分な登録・関数名不一致なし。未登録516件は予定された残件として出力された。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — 再実行で **61/61成功**。初回実行では `insertsort` fixture が30秒上限に達したが、コード変更を追加せずに再実行したところ成功したため、初回は一過性のタイムアウトとして記録する。

### 残る注意点

区切り0時点では全743件の番号・C関数名・分類に既存の全命令一覧を使用した。引数／結果のスタック配置、即値長、個別の副作用などの詳細契約は、各機能群を実装する前にC関数本体と照合し、そのバッチの作業記録へ追記する方針とした。区切り0だけでは未実装数に変化はなかった。

## 区切り1: 登録済み15スタブの実処理化

状態: **完了**

### 実施内容

- `0x004B`・`0x0059`の間接／局所文字列参照を、実体ヘッダー・余白を読む処理に置き換えた。
- `0x0060`・`0x0061`の別名を含むメモリ移動と、`0x0062`の移動後の残り文字列情報返却を実装した。重複領域でも動くよう、書込み前にコピー元を読み取る。
- `0x0073`・`0x0089`・`0x008E`の64ビット浮動小数点クリア／加算／減算を実装し、データスタックと変数領域間のdouble変換を追加した。
- `0x0090`〜`0x0094`のword/double load/storeをタグ付きメモリアドレスに対応させた。
- `0x0083`・`0x0084`のquad/floatテスト命令にスタック往復処理と診断出力を追加した。
- 上記15 opcode向けの回帰ケースを4件追加した。合計テスト数は61件から65件になった。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 516 |
| 実装済未検証 | 137 |
| 実装済検証済 | 90 |
| 合計 | 743 |

15件すべての実処理を追加した。13件は命令単位の期待値テストで確認し、`0x0083`・`0x0084`は64ビット値のスタック往復を確認したものの、正規C版の診断出力との完全照合が未完了のため実装済未検証としている。各行の分類と根拠は進捗表および全console中間コード一覧にも反映した。

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **65/65成功**。新規ケースではJvarの領域・余白、重複メモリ移動・切詰め・残り長、1/2/4バイトの間接ロード／ストア、浮動小数点の変数演算とスタック往復を確認した。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。登録は227件のまま（既存登録済みスタブを本体化したため）、C表に対する欠落516件、重複・余分な登録・名称不一致はなし。

## 区切り2: 実行制御・ポインター・変数・メモリ範囲の照合

状態: **コード範囲上の未実装解消を確認**

`0x0010`〜`0x0094`を正規表・C#登録表で照合した。この範囲に残っていた15件は区切り1で実処理化され、残りのopcodeは既にハンドラーが登録されているため、この区切りで追加実装する未登録／例外スタブはなかった。範囲全体のC版との互換性を網羅検証したという意味ではなく、個々の未検証分類は維持した。

この時点での作業は以降の数値・表示系に移る。未実装残は **516件**。

## 区切り3: 数値・浮動小数点・表示（進行中）

### 今回の実施範囲

正規C表と `0ker.c`・`array.c`・`compword.c`・`dispword.c` を参照し、次の63 opcodeを実装した。

- `0x00A6`〜`0x00BD`の24件: `c_atof`、浮動小数点定数、stack/data領域情報、整数部・小数部操作とpack/unpack。
- `0x00C0`, `0x00C2`, `0x00C3`, `0x00C5`〜`0x00C8`, `0x00CB`, `0x00CC`, `0x00CE`: `wordStore11`、文字列・文字表示、16進数・浮動小数点・quad表示。
- `0x00CF`, `0x00D0`, `0x00D2`〜`0x00D4`, `0x00D7`: byte/word dump、return stack monitor、byte/word配列参照、quad配列別名。
- `0x00CA`, `0x00CD`, `0x00D1`, `0x00D8`〜`0x00EB`: 数値→文字列変換、data stack dump、可変長／局所／定数配列、global/local構造体参照と一時レコード再参照。

個別テストで浮動小数点値とスタック配置、`c_atof` の数値prefix/end pointer、アドレス・サイズ、pack/unpack、Shift-JIS文字、C表示書式とメモリ書込み、dump出力、数値文字列の符号／幅／精度／容量、配列境界・要素幅、構造体添字・レコード再参照を確認した。対象63件は実装済検証済へ分類した。区切り3は継続中で、残る数値・表示opcodeと後続の標準console opcodeを調査する。

### 集計と検証

| 項目 | 結果 |
| --- | ---: |
| 未実装 | 453 |
| 実装済未検証 | 137 |
| 実装済検証済 | 153 |
| 合計 | 743 |
| C#登録数 | 290 |
| C表との番号・名称不一致 | 0 |

- opcode登録監査 — 成功。743件、C#登録290件、未登録453件、名称不一致・重複なし。
- `dotnet build --no-restore --nologo` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **73/73成功**。hello、variables、binarysearch、bubblesort、insertsortのfixtureもすべて成功。
- 区切り3は未完了。次は残る数値・表示opcodeと後続のconsole opcodeを継続する。

## 区切り4-1: 浮動小数点演算・関数 opcode

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と [1kerF.c](C:/pmind/kernel/1kerF.c)、[1kerFunc.c](C:/pmind/kernel/1kerFunc.c) の処理を照合し、`0x0144`〜`0x015E` の27 opcodeを実装・登録した。
- 加減乗除、比較6種、三角・双曲線関数、指数・対数、べき乗、平方根、絶対値、度／ラジアン変換を実装した。64bit値の読み書きは既存 `PopFloat` / `PushFloat` を使用し、C側の2ワード順を維持した。
- 比較命令は2つの浮動小数点値を消費し、Cの `PUSH_Q(boolean, 0)` と同じ2ワード結果を返す。
- 全27 opcodeを個別に実行し、スタック消費・結果値・比較結果配置を確認するテストを追加した。
- 既存の実行制御／case 12 opcode (`0x00F2`〜`0x00FC`, `0x00FF`) は、実処理と命令単位テストが存在するのに進捗表が「未実装」としていたため、根拠を確認して「実装済検証済」へ訂正した。`0x00F8` のC#メソッド名の誤綴りも正規名に修正した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 414 |
| 実装済未検証 | 137 |
| 実装済検証済 | 192 |
| 合計 | 743 |
| C#登録数 | 329 |
| 正規表に対する未登録数 | 414 |

27件の追加実装と12件の既存分類訂正を反映した。命令ごとの分類・実装根拠は進捗表と全console命令一覧にも反映した。引き続き未実装414件を順次解消する。

### 検証

- opcode登録監査 — 743件、登録329件、未登録414件。番号重複、C#側だけの登録、関数名不一致なし。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — 再実行で **75/75成功**。hello、variables、binarysearch、bubblesort、insertsortのfixtureもすべて成功した。初回のbubblesort 30秒タイムアウトは再現せず、一過性として記録する。
- opcode登録監査 — 名称不一致・重複・余分な登録なし。`git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

数値・演算群の未実装 `0x010B`〜`0x0143` を正規C処理と照合して続行し、その後に文字列実体・OS機能の順で進める。次の区切り完了時にも本レポートを更新する。

## 区切り4-2: 整数演算・ビット操作・変換

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と [1ker.c](C:/pmind/kernel/1ker.c)、[1kerF.c](C:/pmind/kernel/1kerF.c) に基づき、未登録43 opcode (`0x010B`, `0x010E`〜`0x010F`, `0x0113`, `0x0115`〜`0x0119`, `0x011B`, `0x011D`, `0x011F`〜`0x0120`, `0x0125`〜`0x0137`, `0x0139`〜`0x0143`) を実装・登録した。
- 符号付き除算と剰余、範囲／二択比較、最小・最大、複製・符号判定、バイト／ワード入替・抽出、シフト・論理演算、即値演算、pack/unpack、メモリfill/copy、整数／浮動小数点変換を追加した。
- `jyogeByteKoukan` と `tenso` の別名は同じC処理を共有しつつopcodeごとに登録した。メモリcopyは読み取りを先に完了してから書き込むため重複領域でも動作する。
- 43 opcodeを個別に通すテストを追加し、結果の符号・ワード順、即値長、エンディアン、別名、メモリ副作用を確認した。
- 未実装一覧の該当43行を「実装済検証済」へ更新した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 371 |
| 実装済未検証 | 137 |
| 実装済検証済 | 235 |
| 合計 | 743 |
| C#登録数 | 372 |
| 正規表に対する未登録数 | 371 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **76/76成功**。全既存fixtureを含む。
- opcode登録監査 — 743件、C#登録372件、未登録371件。番号重複、C#側だけの登録、関数名不一致なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

実装順を継続し、`0x015F`以降の文字列実体・文字操作へ進む。分類表に残る371件のうち、大きな文字列API群をC側の個別契約と照合して小分けに実装する。

## 区切り4-3: 文字列境界・Xvar・余白操作

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と `2ker0.c` / `2ker1.c` の契約を照合し、未登録18 opcode (`0x0162`・`0x0163`、`0x016B`〜`0x016D`、`0x016F`、`0x0172`、`0x0174`〜`0x0176`、`0x0178`・`0x0179`、`0x017C`〜`0x0181`) を実装・登録した。
- 先頭／末尾制限はShift-JISの2バイト文字を分割せずに参照の長さ・開始アドレスを更新する。Xvarは実体ヘッダーを持たない固定長領域として扱い、容量境界で文字を分割せずに切り詰め、残りをASCII spaceで埋める。
- 左右の余白照会、文字／文字列の左右追加、Jinfo経由の各別名、余白のspace埋め、右寄せを実装した。左追加で容量を超える場合はC実装どおり先頭側を取り除いて収まる末尾を維持する。`fillSpace`は既存文字列を保持し、左右の余白だけをspaceで満たす。
- C実装が何もしない `mojiretuJittaiJohoWoEru` (`0x0172`) は予約no-opとして登録し、スタックに副作用がないことを確認した。
- 文字列境界・Xvarと余白操作の個別期待値テストを2件追加した。合計テスト数は76件から78件になった。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 353 |
| 実装済未検証 | 137 |
| 実装済検証済 | 253 |
| 合計 | 743 |
| C#登録数 | 390 |
| 正規表に対する未登録数 | 353 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **78/78成功**。全既存fixtureを含み、今回の18 opcodeも文字境界、固定長padding、Jinfo／直接アドレス、左右余白および文字列内容を確認した。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録390件、未登録353件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0183`以降の右／左寄せと文字列計数・検索系へ進む。未実装残は353件。

## 区切り4-4: 文字列寄せ・実体情報設定

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と `2ker1.c` の契約を照合し、未登録10 opcode (`0x0183`〜`0x018C`) を実装・登録した。
- 右寄せ／左寄せの部分移動と全移動、それぞれのJinfo別名を実装した。部分寄せは指定バイト数を余白の範囲に制限し、指定量0ではC実装どおりスタック値を消費してデータを変更しない。
- 文字列実体のcount／offset設定と各Jinfo別名を実装し、直接アドレスでは即値サイズを読み飛ばす契約を保持した。
- 追加したテストで、右／左それぞれの部分・全寄せ、余白超過のclamp、0移動、count／offsetの書込み位置を確認した。合計テスト数は78件から79件になった。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 343 |
| 実装済未検証 | 137 |
| 実装済検証済 | 263 |
| 合計 | 743 |
| C#登録数 | 400 |
| 正規表に対する未登録数 | 343 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **79/79成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録400件、未登録343件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x018D`以降の文字コード依存の大文字変換、および文字・バイト単位の削除／切出し系をC実装と照合して進める。未実装残は343件。

## 区切り4-5: Shift-JIS大文字変換

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2ker1.c` の `ooMojiHenkan_0` とSJIS変換表を照合し、`0x018D` とJinfo別名 `0x018E` を実装・登録した。
- ASCII小文字を大文字へ変換し、Shift-JISの `0x8281`〜`0x829A` の文字をC実装と同じ値に変換する。その他の文字、文字列ヘッダー、長さ、余白は維持する。
- 個別期待値テストで両opcodeのASCII／SJIS変換、対象外文字の保持、末尾に不完全なリードバイトがある場合の安全な処理を確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 341 |
| 実装済未検証 | 137 |
| 実装済検証済 | 265 |
| 合計 | 743 |
| C#登録数 | 402 |
| 正規表に対する未登録数 | 341 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **80/80成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録402件、未登録341件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x018F`以降の1バイト／1文字削除・切出しと、Jvar／Jinfo別名のスタック・ヘッダー契約を調査して実装する。未実装残は341件。

## 区切り4-6: 文字列の左右削除

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と `2ker2.c` の削除マクロ・参照設定を照合し、未登録12 opcode (`0x018F`〜`0x019A`) を実装・登録した。
- 左右の1バイト削除、左右の1文字削除について、Jvar／直接Svar／Jinfoの各データ配置に対応した。左削除は文字列長と左余白、Svarでは参照アドレスを更新し、右削除は長さだけを更新する。
- 文字単位削除はShift-JISの先頭・末尾文字幅に合わせ、2バイト文字を分割せずに削除する。バイト単位削除はC契約どおり1バイトだけを対象とする。
- 追加したテストで12 opcodeすべての配置別動作と2バイト文字の境界を確認した。合計テスト数は80件から81件になった。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 329 |
| 実装済未検証 | 137 |
| 実装済検証済 | 277 |
| 合計 | 743 |
| C#登録数 | 414 |
| 正規表に対する未登録数 | 329 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **81/81成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録414件、未登録329件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x019B`以降の左右切出し系を、バイト列／文字列・Jvar／Svar／Jinfo別名ごとの戻り値と元文字列更新契約に分けて調査する。未実装残は329件。

## 区切り4-7: 文字列の左右切出し

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と `2ker2.c` の切出し処理を照合し、未登録11 opcode (`0x019B`〜`0x01A4`、`0x01A6`) を実装・登録した。既存の `0x01A5` は引き続き既存実装・テストを使用する。
- 左右の1バイト切出しと1文字切出しを、Jvar／直接Svar／Jinfoの各配置に対応させた。切出し値はC契約どおり整数quadとして返し、文字単位ではShift-JISの2バイト文字をひとまとまりで返す。
- 左切出しはJvar／Jinfoの長さと左余白、Svarの長さと参照アドレスを更新する。右切出しは長さだけを短縮し、Svarの参照アドレスと左余白は維持する。空文字列では0を返し、元データを変更しない。
- 個別テストで11 opcodeの戻り値、ヘッダー・参照更新、Shift-JIS文字境界、空文字列を確認した。合計テスト数は81件から82件になった。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 318 |
| 実装済未検証 | 137 |
| 実装済検証済 | 288 |
| 合計 | 743 |
| C#登録数 | 425 |
| 正規表に対する未登録数 | 318 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **82/82成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録425件、未登録318件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x01A7`以降のバイト列切出し・範囲削除を、要求長と結果スタックの契約をC実装と照合して進める。未実装残は318件。

## 区切り4-8: バイト列の範囲切出し・削除

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と `2ker2.c` の `PUSH_S`／`DELETE_NBYTE` 処理を照合し、未登録12 opcode (`0x01A7`〜`0x01B2`) を実装・登録した。
- 要求バイト数はデータstack上のquadから取り出し、文字列長を超えた要求をC契約どおり現在長で制限する。範囲切出しは文字列アドレスと切出し長を返し、元文字列を短縮する。範囲削除は返却値を作らずに元文字列を短縮する。
- 左操作はJvar／Jinfoで左余白を増やし、Svarでは参照アドレスを進める。右操作は左余白・Svar参照アドレスを維持する。byte操作はShift-JIS文字境界を意図的に保持せず、指定どおりバイト単位で処理する。
- 個別テストで12 opcodeすべての配置別動作、戻り値、左／右更新、要求長の切詰めを確認した。合計テスト数は82件から83件になった。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 306 |
| 実装済未検証 | 137 |
| 実装済検証済 | 300 |
| 合計 | 743 |
| C#登録数 | 437 |
| 正規表に対する未登録数 | 306 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **83/83成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録437件、未登録306件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x01B3`以降の文字数単位切出し・区切り・削除を、要求文字数とShift-JIS byte幅の変換を含めて確認する。未実装残は306件。

## 区切り4-9: 文字数単位の左右切出し

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と `2ker2.c` の `countMojisuLeft`／`countMojisuRight` を照合し、未登録5 opcode (`0x01B3`〜`0x01B6`、`0x01B8`) を実装・登録した。既存の直接Svar opcode `0x01B7` も共通の文字幅計算へ整理して再テストした。
- 要求文字数を実際のShift-JIS byte数へ変換し、文字列の先頭または末尾から切り出した領域のアドレス・byte長を返す。元文字列は切出しbyte数だけ短縮する。
- 左操作ではJvar／Jinfoの長さと左余白、Svarの長さと参照アドレスを更新する。右操作では長さのみを短縮し、左余白とSvar参照アドレスを保持する。
- 個別テストで6 opcodeすべての配置別動作、ASCIIと2バイト文字の混在、要求数0を確認した。合計テスト数は83件から84件になった。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 301 |
| 実装済未検証 | 137 |
| 実装済検証済 | 305 |
| 合計 | 743 |
| C#登録数 | 442 |
| 正規表に対する未登録数 | 301 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **84/84成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録442件、未登録301件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x01B9`以降の区切り・削除系opcodeをC実装と照合し、位置・byte幅・戻り値の契約を分けて実装する。未実装残は301件。

## 区切り4-10: 文字・バイト位置の区切り

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と `2ker2.c` の `bundan_0`／`byte_bundan_0` を照合し、未登録6 opcode (`0x01B9`〜`0x01BE`) を実装・登録した。
- 文字位置の区切りは指定位置の前までをShift-JIS文字数で切り出し、指定文字も元文字列から削除する。byte位置版は前置領域と区切りbyteをバイト単位で処理するため、Shift-JIS文字の途中で分割されうるC契約を維持する。
- 要求位置0または空文字列では空文字列を返し、元データを変更しない。要求位置が文字列の末尾を越える場合も、C実装どおり切り出し可能な範囲に制限する。
- 個別テストで6 opcodeすべての配置別動作、戻り値、区切り削除、左余白／Svar参照更新、位置0を確認した。合計テスト数は84件から85件になった。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 295 |
| 実装済未検証 | 137 |
| 実装済検証済 | 311 |
| 合計 | 743 |
| C#登録数 | 448 |
| 正規表に対する未登録数 | 295 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **85/85成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録448件、未登録295件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x01BF`以降の左右文字削除、余白除去、単語切出しを小区切りに分け、各処理の文字幅と更新範囲を確認する。未実装残は295件。

## 区切り4-11: 左右の文字数範囲削除

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と `2ker2.c` の `sakujyo_Left_0`／`sakujyo_Right_0` を照合し、未登録6 opcode (`0x01BF`〜`0x01C4`) を実装・登録した。
- 要求文字数をShift-JISの先頭・末尾文字幅に沿ったbyte数へ変換し、文字列を左右から削除する。左削除はJvar／Jinfoの長さと左余白、Svarの長さと参照アドレスを更新し、右削除は長さだけを短縮する。
- 個別テストで6 opcodeすべての配置別動作、ASCIIと2バイト文字の混在、要求数超過時の全消去、データstackの消費を確認した。テストfixtureのSvar文字列本体の初期化漏れを直してから再実行し、86/86成功を確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 289 |
| 実装済未検証 | 137 |
| 実装済検証済 | 317 |
| 合計 | 743 |
| C#登録数 | 454 |
| 正規表に対する未登録数 | 289 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **86/86成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録454件、未登録289件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x01C5`以降の左右余白除去と単語切出しへ進み、空白文字の判定範囲、元文字列更新、返却する領域の契約を確認する。未実装残は289件。

## 区切り4-12: 左右の空白除去

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と `2ker2.c` の `countSpacer_Left`／`countSpacer_Right` を照合し、未登録6 opcode (`0x01C5`〜`0x01CA`) を実装・登録した。
- ASCIIでは `0x20` 以下およびcomma (`0x2C`)、Shift-JISでは `0x8140`、`0x8141`、`0x8143` を空白として左右端から除去する。先頭除去はJvar／Jinfoの長さと左余白、Svarの長さと参照アドレスを更新し、末尾除去は長さだけを短縮する。
- 個別テストで6 opcodeすべての配置別動作、制御byte・comma・3種の全角空白、残った文字列長、左余白／Svar参照更新を確認した。合計テスト数は86件から87件になった。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 283 |
| 実装済未検証 | 137 |
| 実装済検証済 | 323 |
| 合計 | 743 |
| C#登録数 | 460 |
| 正規表に対する未登録数 | 283 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **87/87成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録460件、未登録283件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

## 区切り4-13: 単語切出し

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `c_words.tbl` と `2ker2.c` の `tangoKiridasi_0` を照合し、`0x01CB`〜`0x01CD` のJvar／Svar／Jinfo単語切出しを実装・登録した。
- C版と同じく、先頭空白を除去して単語を返し、元文字列から先頭空白と単語だけを削除する。単語末尾の空白以降は保持する。
- テストでASCIIとShift-JISの空白、混在単語、後続空白、Svar参照の更新、全空白入力を確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 280 |
| 実装済未検証 | 137 |
| 実装済検証済 | 326 |
| 合計 | 743 |
| C#登録数 | 463 |
| 正規表に対する未登録数 | 280 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **88/88成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録463件、未登録280件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x01CE`以降の文字数・先頭／末尾文字・指定位置文字・右切出しを、C版のShift-JIS文字境界とスタック契約に合わせて継続する。未実装残は280件。

## 区切り4-14: 文字数・文字選択・右切出し

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2ker2.c` と照合し、未登録7 opcode (`0x01CE`〜`0x01D1`, `0x01D3`・`0x01D4`, `0x01D6`) を実装・登録した。既存の末尾文字取得 `0x01D2` と左切出し `0x01D5` もテストで再確認した。
- Shift-JISの文字数、先頭／末尾のbyteまたはcharacter、左／右からの1始まり指定位置を返す。位置0・範囲外・空文字列ではC版の0を返す。
- 右切出しは要求文字数を文字境界で制限し、返却する部分文字列の開始アドレスとバイト長を確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 273 |
| 実装済未検証 | 137 |
| 実装済検証済 | 333 |
| 合計 | 743 |
| C#登録数 | 470 |
| 正規表に対する未登録数 | 273 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **89/89成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録470件、未登録273件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x01D9`以降の文字列検索・比較をC版と照合して進める。未実装残は273件。

## 区切り4-15: 文字列検索・比較

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2ker2.c` と照合し、未登録7 opcode (`0x01D9`〜`0x01DC`, `0x01DE`〜`0x01E0`) を実装・登録した。
- 文字検索と部分文字列検索はShift-JIS文字境界を意識したC動作に合わせた。検索成功後の残り文字列参照も保持し、失敗検索が直前の成功結果を消さないことを確認した。バイト列検索はShift-JIS文字の途中からの一致も許す。
- バイト単位比較、文字単位比較、ASCII英字を大文字小文字同一視するファイル名比較を実装し、等値・大小関係と部分文字列位置をテストした。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 266 |
| 実装済未検証 | 137 |
| 実装済検証済 | 340 |
| 合計 | 743 |
| C#登録数 | 477 |
| 正規表に対する未登録数 | 266 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **90/90成功**。全既存fixtureを含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録477件、未登録266件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x01E1`以降の文字種判定・文字幅・空白判定を調べて続行する。未実装残は266件。

## 区切り4-16: 文字種判定・幅・空白判定

状態: **実装・個別期待値テスト完了。全回帰テストは再実行待ち**

### 実施内容

- 正規 `2ker2.c` と `osdefine.def` のSJIS/EUC設定を照合し、未登録8 opcode (`0x01E1`〜`0x01E8`) を実装・登録した。
- SJIS/EUCの先頭byte判定、16bit文字コード判定、半角カナ、文字幅・表示幅、ASCII／SJIS空白判定を追加した。C版の `USHORT` への切詰めとquad上位word保持も確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 258 |
| 実装済未検証 | 137 |
| 実装済検証済 | 348 |
| 合計 | 743 |
| C#登録数 | 485 |
| 正規表に対する未登録数 | 258 |

### 検証

- 個別期待値テスト — 今回の文字種判定テストは成功。境界値、文字幅、ASCII／SJIS空白およびquad上位word保持を確認した。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **89/92成功**。今回追加したサイズ操作の個別期待値テストは通過したが、bubblesort／insertsortのfixtureとC kernel比較がそれぞれ30秒／10秒でタイムアウトしたため、全回帰成功とはしていない。
- `dotnet --version` は120秒以上経過後に完了した。ランタイム実行環境の応答が著しく遅いため、全fixtureを含むテストは環境が回復した時点で再実行する。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録485件、未登録258件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

環境回復後に全回帰テストを再実行し、その後 `0x01EA`以降の文字列・容量操作を調査する。未実装残は258件。

## 区切り4-17: 文字列byte数・サイズ縮小

状態: **個別期待値テストで確認。全回帰テストは未完了**

### 実施内容

- 正規 `2ker2.c` の契約に基づき、`0x01EA`・`0x01EB` の別名と `0x01ED` を実装・登録した。byte数取得は元の文字列情報をquad値に置換し、サイズ縮小は要求を現長に制限してSvarの長さだけを短縮する。
- stack深さ、別名、および要求が長さを超える場合を含むテストを追加した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 255 |
| 実装済未検証 | 137 |
| 実装済検証済 | 351 |
| 合計 | 743 |
| C#登録数 | 488 |
| 正規表に対する未登録数 | 255 |

### 検証

- opcode登録監査 — 成功。C表743件、C#登録488件、未登録255件。名称不一致、重複番号、C#側だけの登録はなし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。
- サイズ操作を含む完了済みの全体実行は92件中89件成功。bubblesort／insertsort fixture とC kernel比較がタイムアウトしたが、サイズ操作の個別期待値テストは成功したため3 opcodeを検証済みに分類した。
- その後の再実行は10分以上完了しなかったため停止。全回帰テストとしては未完了のまま扱う。

### 次の作業

文字コード変換とSvar操作を続ける。未実装残は255件。

## 区切り4-18: 文字変換・Svar基本操作

状態: **13 opcodeの個別期待値テスト成功。全回帰テストは一部fixture timeout**

### 実施内容

- `0x01EE`〜`0x01F4` を登録し、Shift-JIS/JIS変換、文字の大文字化・数値化、全角変換、空白／区切り判定を実装した。全角変換は正規 `2ker22.c` のSJIS `KanjiTable` と同じ256文字の対応を持たせた。
- `0x01F5`〜`0x01FA` を登録し、Svarの空／非空判定と先頭・末尾のbyte／文字削除を実装した。既存のJvar等向け処理を誤用せず、直接スタック上のSvar対を更新する。
- 文字コード、全角テーブルの代表値、成功フラグ、スタック語順、空文字、Shift-JIS文字境界、隣接スタック値を確認するテストを追加した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 242 |
| 実装済未検証 | 137 |
| 実装済検証済 | 364 |
| 合計 | 743 |
| C#登録数 | 501 |
| 正規表に対する未登録数 | 242 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。0 warning／0 error。
- `dotnet tests\bin\Debug\net8.0\McodeLoaderTests.dll` — 94件中92件成功。今回追加した文字変換・Svarテストは両方成功し、bubblesort／insertsort fixtureだけが各30秒でtimeoutした。
- 全角変換テーブルの代表値、quad上位word、変換成功flag、空Svar、byte／文字削除、Shift-JIS境界およびstack隣接値を確認した。区切り4-18の13 opcodeを実装済検証済みに分類した。

### 次の作業

`0x01FB`以降の文字列操作を続ける。未実装残は242件。

## 区切り4-19: Svar文字列操作

状態: **実装・個別期待値テスト完了**

### 実施内容

- 作業再開時の照合で、レポートの前回時点には記載されていなかった `0x01FB`〜`0x0202` の8 opcodeについて、登録・実処理・個別期待値テストが既にソースに存在することを確認し、分類を反映した。
- 正規 `c_words.tbl` と既存ハンドラーを照合し、未登録だった19 opcode (`0x0203`〜`0x020B`、`0x020D`〜`0x0212`、`0x0215`〜`0x0218`) を登録した。文字数切出し、位置区切り、範囲削除、左右空白除去、単語切出し、文字選択、範囲取得、文字／部分文字列検索を処理する。
- 既存ハンドラーを使いつつ、Svar descriptorのメモリ配置とdata stack引数の形式を区別してテストした。Shift-JIS文字数・byte長、区切り文字の除去、Svar参照の更新、戻り値のアドレス／長さと検索位置を確認した。
- 登録監査がこれらの正当なC/C#関数名差を認識するよう、opcodeごとの明示的なhandler aliasを照合ツールへ追加した。
- `0x020C` (`Mind_tangoKiridasi`)、`0x0213`・`0x0214` はこの区切りで登録していない。正規関数の契約と適切な実処理を別途確認する。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 215 |
| 実装済未検証 | 137 |
| 実装済検証済 | 391 |
| 合計 | 743 |
| C#登録数 | 528 |
| 正規表に対する未登録数 | 215 |

27 opcodeを実装済検証済へ反映した。未登録番号は `0x020C`、`0x0213`〜`0x0214`、`0x0219`以降などに残る。

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **98/98成功**。Svar個別テスト、既存fixture、C kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録528件、未登録215件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x020C` と `0x0213`〜`0x0214` の正規C処理・引数契約を確認し、実処理を登録する。その後 `0x0219`以降の文字列削除・取得系へ進む。未実装残は215件。

## 区切り4-20: Svar byte範囲の取得

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2ker3.c` の `S_baitoRetuWoEru`／`S_baitoRetuMigiWoEru` を確認し、`0x0213`・`0x0214` を追加実装・登録した。
- データstackから要求byte数を読み、AccessPointer上のSvar descriptorから先頭／末尾の範囲を返す。要求byte数はSvarの長さでclampし、元descriptorを変更しない契約をテストした。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 213 |
| 実装済未検証 | 137 |
| 実装済検証済 | 393 |
| 合計 | 743 |
| C#登録数 | 530 |
| 正規表に対する未登録数 | 213 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **98/98成功**。Svar byte範囲の通常・要求長超過のケースを含み、既存fixtureとC kernel比較も成功。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録530件、未登録213件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x020C Mind_tangoKiridasi` は通常の単語切出しと異なるMind固有の空白・区切り判定を実装する。C側のseparator契約を確認してから登録し、その後 `0x0219`以降へ進む。未実装残は213件。

## 区切り4-21: Mind専用単語切出し

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2ker3.c` の `Mind_tangoKiridasi`、`countSpacerMind`、`countWordMind` とseparator定義を確認し、`0x020C` を実装・登録した。通常の単語切出しと異なり、先頭空白を飛ばした後の区切り文字は単独tokenとして返し、元Svarからは削除しない。通常語はASCII/SJIS空白またはseparatorまでを返して消費する。
- ASCII `()[]`、Shift-JISの `0x8169` 等の区切りを文字境界で扱い、空文字・空白のみ・区切りのみ・通常語の戻り範囲とSvar descriptor更新をテストした。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 212 |
| 実装済未検証 | 137 |
| 実装済検証済 | 394 |
| 合計 | 743 |
| C#登録数 | 531 |
| 正規表に対する未登録数 | 212 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **98/98成功**。Mind separatorと空入力の各ケース、既存fixture、C kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録531件、未登録212件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0219`以降のSvar文字列検索結果に対する左右削除・byte数返却と、文字列取得をC処理と照合して進める。未実装残は212件。

## 区切り4-22: Svarアドレス範囲の削除・byte数

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2ker3.c` の `0x0219`〜`0x021D` の処理を確認し、Svarの指定位置までの削除、左側byte数、指定範囲の後から末尾までの削除／byte数、および指定アドレスから末尾までのbyte数を実装・登録した。
- C処理どおりのSvar descriptor更新とquad返却を検証した。タグ付きアドレスの差分は同一メモリ領域内だけ許可し、領域をまたぐ入力は明示的に例外とする。
- テストで文字列先頭・内部位置・末尾範囲、元Svarを保持するbyte数照会、異なるメモリ領域の拒否を確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 207 |
| 実装済未検証 | 137 |
| 実装済検証済 | 399 |
| 合計 | 743 |
| C#登録数 | 536 |
| 正規表に対する未登録数 | 207 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **98/98成功**。全既存fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録536件、未登録207件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0220`以降のUnicode文字列機能へ進む。未実装残は205件。

## 区切り4-23: stack上Svarのbyte範囲取得

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2ker4.c` の `baitoRetuToridasi`・`baitoRetuMigiToridasi` を確認し、`0x021E`・`0x021F` を実装・登録した。stack上のSvar pairとquad要求byte数を受け取り、先頭／末尾の指定範囲を新しいSvar pairとして返す。
- Svar descriptor参照を使う `0x0213`・`0x0214` とは異なり、入力pairをstackから消費する契約を維持した。要求byte数が元文字列長を超える場合のclampと右側rangeのaddressをテストした。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 205 |
| 実装済未検証 | 137 |
| 実装済検証済 | 401 |
| 合計 | 743 |
| C#登録数 | 538 |
| 正規表に対する未登録数 | 205 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **98/98成功**。byte範囲の左右取得・要求長clampを含み、全fixtureとC kernel比較を通過。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録538件、未登録205件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0220` `zzUCtoS` とUnicode文字列opcode群へ進む。未実装残は204件。

## 区切り4-24: Unicode文字のSvar化

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `zzUCtoS` を確認し、`0x0220` を実装・登録した。Unicode文字はUCS-2 little-endianの2byteとして扱い、元のstack上のcharacterを変更せず、そのbyte領域を指すSvar addressとlength 2を返す。
- ASCII文字とU+3042を使い、返却されたstack addressの2byte、length、および元character保持を個別に照合した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 204 |
| 実装済未検証 | 137 |
| 実装済検証済 | 402 |
| 合計 | 743 |
| C#登録数 | 539 |
| 正規表に対する未登録数 | 204 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **99/99成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録539件、未登録204件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。


## 区切り4-26: Unicode文字列のJvar格納

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_mojiretuJittaiWoIre`・`u_popJvar_0` を確認し、`0x0223` を実装・登録した。stackからsource Svarとtarget address/capacityを受け取り、Jvarのlengthとleft marginを設定してUnicode bytesを格納する。
- 容量がsource length未満の場合に上限を2byte境界へ切り下げ、sourceの先頭から格納する動作を確認した。capacity4とcapacity3をテストした。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 201 |
| 実装済未検証 | 137 |
| 実装済検証済 | 405 |
| 合計 | 743 |
| C#登録数 | 542 |
| 正規表に対する未登録数 | 201 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **101/101成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録542件、未登録201件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0228`以降のUnicode文字列追加を、各C helperのcapacity契約を確認しながら進める。未実装残は197件。

## 区切り4-27: Unicode一文字の左右追加

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_itiMojiTuika`・`u_itiMojiTuikaForJinfo`・`u_itiMojiHigaTuika`・`u_itiMojiHigaTuikaForJinfo` を確認し、`0x0224`〜`0x0227` を実装・登録した。
- Jvar直指定とJinfo descriptorの両形式でUnicode 16bit characterをUCS-2LEの2byteとして追加した。右追加はright marginが2byte以上、左追加はleft marginが2byte以上ある場合のみ内容・length・marginを更新する。
- 4 opcodeすべてでUTF-16LE文字byte列、lengthとleft margin、stack消費を期待値照合した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 197 |
| 実装済未検証 | 137 |
| 実装済検証済 | 409 |
| 合計 | 743 |
| C#登録数 | 546 |
| 正規表に対する未登録数 | 197 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **102/102成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録546件、未登録197件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

次の区切りでは`0x0232`〜`0x0237`のUnicode一文字切出しを進める。未実装残は187件。

## 区切り4-28: Unicode文字列の左右追加

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_tuika`・`u_tuikaForJinfo`・`u_higaTuika`・`u_higaTuikaForJinfo` と左右追加helperを確認し、`0x0228`〜`0x022B` を実装・登録した。
- Jvar直指定とJinfo descriptorの各形式で、Unicode sourceを右側／左側へbyte単位で追加する。右margin・left marginによる切詰め、空きがない場合の無更新、追加後のlengthとleft marginをC側helperに合わせた。
- 右追加では上限を超えるsource lengthをright marginの偶数byte分までに切詰め、左追加ではsource末尾からleft marginに収まる偶数byte分を保持するケースを検証した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 193 |
| 実装済未検証 | 137 |
| 実装済検証済 | 413 |
| 合計 | 743 |
| C#登録数 | 550 |
| 正規表に対する未登録数 | 193 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **103/103成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録550件、未登録193件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x022C`以降のUnicode一文字削除・切出しへ進む。未実装残は193件。

## 区切り4-25: Unicode文字列の長さ制限

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_sentoKetasuSeigen`・`u_matubiKetasuSeigen` と `u_limitLength` を確認し、`0x0221`・`0x0222` を実装・登録した。上限を超える場合はbyte上限を2の倍数に切り下げ、先頭側制限では先頭byte範囲を除き、末尾側制限では末尾を除く。変更有無をquad booleanで返す。
- ASCIIとUCS-2LE文字の混在、上限超過、上限が文字列長より大きい場合、0byte上限を照合し、Svar address/lengthと返却flagを検証した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 202 |
| 実装済未検証 | 137 |
| 実装済検証済 | 404 |
| 合計 | 743 |
| C#登録数 | 541 |
| 正規表に対する未登録数 | 202 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **100/100成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録541件、未登録202件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

## 区切り4-29: Unicode一文字の左右削除

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` のUnicode一文字左右削除helperを確認し、`0x022C`〜`0x0231`を実装・登録した。JvarとJinfoではlengthを2byte減らし、左削除時のみleft marginを2byte増やす。Svarではlengthを2byte減らし、左削除時のみaddressを2byte進める。
- lengthが2byte未満の場合にJvar/Svar/Jinfoの各形式で無変更となること、通常時の左右削除でlength・address・marginが正しいことを確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 187 |
| 実装済未検証 | 137 |
| 実装済検証済 | 419 |
| 合計 | 743 |
| C#登録数 | 556 |
| 正規表に対する未登録数 | 187 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **104/104成功**。Unicode一文字削除のJvar/Svar/Jinfo、左右、lengthが0/1の場合を含む。全fixtureとC kernel比較を通過。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録556件、未登録187件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0232`〜`0x0237`のUnicode一文字切出しを、C helperの返値・Svar/Jvar/Jinfo更新契約に合わせて実装する。未実装残は187件。

## 区切り4-30: Unicode文字数指定の左右切出し

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_kiridasiForJvar`・`u_kiridasi`・`u_kiridasiForJinfo` と左右切出しhelper、`u_countMojisu`を確認し、`0x0232`〜`0x0237`を実装・登録した。
- 要求文字数をUnicode 2byte単位の要求byte数へ変換し、元のlengthを上限にclampする。左切出しは先頭範囲を戻り値へpushしてsourceのlength/address/left marginを更新し、右切出しは末尾範囲を返してlengthを縮める。
- Jvar/Svar/Jinfoの左右各opcodeで1文字と要求超過を検証し、lengthが0または1の場合の一文字切出しの0返却・無変更も検証した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 181 |
| 実装済未検証 | 137 |
| 実装済検証済 | 425 |
| 合計 | 743 |
| C#登録数 | 562 |
| 正規表に対する未登録数 | 181 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **105/105成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録562件、未登録181件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0238`〜`0x023D`のUnicode文字数指定による左右切出しを実装する。未実装残は181件。

## 区切り4-31: Unicode文字数指定の左右切出し

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` のUnicode `u_countMojisu`と左右切出しhelperを確認し、`0x0238`〜`0x023D`を実装・登録した。要求文字数を2byte単位へ変換し、文字列長までclampして戻り値のaddress/lengthを返す。
- 左切出しでは元文字列の先頭範囲を戻り値にし、Svar addressまたはJvar/Jinfoのlengthとleft marginを更新する。右切出しでは末尾範囲を戻り値にし、残ったprefixのlengthを保つ。
- Jvar/Svar/Jinfoの左右各opcodeで要求0、1文字、文字列長を超える要求を検証し、出力範囲とsource descriptor/header、stack shapeを確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 175 |
| 実装済未検証 | 137 |
| 実装済検証済 | 431 |
| 合計 | 743 |
| C#登録数 | 568 |
| 正規表に対する未登録数 | 175 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **106/106成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録568件、未登録175件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x023E`〜`0x0240`のUnicode区切り位置処理をC側helperに合わせて実装する。未実装残は175件。

## 区切り4-32: Unicode区切り位置処理

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_bundan_0` と3つのJvar/Svar/Jinfo wrapperを確認し、`0x023E`〜`0x0240`を実装・登録した。
- 位置0では空prefixを返して無変更、位置1では空prefixを返して先頭UCS-2単位を削除、位置2以降では位置直前のprefixを返し、そのprefixと次の1文字をsourceから除去する。lengthが2byte未満の場合は空prefixを返して無変更。
- Jvar/Svar/Jinfoそれぞれで位置0・1・2・文字列長を超える位置、短い文字列を確認し、返却address/lengthとsource length/address/left marginを照合した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 172 |
| 実装済未検証 | 137 |
| 実装済検証済 | 434 |
| 合計 | 743 |
| C#登録数 | 571 |
| 正規表に対する未登録数 | 172 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **107/107成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録571件、未登録172件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0241`〜`0x0246`のUnicode文字数指定による左右削除を実装する。未実装残は172件。

## 区切り4-33: Unicode文字数指定の左右削除

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_sakujyo_Left_0`・`u_sakujyo_Right_0` とJvar/Svar/Jinfo wrapperを確認し、`0x0241`〜`0x0246`を実装・登録した。指定文字数を2byte単位へ変換し、文字列lengthまでclampして削除する。
- Jvar/Jinfoではlengthを更新し、左削除時のみleft marginを増やす。Svarではlengthを更新し、左削除時のみaddressを進める。右削除では先頭address/marginを維持する。
- 左右各opcodeでJvar/Svar/Jinfo形式を確認し、要求0・1・文字列長を超える要求でlength/address/marginおよびstack消費を期待値照合した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 166 |
| 実装済未検証 | 137 |
| 実装済検証済 | 440 |
| 合計 | 743 |
| C#登録数 | 577 |
| 正規表に対する未登録数 | 166 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **108/108成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録577件、未登録166件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0247`〜`0x024B`のUnicode文字数・文字取得opcodeを実装する。未実装残は166件。

## 区切り4-34: Unicode文字数と文字取得

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_mojisu`、`u_satanMoji`、`u_utanMoji`、左右の指定位置文字取得helperを確認し、`0x0247`〜`0x024B`を実装・登録した。
- 文字数はlengthを2で割った整数、先頭・末尾文字はUCS-2LEの2byte、位置指定取得は1-based positionを左右から数えて2byte単位で選ぶ。position 0、範囲外、lengthが2byte未満の場合は0を返す。
- ASCIIとUCS-2文字の混在、左右position、0・範囲外position、空または1byte文字列を期待値照合した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 161 |
| 実装済未検証 | 137 |
| 実装済検証済 | 445 |
| 合計 | 743 |
| C#登録数 | 582 |
| 正規表に対する未登録数 | 161 |

### 検証

- `dotnet build --no-restore --nologo -m:1 tests\McodeLoaderTests.csproj` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **109/109成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録582件、未登録161件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x024C`〜`0x024D`のUnicode文字数指定切出しを実装する。未実装残は161件。

## 区切り4-35: Unicode文字数指定の左右切出し

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_toridasi` と `u_migiToridasi` のスタック契約を確認し、`0x024C`〜`0x024D`を実装・登録した。入力のaddress/lengthとquad要求文字数から、Svar参照を更新せず、切出した領域のaddress/byte lengthを返す。
- 要求文字数×2をlengthでclampし、lengthが奇数のケースもC側helperのbyte-count契約に合わせて検証した。
- 左右切出し、0文字、過大要求、奇数byte lengthを期待値照合した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 159 |
| 実装済未検証 | 137 |
| 実装済検証済 | 447 |
| 合計 | 743 |
| C#登録数 | 584 |
| 正規表に対する未登録数 | 159 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **110/110成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録584件、未登録159件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x024E`以降のUnicode検索opcodeを正規C実装と照合して進める。未実装残は159件。

## 区切り4-36: Unicode文字・文字列検索

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_itiMojiKensaku` と `u_kensaku_0` の契約を確認し、`0x024E`〜`0x024F`を実装・登録した。
- 文字検索はUCS-2LE code unitの1-based位置を返す。文字列検索はexact matchの開始位置を1-basedで返し、成功時は既存の残り文字列opcodeが使うsuffix address/lengthも更新する。空key、長いkey、未一致は0を返す。
- 混在したASCII/UCS-2文字列の検索位置、未一致、空key、検索成功後の残り文字列を期待値照合した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 157 |
| 実装済未検証 | 137 |
| 実装済検証済 | 449 |
| 合計 | 743 |
| C#登録数 | 586 |
| 正規表に対する未登録数 | 157 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **111/111成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録586件、未登録157件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0250`以降のUnicode Svar文字操作を正規C実装の契約に沿って進める。未実装残は157件。

## 区切り4-37: Unicode Svar操作

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `2kerU.c` の `u_S_*`命令群を照合し、`0x0250`〜`0x0260`の17 opcodeを実装・登録した。Svar descriptorを直接更新する左右一文字削除・切出し、範囲切出し・区切り・削除、先頭末尾／位置指定文字取得、非破壊の文字数指定範囲取得、文字・文字列検索に対応した。
- Svar descriptorのlength/address、返却quadとaddress-length stack pair、検索後のsuffix参照を全opcodeで検証した。
- `0x0257`は既存`USakujyo`の名称衝突を避けるC側名対応wrapperに分け、C/C#名監査でも不一致がないことを確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 140 |
| 実装済未検証 | 137 |
| 実装済検証済 | 466 |
| 合計 | 743 |
| C#登録数 | 603 |
| 正規表に対する未登録数 | 140 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **112/112成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録603件、未登録140件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0262`以降の環境・時刻・メモリ・ファイル操作opcodeを正規C実装と照合して進める。未実装残は140件。

## 区切り4-38: 環境変数検索

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `3ker.c` の `kankyoHensuNoKensaku_C`を確認し、`0x0262`を実装・登録した。Shift-JISのNUL終端keyを読み、値をcode領域にNUL終端Shift-JISで格納してaddressと成功flagを返す。未設定keyはC契約に合わせて空の2つのquadを返す。
- code/data/stack各memory regionをNULまで読み、領域境界を越えた場合は既存memory accessの明示的な例外に任せる。
- 成功時の値bytesとstack順、未設定時のゼロ結果をテスト。テスト後にプロセス環境を元の値へ復元した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 139 |
| 実装済未検証 | 137 |
| 実装済検証済 | 467 |
| 合計 | 743 |
| C#登録数 | 604 |
| 正規表に対する未登録数 | 139 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **113/113成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録604件、未登録139件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0265`〜`0x026C`のsignal/time opcodeをC契約と照合して進める。未実装残は139件。

## 区切り4-39: 制御信号・時刻関数

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `3ker.c` のsignal/time関数と `osdefine.def` の `FTIME_SUPPORTED` 設定を確認し、`0x0265`〜`0x0267`・`0x0269`〜`0x026C`の7 opcodeを実装・登録した。既存の `0x0268` も含め、8 opcodeすべてを命令単位テストで確認した。
- Ctrl+C / Ctrl+Break の抑止設定、受信フラグの一度だけの返却とreset、Ctrl+C通常動作の有効化を追加した。
- `c_time_or_ftime` のquery/time/ftime各mode、`c_localtime` の年月日時分秒・曜日・DST情報、`c_ctime` のローカル時刻文字列を実装した。ftime対応は正規ビルド設定に合わせ、query modeで対応flagを返す。
- 信号フラグと、時刻値・ミリ秒・localtimeの各quad結果・ctimeの書式／文字列長を確認するテストを2件追加した。合計テスト数は113件から115件になった。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 132 |
| 実装済未検証 | 136 |
| 実装済検証済 | 475 |
| 合計 | 743 |
| C#登録数 | 611 |
| 正規表に対する未登録数 | 132 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **115/115成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録611件、未登録132件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x026E`以降のconsole入力・メモリ・ファイル操作opcodeを正規C実装と照合して進める。未実装残は132件。

## 区切り4-40: 動的メモリ確保・解放

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `3ker.c` の `c_malloc` / `c_free` 契約に合わせて、`0x026F`・`0x0270`を実装・登録した。サイズ不正または確保失敗時はNULLを返し、NULLポインターの解放はno-opとする。
- 32bit M-codeアドレスとして扱える仮想heapを [MCodePointer.cs](../MCodePointer.cs) に追加した。割当て領域はM-code本体とは分離し、解放済み領域を再利用する。領域外・解放済みアドレスの読み書きは拒否し、M-code再ロード時にheap状態を初期化する。
- テストで同時確保の非重複、確保領域の読み書き、free後のアクセス拒否、領域再利用、NULL解放、表現不能サイズ、再ロード時の初期化を確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 130 |
| 実装済未検証 | 136 |
| 実装済検証済 | 477 |
| 合計 | 743 |
| C#登録数 | 613 |
| 正規表に対する未登録数 | 130 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **116/116成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録613件、未登録130件。名称不一致、重複番号、C#側だけの登録なし。
- `dotnet build --no-restore --nologo` — 警告0、エラー0。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

未実装 `0x026E` の標準入力と `0x0271`以降のカレントディレクトリ・errno・ファイル操作を、引き続き正規C契約と照合して進める。未実装残は130件。

## 区切り4-41: 標準入力

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `3ker.c` の `itigyo_nyuryoku_0` (`read(0, buffaddr, bufflength)`) に沿って `0x026E` を実装・登録した。標準入力から要求byte数までを一度読み、実際に読めた分だけ指定メモリへ書き込んで読取byte数をquadで返す。
- バッファはM-code、data、stackいずれの領域にも対応する既存のmemory helper経由で書き込み、要求長がC `int`で表せない場合は `-1` を返す。
- MemoryStreamを入力とする個別テストで、短いreadの返却数、未読領域の保全、範囲外長の `-1` 結果を確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 129 |
| 実装済未検証 | 136 |
| 実装済検証済 | 478 |
| 合計 | 743 |
| C#登録数 | 614 |
| 正規表に対する未登録数 | 129 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **117/117成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録614件、未登録129件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0271`以降のカレントディレクトリ・errno・ファイル操作opcodeを正規C契約と照合して進める。未実装残は129件。

## 区切り4-42: カレントディレクトリと基本errno

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `3ker.c` の `c_getcwd` 契約 `(address, length → length, errno)` に沿って `0x0271` を登録した。Shift-JISパスとNUL終端を書き込み、バッファ不足時は `ERANGE` (34) を返す。
- `c_chdir` (`0x0272`) はASCIZパスを読み取ってプロセスのカレントディレクトリを変更し、失敗時に対応errnoを返す。`c_errno` (`0x0273`) は直近の失敗errnoを保持して返す。
- C定数命令 `c_ENOENT` (`0x0275`) と `c_ENOSPC` (`0x0276`) をそれぞれ2・28として実装した。
- 一時ディレクトリへの移動、存在しないパス、getcwdのバッファ不足、errnoの保持、文字列終端を個別テストした。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 124 |
| 実装済未検証 | 136 |
| 実装済検証済 | 483 |
| 合計 | 743 |
| C#登録数 | 619 |
| 正規表に対する未登録数 | 124 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **118/118成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録619件、未登録124件。名称不一致、重複番号、C#側だけの登録なし。

### 次の作業

`0x0274`と`0x0277`〜`0x0279`のstrerror・errno定数を実装し、続いて`0x027A`以降のファイル操作を進める。未実装残は124件。

## 区切り4-43: strerrorとerrno定数

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `4ker.c` の `c_strerror` (`0x0274`) に合わせ、引数のerrnoをnative C runtimeの`strerror`へ渡し、返却文字列をShift-JISのNUL終端データとしてM-code領域に保持し、quadポインターを返す。
- `c_ENOMEM` (`0x0277`)、`c_EINTR` (`0x0278`)、`c_ENAMETOOLONG` (`0x0279`) をPOSIX errno値12・4・36で登録した。
- 個別テストで `strerror(2)` の非空NUL終端文字列と、errno定数の返却値を確認した。`strerror`の文言自体はOSのC runtimeに依存する。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 120 |
| 実装済未検証 | 136 |
| 実装済検証済 | 487 |
| 合計 | 743 |
| C#登録数 | 623 |
| 正規表に対する未登録数 | 120 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **119/119成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録623件、未登録120件。名称不一致、重複番号、C#側だけの登録なし。

### 次の作業

`0x027A`〜`0x028E`のcreate/open/close/seek/read/writeとfilesystem metadata/directory操作を、正規 `4ker.c` のハンドル・フラグ・エラー契約に沿って機能群ごとに実装する。未実装残は120件。

## 区切り4-44: ファイルの作成・open・seek・read/write

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `4ker.c` のopenモードに合わせ、`0x027A`〜`0x027D`を`FileStream`のCreate / CreateNew / read-only Open / read-write Openとして実装した。ファイルdescriptorは3以上の整数で管理する。
- `0x027E`のclose、`0x027F`のseek、`0x0280`〜`0x0282`のSEEK_SET/CUR/END定数、`0x0283`のread、`0x0284`のwriteを実装した。read/writeはC契約どおり1ワードのbuffer address/byte countとquad descriptorを消費し、byte countとerrnoをquadで返す。
- `read`は実読取byte数だけをメモリに書き、`write`はraw bytesを転送する。標準descriptor 0/1/2はそれぞれ標準入出力ストリームへ接続し、通常ファイルはdispatcher終了時に解放する。
- 個別テストでcreate・create_newの重複拒否・open・open_for_write、読み書き、SET/CUR/END seek、無効origin、read-only descriptorへのwrite拒否、closeを確認した。ファイル転送長は.NET配列上限の`int.MaxValue`を超える場合にEINVALを返す。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 109 |
| 実装済未検証 | 136 |
| 実装済検証済 | 498 |
| 合計 | 743 |
| C#登録数 | 634 |
| 正規表に対する未登録数 | 109 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **120/120成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録634件、未登録109件。名称不一致、重複番号、C#側だけの登録なし。

### 次の作業

`0x0285`〜`0x028E`のmode定数、fstat/stat、utime、unlink/rename、mkdir/rmdirを正規 `4ker.c` と照合する。未実装残は109件。

## 区切り4-45: ファイル情報・時刻・ディレクトリ操作

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `4ker.c` の契約に沿って、`0x0285`〜`0x0287`のファイル種別定数、`0x0288`のdescriptor metadata (`fstat`)、`0x0289`のpath metadata (`stat`)、`0x028A`のtimestamp更新 (`utime`)、`0x028B`〜`0x028E`のunlink/rename/mkdir/rmdirを登録・実装した。
- `stat`/`fstat`はaccess time、modify time、size、modeとerrnoをquadで返す。ファイル・ディレクトリの種別をmodeへ反映し、`utime`はUnix秒を使ってaccess/modify timestampを設定する。
- 個別テストでmode定数、既存ファイルのstat、open descriptorのfstat、timestamp更新の再読取、rename/unlinkとENOENT、mkdir/stat/rmdirおよびEEXIST/ENOENTを確認した。テスト中のutime後stat結果読取りでmetadata fieldを一つ余分にpopしていた箇所を修正した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 99 |
| 実装済未検証 | 136 |
| 実装済検証済 | 508 |
| 合計 | 743 |
| C#登録数 | 644 |
| 正規表に対する未登録数 | 99 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **121/121成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録644件、未登録99件。名称不一致、重複番号、C#側だけの登録なし。

### 次の作業

`0x028F`〜`0x0295`のprocess spawn・UTC time conversion・directory enumerationを、正規 `4ker.c` の呼出しと戻り値・resource lifecycle契約に沿って調査する。未実装残は99件。

## 区切り4-46: Windows process spawn

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `4ker.c` の `(progname, argv, waitflag, usePATH, overlay → status, errno)` 契約に沿い、`0x028F`を登録した。WindowsではUCRTの`_wspawnv`/`_wspawnvp`を呼び、待機・PATH検索・overlayの各modeをCRTへ渡す。
- argvポインター配列とShift-JIS文字列を読み取り、UTF-16でUCRTへマーシャリングする。失敗時はUCRTのerrnoを取得して、status 0とerrnoをquadで返す。Windows以外では黙って代替せず、明示的に`PlatformNotSupportedException`を送出する。
- 個別テストでwait modeの子プロセス終了status、PATH検索、存在しない実行ファイルのENOENT、Windows以外での明示的な非対応を確認した。overlayは現在プロセスを置き換えるため、テストからは実行していない。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 98 |
| 実装済未検証 | 136 |
| 実装済検証済 | 509 |
| 合計 | 743 |
| C#登録数 | 645 |
| 正規表に対する未登録数 | 98 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **122/122成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録645件、未登録98件。名称不一致、重複番号、C#側だけの登録なし。

### 次の作業

`0x0290`〜`0x0292`のUTC変換・local mktime・asctimeを、正規 `mktime.c` の内部時刻状態とスタック契約に沿って実装する。未実装残は98件。

## 区切り4-47: UTC/local時刻変換

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `mktime.c` の契約に合わせ、`0x0290` `c_gmtime`は32-bit Unix秒からUTCの年・月・日・曜日・時・分・秒を返す。`0x0291` `c_mktime`は7つのquad入力を消費し、年月日時分秒を正規化した値とUnix秒を返す。
- `c_mktime`が更新するstatic `unitime` stateを保持し、`0x0292` `c_asctime`はそこからC形式の英語曜日/月名・空白埋め日・改行・NUL終端文字列を返す。`mktime`はホストの`.NET TimeZoneInfo.Local`を使用する。
- 個別テストでepochのUTC変換、leap dayのlocal mktime、戻りstack順、asctimeのNUL終端と書式、範囲外のmonth/day/hour/minute/secondの正規化を確認した。DSTの曖昧時刻に対するC runtimeの`tm_isdst`指定との完全一致は未検証。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 95 |
| 実装済未検証 | 136 |
| 実装済検証済 | 512 |
| 合計 | 743 |
| C#登録数 | 648 |
| 正規表に対する未登録数 | 95 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **122/122成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録648件、未登録95件。名称不一致、重複番号、C#側だけの登録なし。

### 次の作業

`0x0293`〜`0x0295`のdirectory enumeration size/first-next/closeを、正規 `ms_c.c` および`t_mindstamps`のmemory layout・error/resource lifecycle契約に沿って実装する。未実装残は95件。

## 区切り4-48: ディレクトリ列挙

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規 `ms_c.c` の32-bit `_finddata_t`/`t_mindstamps` layoutに合わせ、`0x0293`のfind-data buffer size (280 bytes)、`0x0294`のwildcard first/next列挙、`0x0295`のcloseを実装した。
- `c_finddir`は`mind_atime`/`mind_mtime`/`mind_fsize`/`mind_fmode`を更新し、caller提供のfind-data bufferへattributes・creation/access/write time・size・Shift-JIS nameを書き込む。返すname pointerはそのbuffer内のname fieldを指す。列挙器は`closedir`またはdispatcher終了時に破棄する。
- 個別テストでbuffer size/layout、wildcard first/nextの2件列挙、name pointerと値、file metadata、mark fieldの保持、列挙終端のENOENT、close後のEBADFを確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 92 |
| 実装済未検証 | 136 |
| 実装済検証済 | 515 |
| 合計 | 743 |
| C#登録数 | 651 |
| 正規表に対する未登録数 | 92 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **123/123成功**。全fixtureとC kernel比較を含む。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録651件、未登録92件。名称不一致、重複番号、C#側だけの登録なし。

### 次の作業

`0x0299` `c_chmod`を正規 `4ker.c` と照合し、パス・mode引数と戻りerrnoを実装する。未実装残は92件。

## 区切り4-49: CPU clock・sleep

状態: **実装・個別期待値テスト完了。全体回帰は一部fixture timeout**

### 実施内容

- 正規`dosdep.c`の`c_CLOCKS_PER_SEC`・`c_clock`・`c_sleep`を確認し、`0x029A`〜`0x029C`を登録した。Windows CRT契約に合わせ、clock frequencyは1000 ticks/second、clock値はプロセスCPU時間のmillisecond値、sleepはquad millisecond入力を消費して待機する。
- `Sleep(DWORD)`の32-bit unsigned範囲を保つため、`Thread.Sleep`へ`int.MaxValue`以下の区間に分割して渡す。0msは`Sleep(0)`相当としてthread yieldを行う。
- 個別テストで1000 ticks/second、CPU clockの単調性、20ms sleepの下限時間、引数スタック消費を確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 89 |
| 実装済未検証 | 136 |
| 実装済検証済 | 518 |
| 合計 | 743 |
| C#登録数 | 654 |
| 正規表に対する未登録数 | 89 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **123/124成功**。追加したclock/sleep個別テストは成功。`insertsort` fixtureが30秒でtimeoutし、残りのテストとC kernel比較は成功した。以前も同fixtureの一過性timeout後に再実行成功した履歴があり、全体回帰は再実行待ち。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — 成功。C表743件、C#登録654件、未登録89件。名称不一致、重複番号、C#側だけの登録なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x0299` `c_chmod`を正規`chmod.c`とWindows UCRTのmode／errno契約に照合して実装する。未実装残は89件。

## 区切り4-50: Windows UCRT chmod

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規`chmod.c`の`(filename, mode -> errno)`契約を確認し、`0x0299`をWindows UCRT `_wchmod`に接続した。ファイル名はM-code中のShift-JIS ASCIZから.NET文字列へ変換してUTF-16で渡し、失敗時はUCRTの`errno`を返す。
- Windows以外では代替処理を成功扱いせず、`PlatformNotSupportedException`で明示する。
- 個別テストでUCRTの`_S_IREAD` (`0x100`) と`_S_IWRITE` (`0x80`)の組合せ、readonly属性の設定／解除、存在しないファイルの`ENOENT`を確認した。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 88 |
| 実装済未検証 | 136 |
| 実装済検証済 | 519 |
| 合計 | 743 |
| C#登録数 | 655 |
| 正規表に対する未登録数 | 88 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — `TestChmod`成功。全体は125/126で、同時編集下で後から追加されたterminal opcodeテストがNullReferenceとなったため、この全体結果は確定扱いせずクリーンビルド後に再実行する。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — chmod追加時点ではC#登録655件、未登録88件、名称不一致・重複・余分な登録なし。
- `dotnet build --no-restore --nologo` — 後続区切りの変更を含む現ソースで警告0・エラー0。

### 次の作業

Windows定数、registry lookup、浮動小数点剰余、正規表末尾の予約dummyを実装・テストする。chmod反映後の未実装残は88件。

## 区切り4-51: Windows定数・famari・予約dummy

状態: **実装済未検証。クリーンビルド成功、opcode期待値テスト待ち**

### 実施内容

- `0x02A2`、`0x02D0`〜`0x02D5`、`0x02E6`〜`0x02ED`に、正規Win32定数の`STILL_ACTIVE`、process creation flags、wait codes、HKEY root値を登録した。
- `0x02EF famari`はC `fmod`と同じ符号規則のdouble remainderを計算する。
- 正規`other.c`で空関数と確認できる`0x02F0`〜`0x02F6`は番号ごとに明示的なno-opとして登録した。

### 検証と分類

現ソースは`dotnet build --no-restore --nologo`で警告0・エラー0。登録表照合でも743番号中679登録、未登録64、重複・名称不一致・C#側だけの登録なし。追加した15定数、`famari`、7予約dummyの個別期待値テストは同時編集下の先行実行でNullReferenceとなったため未検証のまま据え置く。

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 65 |
| 実装済未検証 | 159 |
| 実装済検証済 | 519 |
| 合計 | 743 |
| C#登録数 | 678 |
| 正規表に対する未登録数 | 65 |

### 次の作業

`0x02EE c_get_registry_value`を正規`regquery.c`と`regquery_lib.c`の1024-byte buffer・ASCIZ結果契約で実装し、Windows定数/末尾opcodeテストと併せて検証する。区切り4-50以降の正規表未登録数は88件。

## 区切り4-52: registry value lookup

状態: **実装済未検証。クリーンビルド成功、個別テスト待ち**

### 実施内容

- `0x02EE c_get_registry_value`を`Microsoft.Win32.RegistryKey`で実装し、四つのHKEY root pseudo-handleを対応するregistry hiveへ解決する。subkey/value nameはShift-JIS ASCIZとして読み込む。
- 正規`regquery_lib.c`に合わせて1024-byte bufferを上限とし、REG_SZ/string・multi-string・binary・数値値をnative bytesへ写して最初のNULまでをMindStringとして返す。未存在key/valueはC版同様、空MindStringを返す。Windows以外は明示的に非対応とする。
- 現ソース全体はビルド成功。個別テストではHKCUに一時keyを作り、REG_SZ、NUL入りbinary、未存在valueを確認するが、まだテスト実行前である。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 64 |
| 実装済未検証 | 160 |
| 実装済検証済 | 519 |
| 合計 | 743 |
| C#登録数 | 679 |
| 正規表に対する未登録数 | 64 |

### 次の作業

クリーンなソース状態で全テストを実行し、区切り4-51/52の個別テストを確認する。その後、`0x029D`〜`0x02A1`のpipe/descriptor/process wait群を進める。

## 区切り4-53: process ID・wait

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規`dosdep.c`と`cwait.c`を確認し、`0x02A0 get_process_id`は現在のプロセスIDを返し、`0x02A1 c_wait`はWindows UCRT `_cwait`で指定した子プロセスを待機する実処理を追加した。
- `c_wait`は入力PIDを消費し、成功時に終了コード下位16bit・PID・errno 0を、失敗時にC版どおりdummy値とENOMEMを返す。Windows以外では明示的に`PlatformNotSupportedException`を返す。
- `0x02A3 c_procstatus_2`はCreateProcessが返すprocess handleとの対応表が必要なため、この区切りでは未登録のまま残し、後続のCreateProcess実装と合わせる。
- Windows上でprocess IDと非同期`c_spawn`後の`c_wait`による終了コード・PIDを確認するテストを追加した。Windows以外の非対応動作も検査する。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 62 |
| 実装済未検証 | 160 |
| 実装済検証済 | 521 |
| 合計 | 743 |
| C#登録数 | 681 |
| 正規表に対する未登録数 | 62 |

`0x02A0`と`0x02A1`を実装済検証済へ移した。その他の分類は維持した。

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj` — **128/128成功**。process ID、Windows async spawn/waitの戻り値とスタック順を確認し、全fixtureも成功した。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — C表743件、C#登録681件、未登録62件。番号重複、C#側だけの登録、名称不一致なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

区切り4-54で`0x029D`〜`0x029F`のpipe・descriptor複製を完了した。次は`0x02A4`〜`0x02B5`のWinsock群を進め、その後`0x02A3`を`0x02D6 c_CreateProcess`のhandle表現と合わせて実装する。

## 区切り4-54: anonymous pipe・descriptor複製

状態: **実装・個別期待値テスト完了**

### 実施内容

- 正規`dosdep.c`の契約に基づき、`0x029D openPipes`はWin32 `CreatePipe`でread/write両端を作成し、buffer sizeとinheritance flagを反映する。read/write streamをruntime descriptorへ割り当て、エラー時はerrnoを返す。Windows以外では明示的に非対応とする。
- `0x029E dup_fd`と`0x029F dup_fd2`を実装した。open file/pipe descriptorは同じstreamを参照し、descriptorごとの参照数でclose後も他の複製を有効に保つ。標準descriptor複製、dup2での置換、最小利用可能番号の割当ても扱う。不正descriptorはEBADFを返す。
- CRTの`write`相当に合わせ、transfer書込みは完了時にstreamをflushする。seek不可のpipeではESPIPEを返す。
- Windowsテストでpipeのread/write、dupによる共有byte stream、dup2、close後の不正descriptorを確認した。非Windowsではpipeの非対応通知を検査する。

### 分類の更新

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 59 |
| 実装済未検証 | 160 |
| 実装済検証済 | 524 |
| 合計 | 743 |
| C#登録数 | 684 |
| 正規表に対する未登録数 | 59 |

`0x029D`〜`0x029F`の3件を実装済検証済へ移した。

### 検証

- `dotnet build --no-restore --nologo -p:UseSharedCompilation=false` — 成功。警告0、エラー0。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj -p:UseSharedCompilation=false` — **129/129成功**。全5 fixtureを含む。初回はpipe readがstream write flush待ちで停止したため、Cのwrite動作に合わせてflushし、全体テストを再実行して成功を確認した。
- `node tools\compare-c-function-table.js C:\pmind\kernel\c_words.tbl CsFunctions.cs` — C表743件、C#登録684件、未登録59件。番号重複、C#側だけの登録、名称不一致なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

`0x02A4`〜`0x02B5`のWinsock初期化、socket handle、FD_SET/select、送受信を正規`dosdep.c`の32-bit `fd_set`とネットワークbyte orderに合わせて実装する。以後はDLL/API、extended file I/Oと同期・process handle群へ進む。

## 区切り4-55: Winsock・ソケット通信

状態: **実装・限定的な期待値テスト完了**

- `0x02A4`〜`0x02B5`の18命令について、Winsock初期化、IPv4名前解決、TCP/UDP、受理、送受信、shutdown、32-bit `fd_set`、selectを実装した。64-bit .NET環境ではsocketを32-bit仮想handleで管理し、dispatcher終了時に解放する。
- `Socket.Select`の戻り値と名前空間のコンパイルエラーを修正し、`FD_ZERO`は正規マクロ同様countのみ変更する。
- Windows上でTCP loopback、UDP送受信と送信元、fd_set、select、shutdown、closeを確認した。非WindowsではWinsock初期化が非対応を明示する。
- 制約: 仮想socket handleはネイティブAPIに直接渡せない。selectの有限タイムアウトは.NET APIのマイクロ秒int範囲に制限され、すべての失敗分岐や非同期接続の互換性は未検証。

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 41 |
| 実装済未検証 | 160 |
| 実装済検証済 | 542 |
| 合計 | 743 |
| C#登録数 | 702 |
| 正規表に対する未登録数 | 41 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj -p:UseSharedCompilation=false` — **130/130成功**。5 fixtureを含む。
- 正規C表との登録照合: 743件中702件登録、未登録41件。番号重複・名称不一致なし。

### 次の作業

DLL/APIとextended file I/O、process・同期handleの相互運用を正規C版と照合しながら進める。

## 区切り4-56: Windowsエラー文字列

状態: **実装・個別期待値テスト完了**

- `0x02C5 c_getErrorStringEx`は正規C版と同じ`FormatMessageA`でシステムエラー文字列を取得し、終端NULを含む仮想heap上のASCIZ文字列として返す。取得失敗時はNULLを返す。
- `0x02C6 c_freeErrorStringEx`は返却文字列の仮想heapを解放する。非Windowsでは両命令とも非対応を明示する。
- Windows上で既知エラーの非空ASCIZ、解放後の無効化、未知番号のNULL、NULL解放を確認した。

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 39 |
| 実装済未検証 | 160 |
| 実装済検証済 | 544 |
| 合計 | 743 |
| C#登録数 | 704 |
| 正規表に対する未登録数 | 39 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj -p:UseSharedCompilation=false` — **131/131成功**。5 fixtureを含む。
- 正規C表との登録照合: 743件中704件登録、未登録39件。番号重複・名称不一致なし。
- `git -c core.whitespace=cr-at-eol diff --check` — 成功。

### 次の作業

残るDLL/API、extended file I/O、process・同期handleを、相互運用と所有権を含めて実装する。

## 区切り4-57: Windows handleと拡張I/O

状態: **実装・個別期待値テスト完了**

- `0x02C7`〜`0x02CC`、`0x02CF`、`0x02D7`を実装し、Windows handleを32-bit仮想番号と対応付けた。pipeとfileのReadFile/WriteFile、固定長、2-byte長さ付きblock、CloseHandleを扱う。
- anonymous pipeは通常securityに加え、低securityモードのNULL DACLとhandle継承に対応する。残存handleはdispatcher終了時に解放する。
- Windows上でpipe/file転送、blockサイズ超過、EOF、無効handle、通常・低securityのpipeを検証した。未対応OSでは明示的に例外とする。
- 仮想handleはネイティブAPIへ直接渡せない。block読取り失敗時のC側未初期化長さは0として扱う。

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 31 |
| 実装済未検証 | 160 |
| 実装済検証済 | 552 |
| 合計 | 743 |
| C#登録数 | 712 |
| 正規表に対する未登録数 | 31 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj -p:UseSharedCompilation=false` — **132/132成功**。5 fixtureを含む。
- 正規C表との登録照合: 743件中712件登録、未登録31件。番号重複・名称不一致なし。

### 次の作業

既存handle表を利用してprocess、同期オブジェクトと共有メモリの契約を実装する。

## 区切り4-58: Windows process handle

状態: **実装・個別期待値テスト完了**

- `0x02D6 c_CreateProcess`はANSIコマンドライン、creation flags、security属性、handle継承をWindows APIに渡し、process handle・PID・errorを返す。不要なthread handleは閉じる。
- `0x02A3 c_procstatus_2`は同じ仮想handle表から実handleを解決し、終了コードまたはWindowsエラーを返す。正規Cソースの失敗分岐にある`GetLastError`関数ポインター返却は、意図されたエラー番号返却に補正した。
- Windows上で子プロセスの終了コード、未存在プログラム、close後の無効handleを確認した。非Windowsでは非対応を明示する。

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 29 |
| 実装済未検証 | 160 |
| 実装済検証済 | 554 |
| 合計 | 743 |
| C#登録数 | 714 |
| 正規表に対する未登録数 | 29 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj -p:UseSharedCompilation=false` — **133/133成功**。5 fixtureを含む。
- 正規C表との登録照合: 743件中714件登録、未登録29件。番号重複・名称不一致なし。

### 次の作業

同じhandle表を使うevent/mutex/waitと共有メモリ、DLL/API命令を進める。

## 区切り4-59: event・mutex・wait

状態: **実装・個別期待値テスト完了**

- `0x02DC`〜`0x02E5`の10命令をWindows APIで実装し、共通の仮想handle表とCloseHandleを利用する。eventはauto-reset、mutexは初期所有、重複作成とforce作成は正規版の戻り契約に従う。
- 単一・最大5件の複数待機について通知番号、timeout、放棄、Windowsエラーを変換する。不正個数は明示的にエラーとし、6件以上は入力を消費してERROR_TOO_MANY_MUXWAITERSを返す。
- Windows上で名前付きevent/mutexの作成・重複・open、通知・自動reset、所有権解放、待機index、個数超過と無効handleを確認した。非Windowsでは非対応を明示する。

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 19 |
| 実装済未検証 | 160 |
| 実装済検証済 | 564 |
| 合計 | 743 |
| C#登録数 | 724 |
| 正規表に対する未登録数 | 19 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj -p:UseSharedCompilation=false` — **134/134成功**。初回はテスト用スタック容量不足だったため拡張し再実行した。5 fixtureを含む。
- 正規C表との登録照合: 743件中724件登録、未登録19件。番号重複・名称不一致なし。

### 次の作業

共有メモリ、DLL/API、コンソール入力検査を実装する。共有メモリは仮想アドレス経由でも他プロセスとの即時共有を維持する必要がある。

## 区切り4-60: console入力検査

状態: **実装済未検証**

- `0x02C4 c_isCRTyped`にWindows `PeekConsoleInputA`を追加した。先頭160件のkey-downを数え、Enterがあれば-1を返す。入力は消費しない。
- key-down、key-up、他イベント、Enter、空配列の集計を合成recordで確認した。共有環境のconsole入力に干渉しないよう、実console上の入力取得は未検証であり、検証済みには分類しない。取得失敗・非Windowsは明示的に例外とする。

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 18 |
| 実装済未検証 | 161 |
| 実装済検証済 | 564 |
| 合計 | 743 |
| C#登録数 | 725 |
| 正規表に対する未登録数 | 18 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj -p:UseSharedCompilation=false` — **135/135成功**。console record集計と5 fixtureを含む。
- 正規C表との登録照合: 743件中725件登録、未登録18件。番号重複・名称不一致なし。

### 次の作業

共有メモリとDLL/APIの仮想アドレス・handle・ネイティブポインター間の相互運用を進める。

## 区切り4-61: Windows file mapping

状態: **実装・限定的な期待値テスト完了**

- `0x02D8`〜`0x02DB`のmapping作成・open・map・unmapを実装した。共通handle表と仮想heapアドレスにnative viewを対応付け、読み書きをコピーではなく共有領域に直接反映する。
- Windows上でファイル-backed mapping、名前の重複、別handleから開いた二つのviewの即時共有、clear、handle close後のview有効性、unmap後のアクセス拒否とファイル反映を確認した。別プロセスとの共有は未検証。
- viewは仮想heapの空きアドレスに収まる必要があり、`VirtualQuery`のページ単位の領域長で境界を管理する。非Windowsでは非対応を明示する。

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 14 |
| 実装済未検証 | 161 |
| 実装済検証済 | 568 |
| 合計 | 743 |
| C#登録数 | 729 |
| 正規表に対する未登録数 | 14 |

### 検証

- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj -p:UseSharedCompilation=false` — **136/136成功**。初回のコンパイル時のローカル名重複を修正後に再実行した。5 fixtureを含む。
- 正規C表との登録照合: 743件中729件登録、未登録14件。番号重複・名称不一致なし。

### 次の作業

残るDLL読み込みとAPI呼出しについて、モジュール寿命・関数アドレスと仮想ポインターの変換を整備する。

## 区切り4-62: Windows DLL読み込み

- `0x02B6`〜`0x02B9`のDLL読み込み・関数取得・解放を登録し、仮想IDによるモジュールと関数の寿命管理を追加した。
- Windows上でロード、関数取得、失敗時、複数参照と解放の期待値テストが成功した。`c_load_module`の暗黙の参照はdispatcher終了時に解放し、同じモジュールの最後の参照が解放されると関数IDを無効化する。
- `dotnet run --no-restore --project tests\McodeLoaderTests.csproj -p:UseSharedCompilation=false` — ID登録失敗時の資源解放変更後の再実行も **137/137成功**、5 fixtureを含む。ID枯渇時の解放経路自体は未実行。
- 正規C表との登録照合は743件中733件登録、未登録10件（`0x02BA`〜`0x02C3`）、番号重複・名称不一致なし。対象4命令を限定的な期待値テストに基づき検証済みに分類した。
- 関数IDはネイティブアドレスではなくdispatcher内の仮想IDであり、未実装のAPI呼出し命令から使用するには変換が必要。非Windowsでは明示的に非対応とする。

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 10 |
| 実装済未検証 | 161 |
| 実装済検証済 | 572 |
| 合計 | 743 |
| C#登録数 | 733 |
| 正規表に対する未登録数 | 10 |

### 残る課題

`0x02BA`〜`0x02C3`は任意のWindows API呼出し。C版は32ビットの実アドレスを整数と同じスタック形式で渡すが、C#版は仮想アドレス・仮想ハンドルを使用し、型やバッファ長を引数から一意に判別できない。64ビット環境で単純にネイティブポインターに変換するとアクセス違反や誤った書込みを招くため、未実装のままとし、成功形スタブや根拠のない推測変換は行わない。

## 区切り4-63: 型付きWindows API呼出し

- 64ビット対応を優先し、定義されていないAPIを明示的に拒否する方針を選択した。`0x02BA`〜`0x02BC`について、既知のkernel32関数だけに型情報を与え、引数なしの整数API、ASCIZ入力、長さ付き出力バッファを扱う実装を追加した。
- `GetWindowsDirectoryA`、`GetSystemDirectoryA`は正規ソースの実利用例であり、仮想アドレスを長さ付きバッファとしてコピー・書き戻す。関数名だけでなく実際のkernel32モジュールも照合する。その他のAPIと引数個数の不一致は明示的に拒否する。
- Windows上の個別期待値テストで、process ID、ディレクトリ取得、バッファ不足時の範囲、ファイル属性、未知の関数・引数個数の不一致・解放済み関数の拒否を確認した。全回帰は **138/138成功**、5 fixtureを含む。
- 正規C表照合は736件登録、未登録7件（`0x02BD`〜`0x02C3`）、番号重複・名称不一致なし。`0x02BA`〜`0x02BC`は上記の限定された型付きAPIを実装・検証したが、任意のDLL関数の互換性を意味しない。

| 項目 | 更新後 |
| --- | ---: |
| 未実装 | 7 |
| 実装済未検証 | 161 |
| 実装済検証済 | 575 |
| 合計 | 743 |
| C#登録数 | 736 |

## 区切り4-64: 型付きAPIの引数3・4個

- `c_API3`に`MulDiv`と`GetEnvironmentVariableA`、`c_API4`に`GetTempFileNameA`の型定義を追加した。符号付き整数、ASCIZ入力、長さ付き出力と固定長出力をそれぞれ扱う。
- 負の整数演算、環境変数の取得、ファイルを作成しない一時ファイル名生成を確認し、回帰は **138/138成功**、5 fixtureを含む。未定義APIは引き続き明示的に拒否する。
- 正規C表照合は738件登録、未登録5件、重複・名称不一致なし。分類は未実装5・実装済未検証161・実装済検証済577、合計743。

## 区切り4-65: 型付きAPIの引数5〜9個

- 同期`ReadFile`、`MultiByteToWideChar`、`GetDateFormatEx`、`WideCharToMultiByte`、`LCMapStringEx`の型定義とスタック処理を追加した。
- 非同期読取り、変換の既定文字ポインター、照合APIの未対応オプションは明示的に拒否する。
- 正規C表との登録照合は743件すべて登録、未登録・番号重複・名称不一致は0件。登録だけでは実装・検証完了としない。
- 初回回帰は **137/138**。追加した高引数テストが共通fixtureの64バイトのデータスタックを超えたため、当該テストのスタックを256バイトに拡張した。再実行は **138/138成功**、5 fixtureを含む。
- 同期pipe読取りと読取バイト数、UTF-8/UTF-16相互変換、指定日付の書式化、大文字変換、未対応optionの拒否を確認した。限定された期待値に基づき5命令を検証済みに分類した。

型付き呼出しはWindowsの実際のkernel32モジュールから取得した次のexportだけを対象とする。その他のDLL・関数は取得できても呼出し時に拒否する。

| 引数 | 対象export |
| ---: | --- |
| 0 | `GetCurrentProcessId`, `GetCurrentThreadId`, `GetTickCount` |
| 1 | `GetFileAttributesA` |
| 2 | `GetWindowsDirectoryA`, `GetSystemDirectoryA` |
| 3 | `MulDiv`, `GetEnvironmentVariableA` |
| 4 | `GetTempFileNameA` |
| 5 | `ReadFile`（同期のみ、登録済み仮想handle） |
| 6 | `MultiByteToWideChar` |
| 7 | `GetDateFormatEx`（予約引数はNULL） |
| 8 | `WideCharToMultiByte`（既定文字・使用結果ポインターはNULL） |
| 9 | `LCMapStringEx`（大文字・小文字変換のみ、追加ポインターはNULL） |

### 最終集計と残る制約

| 項目 | 結果 |
| --- | ---: |
| 未実装 | 0 |
| 実装済未検証 | 161 |
| 実装済検証済 | 582 |
| 合計 | 743 |
| C#登録数 | 743 |
| 正規表に対する未登録・重複・名称不一致 | 0 |

この集計は選択された64ビット型付き方式の限定対応を含む。**任意のDLL関数を呼び出せるC版との完全互換は未達**であり、上記一覧にない関数は明示的に失敗する。非WindowsではWindows固有命令を非対応とする。実console入力、別プロセス間のmapping共有、DLL登録失敗時の資源解放経路などは未検証。全743命令のあらゆる入力・OSでの互換性を実証したものではない。
