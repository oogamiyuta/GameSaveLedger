Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports System.Text
Imports System.Windows.Forms

Public Class MainFormBase
    Inherits Form

    Protected ReadOnly GameNameBox As New TextBox()
    Protected ReadOnly SaveFolderBox As New TextBox()
    Protected ReadOnly BackupRootBox As New TextBox()
    Protected ReadOnly LogBox As New TextBox()
    Protected ReadOnly StatusLabel As New Label()
    Protected ReadOnly GenerationList As New ListBox()
    Protected Property Generations As New List(Of Generation)()

    Public Sub New()
        Text = "ゲームセーブ台帳(無料版)"
        Size = New Size(980, 720)
        MinimumSize = New Size(760, 560)
        StartPosition = FormStartPosition.CenterScreen
        Font = New Font("Yu Gothic UI", 10.0F)
        BuildLayout()
        AddHouseAd()
    End Sub

    Protected Overridable Sub AddHouseAd()
        Dim items = HouseAds.CommonItems()
        items.Insert(0, New HouseAdItem("ゲームセーブ台帳 有料版: 復元プレビュー・復元用フォルダ作成・保持世代レポート・一括バックアップ・CSV出力(BOOTHで見る)",
                                        "https://yuta-vtuber.booth.pm/"))
        Controls.Add(New HouseAdBanner(items))
    End Sub

    Private Function LabeledRow(labelText As String, box As TextBox, browse As Boolean) As Panel
        Dim panel As New Panel With {.Dock = DockStyle.Top, .Height = 38}
        Dim label As New Label With {.Text = labelText, .Dock = DockStyle.Left, .Width = 170,
            .TextAlign = ContentAlignment.MiddleLeft}
        box.Dock = DockStyle.Fill
        panel.Controls.Add(box)
        If browse Then
            Dim btn As New Button With {.Text = "参照", .Dock = DockStyle.Right, .Width = 80}
            AddHandler btn.Click, Sub(s, e)
                                      Using dlg As New FolderBrowserDialog()
                                          If dlg.ShowDialog(Me) = DialogResult.OK Then box.Text = dlg.SelectedPath
                                      End Using
                                  End Sub
            panel.Controls.Add(btn)
        End If
        panel.Controls.Add(label)
        Return panel
    End Function

    Private Sub BuildLayout()
        Dim title As New Label With {.Text = "セーブデータの世代バックアップと復元点検(元セーブは変更しません)",
            .Dock = DockStyle.Top, .Height = 34, .Font = New Font("Yu Gothic UI", 13.0F, FontStyle.Bold)}
        Dim btnPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 44}
        Dim btnScan As New Button With {.Text = "スキャン(プレビュー)", .Width = 190, .Height = 36}
        AddHandler btnScan.Click, Sub(s, e) RunScan()
        Dim btnBackup As New Button With {.Text = "世代バックアップ作成", .Width = 200, .Height = 36}
        AddHandler btnBackup.Click, Sub(s, e) RunBackup()
        Dim btnList As New Button With {.Text = "世代一覧を更新", .Width = 160, .Height = 36}
        AddHandler btnList.Click, Sub(s, e) RefreshGenerations()
        Dim btnVerify As New Button With {.Text = "選択世代を点検", .Width = 160, .Height = 36}
        AddHandler btnVerify.Click, Sub(s, e) RunVerify()
        btnPanel.Controls.AddRange({btnScan, btnBackup, btnList, btnVerify})
        AddExtraButtons(btnPanel)

        Dim split As New SplitContainer With {.Dock = DockStyle.Fill, .Orientation = Orientation.Vertical}
        GenerationList.Dock = DockStyle.Fill
        Dim leftPanel As New Panel With {.Dock = DockStyle.Fill}
        leftPanel.Controls.Add(GenerationList)
        leftPanel.Controls.Add(New Label With {.Text = "バックアップ世代", .Dock = DockStyle.Top, .Height = 24})
        LogBox.Multiline = True
        LogBox.Dock = DockStyle.Fill
        LogBox.ScrollBars = ScrollBars.Both
        LogBox.WordWrap = False
        LogBox.ReadOnly = True
        LogBox.Font = New Font("Consolas", 10.0F)
        Dim rightPanel As New Panel With {.Dock = DockStyle.Fill}
        rightPanel.Controls.Add(LogBox)
        rightPanel.Controls.Add(New Label With {.Text = "プレビュー / 点検結果", .Dock = DockStyle.Top, .Height = 24})
        split.Panel1.Controls.Add(leftPanel)
        split.Panel2.Controls.Add(rightPanel)
        StatusLabel.Dock = DockStyle.Bottom
        StatusLabel.Height = 30
        Controls.Add(split)
        Controls.Add(StatusLabel)
        Controls.Add(btnPanel)
        Controls.Add(LabeledRow("バックアップ先", BackupRootBox, True))
        Controls.Add(LabeledRow("セーブフォルダ", SaveFolderBox, True))
        Controls.Add(LabeledRow("ゲーム名", GameNameBox, False))
        Controls.Add(title)
        AddHandler Shown, Sub(s, e) split.SplitterDistance = 320
    End Sub

    Protected Overridable Sub AddExtraButtons(panel As FlowLayoutPanel)
    End Sub

    Protected Function CurrentEntry() As GameEntry
        Return New GameEntry With {.Name = GameNameBox.Text.Trim(),
            .SaveFolder = SaveFolderBox.Text.Trim(), .BackupRoot = BackupRootBox.Text.Trim()}
    End Function

    Protected Sub Log(text As String)
        LogBox.Text = text
    End Sub

    Private Sub RunScan()
        Try
            Dim records = SaveLedger.ScanFolder(SaveFolderBox.Text.Trim())
            Dim sb As New StringBuilder()
            sb.AppendLine("スキャン結果(プレビュー、変更なし): " & records.Count.ToString() & "件")
            For Each r In records
                sb.AppendLine(r.RelativePath & "  " & SaveLedger.FormatSize(r.Size) & "  sha256:" & r.Sha256.Substring(0, 12) & "…")
            Next
            Log(sb.ToString())
            StatusLabel.Text = records.Count.ToString() & "件のセーブファイルを検出しました。"
        Catch ex As Exception
            StatusLabel.Text = ex.Message
        End Try
    End Sub

    Private Sub RunBackup()
        Try
            Dim entry = CurrentEntry()
            Dim records = SaveLedger.ScanFolder(entry.SaveFolder)
            Dim msg = records.Count.ToString() & "件を新しい世代としてコピーします。" & vbCrLf &
                      "元のセーブデータは変更・削除しません。よろしいですか?"
            If MessageBox.Show(msg, "確認", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) <> DialogResult.OK Then Return
            Dim gen = SaveLedger.CreateBackup(entry)
            Log("世代バックアップを作成しました: " & gen.Id & vbCrLf &
                gen.Files.Count.ToString() & "件 / " & SaveLedger.FormatSize(gen.TotalSize))
            StatusLabel.Text = "バックアップ完了: " & gen.Id
            RefreshGenerations()
        Catch ex As Exception
            StatusLabel.Text = ex.Message
        End Try
    End Sub

    Protected Sub RefreshGenerations()
        Try
            Generations = SaveLedger.ListGenerations(BackupRootBox.Text.Trim(), GameNameBox.Text.Trim())
            GenerationList.Items.Clear()
            For Each g In Generations
                GenerationList.Items.Add(g.Id & "  " & g.Files.Count.ToString() & "件 / " & SaveLedger.FormatSize(g.TotalSize))
            Next
            If GenerationList.Items.Count > 0 Then GenerationList.SelectedIndex = GenerationList.Items.Count - 1
            StatusLabel.Text = "世代: " & Generations.Count.ToString() & "件"
        Catch ex As Exception
            StatusLabel.Text = ex.Message
        End Try
    End Sub

    Protected Function SelectedGeneration() As Generation
        Dim i = GenerationList.SelectedIndex
        If i < 0 OrElse i >= Generations.Count Then Return Nothing
        Return Generations(i)
    End Function

    Private Sub RunVerify()
        Dim gen = SelectedGeneration()
        If gen Is Nothing Then StatusLabel.Text = "世代を選択してください。" : Return
        Dim problems = SaveLedger.Verify(gen)
        If problems.Count = 0 Then
            Log("点検OK: " & gen.Id & " の全" & gen.Files.Count.ToString() & "件が台帳のハッシュと一致しました。")
            StatusLabel.Text = "点検OK"
        Else
            Log("点検で問題が見つかりました:" & vbCrLf & String.Join(vbCrLf, problems))
            StatusLabel.Text = "問題 " & problems.Count.ToString() & "件"
        End If
    End Sub

    Public Overridable Sub LoadDemo()
        GameNameBox.Text = "ダミーゲーム"
        SaveFolderBox.Text = "(ダミー) ゲームのセーブフォルダ"
        BackupRootBox.Text = "(ダミー) バックアップ先フォルダ"
        Generations = New List(Of Generation) From {
            New Generation With {.Id = "20261218-120000", .GameName = "ダミーゲーム",
                .Files = New List(Of FileRecord) From {
                    New FileRecord With {.RelativePath = "save.dat", .Size = 102400, .Sha256 = "dummy"},
                    New FileRecord With {.RelativePath = "slot1\auto.dat", .Size = 51200, .Sha256 = "dummy"}}},
            New Generation With {.Id = "20261218-130000", .GameName = "ダミーゲーム",
                .Files = New List(Of FileRecord) From {
                    New FileRecord With {.RelativePath = "save.dat", .Size = 103000, .Sha256 = "dummy"}}}}
        GenerationList.Items.Clear()
        For Each g In Generations
            GenerationList.Items.Add(g.Id & "  " & g.Files.Count.ToString() & "件 / " & SaveLedger.FormatSize(g.TotalSize))
        Next
        GenerationList.SelectedIndex = 1
        Log("スキャン結果(プレビュー、変更なし): 2件" & vbCrLf &
            "save.dat  100.0 KB" & vbCrLf & "slot1\auto.dat  50.0 KB" & vbCrLf & vbCrLf &
            "点検OK: 全ファイルが台帳のハッシュと一致しました(ダミーデータ)。")
        StatusLabel.Text = "世代: 2件(ダミーデータ表示中)"
    End Sub
End Class
