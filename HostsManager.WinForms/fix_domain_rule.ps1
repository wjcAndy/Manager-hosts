$path = Join-Path $PSScriptRoot 'HostsServiceFinal.cs'
$text = [IO.File]::ReadAllText($path)
$text = $text.Replace("if (value.Length < 3 || value.Length > 253 || !value.Contains('.') || value.StartsWith('.') || value.EndsWith('.') || value.Contains(\"..\")) return false;", "if (value.Length < 3 || value.Length > 253 || !value.Contains('.') || !value.Any(char.IsLetter) || value.StartsWith('.') || value.EndsWith('.') || value.Contains(\"..\")) return false;")
[IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding($false)))
