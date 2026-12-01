# Separa un CSV grabado en un archivo por mision (cada vez que la fase vuelve a 1).
param([Parameter(Mandatory = $true)][string]$Csv)
$lines = [IO.File]::ReadAllLines($Csv)
$header = $lines[0]
$n = 0; $prev = 0; $cur = $null; $out = @()
foreach ($l in $lines[1..($lines.Length - 1)]) {
  $ph = [int]($l.Split(',')[0])
  if ($ph -eq 0) { continue }
  if ($ph -eq 1 -and $prev -ne 1) {
    if ($cur) { $cur.Close() }
    $n++; $f = $Csv -replace '\.csv$', "_mision$n.csv"; $out += $f
    $cur = New-Object IO.StreamWriter($f, $false); $cur.WriteLine($header)
  }
  if ($cur) { $cur.WriteLine($l) }
  $prev = $ph
}
if ($cur) { $cur.Close() }
$out
