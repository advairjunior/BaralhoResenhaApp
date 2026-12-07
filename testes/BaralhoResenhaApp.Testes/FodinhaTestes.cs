using BaralhoResenhaApp.Api.Dominio;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// 🃏 Fodinha, do jeito da turma: baralho de 40 cartas, manilha da virada, empate
/// mela, 3 vidas, as mãos sobem e descem, e a mão de 1 carta vai na testa. Quem
/// erra a aposta perde a diferença em vidas; o último vivo vence.
/// </summary>
public sealed class FodinhaTestes
{
    private static readonly Guid Ana = Guid.NewGuid(), Beto = Guid.NewGuid(), Caio = Guid.NewGuid();
    private static readonly Guid[] Mesa = [Ana, Beto, Caio];

    private static CartaDeBaralho C(string texto) => CartaDeBaralho.Ler(texto);

    private static List<CartaNaMesa> NaMesa(params (Guid Quem, string Carta)[] cartas) =>
        cartas.Select(c => new CartaNaMesa(c.Quem, c.Carta)).ToList();

    /// <summary>Uma mão com cartas escolhidas; Caio dá as cartas, então Ana abre e Caio é o pé.</summary>
    private static Fodinha Mao(string vira, string[] ana, string[] beto, string[] caio)
    {
        var fodinha = new Fodinha(Mesa, new Random(1));
        fodinha.Dar(Caio, C(vira), new Dictionary<Guid, IReadOnlyList<CartaDeBaralho>>
        {
            [Ana] = ana.Select(C).ToList(), [Beto] = beto.Select(C).ToList(), [Caio] = caio.Select(C).ToList(),
        });
        return fodinha;
    }

    [Theory]
    [InlineData("7♥", "Q")]
    [InlineData("K♣", "A")]
    [InlineData("3♦", "4")]
    [InlineData("Q♠", "J")]
    public void AManilhaEACartaSeguinteAVira(string vira, string manilha)
    {
        var fodinha = Mao(vira, ["4♦"], ["5♦"], ["6♦"]);

        Assert.Equal(manilha, fodinha.Manilha);
    }

    [Fact]
    public void ManilhaGanhaDeTudoEEntreElasMandaONaipe()
    {
        // Manilha 4: zap (paus) > copas > espadas > ouros, e a pior manilha ainda ganha do 3.
        Assert.Equal(Beto, Fodinha.Vencedor(NaMesa((Ana, "4♥"), (Beto, "4♣"), (Caio, "3♠")), "4"));
        Assert.Equal(Ana, Fodinha.Vencedor(NaMesa((Ana, "4♦"), (Beto, "3♣"), (Caio, "2♣")), "4"));
        Assert.Equal(Caio, Fodinha.Vencedor(NaMesa((Ana, "4♦"), (Beto, "4♠"), (Caio, "4♥")), "4"));
    }

    [Fact]
    public void ForaAManilhaValeAOrdemDoTrucoSemNaipe()
    {
        Assert.Equal(Caio, Fodinha.Vencedor(NaMesa((Ana, "A♣"), (Beto, "K♣"), (Caio, "2♦")), "5"));
        Assert.Equal(Ana, Fodinha.Vencedor(NaMesa((Ana, "Q♦"), (Beto, "7♣"), (Caio, "4♣")), "5"));
    }

    [Fact]
    public void EmpateMelaEGanhaAMaiorQueSobrou()
    {
        Assert.Equal(Caio, Fodinha.Vencedor(NaMesa((Ana, "K♠"), (Beto, "K♥"), (Caio, "5♣")), "4"));
    }

    [Fact]
    public void MelouTudoNinguemLevaAVaza()
    {
        Assert.Null(Fodinha.Vencedor(NaMesa((Ana, "K♠"), (Beto, "K♥")), "4"));
    }

    [Fact]
    public void APrimeiraMaoTemUmaCartaParaCadaUmEAbreQuemEstaDepoisDeQuemDeu()
    {
        var fodinha = new Fodinha(Mesa, new Random(3));

        Assert.Equal(1, fodinha.CartasNaMao);
        Assert.All(Mesa, j => Assert.Single(fodinha.Maos[j]));
        Assert.Equal(FaseDaFodinha.Apostando, fodinha.Fase);
        Assert.Equal(fodinha.OrdemDaMao[0], fodinha.Vez);
        Assert.Equal(fodinha.Distribuidor, fodinha.OrdemDaMao[^1]);
        Assert.All(Mesa, j => Assert.Equal(Fodinha.VidasIniciais, fodinha.Vidas[j]));
        // As 3 cartas da mão e a vira saem do mesmo baralho, sem repetir.
        var todas = fodinha.Maos.Values.SelectMany(m => m).Append(fodinha.Vira).ToList();
        Assert.Equal(todas.Count, todas.Distinct().Count());
    }

    [Fact]
    public void OPeNaoPodeFecharAConta()
    {
        var fodinha = Mao("7♥", ["3♦"], ["5♦"], ["6♦"]);
        fodinha.Apostar(Ana, 0);
        fodinha.Apostar(Beto, 0);

        Assert.Equal(1, fodinha.ApostaProibida);
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => fodinha.Apostar(Caio, 1));
        Assert.Equal("Você é o pé: não pode apostar 1, senão a conta fecha.", erro.Message);
        fodinha.Apostar(Caio, 0);
        Assert.Equal(FaseDaFodinha.Jogando, fodinha.Fase);
        Assert.Equal(Ana, fodinha.Vez);
    }

    [Fact]
    public void SoApostaEJogaNaSuaVez()
    {
        var fodinha = Mao("7♥", ["3♦"], ["5♦"], ["6♦"]);

        Assert.Throws<AcaoNaoPermitidaException>(() => fodinha.Apostar(Beto, 0));
        Assert.Throws<AcaoNaoPermitidaException>(() => fodinha.Apostar(Ana, 2));
        Assert.Throws<AcaoNaoPermitidaException>(() => fodinha.Jogar(Ana, 0));
    }

    [Fact]
    public void QuemErraAApostaPerdeADiferencaEmVidas()
    {
        // Manilha Q. Ana tem o 3 e o zap: faz as duas vazas.
        var fodinha = Mao("7♥", ["3♦", "Q♣"], ["5♦", "6♠"], ["4♥", "A♠"]);
        fodinha.Apostar(Ana, 0);
        fodinha.Apostar(Beto, 1);
        fodinha.Apostar(Caio, 0);

        fodinha.Jogar(Ana, 1); // zap
        fodinha.Jogar(Beto, 0);
        fodinha.Jogar(Caio, 0);
        Assert.Equal(Ana, fodinha.UltimaVaza!.Vencedor);
        Assert.Equal(Ana, fodinha.Vez);
        fodinha.Jogar(Ana, 0); // 3
        fodinha.Jogar(Beto, 0);
        fodinha.Jogar(Caio, 0);

        Assert.Equal(FaseDaFodinha.FimDaMao, fodinha.Fase);
        Assert.Equal(2, fodinha.Vazas[Ana]);
        Assert.Equal(2, fodinha.Perdas[Ana]);
        Assert.Equal(1, fodinha.Perdas[Beto]);
        Assert.False(fodinha.Perdas.ContainsKey(Caio));
        Assert.Equal(1, fodinha.Vidas[Ana]);
        Assert.Equal(2, fodinha.Vidas[Beto]);
        Assert.Equal(3, fodinha.Vidas[Caio]);
    }

    [Fact]
    public void QuandoMelaAMaiorQueSobrouLevaEAbreAProxima()
    {
        var fodinha = Mao("7♥", ["K♦", "4♦"], ["K♠", "5♠"], ["A♣", "6♣"]);
        fodinha.Apostar(Ana, 0);
        fodinha.Apostar(Beto, 0);
        fodinha.Apostar(Caio, 1);

        fodinha.Jogar(Ana, 0);
        fodinha.Jogar(Beto, 0);
        fodinha.Jogar(Caio, 1); // 6: os dois K melam e o 6 leva
        Assert.Equal(Caio, fodinha.UltimaVaza!.Vencedor);

        var mela = Mao("7♥", ["K♦", "4♦"], ["K♠", "5♠"], ["4♣", "6♣"]);
        mela.Apostar(Ana, 0);
        mela.Apostar(Beto, 0);
        mela.Apostar(Caio, 0);
        mela.Jogar(Ana, 1); // 4
        mela.Jogar(Beto, 1); // 5
        mela.Jogar(Caio, 0); // 4: os dois 4 melam, o 5 leva
        Assert.Equal(Beto, mela.UltimaVaza!.Vencedor);
        Assert.Equal(Beto, mela.Vez);
    }

    [Theory]
    [InlineData(1, true, 6, 2, true)]
    [InlineData(5, true, 6, 6, true)]
    [InlineData(6, true, 6, 5, false)]
    [InlineData(2, false, 6, 1, false)]
    [InlineData(1, false, 6, 2, true)]
    [InlineData(6, false, 4, 4, false)]
    public void AsMaosSobemEDescem(int atual, bool subindo, int maximo, int proxima, bool continuaSubindo)
    {
        Assert.Equal((proxima, continuaSubindo), Fodinha.ProximoTamanho(atual, subindo, maximo));
    }

    [Fact]
    public void AMaoSeguinteRodaQuemDaECresceUmaCarta()
    {
        var fodinha = new Fodinha(Mesa, new Random(5));
        var deuAntes = fodinha.Distribuidor;
        JogarAMaoInteira(fodinha);

        fodinha.ProximaMao();

        Assert.Equal(2, fodinha.CartasNaMao);
        Assert.NotEqual(deuAntes, fodinha.Distribuidor);
        Assert.All(fodinha.OrdemDaMao, j => Assert.Equal(2, fodinha.Maos[j].Count));
    }

    [Fact]
    public void QuemFicaSemVidaSaiEOUltimoVivoVence()
    {
        var fodinha = Mao("7♥", ["3♦", "Q♣"], ["5♦", "6♠"], ["4♥", "A♠"]);
        fodinha.Vidas[Ana] = 2;
        fodinha.Vidas[Beto] = 1;
        fodinha.Apostar(Ana, 0);
        fodinha.Apostar(Beto, 1);
        fodinha.Apostar(Caio, 0);
        for (var vaza = 0; vaza < 2; vaza++)
        {
            fodinha.Jogar(Ana, 0);
            fodinha.Jogar(Beto, 0);
            fodinha.Jogar(Caio, 0);
        }

        Assert.Equal(FaseDaFodinha.Fim, fodinha.Fase);
        Assert.Equal([Caio], fodinha.Vencedores);
        Assert.Equal([Caio], fodinha.Vivos);
    }

    [Fact]
    public void SeTodoMundoMorreJuntoVenceQuemFicouMenosNegativo()
    {
        var fodinha = Mao("7♥", ["3♦", "Q♣"], ["5♦", "6♠"], ["4♥", "A♠"]);
        fodinha.Vidas[Ana] = 1;
        fodinha.Vidas[Beto] = 1;
        fodinha.Vidas[Caio] = 1;
        fodinha.Apostar(Ana, 0);
        fodinha.Apostar(Beto, 1);
        fodinha.Apostar(Caio, 2);
        for (var vaza = 0; vaza < 2; vaza++)
        {
            fodinha.Jogar(Ana, 0);
            fodinha.Jogar(Beto, 0);
            fodinha.Jogar(Caio, 0);
        }

        Assert.Equal(FaseDaFodinha.Fim, fodinha.Fase);
        Assert.Equal([Beto], fodinha.Vencedores);
    }

    [Fact]
    public void QuemSaiDaSalaNoMeioDaMaoAMaoEDadaDeNovo()
    {
        var fodinha = new Fodinha(Mesa, new Random(5));
        var sai = fodinha.OrdemDaMao[1];

        fodinha.Sair(sai);

        Assert.DoesNotContain(sai, fodinha.OrdemDaMao);
        Assert.Equal(2, fodinha.OrdemDaMao.Count);
        Assert.Equal(FaseDaFodinha.Apostando, fodinha.Fase);
        fodinha.Sair(fodinha.OrdemDaMao[0]);
        Assert.Equal(FaseDaFodinha.Fim, fodinha.Fase);
    }

    /// <summary>Aposta 0 para todos (o pé aposta o que puder) e cada um joga a primeira carta.</summary>
    internal static void JogarAMaoInteira(Fodinha fodinha)
    {
        while (fodinha.Fase == FaseDaFodinha.Apostando)
            fodinha.Apostar(fodinha.Vez!.Value, fodinha.ApostaProibida == 0 ? 1 : 0);
        while (fodinha.Fase == FaseDaFodinha.Jogando)
            fodinha.Jogar(fodinha.Vez!.Value, 0);
    }
}
