Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Text

Public Module SelfTestRunner
    Private _pass As Integer
    Private _fail As Integer
    Private ReadOnly _lines As New List(Of String)()
    Private Sub Check(name As String, condition As Boolean)
        If condition Then
            _pass += 1 : _lines.Add("PASS: " & name)
        Else
            _fail += 1 : _lines.Add("FAIL: " & name)
        End If
    End Sub
    Public Function Run(outDir As String) As Integer
        _pass = 0 : _fail = 0 : _lines.Clear()
        Try
            RunChecks(outDir)
        Catch ex As Exception
            Check("例外なし(" & ex.Message & ")", False)
        End Try
        Directory.CreateDirectory(outDir)
        Dim report = "selftest: " & _pass.ToString() & "/" & (_pass + _fail).ToString() & " passed" & vbLf & String.Join(vbLf, _lines) & vbLf
        File.WriteAllText(Path.Combine(outDir, "selftest-report.txt"), report, New UTF8Encoding(False))
        Console.Write(report)
        Return If(_fail = 0, 0, 1)
    End Function
    Private Sub RunChecks(outDir As String)
        Dim work = Path.Combine(outDir, "work")
        If Directory.Exists(work) Then Directory.Delete(work, True)
        Dim saveDir = Path.Combine(work, "dummy-save")
        Directory.CreateDirectory(Path.Combine(saveDir, "slot1"))
        File.WriteAllText(Path.Combine(saveDir, "save.dat"), "dummy-save-data-1", New UTF8Encoding(False))
        File.WriteAllText(Path.Combine(saveDir, "slot1", "auto.dat"), "dummy-auto-data", New UTF8Encoding(False))
        Dim backupRoot = Path.Combine(work, "backups")
        Dim records = SaveLedger.ScanFolder(saveDir)
        Check("スキャンで2件検出", records.Count = 2)
        Check("ハッシュが64桁", records(0).Sha256.Length = 64)
        Check("サイズ記録", records(0).Size > 0)
        Dim entry As New GameEntry With {.Name = "ダミーゲーム", .SaveFolder = saveDir, .BackupRoot = backupRoot}
        Dim gen1 = SaveLedger.CreateBackup(entry, New DateTime(2026, 12, 18, 12, 0, 0))
        Check("世代バックアップ作成", Directory.Exists(gen1.Folder))
        Check("バックアップ内容が一致", File.ReadAllText(Path.Combine(gen1.Folder, "save.dat"), Encoding.UTF8) = "dummy-save-data-1")
        Check("サブフォルダもコピー", File.Exists(Path.Combine(gen1.Folder, "slot1", "auto.dat")))
        Check("元セーブを変更しない", File.ReadAllText(Path.Combine(saveDir, "save.dat"), Encoding.UTF8) = "dummy-save-data-1")
        Check("台帳jsonを保存", File.Exists(Path.Combine(gen1.Folder, "ledger.json")))
        Check("完全性点検OK", SaveLedger.Verify(gen1).Count = 0)
        File.WriteAllText(Path.Combine(saveDir, "save.dat"), "dummy-save-data-2", New UTF8Encoding(False))
        Dim gen2 = SaveLedger.CreateBackup(entry, New DateTime(2026, 12, 18, 13, 0, 0))
        Check("2世代目を作成", gen2.Id <> gen1.Id)
        Dim genDup = SaveLedger.CreateBackup(entry, New DateTime(2026, 12, 18, 13, 0, 0))
        Check("同時刻でも上書きせず連番", genDup.Folder <> gen2.Folder AndAlso Directory.Exists(gen2.Folder))
        Dim gens = SaveLedger.ListGenerations(backupRoot, "ダミーゲーム")
        Check("世代一覧が3件", gens.Count = 3)
        Check("世代一覧の台帳読込", gens(0).Files.Count = 2)
        File.WriteAllText(Path.Combine(gen1.Folder, "save.dat"), "tampered", New UTF8Encoding(False))
        Dim problems = SaveLedger.Verify(gen1)
        Check("改変を検出", problems.Count = 1 AndAlso problems(0).Contains("ハッシュ不一致"))
        File.Delete(Path.Combine(gen1.Folder, "slot1", "auto.dat"))
        Check("欠落を検出", SaveLedger.Verify(gen1).Count = 2)
        Dim emptyThrew = False
        Try
            SaveLedger.CreateBackup(New GameEntry With {.Name = "空", .SaveFolder = Path.Combine(work, "nope"), .BackupRoot = backupRoot})
        Catch ex As DirectoryNotFoundException
            emptyThrew = True
        End Try
        Check("存在しないフォルダはエラー", emptyThrew)
        Check("サイズ表示", SaveLedger.FormatSize(2048).Contains("KB"))
        Check("安全な名前変換", SaveLedger.SafeName("a/b:c") = "a_b_c")
        Dim items = HouseAds.CommonItems()
        items.Insert(0, New HouseAdItem("有料版の案内(ダミー)", "https://yuta-vtuber.booth.pm/"))
        Check("自社広告バナーの検証OK", HouseAds.Validate(items).Count = 0)
    End Sub
End Module
