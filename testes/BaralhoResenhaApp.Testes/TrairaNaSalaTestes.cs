using BaralhoResenhaApp.Api.Dominio;
using Microsoft.Extensions.Time.Testing;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// 🐍 Traíra na sala: ligado na configuração, começa junto com a noite (com 4 ou mais) e
/// roda por baixo das cartas. Cada celular só vê o que pode: o traíra vê as palavras dos
/// outros; os inocentes, só a própria missão. Quem morre, quem é expulso e quem votou
/// errado bebe, e a turma fica sabendo pelos avisos.
/// </summary>
public sealed class TrairaNaSalaTestes
{
    private static readonly Carta EuNunca = new("en-1", ModoDeJogo.EuNunca, NivelDaCarta.Leve, "Eu nunca dormi no cinema.");

    private sealed record Mesa(Sala Sala, Jogador[] Todos, FakeTimeProvider Relogio)
    {
        public PartidaDoTraira Partida => Sala.Traira!;
        public Jogador Traira => Todos.Single(j => Partida.Trairas.Contains(j.Id));
        public Jogador[] Inocentes => Todos.Where(j => !Partida.Trairas.Contains(j.Id)).ToArray();
        public TrairaVisivel Visao(Jogador jogador) => Sala.Visao(jogador.Token).Traira!;
        public string UltimoAviso => Visao(Todos[0]).Avisos.Last().Texto;

        public void Esperar() => Relogio.Advance(PartidaDoTraira.Intervalo);
    }

    private static Mesa Montar(int pessoas = 5, bool traira = true, bool semAlcool = false)
    {
        var relogio = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var sala = new Sala("ABCD", new Baralho([EuNunca]), new Random(5), relogio);
        var todos = new[] { "Ana", "Beto", "Caio", "Dani", "Edu", "Fabi" }.Take(pessoas)
            .Select(n => sala.Entrar(n, false)).ToArray();
        sala.Configurar(todos[0].Token, new ConfiguracaoDoJogo(NivelDaCarta.Leve, [ModoDeJogo.EuNunca], ZonaSegura: true,
            PassarSozinho: false, SemAlcool: semAlcool, Traira: traira));
        sala.Comecar(todos[0].Token);
        return new Mesa(sala, todos, relogio);
    }

    [Fact]
    public void ComOTrairaLigadoAPartidaComecaJuntoComANoite()
    {
        var mesa = Montar();

        Assert.Equal(5, mesa.Partida.Jogadores.Count);
        Assert.Contains("Traíra", mesa.UltimoAviso);
        Assert.Null(Montar(traira: false).Sala.Traira);
    }

    [Fact]
    public void ComMenosDeQuatroQuemCriouComecaQuandoChegarGente()
    {
        var mesa = Montar(3);
        Assert.Null(mesa.Sala.Traira);
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.ComecarTraira(mesa.Todos[0].Token));
        Assert.Equal("O Traíra precisa de pelo menos 4 pessoas.", erro.Message);

        var dani = mesa.Sala.Entrar("Dani", false);
        erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.ComecarTraira(dani.Token));
        Assert.Equal("Só quem criou a sala começa o Traíra.", erro.Message);
        mesa.Sala.ComecarTraira(mesa.Todos[0].Token);

        Assert.Equal(4, mesa.Sala.Traira!.Jogadores.Count);
    }

    [Fact]
    public void SoOTrairaVeAsPalavrasENinguemSabeQuemEOTraira()
    {
        var mesa = Montar();

        var doTraira = mesa.Visao(mesa.Traira);
        Assert.True(doTraira.SouTraira);
        Assert.Equal(mesa.Inocentes.Select(j => j.Id).Order(), doTraira.Alvos.Select(a => a.JogadorId).Order());
        Assert.All(doTraira.Alvos, a => Assert.Equal(mesa.Partida.Palavras[a.JogadorId], a.Palavra));
        foreach (var inocente in mesa.Inocentes)
        {
            var visao = mesa.Visao(inocente);
            Assert.False(visao.SouTraira);
            Assert.Empty(visao.Alvos);
            Assert.Empty(visao.Trairas);
            Assert.NotNull(visao.MinhaMissao);
        }
    }

    [Fact]
    public void QuemMorreBebeEATurmaFicaSabendoAPalavra()
    {
        var mesa = Montar();
        var vitima = mesa.Inocentes[0];
        var palavra = mesa.Partida.Palavras[vitima.Id];
        mesa.Esperar();

        mesa.Sala.PegarNoTraira(mesa.Traira.Token, vitima.Id);

        Assert.Equal(1, vitima.Goles);
        Assert.Contains(mesa.Visao(mesa.Todos[0]).Fora, e => e.JogadorId == vitima.Id && e.Palavra == palavra);
        Assert.Contains(vitima.Nome, mesa.UltimoAviso);
        Assert.Contains(palavra, mesa.UltimoAviso);
        Assert.Equal(vitima.Id, mesa.Visao(vitima).Avisos.Last().Morreu);
    }

    [Fact]
    public void InocenteNaoPegaNinguem()
    {
        var mesa = Montar();
        mesa.Esperar();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() =>
            mesa.Sala.PegarNoTraira(mesa.Inocentes[0].Token, mesa.Inocentes[1].Id));
        Assert.Equal("Só o traíra faz isso.", erro.Message);
    }

    [Fact]
    public void ExpulsarInocenteFazEleEQuemVotouBeberem()
    {
        var mesa = Montar();
        var alvo = mesa.Inocentes[0];
        mesa.Sala.ChamarReuniaoDoTraira(mesa.Inocentes[1].Token);
        Assert.Contains("reunião", mesa.UltimoAviso);

        foreach (var jogador in mesa.Todos)
            mesa.Sala.VotarNoTraira(jogador.Token, jogador == alvo ? null : alvo.Id);

        Assert.Equal(2, alvo.Goles);
        Assert.All(mesa.Todos.Where(j => j != alvo), j => Assert.Equal(1, j.Goles));
        Assert.Contains("inocente", mesa.UltimoAviso);
        Assert.Equal(alvo.Id, mesa.Visao(mesa.Todos[0]).UltimaReuniao!.Expulso);
    }

    [Fact]
    public void TrairaExpulsoBebeUmaDoseEOJogoMostraTudo()
    {
        var mesa = Montar();
        var traira = mesa.Traira;
        mesa.Sala.ChamarReuniaoDoTraira(mesa.Inocentes[0].Token);

        foreach (var jogador in mesa.Todos)
            mesa.Sala.VotarNoTraira(jogador.Token, jogador == traira ? mesa.Inocentes[0].Id : traira.Id);

        Assert.Equal(3, traira.Goles);
        var visao = mesa.Visao(mesa.Inocentes[0]);
        Assert.Equal(FaseDoTraira.Fim, visao.Fase);
        Assert.Equal(LadoDoTraira.Inocentes, visao.Vencedor);
        Assert.Equal([traira.Id], visao.Trairas);
        Assert.Equal(4, visao.Palavras.Count);
        Assert.Contains("inocentes venceram", mesa.UltimoAviso);
    }

    [Fact]
    public void QuemCriouASalaEncerraAReuniaoSemEsperarTodoMundo()
    {
        var mesa = Montar();
        mesa.Sala.ChamarReuniaoDoTraira(mesa.Inocentes[0].Token);
        mesa.Sala.VotarNoTraira(mesa.Inocentes[0].Token, null);

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.EncerrarReuniaoDoTraira(mesa.Todos[1].Token));
        Assert.Equal("Só quem criou a sala encerra a votação.", erro.Message);
        mesa.Sala.EncerrarReuniaoDoTraira(mesa.Todos[0].Token);

        Assert.Equal(FaseDoTraira.Jogando, mesa.Partida.Fase);
        Assert.Contains("Ninguém saiu", mesa.UltimoAviso);
    }

    [Fact]
    public void NaSalaSemAlcoolQuemMorrePagaPrenda()
    {
        var mesa = Montar(semAlcool: true);
        var vitima = mesa.Inocentes[0];
        mesa.Esperar();

        mesa.Sala.PegarNoTraira(mesa.Traira.Token, vitima.Id);

        Assert.Equal(1, vitima.Goles);
        Assert.Contains("prenda", mesa.UltimoAviso);
    }

    [Fact]
    public void QuemEntrouDepoisFicaDeForaAteAProximaPartida()
    {
        var mesa = Montar();
        var fabi = mesa.Sala.Entrar("Fabi", false);

        Assert.False(mesa.Visao(fabi).Participo);
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.CumprirMissaoDoTraira(fabi.Token));
        Assert.Equal("Você está de fora desta partida: entra na próxima.", erro.Message);
    }

    [Fact]
    public void QuemCriouASalaComecaOutraPartidaDepoisDoFim()
    {
        var mesa = Montar();
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.ComecarTraira(mesa.Todos[0].Token));
        Assert.Equal("Já tem uma partida do Traíra rolando.", erro.Message);
        var traira = mesa.Traira;
        mesa.Sala.Sair(traira.Token);
        Assert.Equal(FaseDoTraira.Fim, mesa.Partida.Fase);

        // Se o traíra era quem criou a sala, a sala passa para outra pessoa.
        mesa.Sala.ComecarTraira(mesa.Todos.First(j => j.Anfitriao && j != traira).Token);

        Assert.Equal(FaseDoTraira.Jogando, mesa.Partida.Fase);
        Assert.Equal(4, mesa.Partida.Jogadores.Count);
    }

    [Fact]
    public void DesligarNaConfiguracaoEncerraAPartida()
    {
        var mesa = Montar();

        mesa.Sala.Configurar(mesa.Todos[0].Token, mesa.Sala.Configuracao with { Traira = false });

        Assert.Null(mesa.Sala.Traira);
        Assert.Null(mesa.Sala.Visao(mesa.Todos[0].Token).Traira);
    }
}
