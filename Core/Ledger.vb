Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Security.Cryptography
Imports System.Text
Imports System.Text.Json

Public Class GameEntry
    Public Property Name As String = ""
    Public Property SaveFolder As String = ""
    Public Property BackupRoot As String = ""
End Class

Public Class FileRecord
    Public Property RelativePath As String = ""
    Public Property Size As Long
    Public Property Sha256 As String = ""
End Class

Public Class Generation
    Public Property Id As String = ""
    Public Property GameName As String = ""
    Public Property CreatedText As String = ""
    Public Property Folder As String = ""
    Public Property Files As List(Of FileRecord) = New List(Of FileRecord)()
    Public ReadOnly Property TotalSize As Long
        Get
            Dim t As Long = 0
            For Each f In Files : t += f.Size : Next
            Return t
        End Get
    End Property
End Class

Public Module SaveLedger
    Public Function ComputeHash(path As String) As String
        Using sha = SHA256.Create(), fs = File.OpenRead(path)
            Return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant()
        End Using
    End Function

    Public Function ScanFolder(folder As String) As List(Of FileRecord)
        Dim records As New List(Of FileRecord)()
        If Not Directory.Exists(folder) Then Throw New DirectoryNotFoundException("セーブフォルダが見つかりません: " & folder)
        For Each f In Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            Dim rel = f.Substring(folder.TrimEnd("\"c, "/"c).Length).TrimStart("\"c, "/"c)
            records.Add(New FileRecord With {.RelativePath = rel, .Size = New FileInfo(f).Length, .Sha256 = ComputeHash(f)})
        Next
        records.Sort(Function(a, b) String.Compare(a.RelativePath, b.RelativePath, StringComparison.OrdinalIgnoreCase))
        Return records
    End Function

    Public Function SafeName(name As String) As String
        Dim sb As New StringBuilder()
        For Each ch In If(name, "")
            If Array.IndexOf(IO.Path.GetInvalidFileNameChars(), ch) >= 0 Then sb.Append("_"c) Else sb.Append(ch)
        Next
        Dim s = sb.ToString().Trim()
        Return If(s.Length = 0, "game", s)
    End Function

    Public Function CreateBackup(entry As GameEntry, Optional now As DateTime = Nothing) As Generation
        If entry Is Nothing OrElse String.IsNullOrWhiteSpace(entry.Name) Then Throw New ArgumentException("ゲーム名を入力してください")
        If String.IsNullOrWhiteSpace(entry.BackupRoot) Then Throw New ArgumentException("バックアップ先を入力してください")
        Dim stamp = If(now = DateTime.MinValue, DateTime.Now, now)
        Dim records = ScanFolder(entry.SaveFolder)
        If records.Count = 0 Then Throw New InvalidOperationException("セーブファイルが1件もありません")
        Dim id = stamp.ToString("yyyyMMdd-HHmmss")
        Dim gameDir = IO.Path.Combine(entry.BackupRoot, SafeName(entry.Name))
        Dim dest = IO.Path.Combine(gameDir, id)
        Dim n = 2
        While Directory.Exists(dest)
            dest = IO.Path.Combine(gameDir, id & "-" & n.ToString())
            n += 1
        End While
        Directory.CreateDirectory(dest)
        For Each rec In records
            Dim src = IO.Path.Combine(entry.SaveFolder, rec.RelativePath)
            Dim dst = IO.Path.Combine(dest, rec.RelativePath)
            Directory.CreateDirectory(IO.Path.GetDirectoryName(dst))
            File.Copy(src, dst, False)
        Next
        Dim gen As New Generation With {
            .Id = IO.Path.GetFileName(dest), .GameName = entry.Name,
            .CreatedText = stamp.ToString("yyyy-MM-dd HH:mm:ss"), .Folder = dest, .Files = records}
        File.WriteAllText(IO.Path.Combine(dest, "ledger.json"),
            JsonSerializer.Serialize(gen, New JsonSerializerOptions With {.WriteIndented = True}), New UTF8Encoding(False))
        Return gen
    End Function

    Public Function Verify(gen As Generation) As List(Of String)
        Dim problems As New List(Of String)()
        For Each rec In gen.Files
            Dim p = IO.Path.Combine(gen.Folder, rec.RelativePath)
            If Not File.Exists(p) Then
                problems.Add("欠落: " & rec.RelativePath)
            ElseIf ComputeHash(p) <> rec.Sha256 Then
                problems.Add("ハッシュ不一致: " & rec.RelativePath)
            End If
        Next
        Return problems
    End Function

    Public Function LoadGeneration(folder As String) As Generation
        Dim ledgerPath = IO.Path.Combine(folder, "ledger.json")
        If Not File.Exists(ledgerPath) Then Throw New FileNotFoundException("ledger.jsonがありません", ledgerPath)
        Dim gen = JsonSerializer.Deserialize(Of Generation)(File.ReadAllText(ledgerPath, Encoding.UTF8))
        If gen Is Nothing Then Throw New InvalidOperationException("台帳を読み込めませんでした")
        gen.Folder = folder
        If gen.Files Is Nothing Then gen.Files = New List(Of FileRecord)()
        Return gen
    End Function

    Public Function ListGenerations(backupRoot As String, gameName As String) As List(Of Generation)
        Dim list As New List(Of Generation)()
        Dim gameDir = IO.Path.Combine(backupRoot, SafeName(gameName))
        If Not Directory.Exists(gameDir) Then Return list
        For Each d In Directory.GetDirectories(gameDir)
            If File.Exists(IO.Path.Combine(d, "ledger.json")) Then list.Add(LoadGeneration(d))
        Next
        list.Sort(Function(a, b) String.Compare(a.Id, b.Id, StringComparison.Ordinal))
        Return list
    End Function

    Public Function FormatSize(bytes As Long) As String
        If bytes < 1024 Then Return bytes.ToString() & " B"
        If bytes < 1024 * 1024 Then Return (bytes / 1024.0).ToString("0.0") & " KB"
        Return (bytes / 1024.0 / 1024.0).ToString("0.00") & " MB"
    End Function
End Module
