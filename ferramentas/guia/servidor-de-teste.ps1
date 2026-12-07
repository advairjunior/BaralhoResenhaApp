# Servidor de teste para as capturas do guia: gera o site, publica a API numa pasta
# temporária com o site em wwwroot e sobe tudo na porta 5091 (o rodar.ps1 usa a 5090).
#
# Uso, na raiz do projeto:
#   .\ferramentas\guia\servidor-de-teste.ps1            # gera o site e sobe
#   .\ferramentas\guia\servidor-de-teste.ps1 -SemSite   # reaproveita cliente\build\web
# Pare com Ctrl+C.
param(
    [int]$Porta = 5091,
    [switch]$SemSite
)

$ErrorActionPreference = 'Stop'

$raiz = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$pastaCliente = Join-Path $raiz 'cliente'
$site = Join-Path $pastaCliente 'build\web'
$publicado = Join-Path ([System.IO.Path]::GetTempPath()) 'baralho-servidor-de-teste'

if (-not $SemSite) {
    Write-Host 'Gerando o site...'
    Push-Location $pastaCliente
    try { flutter build web --release; if ($LASTEXITCODE) { throw 'flutter build web falhou' } }
    finally { Pop-Location }
}
if (-not (Test-Path (Join-Path $site 'assets\FontManifest.json'))) {
    throw "Não achei o site em $site. Rode sem -SemSite."
}

Write-Host 'Publicando a API...'
if (Test-Path $publicado) { Remove-Item -Recurse -Force $publicado }
dotnet publish (Join-Path $raiz 'servidor\BaralhoResenhaApp.Api') -c Release -o $publicado
if ($LASTEXITCODE) { throw 'dotnet publish falhou' }

# A pasta inteira, não o conteúdo: com "web\*" as fontes iam parar fora de assets\
# e as capturas saíam sem a fonte do app.
$wwwroot = Join-Path $publicado 'wwwroot'
if (Test-Path $wwwroot) { Remove-Item -Recurse -Force $wwwroot }
Copy-Item -Recurse $site $wwwroot
if (-not (Test-Path (Join-Path $wwwroot 'assets\FontManifest.json'))) { throw 'A cópia do site saiu errada.' }

Write-Host "Servidor de teste em http://localhost:$Porta (Ctrl+C para parar)"
& (Join-Path $publicado 'BaralhoResenhaApp.Api.exe') --urls "http://localhost:$Porta" --contentRoot $publicado
