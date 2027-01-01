# きふわらべ麻雀ベークライト / KifuwarabeMahjongBakelite

C# / .NET 10 の四人麻雀思考エンジンです。[OasisMahjong](https://github.com/muzudho/OasisMahjong) が卓と山を管理します。東一局・東風戦・半荘、各家25,000点持ち。採用役、鳴き、フリテンなどは対局室のREADMEを参照してください。Hand.Evaluate は末尾を和了牌として各分解を採点し、Table が親子の支払い・供託・流局の精算を管理します。Round が連荘・本場・供託・席順を管理します。

```powershell
dotnet run -c Release -- --self-test
dotnet run -c Release
```

## mahjong-gtp-v1

標準入出力を使い、UTF-8で１行１命令。成功は「= 」、エラーは「? 」で始まり空行で区切ります。name、version、known_command mahjong-gtp-v1、get_options、setoption RandomOnly true、setoption Seed 42、clear_board、quit に対応。Seed は同点時の選択用で -1 は自動です。配牌の乱数は別です。

genmove の後ろに１行のJSON（View、camelCase）を送ると、選んだ合法手（Move）をJSONで返します。seat は東南西北の順に0から3。hand は自分の手牌だけで自摸牌は末尾。open と rivers は全席の公開面子と河。doraIndicator は公開ドラ表示牌。remaining は残りツモ数。from は通常 -1、応答時は捨てた席で offered が対象牌。drew は自摸直後か。legal は卓が検証した自席の合法手です。動作例は次の通り。

```text
genmove {"seat":0,"hand":[0,1,2,4,5,6,10,11,12,23,24,25,29,29],"open":[[],[],[],[]],"rivers":[[],[],[],[]],"remaining":69,"from":-1,"offered":-1,"drew":true,"legal":[{"kind":"tsumo","tile":29},{"kind":"discard","tile":29}]}
= {"kind":"tsumo","tile":29}
```

牌は0〜8が一〜九萬、9〜17が一〜九筒、18〜26が一〜九索、27〜33が東南西北白發中。34～36は赤五萬・赤五筒・赤五索。Tile.Base で通常牌に換算します。discard、riichi、pon、tsumo、ron の tile は対象牌、chi は順子の先頭、pass は -1。標準は和了・立直を優先し、面子と搭子、残りの待ち牌、自分以外のリーチ者の現物を基準に選びます。鳴きは役牌のポンを狙います。RandomOnly では和了を優先して残りを無作為に選択。相手の手牌・山・他席の合法手は渡さない設計です。

v0.3.0 では ankan（暗槓、通常の牌種。立直後は自摸牌）、daiminkan（大明槓、捨て牌）、kakan（加槓、加える牌）を追加。Group の kan・concealed・red で槓子・暗槓・赤入りを区別します。View の indicators は全公開ドラ表示牌、pendingKan は槍槓応答時の種別、roundWind は東=0・南=1、honba は本場、points は現在の東南西北順、sticks は供託点です。赤牌とカンを扱える同版の対局室を使用してください。

MIT License.

four-seat-v5では、ダブルリーチ・九蓮宝燈・天和・地和、九種九牌・四風連打・四人リーチ・流し満貫に対応します。九種九牌の合法手は `{"kind":"kyuushu","tile":-1}`。他の合法手も選べる任意の宣言です。標準思考は和了を優先し、その次に九種九牌を選びます。途中流局の理由はTable.AbortReason、流し満貫の成立席はTable.NagashiWinnersです。Round.FirstにMatchRulesを渡して延長・アガリやめ・返し点・ウマを指定でき、Table.EndReasonとFinalStandingsで終了理由と最終成績を取得できます。複数成立時の精算を含む採用ルールは対局室のREADMEを参照してください。
