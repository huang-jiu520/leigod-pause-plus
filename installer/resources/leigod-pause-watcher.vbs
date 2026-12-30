Option Explicit
' leigod-pause watcher: start leigod-pause when the Leigod client starts.
' The script locates leigod-pause relative to its own folder, so the install
' directory can be chosen freely by the installer.
Dim sh, fso, baseDir, pauseExe, launcherExe, logPath, svc, evt, p
Set sh = CreateObject("WScript.Shell")
Set fso = CreateObject("Scripting.FileSystemObject")
baseDir = fso.GetParentFolderName(WScript.ScriptFullName)
pauseExe = baseDir & "\leigod-pause.exe"
launcherExe = baseDir & "\leigod-pause-launcher.exe"
logPath = baseDir & "\watcher.log"
On Error Resume Next

Function Timestamp()
  Dim d
  On Error Resume Next
  d = Now
  Timestamp = Year(d) & "-" & Right("0" & Month(d), 2) & "-" & Right("0" & Day(d), 2) & " " & Right("0" & Hour(d), 2) & ":" & Right("0" & Minute(d), 2) & ":" & Right("0" & Second(d), 2)
End Function

Sub LogLine(msg)
  Dim f
  On Error Resume Next
  If fso.FileExists(logPath) Then
    If fso.GetFile(logPath).Size > 524288 Then
      Set f = fso.OpenTextFile(logPath, 2, True)
      f.Close
    End If
  End If
  Set f = fso.OpenTextFile(logPath, 8, True)
  f.WriteLine "[" & Timestamp() & "] " & msg
  f.Close
End Sub

Function ProcessExists(procName)
  Dim procs
  On Error Resume Next
  ProcessExists = False
  Set procs = svc.ExecQuery("SELECT ProcessId FROM Win32_Process WHERE Name = '" & procName & "'")
  If Err.Number = 0 And IsObject(procs) Then
    If procs.Count > 0 Then ProcessExists = True
  End If
End Function

Sub StartPause(reason)
  On Error Resume Next
  If ProcessExists("leigod-pause.exe") Or ProcessExists("leigod-pause-launcher.exe") Then
    LogLine reason & "; leigod-pause already running"
  ElseIf fso.FileExists(launcherExe) Then
    LogLine reason & "; starting leigod-pause-launcher"
    sh.Run Chr(34) & launcherExe & Chr(34) & " --hidden", 0, False
  ElseIf fso.FileExists(pauseExe) Then
    LogLine reason & "; starting leigod-pause"
    sh.Run Chr(34) & pauseExe & Chr(34) & " --hidden", 0, False
  Else
    LogLine reason & "; leigod-pause.exe not found in " & baseDir
  End If
End Sub

Do
  Err.Clear
  Set svc = GetObject("winmgmts:\\.\root\cimv2")
  If Err.Number = 0 And IsObject(svc) Then
    Set evt = svc.ExecNotificationQuery("SELECT * FROM __InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_Process' AND (TargetInstance.Name = 'leigod.exe' OR TargetInstance.Name = 'leigod_launcher.exe')")
    If Err.Number = 0 And IsObject(evt) Then
      If ProcessExists("leigod.exe") Or ProcessExists("leigod_launcher.exe") Then
        StartPause "Leigod already running at watcher startup"
      End If
      Do
        Err.Clear
        Set p = evt.NextEvent
        If Err.Number <> 0 Then
          WScript.Sleep 1000
          Exit Do
        End If
        If Not IsObject(p) Then
          WScript.Sleep 1000
          Exit Do
        End If
        If p Is Nothing Then
          WScript.Sleep 1000
          Exit Do
        End If
        StartPause "Leigod process started: " & p.TargetInstance.Name
      Loop
    Else
      LogLine "WMI subscription failed: " & Err.Description
      WScript.Sleep 5000
    End If
  Else
    LogLine "WMI connect failed: " & Err.Description
    WScript.Sleep 5000
  End If
Loop
