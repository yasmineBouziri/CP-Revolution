function Find-GppExecutable {
  $cmd = Get-Command "g++" -ErrorAction SilentlyContinue
  if ($cmd) { return $cmd.Source }

  if ($IsWindows -or $env:OS -eq "Windows_NT") {
    $candidates = @(
      "C:\msys64\ucrt64\bin\g++.exe",
      "C:\msys64\mingw64\bin\g++.exe",
      "C:\mingw64\bin\g++.exe",
      "C:\Program Files\mingw-w64\x86_64-8.1.0-posix-seh-rt_v6-rev0\mingw64\bin\g++.exe",
      (Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Links\g++.exe")
    )

    $wingetPkgs = Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages"
    if (Test-Path $wingetPkgs) {
      Get-ChildItem $wingetPkgs -Filter "BrechtSanders.WinLibs*" -Directory -ErrorAction SilentlyContinue | ForEach-Object {
        $candidates += (Join-Path $_.FullName "mingw64\bin\g++.exe")
      }
    }

    foreach ($c in $candidates) {
      if (Test-Path $c) { return $c }
    }
  }

  return $null
}

$tools = @(
  @{ Name = "dotnet"; Args = "--version" },
  @{ Name = "git";    Args = "--version" },
  @{ Name = "mysql";  Args = "--version" },
  @{ Name = "mongod"; Args = "--version" },
  @{ Name = "g++";    Args = "--version" }
)

foreach ($t in $tools) {
  $exe = if ($t.Name -eq "g++") { Find-GppExecutable } else { (Get-Command $t.Name -ErrorAction SilentlyContinue).Source }
  if ($exe) {
    $v = & $exe $t.Args 2>&1 | Select-Object -First 1
    Write-Host ("OK       {0,-8} {1}" -f $t.Name, $v) -ForegroundColor Green
  } else {
    Write-Host ("MISSING  {0}" -f $t.Name) -ForegroundColor Red
  }
}
