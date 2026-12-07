using BaralhoResenhaApp.Api.Dominio;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// 🃏 Truco paulista: manilha da virada, 3 cartas, melhor de 3 vazas, partida até 12.
/// Truco vale 3, seis, nove e doze; quem corre entrega o que valia. Mão de onze: o time
/// com 11 decide se joga (vale 3) ou corre (o outro leva 1); 11 a 11 é mão de ferro, no escuro.
/// </summary>
public sealed class TrucoTestes
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid(), D = Guid.NewGuid();

    private static CartaDeBaralho Carta(string texto) => CartaDeBaralho.Ler(texto);

    private static IReadOnlyList<CartaDeBaralho> Mao(params string[] cartas) => cartas.Select(Carta).ToList();

    /// <summary>Dupla: A e C contra B e D. Quem deu é D, então A abre. Vira 7♥: manilha Q.</summary>
    private static Truco Dupla(
        IReadOnlyList<CartaDeBaralho>? a = null, IReadOnlyList<CartaDeBaralho>? b = null,
        IReadOnlyList<CartaDeBaralho>? c = null, IReadOnlyList<CartaDeBaralho>? d = null)
    {
        var truco = new Truco([A, B, C, D], new Random(1));
        truco.Dar(D, Carta("7♥"), new Dictionary<Guid, IReadOnlyList<CartaDeBaralho>>
        {
            [A] = a ?? Mao("4♦", "5♦", "6♦"),
            [B] = b ?? Mao("4♠", "5♠", "6♠"),
            [C] = c ?? Mao("4♥", "5♥", "6♥"),
            [D] = d ?? Mao("4♣", "5♣", "6♣"),
        });
        return truco;
    }

    /// <summary>Cada um, na vez, joga a primeira carta da mão.</summary>
    private static void JogarAVaza(Truco truco)
    {
        for (var i = 0; i < truco.Ordem.Count; i++) truco.Jogar(truco.Vez!.Value, 0);
    }

    [Fact]
    public void ADuplaSentaAlternadaEQuemSegueQuemDeuAbre()
    {
        var truco = Dupla();

        Assert.Equal(0, truco.TimeDe(A));
        Assert.Equal(1, truco.TimeDe(B));
        Assert.Equal(0, truco.TimeDe(C));
        Assert.Equal([A, C], truco.Time(0));
        Assert.Equal(A, truco.Vez);
        Assert.Equal("Q", truco.Manilha);
        Assert.Equal(1, truco.Valor);
    }

    [Fact]
    public void SoJogaQuemEstaNaVez()
    {
        var truco = Dupla();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => truco.Jogar(B, 0));
        Assert.Equal("Espere a sua vez de jogar.", erro.Message);
        truco.Jogar(A, 2);
        Assert.Equal(B, truco.Vez);
        Assert.Equal(["4♦", "5♦"], truco.Maos[A].Select(c => c.ToString()));
    }

    [Fact]
    public void AMaiorCartaLevaAVazaParaOTimeEQuemLevouAbreAProxima()
    {
        var truco = Dupla(a: Mao("3♦", "4♦", "4♦"), c: Mao("Q♦", "5♥", "6♥"));

        JogarAVaza(truco);

        // Q é manilha: ganha do 3. Quem jogou a Q foi C.
        Assert.Equal(0, truco.Vazas[0].Time);
        Assert.Equal(C, truco.Vez);
    }

    [Fact]
    public void EntreManilhasOZapGanha()
    {
        var truco = Dupla(a: Mao("Q♥", "4♦", "4♦"), b: Mao("Q♣", "4♠", "4♠"));

        JogarAVaza(truco);

        Assert.Equal(1, truco.Vazas[0].Time);
    }

    [Fact]
    public void CartasIguaisDeTimesDiferentesEmpatamAVaza()
    {
        var truco = Dupla(a: Mao("3♦", "4♦", "4♦"), b: Mao("3♠", "4♠", "4♠"));

        JogarAVaza(truco);

        Assert.Null(truco.Vazas[0].Time);
        // Empatou: quem abriu abre de novo.
        Assert.Equal(A, truco.Vez);
    }

    [Theory]
    // Ganhou as duas primeiras: acabou.
    [InlineData(new[] { 0, 0 }, 0)]
    // Uma para cada: a terceira decide.
    [InlineData(new[] { 0, 1, 1 }, 1)]
    // Empatou a primeira: quem ganhar a segunda leva.
    [InlineData(new[] { -1, 1 }, 1)]
    // Empatou a segunda ou a terceira: leva quem fez a primeira.
    [InlineData(new[] { 0, -1 }, 0)]
    [InlineData(new[] { 1, 0, -1 }, 1)]
    // Empatou tudo: ninguém leva.
    [InlineData(new[] { -1, -1, -1 }, -1)]
    public void QuemLevaAMao(int[] vazas, int esperado)
    {
        var (acabou, time) = Truco.VencedorDaMao(vazas.Select(v => v < 0 ? (int?)null : v).ToList());

        Assert.True(acabou);
        Assert.Equal(esperado < 0 ? null : esperado, time);
    }

    [Theory]
    [InlineData(new[] { 0 })]
    [InlineData(new[] { 0, 1 })]
    [InlineData(new[] { -1, -1 })]
    public void AMaoAindaNaoAcabou(int[] vazas)
    {
        Assert.False(Truco.VencedorDaMao(vazas.Select(v => v < 0 ? (int?)null : v).ToList()).Acabou);
    }

    [Fact]
    public void QuemGanhaAMaoLevaUmTento()
    {
        var truco = Dupla(a: Mao("3♦", "3♦", "4♦"));

        JogarAVaza(truco);
        JogarAVaza(truco);

        Assert.Equal(FaseDoTruco.FimDaMao, truco.Fase);
        Assert.Equal(0, truco.VenceuAMao);
        Assert.Equal([1, 0], truco.Pontos);
    }

    [Fact]
    public void TrucoAceitoValeTresESeisNoveDoze()
    {
        var truco = Dupla();

        truco.PedirTruco(A);
        Assert.Equal(new PedidoDeTruco(0, A, 3), truco.Pedido);
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => truco.Responder(C, RespostaAoTruco.Aceitar));
        Assert.Equal("Quem responde é o outro time.", erro.Message);
        Assert.Throws<AcaoNaoPermitidaException>(() => truco.Jogar(A, 0));

        truco.Responder(D, RespostaAoTruco.Aumentar);
        Assert.Equal(3, truco.Valor);
        Assert.Equal(new PedidoDeTruco(1, D, 6), truco.Pedido);
        truco.Responder(C, RespostaAoTruco.Aceitar);

        Assert.Equal(6, truco.Valor);
        Assert.Null(truco.Pedido);
        // Quem pediu por último não pede de novo: agora só o time de A pode pedir nove.
        truco.Jogar(A, 0);
        var deNovo = Assert.Throws<AcaoNaoPermitidaException>(() => truco.PedirTruco(B));
        Assert.Equal("Seu time já pediu: agora é a vez do outro aumentar.", deNovo.Message);
    }

    [Fact]
    public void QuemCorreEntregaOQueValiaAntes()
    {
        var truco = Dupla();
        truco.PedirTruco(A);
        truco.Responder(B, RespostaAoTruco.Aumentar);

        truco.Responder(A, RespostaAoTruco.Correr);

        Assert.Equal(FaseDoTruco.FimDaMao, truco.Fase);
        Assert.True(truco.Correu);
        Assert.Equal(1, truco.VenceuAMao);
        Assert.Equal([0, 3], truco.Pontos);
    }

    [Fact]
    public void SoPedeTrucoNaPropriaVez()
    {
        var truco = Dupla();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => truco.PedirTruco(B));
        Assert.Equal("Peça truco na sua vez de jogar.", erro.Message);
    }

    [Fact]
    public void ADozeNaoSobeMais()
    {
        var truco = Dupla();
        truco.PedirTruco(A);
        truco.Responder(B, RespostaAoTruco.Aumentar);
        truco.Responder(A, RespostaAoTruco.Aumentar);
        truco.Responder(B, RespostaAoTruco.Aumentar);

        Assert.Equal(new PedidoDeTruco(1, B, 12), truco.Pedido);
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => truco.Responder(A, RespostaAoTruco.Aumentar));
        Assert.Equal("Doze é o máximo.", erro.Message);
    }

    [Fact]
    public void ChegandoADozeAcabaAPartida()
    {
        var truco = Dupla(a: Mao("3♦", "3♦", "4♦"));
        truco.Pontos[0] = 10;
        truco.PedirTruco(A);
        truco.Responder(B, RespostaAoTruco.Aceitar);

        JogarAVaza(truco);
        JogarAVaza(truco);

        Assert.Equal(FaseDoTruco.Fim, truco.Fase);
        Assert.Equal([A, C], truco.Vencedores);
    }

    [Fact]
    public void NaMaoDeOnzeOTimeDecideEOParceiroVeAMao()
    {
        var truco = new Truco([A, B, C, D], new Random(1));
        truco.Pontos[0] = 11;
        truco.Dar(D, Carta("7♥"), new Dictionary<Guid, IReadOnlyList<CartaDeBaralho>>
        {
            [A] = Mao("4♦", "5♦", "6♦"), [B] = Mao("4♠", "5♠", "6♠"),
            [C] = Mao("4♥", "5♥", "6♥"), [D] = Mao("4♣", "5♣", "6♣"),
        });

        Assert.Equal(FaseDoTruco.MaoDeOnze, truco.Fase);
        Assert.Equal(0, truco.TimeNaMaoDeOnze);
        Assert.Throws<AcaoNaoPermitidaException>(() => truco.Jogar(A, 0));
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => truco.DecidirMaoDeOnze(B, jogar: true));
        Assert.Equal("Quem decide a mão de onze é o time que tem 11.", erro.Message);

        truco.DecidirMaoDeOnze(C, jogar: true);

        Assert.Equal(FaseDoTruco.Jogando, truco.Fase);
        Assert.Equal(3, truco.Valor);
        var semTruco = Assert.Throws<AcaoNaoPermitidaException>(() => truco.PedirTruco(A));
        Assert.Equal("Na mão de onze não tem truco.", semTruco.Message);
    }

    [Fact]
    public void CorrerDaMaoDeOnzeDaUmTentoAoOutroTime()
    {
        var truco = new Truco([A, B], new Random(1));
        truco.Pontos[1] = 11;
        truco.Dar(A, Carta("7♥"), new Dictionary<Guid, IReadOnlyList<CartaDeBaralho>>
        {
            [A] = Mao("4♦", "5♦", "6♦"), [B] = Mao("4♠", "5♠", "6♠"),
        });

        truco.DecidirMaoDeOnze(B, jogar: false);

        Assert.Equal([1, 11], truco.Pontos);
        Assert.True(truco.Correu);
    }

    [Fact]
    public void OnzeAOnzeEMaoDeFerro()
    {
        var truco = new Truco([A, B], new Random(1));
        truco.Pontos[0] = 11;
        truco.Pontos[1] = 11;
        truco.Dar(A, Carta("7♥"), new Dictionary<Guid, IReadOnlyList<CartaDeBaralho>>
        {
            [A] = Mao("4♦", "5♦", "6♦"), [B] = Mao("4♠", "5♠", "6♠"),
        });

        Assert.Equal(FaseDoTruco.Jogando, truco.Fase);
        Assert.True(truco.MaoDeFerro);
        Assert.Throws<AcaoNaoPermitidaException>(() => truco.PedirTruco(B));
    }

    [Fact]
    public void AProximaMaoPassaOBaralhoParaOLadoESorteiaDeNovo()
    {
        var truco = Dupla(a: Mao("3♦", "3♦", "4♦"));
        JogarAVaza(truco);
        JogarAVaza(truco);

        truco.ProximaMao();

        Assert.Equal(A, truco.Distribuidor);
        Assert.Equal(B, truco.Vez);
        Assert.Equal(2, truco.Mao);
        Assert.All(truco.Ordem, id => Assert.Equal(3, truco.Maos[id].Count));
        Assert.Equal(1, truco.Valor);
        Assert.Empty(truco.Vazas);
    }

    [Fact]
    public void ADistribuicaoNaoRepeteCarta()
    {
        var truco = new Truco([A, B, C, D], new Random(5));

        var todas = truco.Maos.Values.SelectMany(m => m).Append(truco.Vira).ToList();

        Assert.Equal(13, todas.Distinct().Count());
    }

    [Fact]
    public void SoJogaComDoisOuQuatro()
    {
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => new Truco([A, B, C], new Random(1)));
        Assert.Equal("O truco é de 2 ou de 4 (em dupla).", erro.Message);
    }

    [Fact]
    public void QuemSaiEncerraAPartidaEOOutroTimeVence()
    {
        var truco = Dupla();

        truco.Sair(B);

        Assert.Equal(FaseDoTruco.Fim, truco.Fase);
        Assert.Equal([A, C], truco.Vencedores);
    }
}
