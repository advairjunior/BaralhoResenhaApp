using BaralhoResenhaApp.Api.Dominio;
using BaralhoResenhaApp.Api.Infraestrutura;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// 🃏 Truco na sala: a carta é a partida inteira e só sai sozinha. Com 4 ou mais na sala,
/// joga uma dupla contra outra; com 2 ou 3, um contra um. Na partida seguinte, entra quem
/// ficou de fora. Quem perde a mão bebe (1 gole; mão trucada, 2).
/// </summary>
public sealed class TrucoNaSalaTestes
{
    private static readonly Carta Partida = new("tc-001", ModoDeJogo.Truco, NivelDaCarta.Leve,
        "Truco: manilha da virada, partida até 12.");

    private static readonly Carta EuNunca = new("en-1", ModoDeJogo.EuNunca, NivelDaCarta.Leve, "Eu nunca dormi no cinema.");

    private sealed record Mesa(Sala Sala, Jogador[] Todos)
    {
        public int Rodada => Sala.Rodada!.Numero;
        public Truco Truco => Sala.Rodada!.Truco!;
        public TrucoVisivel Visao(Jogador jogador) => Sala.Visao(jogador.Token).Rodada!.Truco!;
        public Jogador Quem(Guid id) => Todos.Single(j => j.Id == id);
        public Jogador DaVez => Quem(Truco.Vez!.Value);

        /// <summary>Joga a mão até acabar, cada um com a primeira carta.</summary>
        public void JogarAMao()
        {
            if (Truco.Fase == FaseDoTruco.MaoDeOnze)
                Sala.DecidirMaoDeOnze(Quem(Truco.Time(Truco.TimeNaMaoDeOnze!.Value)[0]).Token, Rodada, jogar: true);
            while (Truco.Fase == FaseDoTruco.Jogando) Sala.JogarNoTruco(DaVez.Token, Rodada, 0);
        }
    }

    private static Mesa Montar(int pessoas = 4, bool semAlcool = false, bool passarSozinho = false)
    {
        var sala = new Sala("ABCD", new Baralho([Partida, EuNunca]), new Random(4));
        var todos = new[] { "Ana", "Beto", "Caio", "Dani", "Edu" }.Take(pessoas).Select(n => sala.Entrar(n, false)).ToArray();
        sala.Configurar(todos[0].Token, new ConfiguracaoDoJogo(NivelDaCarta.Leve, [ModoDeJogo.Truco], ZonaSegura: true,
            PassarSozinho: passarSozinho, SemAlcool: semAlcool));
        sala.Comecar(todos[0].Token);
        return new Mesa(sala, todos);
    }

    [Fact]
    public void SoSaiQuandoEOUnicoJogoEscolhido()
    {
        var baralho = new Baralho([Partida, EuNunca]);
        var sorteio = new Random(2);
        var misturado = new ConfiguracaoDoJogo(NivelDaCarta.Leve, [ModoDeJogo.Truco, ModoDeJogo.EuNunca], ZonaSegura: true);

        Assert.All(Enumerable.Range(0, 100), _ =>
            Assert.Equal(ModoDeJogo.EuNunca, baralho.Sortear(misturado, new HashSet<string>(), 4, false, sorteio)!.Modo));
        Assert.Equal(ModoDeJogo.Truco,
            baralho.Sortear(misturado with { Modos = [ModoDeJogo.Truco] }, new HashSet<string>(), 2, false, sorteio)!.Modo);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(4, 4)]
    [InlineData(5, 4)]
    public void ComQuatroOuMaisEDuplaSenaoUmContraUm(int pessoas, int naMesa)
    {
        var mesa = Montar(pessoas);

        Assert.Equal(naMesa, mesa.Truco.Ordem.Count);
    }

    [Fact]
    public void NaPartidaSeguinteEntraQuemFicouDeFora()
    {
        var mesa = Montar(3);
        var deFora = mesa.Todos.Single(j => !mesa.Truco.Ordem.Contains(j.Id));
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.JogarNoTruco(deFora.Token, mesa.Rodada, 0));
        Assert.Equal("Você está de fora desta partida: entra na próxima.", erro.Message);

        mesa.Sala.Proxima(mesa.Todos[0].Token, mesa.Rodada);

        Assert.Contains(deFora.Id, mesa.Truco.Ordem);
    }

    [Fact]
    public void CadaUmSoVeAPropriaMao()
    {
        var mesa = Montar();

        foreach (var jogador in mesa.Todos)
        {
            var visao = mesa.Visao(jogador);
            Assert.Equal(mesa.Truco.Maos[jogador.Id].Select(c => c.ToString()), visao.MinhaMao);
            Assert.Empty(visao.MaoDoParceiro);
        }
    }

    [Fact]
    public void NaMaoDeOnzeOParceiroVeAMaoDoOutroENaDeFerroNinguemVeASua()
    {
        var mesa = Montar();
        var ana = mesa.Todos[0];
        var time = mesa.Truco.TimeDe(ana.Id);
        mesa.JogarAMao();
        mesa.Truco.Pontos[time] = 11;
        mesa.Truco.Pontos[1 - time] = 0;
        mesa.Sala.SeguirNoTruco(ana.Token, mesa.Rodada);

        var parceiro = mesa.Truco.Time(time).Single(id => id != ana.Id);
        Assert.Equal(FaseDoTruco.MaoDeOnze, mesa.Truco.Fase);
        Assert.Equal(mesa.Truco.Maos[parceiro].Select(c => c.ToString()), mesa.Visao(ana).MaoDoParceiro);
        var adversario = mesa.Quem(mesa.Truco.Time(1 - time)[0]);
        Assert.Empty(mesa.Visao(adversario).MaoDoParceiro);
    }

    [Fact]
    public void QuemPerdeAMaoBebe()
    {
        var mesa = Montar(2);

        mesa.JogarAMao();

        var truco = mesa.Truco;
        Assert.Equal(FaseDoTruco.FimDaMao, truco.Fase);
        foreach (var jogador in mesa.Todos)
        {
            var perdeu = truco.PerderamAMao.Contains(jogador.Id);
            Assert.Equal(perdeu ? 1 : 0, jogador.Goles);
            Assert.Equal(perdeu ? 1 : 0, jogador.Pontos);
        }
    }

    [Fact]
    public void MaoTrucadaValeDoisGoles()
    {
        var mesa = Montar(2);
        var pede = mesa.DaVez;
        mesa.Sala.PedirTruco(pede.Token, mesa.Rodada);
        var outro = mesa.Todos.Single(j => j != pede);
        Assert.True(mesa.Visao(outro).PossoResponder);
        Assert.False(mesa.Visao(pede).PossoPedir);
        mesa.Sala.ResponderAoTruco(outro.Token, mesa.Rodada, RespostaAoTruco.Correr);

        // Correu do truco: entrega o que valia antes (1), então é 1 gole.
        Assert.Equal(1, outro.Goles);

        mesa.Sala.SeguirNoTruco(mesa.Todos[0].Token, mesa.Rodada);
        mesa.Sala.PedirTruco(mesa.DaVez.Token, mesa.Rodada);
        mesa.Sala.ResponderAoTruco(mesa.Todos.Single(j => j.Id != mesa.Truco.Pedido!.Por).Token, mesa.Rodada,
            RespostaAoTruco.Aceitar);
        mesa.JogarAMao();
        var perdedor = mesa.Quem(mesa.Truco.PerderamAMao.Single());
        Assert.Equal(perdedor == outro ? 3 : 2, perdedor.Goles);
    }

    [Fact]
    public void SoQuemCriouASalaDaAsCartas()
    {
        var mesa = Montar(2);
        mesa.JogarAMao();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.SeguirNoTruco(mesa.Todos[1].Token, mesa.Rodada));
        Assert.Equal("Só quem criou a sala dá as cartas.", erro.Message);
    }

    [Fact]
    public void OFimDaPartidaMostraQuemVenceuENaoPassaSozinho()
    {
        var mesa = Montar(2, passarSozinho: true);
        mesa.Truco.Pontos[0] = 11;
        mesa.Truco.Pontos[1] = 11;

        while (mesa.Sala.Fase == FaseDaSala.Carta)
        {
            if (mesa.Truco.Fase == FaseDoTruco.FimDaMao) mesa.Sala.SeguirNoTruco(mesa.Todos[0].Token, mesa.Rodada);
            mesa.JogarAMao();
        }

        Assert.Equal(FaseDaSala.Revelada, mesa.Sala.Fase);
        Assert.Equal(mesa.Truco.Vencedores, mesa.Sala.Rodada!.Revelacao!.Escolhidos);
        Assert.Null(mesa.Sala.Rodada!.PassaEm);
    }

    [Fact]
    public void NaSalaSemAlcoolQuemPerdeAPartidaPagaPrenda()
    {
        var mesa = Montar(2, semAlcool: true);
        mesa.Truco.Pontos[0] = 11;
        mesa.Truco.Pontos[1] = 11;

        while (mesa.Sala.Fase == FaseDaSala.Carta)
        {
            if (mesa.Truco.Fase == FaseDoTruco.FimDaMao) mesa.Sala.SeguirNoTruco(mesa.Todos[0].Token, mesa.Rodada);
            mesa.JogarAMao();
        }

        var perdedor = mesa.Truco.Ordem.Single(id => !mesa.Truco.Vencedores.Contains(id));
        Assert.Single(mesa.Visao(mesa.Todos[0]).Prendas[perdedor]);
        // Gole conta prenda: só a do fim, nada por mão perdida.
        Assert.All(mesa.Todos, j => Assert.Equal(j.Id == perdedor ? 1 : 0, j.Goles));
    }

    [Fact]
    public void QuemSaiDaSalaEncerraAPartida()
    {
        var mesa = Montar(2);

        mesa.Sala.Sair(mesa.Todos[1].Token);

        Assert.Equal(FaseDaSala.Revelada, mesa.Sala.Fase);
        Assert.Equal([mesa.Todos[0].Id], mesa.Sala.Rodada!.Revelacao!.Escolhidos);
    }

    [Fact]
    public void OTrucoNaoSaiNoTiraEssa()
    {
        var mesa = Montar(2);

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.Tirar(mesa.Todos[0].Token, mesa.Rodada));
        Assert.Equal("O Truco não sai do baralho: para parar, troque o jogo ou encerre a noite.", erro.Message);
    }

    [Fact]
    public void OBancoTemACartaDoTruco()
    {
        var cartas = CatalogoDeCartas.Carregar().Cartas.Where(c => c.Modo == ModoDeJogo.Truco).ToList();

        Assert.Single(cartas);
        Assert.Equal("tc-001", cartas[0].Id);
    }
}
