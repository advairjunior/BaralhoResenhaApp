using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using BaralhoResenhaApp.Api.Dominio;
using BaralhoResenhaApp.Api.Infraestrutura;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// 👎 Tira essa: a carta que a turma tirou fica anotada fora do servidor (que esquece tudo
/// a cada deploy), numa issue do GitHub. Na próxima revisão das cartas, quem cuida do
/// baralho olha a lista e tira as que não funcionaram.
/// </summary>
public sealed class CartasTiradasTestes
{
    private static readonly Carta Narrador = new("bs-087", ModoDeJogo.BebaSe, NivelDaCarta.Resenha,
        "{jogador} narra a última rodada como narrador de futebol.");

    private sealed class GitHubFalso(string issuesAbertas) : HttpMessageHandler
    {
        public List<(HttpMethod Metodo, string Caminho, string? Corpo, string? Chave)> Pedidos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage requisicao, CancellationToken cancelamento)
        {
            var corpo = requisicao.Content is null ? null : await requisicao.Content.ReadAsStringAsync(cancelamento);
            Pedidos.Add((requisicao.Method, requisicao.RequestUri!.PathAndQuery, corpo,
                requisicao.Headers.Authorization?.Parameter));
            var resposta = requisicao.Method == HttpMethod.Get ? issuesAbertas
                : requisicao.RequestUri.AbsolutePath.EndsWith("/issues") ? """{ "number": 7 }"""
                : "{}";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(resposta, Encoding.UTF8, "application/json")
            };
        }
    }

    private static CartasTiradasNoGitHub Registro(GitHubFalso github) =>
        new(new HttpClient(github), "turma/baralho", "chave-secreta", NullLogger<CartasTiradasNoGitHub>.Instance);

    [Fact]
    public void TirarDevolveACartaQueSaiuDaNoite()
    {
        var sala = new Sala("ABCD", new Baralho([Narrador, Narrador with { Id = "bs-088" }]), new Random(1));
        var ana = sala.Entrar("Ana", false);
        sala.Entrar("Bia", false);
        sala.Configurar(ana.Token, new ConfiguracaoDoJogo(NivelDaCarta.Resenha, [ModoDeJogo.BebaSe], true));
        sala.Comecar(ana.Token);
        var naMesa = sala.Rodada!.Carta;

        Assert.Equal(naMesa, sala.Tirar(ana.Token, sala.Rodada.Numero));
        // A mesma rodada de novo (dois toques no "Tira essa"): nada sai.
        Assert.Null(sala.Tirar(ana.Token, sala.Rodada.Numero - 1));
    }

    [Fact]
    public async Task APrimeiraCartaTiradaAbreAIssueEAnotaACartaSemNomeDeNinguem()
    {
        var github = new GitHubFalso("[]");

        await Registro(github).Anotar(Narrador);

        Assert.Equal(3, github.Pedidos.Count);
        Assert.Equal((HttpMethod.Get, "/repos/turma/baralho/issues?state=open&per_page=100"),
            (github.Pedidos[0].Metodo, github.Pedidos[0].Caminho));
        Assert.Equal((HttpMethod.Post, "/repos/turma/baralho/issues"), (github.Pedidos[1].Metodo, github.Pedidos[1].Caminho));
        Assert.Contains(CartasTiradasNoGitHub.Titulo, JsonDocument.Parse(github.Pedidos[1].Corpo!).RootElement.GetProperty("title").GetString());
        var comentario = github.Pedidos[2];
        Assert.Equal((HttpMethod.Post, "/repos/turma/baralho/issues/7/comments"), (comentario.Metodo, comentario.Caminho));
        var texto = JsonDocument.Parse(comentario.Corpo!).RootElement.GetProperty("body").GetString()!;
        Assert.Equal("`bs-087` · BebaSe · Resenha · {jogador} narra a última rodada como narrador de futebol.", texto);
        Assert.All(github.Pedidos, pedido => Assert.Equal("chave-secreta", pedido.Chave));
    }

    [Fact]
    public async Task AIssueQueJaExisteEhReaproveitadaEProcuradaUmaVezSo()
    {
        var github = new GitHubFalso($$"""[{ "number": 3, "title": "Outra coisa" }, { "number": 5, "title": "{{CartasTiradasNoGitHub.Titulo}}" }]""");
        var registro = Registro(github);

        await registro.Anotar(Narrador);
        await registro.Anotar(Narrador with { Id = "rr-033" });

        Assert.Single(github.Pedidos, pedido => pedido.Metodo == HttpMethod.Get);
        Assert.DoesNotContain(github.Pedidos, pedido => pedido.Caminho.EndsWith("/issues") && pedido.Metodo == HttpMethod.Post);
        Assert.Equal(2, github.Pedidos.Count(pedido => pedido.Caminho == "/repos/turma/baralho/issues/5/comments"));
    }

    [Fact]
    public async Task SemAChaveDoGitHubNadaSaiDoServidor()
    {
        var registro = RegistroDeCartasTiradas.Criar(chave: null, repositorio: "turma/baralho", NullLoggerFactory.Instance);

        Assert.IsType<SemRegistroDeTiradas>(registro);
        await registro.Anotar(Narrador);
    }

    private sealed class RegistroFalso : IRegistroDeCartasTiradas
    {
        public List<Carta> Anotadas { get; } = [];

        public Task Anotar(Carta carta)
        {
            Anotadas.Add(carta);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task OTiraEssaDaMesaAnotaACartaNoRegistro()
    {
        var registro = new RegistroFalso();
        using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(construtor =>
            construtor.ConfigureTestServices(servicos => servicos.AddSingleton<IRegistroDeCartasTiradas>(registro)));
        var cliente = fabrica.CreateClient();

        async Task<JsonElement> Pedir(HttpMethod metodo, string rota, string? token, object? corpo = null)
        {
            using var requisicao = new HttpRequestMessage(metodo, rota);
            if (token is not null) requisicao.Headers.Authorization = new("Bearer", token);
            if (corpo is not null) requisicao.Content = JsonContent(corpo);
            var resposta = await cliente.SendAsync(requisicao);
            resposta.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement.Clone();
        }

        var ana = await Pedir(HttpMethod.Post, "/api/salas", null, new { nome = "Ana" });
        var codigo = ana.GetProperty("codigo").GetString();
        var token = ana.GetProperty("token").GetString();
        await Pedir(HttpMethod.Post, $"/api/salas/{codigo}/jogadores", null, new { nome = "Bia" });
        var visao = await Pedir(HttpMethod.Post, $"/api/salas/{codigo}/comecar", token);
        var rodada = visao.GetProperty("rodada");

        await Pedir(HttpMethod.Post, $"/api/salas/{codigo}/tirar", token, new { rodada = rodada.GetProperty("numero").GetInt32() });

        Assert.Equal(rodada.GetProperty("cartaId").GetString(), Assert.Single(registro.Anotadas).Id);
    }

    private static StringContent JsonContent(object corpo) =>
        new(JsonSerializer.Serialize(corpo), Encoding.UTF8, "application/json");
}
