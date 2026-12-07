using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using BaralhoResenhaApp.Api.Dominio;
using BaralhoResenhaApp.Api.Infraestrutura;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(CatalogoDeCartas.Carregar());
builder.Services.AddSingleton<SalasEmMemoria>();
builder.Services.AddSingleton<NotificadorTempoReal>();
// O Render preenche RENDER_EXTERNAL_URL sozinho; rodando local fica vazio e ninguém cutuca.
builder.Services.AddHostedService(servicos => new MantemAcordado(
    servicos.GetRequiredService<SalasEmMemoria>(),
    new HttpClient { Timeout = TimeSpan.FromSeconds(30) },
    builder.Configuration["RENDER_EXTERNAL_URL"],
    TimeProvider.System,
    servicos.GetRequiredService<ILogger<MantemAcordado>>()));
// 👎 Tira essa: a carta tirada fica anotada numa issue do GitHub para a próxima revisão do baralho.
// A chave fica só no Render (TIRADAS_GITHUB_TOKEN); sem ela, ninguém anota nada.
builder.Services.AddSingleton(servicos => RegistroDeCartasTiradas.Criar(
    builder.Configuration["TIRADAS_GITHUB_TOKEN"],
    builder.Configuration["TIRADAS_GITHUB_REPOSITORIO"],
    servicos.GetRequiredService<ILoggerFactory>()));
// Batata quente: o pavio é do servidor, que confere a cada segundo e avisa quando estoura.
builder.Services.AddHostedService(servicos => new PavioDaBatata(
    servicos.GetRequiredService<SalasEmMemoria>(),
    servicos.GetRequiredService<NotificadorTempoReal>(),
    TimeProvider.System));
builder.Services.ConfigureHttpJsonOptions(opcoes =>
    opcoes.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCors(opcoes => opcoes.AddDefaultPolicy(politica => politica
    .AllowAnyOrigin()
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseMiddleware<BaralhoResenhaApp.Api.TratamentoDeErros>();
app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/saude", () => Results.Ok(new { status = "ok" }));

app.MapGet("/api/tempo-real/{codigo}", async Task (
    string codigo,
    HttpResponse resposta,
    NotificadorTempoReal notificador,
    CancellationToken cancelamento) =>
{
    resposta.ContentType = "text/event-stream";
    resposta.Headers.CacheControl = "no-cache";
    resposta.Headers.Append("X-Accel-Buffering", "no");
    await foreach (var evento in notificador.Assinar(codigo, cancelamento))
    {
        var mensagem = evento == "pulso" ? ": pulso\n\n" : $"data: {evento}\n\n";
        await resposta.WriteAsync(mensagem, cancelamento);
        await resposta.Body.FlushAsync(cancelamento);
    }
});

app.MapPost("/api/salas", (EntrarNaSala requisicao, SalasEmMemoria salas) =>
{
    var sala = salas.Criar();
    try
    {
        var jogador = sala.Entrar(requisicao.Nome, requisicao.SemAlcool);
        return Results.Created($"/api/salas/{sala.Codigo}", new EntradaNaSala(sala.Codigo, jogador.Token));
    }
    catch
    {
        salas.DescartarSeVazia(sala);
        throw;
    }
});

app.MapPost("/api/salas/{codigo}/jogadores", (
    string codigo, EntrarNaSala requisicao, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
{
    var sala = salas.Obter(codigo);
    var jogador = sala.Entrar(requisicao.Nome, requisicao.SemAlcool);
    notificador.Publicar(sala.Codigo);
    return Results.Ok(new EntradaNaSala(sala.Codigo, jogador.Token));
});

// A consulta a cada 6 s também diz que o celular está aí: se quem está no
// comando sumiu, o comando passa sozinho; se alguém caiu (ou voltou), a carta
// pode revelar ou passar sem essa pessoa. Nos dois casos, a turma fica sabendo.
app.MapGet("/api/salas/{codigo}", (
    string codigo, HttpRequest http, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
{
    var sala = salas.Obter(codigo);
    var token = Token(http);
    var comandoMudou = sala.MarcarPresenca(token);
    var mesaMudou = sala.ConferirQuemCaiu() | sala.ConferirBatata();
    if (comandoMudou || mesaMudou) notificador.Publicar(sala.Codigo);
    return Results.Ok(sala.Visao(token));
});

app.MapPost("/api/salas/{codigo}/comando", (
    string codigo, PassarOComando requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.PassarComando(token, requisicao.JogadorId)));

// Quem está no comando tira quem caiu e foi embora de vez.
app.MapDelete("/api/salas/{codigo}/jogadores/{jogadorId:guid}", (
    string codigo, Guid jogadorId, HttpRequest http, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.TirarDaSala(token, jogadorId)));

app.MapDelete("/api/salas/{codigo}/jogadores/eu", (
    string codigo, HttpRequest http, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
{
    var sala = salas.Obter(codigo);
    sala.Sair(Token(http));
    salas.DescartarSeVazia(sala);
    notificador.Publicar(sala.Codigo);
    return Results.NoContent();
});

// Selfie do perfil do jogador.
app.MapPut("/api/salas/{codigo}/jogadores/eu/foto", async Task<IResult> (
    string codigo, HttpRequest http, SalasEmMemoria salas,
    NotificadorTempoReal notificador, CancellationToken cancelamento) =>
{
    var sala = salas.Obter(codigo);
    var token = Token(http);
    sala.Reconhecer(token);
    sala.DefinirFoto(token, await LerImagem(http, cancelamento));
    notificador.Publicar(sala.Codigo);
    return Results.Ok(sala.Visao(token));
});

// Selfie de reação para o mural da noite, tirada na revelação.
app.MapPut("/api/salas/{codigo}/momentos", async Task<IResult> (
    string codigo, int rodada, HttpRequest http, SalasEmMemoria salas,
    NotificadorTempoReal notificador, CancellationToken cancelamento) =>
{
    var sala = salas.Obter(codigo);
    var token = Token(http);
    sala.Reconhecer(token);
    sala.RegistrarMomento(token, rodada, await LerImagem(http, cancelamento));
    notificador.Publicar(sala.Codigo);
    return Results.Ok(sala.Visao(token));
});

app.MapPost("/api/salas/{codigo}/apontado", (
    string codigo, MarcarApontado requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.MarcarApontado(token, requisicao.Rodada, requisicao.JogadorId)));

app.MapPost("/api/salas/{codigo}/favorito", (
    string codigo, EscolherFavorito requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.EscolherFavorito(token, requisicao.Rodada, requisicao.Indice)));

app.MapPost("/api/salas/{codigo}/duas-verdades", (
    string codigo, EscreverDuasVerdades requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.EscreverDuasVerdades(token, requisicao.Rodada, requisicao.Frases, requisicao.Mentira)));

// Mico da noite: cada um da turma vota em qual mico quem perdeu paga.
app.MapPost("/api/salas/{codigo}/mico", (
    string codigo, VotoNoMico requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.VotarNoMico(token, requisicao.Opcao)));

// Fodinha: cada um aposta e joga na sua vez; quem criou a sala dá as cartas da mão seguinte.
app.MapPost("/api/salas/{codigo}/fodinha/aposta", (
    string codigo, ApostaNaFodinha requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.ApostarNaFodinha(token, requisicao.Rodada, requisicao.Vazas)));

app.MapPost("/api/salas/{codigo}/fodinha/carta", (
    string codigo, CartaDaFodinha requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.JogarNaFodinha(token, requisicao.Rodada, requisicao.Carta)));

app.MapPost("/api/salas/{codigo}/fodinha/proxima-mao", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.SeguirNaFodinha(token, requisicao.Rodada)));

// Truco: cada um joga e pede truco na sua vez; o outro time responde; quem criou a sala dá as cartas.
app.MapPost("/api/salas/{codigo}/truco/carta", (
    string codigo, CartaDaFodinha requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.JogarNoTruco(token, requisicao.Rodada, requisicao.Carta)));

app.MapPost("/api/salas/{codigo}/truco/pedir", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.PedirTruco(token, requisicao.Rodada)));

app.MapPost("/api/salas/{codigo}/truco/resposta", (
    string codigo, RespostaDoTruco requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.ResponderAoTruco(token, requisicao.Rodada, requisicao.Resposta)));

app.MapPost("/api/salas/{codigo}/truco/mao-de-onze", (
    string codigo, DecisaoDaMaoDeOnze requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.DecidirMaoDeOnze(token, requisicao.Rodada, requisicao.Jogar)));

app.MapPost("/api/salas/{codigo}/truco/proxima-mao", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.SeguirNoTruco(token, requisicao.Rodada)));

// Stop: o rascunho é guardado sem avisar a turma; o grito avisa todo mundo.
app.MapPost("/api/salas/{codigo}/stop/respostas", (
    string codigo, RespostasDoStop requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
{
    var sala = salas.Obter(codigo);
    var token = Token(http);
    if (sala.EscreverNoStop(token, requisicao.Rodada, requisicao.Respostas ?? [], requisicao.Stop))
        notificador.Publicar(sala.Codigo);
    return Results.Ok(sala.Visao(token));
});

app.MapPost("/api/salas/{codigo}/stop/conferir", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.ConferirStop(token, requisicao.Rodada)));

app.MapPost("/api/salas/{codigo}/stop/nao-vale", (
    string codigo, NaoValeNoStop requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.ContestarNoStop(token, requisicao.Rodada, requisicao.JogadorId, requisicao.Categoria)));

app.MapPost("/api/salas/{codigo}/stop/fechar", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.FecharStop(token, requisicao.Rodada)));

// 🐍 Traíra: roda a noite inteira, por baixo das cartas. Só o traíra pega alguém; a
// sala confere de quem é cada ação pelo token.
app.MapPost("/api/salas/{codigo}/traira/comecar", (
    string codigo, HttpRequest http, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.ComecarTraira(token)));

app.MapPost("/api/salas/{codigo}/traira/pegar", (
    string codigo, JogadorDoTraira requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) =>
        sala.PegarNoTraira(token, requisicao.JogadorId ?? throw new AcaoNaoPermitidaException("Escolha um inocente vivo."))));

app.MapPost("/api/salas/{codigo}/traira/missao", (
    string codigo, HttpRequest http, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.CumprirMissaoDoTraira(token)));

app.MapPost("/api/salas/{codigo}/traira/reuniao", (
    string codigo, HttpRequest http, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.ChamarReuniaoDoTraira(token)));

app.MapPost("/api/salas/{codigo}/traira/voto", (
    string codigo, JogadorDoTraira requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.VotarNoTraira(token, requisicao.JogadorId)));

app.MapPost("/api/salas/{codigo}/traira/encerrar-reuniao", (
    string codigo, HttpRequest http, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.EncerrarReuniaoDoTraira(token)));

// Batata quente: quem está com a batata falou e passa para o próximo.
app.MapPost("/api/salas/{codigo}/batata", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.PassarABatata(token, requisicao.Rodada)));

app.MapPost("/api/salas/{codigo}/vacilo", (
    string codigo, MarcarApontado requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.MarcarVacilo(token, requisicao.Rodada, requisicao.JogadorId)));

// Quem sou eu?: quem criou a sala marca se a pessoa da vez acertou quem era.
app.MapPost("/api/salas/{codigo}/quem-sou-eu", (
    string codigo, ResultadoDoQuemSouEu requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.ResultadoDoQuemSouEu(token, requisicao.Rodada, requisicao.Acertou)));

app.MapPost("/api/salas/{codigo}/mimica", (
    string codigo, ResultadoDaMimica requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.ResultadoDaMimica(token, requisicao.Rodada, requisicao.Vencedor)));

app.MapPost("/api/salas/{codigo}/cronometro", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.IniciarCronometro(token, requisicao.Rodada)));

app.MapPost("/api/salas/{codigo}/carta-na-manga", (
    string codigo, UsarCartaNaManga requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.UsarCarta(token, requisicao.Rodada, requisicao.Carta, requisicao.Alvo)));

app.MapPost("/api/salas/{codigo}/pronto", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.MarcarPronto(token, requisicao.Rodada)));

app.MapPost("/api/salas/{codigo}/contou", (
    string codigo, HistoriaContada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.ConfirmarHistoria(token, requisicao.Rodada, requisicao.JogadorId)));

app.MapPost("/api/salas/{codigo}/travou", (
    string codigo, HistoriaContada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.MarcarTravou(token, requisicao.Rodada, requisicao.JogadorId)));

app.MapPost("/api/salas/{codigo}/segurar", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.Segurar(token, requisicao.Rodada)));

app.MapPost("/api/salas/{codigo}/passar-sozinho", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.PassarSozinho(token, requisicao.Rodada)));

app.MapPost("/api/salas/{codigo}/tirar", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador, IRegistroDeCartasTiradas tiradas) =>
    Agir(codigo, http, salas, notificador, (sala, token) =>
    {
        // Anota sem segurar a resposta: a próxima carta não espera o GitHub.
        if (sala.Tirar(token, requisicao.Rodada) is { } carta) _ = tiradas.Anotar(carta);
    }));

app.MapPost("/api/salas/{codigo}/reacao", (
    string codigo, ReagirNaCarta requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.Reagir(token, requisicao.Rodada, requisicao.Emoji)));

app.MapPost("/api/salas/{codigo}/encerrar", (
    string codigo, HttpRequest http, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.Encerrar(token)));

app.MapPost("/api/salas/{codigo}/retomar", (
    string codigo, HttpRequest http, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.Retomar(token)));

app.MapGet("/api/salas/{codigo}/fotos/{fotoId}", (
    string codigo, string fotoId, HttpResponse resposta, SalasEmMemoria salas) =>
{
    var foto = salas.Obter(codigo).Foto(fotoId);
    if (foto is null) return Results.NotFound();
    // Cada foto nova ganha outro id: dá para guardar no navegador à vontade.
    resposta.Headers.CacheControl = "public, max-age=86400, immutable";
    return Results.Bytes(foto.Conteudo, foto.TipoDeConteudo);
});

app.MapPut("/api/salas/{codigo}/configuracao", (
    string codigo, ConfiguracaoDoJogo configuracao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.Configurar(token, configuracao)));

app.MapPost("/api/salas/{codigo}/comecar", (
    string codigo, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ComecarNoite? requisicao,
    HttpRequest http, SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.Comecar(token, requisicao?.Vistas)));

app.MapPost("/api/salas/{codigo}/vistas", (
    string codigo, ComecarNoite requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.LembrarVistas(token, requisicao.Vistas)));

app.MapPost("/api/salas/{codigo}/respostas", (
    string codigo, ResponderCarta requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador,
        (sala, token) => sala.Responder(token, requisicao.Rodada, requisicao.Resposta)));

app.MapPost("/api/salas/{codigo}/revelar", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.Revelar(token, requisicao.Rodada)));

app.MapPost("/api/salas/{codigo}/proxima", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.Proxima(token, requisicao.Rodada)));

app.MapPost("/api/salas/{codigo}/bebi", (
    string codigo, AcaoNaRodada requisicao, HttpRequest http,
    SalasEmMemoria salas, NotificadorTempoReal notificador) =>
    Agir(codigo, http, salas, notificador, (sala, token) => sala.AlternarBebi(token, requisicao.Rodada)));

// Guia para mandar à turma por link: página e imagens embutidas na DLL.
app.MapGet("/como-jogar", () => PaginaComoJogar("index.html"));
app.MapGet("/como-jogar/{arquivo}", (string arquivo) => PaginaComoJogar(arquivo));

app.MapFallbackToFile("index.html");

app.Run();

// Toda ação devolve a sala já atualizada para quem tocou no botão;
// os outros celulares ficam sabendo pelo tempo real.
static IResult Agir(
    string codigo, HttpRequest http, SalasEmMemoria salas,
    NotificadorTempoReal notificador, Action<Sala, string> acao)
{
    var sala = salas.Obter(codigo);
    var token = Token(http);
    acao(sala, token);
    notificador.Publicar(sala.Codigo);
    return Results.Ok(sala.Visao(token));
}

// As fotos chegam cruas no corpo (image/jpeg), sem formulário.
static async Task<byte[]> LerImagem(HttpRequest http, CancellationToken cancelamento)
{
    using var memoria = new MemoryStream();
    var buffer = new byte[16 * 1024];
    int lidos;
    while ((lidos = await http.Body.ReadAsync(buffer, cancelamento)) > 0)
    {
        memoria.Write(buffer, 0, lidos);
        if (memoria.Length > FotoDoJogador.TamanhoMaximo)
            throw new AcaoNaoPermitidaException("A foto ficou grande demais. Tente de novo.");
    }
    return memoria.ToArray();
}

// Só o que foi embutido em Paginas/como-jogar: nada de caminho com barra ou "..".
static IResult PaginaComoJogar(string arquivo)
{
    if (arquivo.Contains('/') || arquivo.Contains('\\') || arquivo.Contains("..")) return Results.NotFound();
    var conteudo = typeof(Program).Assembly.GetManifestResourceStream($"como-jogar/{arquivo}");
    if (conteudo is null) return Results.NotFound();
    var tipo = Path.GetExtension(arquivo) switch
    {
        ".html" => "text/html; charset=utf-8",
        ".jpg" => "image/jpeg",
        ".png" => "image/png",
        _ => "application/octet-stream"
    };
    return Results.Stream(conteudo, tipo);
}

static string Token(HttpRequest http)
{
    var cabecalho = http.Headers.Authorization.ToString();
    return cabecalho.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        ? cabecalho["Bearer ".Length..].Trim()
        : string.Empty;
}

public sealed record EntrarNaSala(string Nome, bool SemAlcool = false);
public sealed record EntradaNaSala(string Codigo, string Token);
public sealed record ResponderCarta(int Rodada, string Resposta);
public sealed record AcaoNaRodada(int Rodada);
public sealed record VotoNoMico(int Opcao);
public sealed record ResultadoDoQuemSouEu(int Rodada, bool Acertou);
public sealed record HistoriaContada(int Rodada, Guid JogadorId);
/// <param name="Vistas">Cartas das noites anteriores, guardadas no celular de quem criou a sala.</param>
public sealed record ComecarNoite(IReadOnlyList<string>? Vistas);
public sealed record MarcarApontado(int Rodada, Guid JogadorId);
public sealed record PassarOComando(Guid JogadorId);
public sealed record ReagirNaCarta(int Rodada, string Emoji);
public sealed record EscolherFavorito(int Rodada, int Indice);
public sealed record EscreverDuasVerdades(int Rodada, IReadOnlyList<string> Frases, int Mentira);
public sealed record ResultadoDaMimica(int Rodada, int? Vencedor);
public sealed record ApostaNaFodinha(int Rodada, int Vazas);
/// <param name="Carta">A posição da carta na mão de quem joga.</param>
public sealed record CartaDaFodinha(int Rodada, int Carta);

public sealed record RespostasDoStop(int Rodada, string[]? Respostas, bool Stop);

public sealed record NaoValeNoStop(int Rodada, Guid JogadorId, int Categoria);

/// <param name="JogadorId">Quem o traíra pegou, ou o voto da reunião (nulo é pular).</param>
public sealed record JogadorDoTraira(Guid? JogadorId);

public sealed record RespostaDoTruco(int Rodada, RespostaAoTruco Resposta);

public sealed record DecisaoDaMaoDeOnze(int Rodada, bool Jogar);
public sealed record UsarCartaNaManga(int Rodada, CartaNaManga Carta, Guid? Alvo);

public partial class Program;
