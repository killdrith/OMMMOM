python compact.py
$raw=[IO.File]::ReadAllBytes("$pwd/raw.bin")
$b=[byte[]]::new($raw.Length);$n=0
if(![IO.Compression.BrotliEncoder]::TryCompress($raw,$b,[ref]$n,11,22)){throw 'compress'}
[Array]::Resize([ref]$b,$n)
[IO.File]::WriteAllBytes("$pwd/Control/mouse.bin",$b)
dotnet publish Control -c Release -o Published
if($LASTEXITCODE){throw 'publish'}
python -c "import zipfile,pathlib; z=zipfile.ZipFile('CONTROL.ZIP','w',8,compresslevel=9);[z.write(p,p.name) for p in pathlib.Path('Published').iterdir() if p.suffix!='.pdb'];z.close()"
Get-Item CONTROL.ZIP,Control/mouse.bin | Select-Object Name,Length
