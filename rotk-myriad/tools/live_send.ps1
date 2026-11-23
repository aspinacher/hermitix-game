param([string][Parameter(Mandatory=$true)]$Json, [int]$Port = 62117)
$py = 'C:\\Users\\aspinacher\\.dsh\\dsh-runtimes\\dsh-primary-runtime\\dependencies\\python\\python.exe'
Set-Location D:\\workspace\\hermitix-game\\rotk-myriad\\tools
& $py libretro_live_client.py --port $Port $Json
exit $LASTEXITCODE
