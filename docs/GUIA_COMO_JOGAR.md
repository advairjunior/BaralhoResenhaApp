# Guia "Como jogar"

O guia mora em `https://baralho-resenha.onrender.com/como-jogar` e é o link que o dono manda
para a turma. O botão "📖 Como jogar?" da tela inicial abre o mesmo guia.

- Página: `servidor/BaralhoResenhaApp.Api/Paginas/como-jogar/index.html`
- Imagens: `servidor/BaralhoResenhaApp.Api/Paginas/como-jogar/*.jpg`
- Tudo é embutido na DLL e servido por `/como-jogar` e `/como-jogar/{arquivo}` (`Program.cs`).

## Quando atualizar

Toda funcionalidade nova que a turma vê entra no guia, na medida da importância dela:

| Importância | O que fazer no guia |
|---|---|
| Jogo novo, mecânica nova (ex.: cartas na manga, mímica) | Seção ou cartão próprio, com captura da tela; jogo novo também ganha a carta na galeria "As cartas" (`carta-<Modo>.jpg`, gerada pelo `capturar.mjs`; o teste `OGuiaMostraACartaDeCadaJogo` cobra) |
| Mudança de regra que muda como se joga (ex.: cofrinho, dose) | Atualizar o texto da seção e a captura, se mudou a tela |
| Opção nova de configuração (ex.: noites prontas) | Uma linha em "Configurar a noite" |
| Ajuste visual ou de texto pequeno | Só refazer a captura afetada, se ficou diferente |
| Correção interna, sem efeito na tela | Nada |

Na mesma entrega também entram o "ⓘ Como joga" do app (`cliente/lib/telas/ajuda.dart`) e,
para carta na manga, a ficha (`cartas_na_manga.dart`).

## Refazer as capturas

1. Suba o servidor de teste na porta 5091 (o `rodar.ps1` usa a 5090). O script gera o site,
   publica a API numa pasta temporária e copia o site para o `wwwroot` do jeito certo
   (copiado pela metade, as fotos saem sem a fonte do app):
   ```powershell
   .\ferramentas\guia\servidor-de-teste.ps1          # -SemSite reaproveita o build anterior
   ```
2. Em outro terminal, em `ferramentas/guia`: `npm install` (uma vez) e
   `node capturar.mjs ../../servidor/BaralhoResenhaApp.Api/Paginas/como-jogar`.
   O roteiro cria salas com selfies de careta e fotografa cada jogo num celular de 390 px.
   Para refazer só algumas fotos, acrescente os nomes separados por vírgula
   (`... como-jogar duelo,jurados,carta-BebaSe`): o roteiro roda inteiro, mas só grava essas.
3. Confira as imagens e o guia em `http://localhost:5091/como-jogar` antes do commit.
