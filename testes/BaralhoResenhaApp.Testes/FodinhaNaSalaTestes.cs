using BaralhoResenhaApp.Api.Dominio;
using BaralhoResenhaApp.Api.Infraestrutura;
using Microsoft.Extensions.Time.Testing;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// 🃏 Fodinha na sala: é uma partida inteira, então só sai quando é o único jogo
/// escolhido. Cada celular vê a própria mão (na testa, a dos outros). Vida perdida
/// é gole de verdade; na sala sem álcool, prenda.
/// </summary>
public sealed class FodinhaNaSalaTestes
{
    private static readonly Carta Partida = new("fo-001", ModoDeJogo.Fodinha, NivelDaCarta.Leve,
        "Fodinha: 3 vidas, manilha da virada. Errou a aposta, perde vida.");

    private static readonly Carta EuNunca = new("en-1", ModoDeJogo.EuNunca, NivelDaCarta.Leve, "Eu nunca dormi no cinema.");

    private sealed record Mesa(Sala Sala, Jogador[] Todos)
    {
        public int Rodada => Sala.Rodada!.Numero;
        public Fodinha Fodinha => Sala.Rodada!.Fodinha!;
        public FodinhaVisivel Visao(Jogador jogador) => Sala.Visao(jogador.Token).Rodada!.Fodinha!;
        public Jogador Quem(Guid id) => Todos.Single(j => j.Id == id);
        public Jogador DaVez => Quem(Fodinha.Vez!.Value);

        /// <summary>Todo mundo aposta 0 (o pé, o que puder) e joga a primeira carta.</summary>
        public void JogarAMao()
        {
            while (Fodinha.Fase == FaseDaFodinha.Apostando)
                Sala.ApostarNaFodinha(DaVez.Token, Rodada, Fodinha.ApostaProibida == 0 ? 1 : 0);
            while (Fodinha.Fase == FaseDaFodinha.Jogando)
                Sala.JogarNaFodinha(DaVez.Token, Rodada, 0);
        }
    }

    private static Mesa Montar(bool semAlcool = false, bool passarSozinho = false)
    {
        var sala = new Sala("ABCD", new Baralho([Partida, EuNunca]), new Random(4));
        var todos = new[] { "Ana", "Beto", "Caio" }.Select(n => sala.Entrar(n, false)).ToArray();
        sala.Configurar(todos[0].Token, new ConfiguracaoDoJogo(NivelDaCarta.Leve, [ModoDeJogo.Fodinha], ZonaSegura: true,
            PassarSozinho: passarSozinho, SemAlcool: semAlcool));
        sala.Comecar(todos[0].Token);
        return new Mesa(sala, todos);
    }

    [Fact]
    public void SoSaiQuandoEOUnicoJogoEscolhido()
    {
        var baralho = new Baralho([Partida, EuNunca]);
        var sorteio = new Random(2);
        var misturado = new ConfiguracaoDoJogo(NivelDaCarta.Leve, [ModoDeJogo.Fodinha, ModoDeJogo.EuNunca], ZonaSegura: true);
        var sozinha = misturado with { Modos = [ModoDeJogo.Fodinha] };

        Assert.All(Enumerable.Range(0, 100), _ =>
            Assert.Equal(ModoDeJogo.EuNunca, baralho.Sortear(misturado, new HashSet<string>(), 4, false, sorteio)!.Modo));
        Assert.Equal(ModoDeJogo.Fodinha, baralho.Sortear(sozinha, new HashSet<string>(), 4, false, sorteio)!.Modo);
        Assert.Null(baralho.Sortear(sozinha, new HashSet<string>(), 1, false, sorteio));
    }

    [Fact]
    public void NaTestaCadaUmVeACartaDosOutrosMenosASua()
    {
        var mesa = Montar();

        foreach (var jogador in mesa.Todos)
        {
            var visao = mesa.Visao(jogador);
            Assert.Equal(1, visao.CartasNaMao);
            Assert.Empty(visao.MinhaMao);
            Assert.Equal(1, visao.CartasComigo);
            Assert.Equal(mesa.Todos.Where(j => j != jogador).Select(j => j.Id).Order(), visao.NaTesta.Keys.Order());
            Assert.DoesNotContain(jogador.Id, visao.NaTesta.Keys);
        }
    }

    [Fact]
    public void ForaDaTestaCadaUmSoVeAPropriaMao()
    {
        var mesa = Montar();
        mesa.JogarAMao();
        mesa.Sala.SeguirNaFodinha(mesa.Todos[0].Token, mesa.Rodada);

        foreach (var jogador in mesa.Todos)
        {
            var visao = mesa.Visao(jogador);
            Assert.Equal(2, visao.MinhaMao.Count);
            Assert.Equal(mesa.Fodinha.Maos[jogador.Id].Select(c => c.ToString()), visao.MinhaMao);
            Assert.Empty(visao.NaTesta);
        }
    }

    [Fact]
    public void VidaPerdidaEGoleDeVerdade()
    {
        var mesa = Montar();

        mesa.JogarAMao();

        Assert.Equal(FaseDaFodinha.FimDaMao, mesa.Fodinha.Fase);
        Assert.NotEmpty(mesa.Fodinha.Perdas);
        foreach (var jogador in mesa.Todos)
        {
            var perda = mesa.Fodinha.Perdas.GetValueOrDefault(jogador.Id);
            Assert.Equal(perda, jogador.Goles);
            Assert.Equal(perda, jogador.Pontos);
        }
        Assert.Equal(mesa.Fodinha.Perdas.Keys.Order(), mesa.Visao(mesa.Todos[1]).Perdas.Keys.Order());
    }

    [Fact]
    public void NaSalaSemAlcoolVidaPerdidaEPrenda()
    {
        var mesa = Montar(semAlcool: true);

        mesa.JogarAMao();

        var prendas = mesa.Visao(mesa.Todos[0]).Prendas;
        Assert.Equal(mesa.Fodinha.Perdas.Keys.Order(), prendas.Keys.Order());
        Assert.All(mesa.Fodinha.Perdas, perda => Assert.Equal(perda.Value, prendas[perda.Key].Count));
    }

    [Fact]
    public void SoQuemCriouASalaDaAsCartasDaProximaMao()
    {
        var mesa = Montar();
        mesa.JogarAMao();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.SeguirNaFodinha(mesa.Todos[1].Token, mesa.Rodada));
        Assert.Equal("Só quem criou a sala dá as cartas.", erro.Message);
        mesa.Sala.SeguirNaFodinha(mesa.Todos[0].Token, mesa.Rodada);
        Assert.Equal(2, mesa.Fodinha.CartasNaMao);
        Assert.Empty(mesa.Visao(mesa.Todos[0]).Prendas);
    }

    [Fact]
    public void OFimDaPartidaMostraQuemVenceuENaoPassaSozinho()
    {
        var mesa = Montar(passarSozinho: true);
        foreach (var jogador in mesa.Todos) mesa.Fodinha.Vidas[jogador.Id] = 1;

        while (mesa.Sala.Fase == FaseDaSala.Carta)
        {
            mesa.JogarAMao();
            if (mesa.Fodinha.Fase == FaseDaFodinha.FimDaMao) mesa.Sala.SeguirNaFodinha(mesa.Todos[0].Token, mesa.Rodada);
        }

        Assert.Equal(FaseDaSala.Revelada, mesa.Sala.Fase);
        Assert.Equal(mesa.Fodinha.Vencedores, mesa.Sala.Visao(mesa.Todos[0].Token).Rodada!.Revelacao!.Escolhidos);
        Assert.Null(mesa.Sala.Rodada!.PassaEm);
    }

    [Fact]
    public void QuemSaiDaSalaSaiDaPartida()
    {
        var mesa = Montar();
        var sai = mesa.Todos[2];

        mesa.Sala.Sair(sai.Token);

        Assert.DoesNotContain(sai.Id, mesa.Fodinha.OrdemDaMao);
        mesa.Sala.Sair(mesa.Todos[1].Token);
        Assert.Equal(FaseDaSala.Revelada, mesa.Sala.Fase);
        Assert.Equal([mesa.Todos[0].Id], mesa.Sala.Rodada!.Revelacao!.Escolhidos);
    }

    [Fact]
    public void ComSoUmCelularOnlineAPartidaComecaComTodosDaSala()
    {
        var relogio = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var sala = new Sala("ABCD", new Baralho([Partida]), new Random(4), relogio);
        var todos = new[] { "Ana", "Beto", "Caio" }.Select(n => sala.Entrar(n, false)).ToArray();
        sala.Configurar(todos[0].Token, new ConfiguracaoDoJogo(NivelDaCarta.Leve, [ModoDeJogo.Fodinha], ZonaSegura: true,
            PassarSozinho: false));
        sala.Comecar(todos[0].Token);
        // Só o celular da Ana continua consultando: Beto e Caio caem.
        for (var i = 0; i < 60; i++)
        {
            relogio.Advance(TimeSpan.FromSeconds(5));
            sala.Visao(todos[0].Token);
        }

        sala.Proxima(todos[0].Token, sala.Rodada!.Numero);

        Assert.Equal(3, sala.Rodada!.Fodinha!.OrdemDaMao.Count);
    }

    [Fact]
    public void AFodinhaNaoSaiNoTiraEssa()
    {
        var mesa = Montar();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.Tirar(mesa.Todos[0].Token, mesa.Rodada));
        Assert.Equal("A Fodinha não sai do baralho: para parar, troque o jogo ou encerre a noite.", erro.Message);
    }

    [Fact]
    public void OBancoTemACartaDaFodinha()
    {
        var cartas = CatalogoDeCartas.Carregar().Cartas.Where(c => c.Modo == ModoDeJogo.Fodinha).ToList();

        Assert.Single(cartas);
        Assert.Equal("fo-001", cartas[0].Id);
    }
}
