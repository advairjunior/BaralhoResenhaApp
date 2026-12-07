using BaralhoResenhaApp.Api.Dominio;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// 🐍 Traíra: roda a noite inteira por baixo das cartas. O traíra sabe a palavra-gatilho
/// de cada um; se fizer a pessoa falar a palavra, marca e ela morre. Os inocentes cumprem
/// missões e chamam reuniões para expulsar alguém no voto.
/// </summary>
public sealed class TrairaTestes
{
    private static readonly DateTimeOffset Inicio = new(2026, 12, 7, 22, 0, 0, TimeSpan.Zero);
    private static readonly Guid[] Seis = [.. Enumerable.Range(0, 6).Select(_ => Guid.NewGuid())];

    private static PartidaDoTraira Nova(int pessoas = 6, int semente = 1) =>
        new([.. Seis.Take(pessoas).Concat(Enumerable.Range(0, Math.Max(0, pessoas - 6)).Select(_ => Guid.NewGuid()))],
            new Random(semente), Inicio);

    private static Guid Traira(PartidaDoTraira partida) => partida.Trairas.First();

    private static Guid Inocente(PartidaDoTraira partida, int qual = 0) =>
        partida.Vivos.Where(id => !partida.Trairas.Contains(id)).ElementAt(qual);

    [Fact]
    public void UmTrairaAteSeteEDoisAPartirDeOito()
    {
        Assert.Single(Nova(6).Trairas);
        Assert.Equal(2, Nova(8).Trairas.Count);
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => Nova(3));
        Assert.Equal("O Traíra precisa de pelo menos 4 pessoas.", erro.Message);
    }

    [Fact]
    public void CadaInocenteTemUmaPalavraDiferenteEOTrairaNaoTem()
    {
        var partida = Nova();

        Assert.Equal(5, partida.Palavras.Count);
        Assert.DoesNotContain(Traira(partida), partida.Palavras.Keys);
        Assert.Equal(5, partida.Palavras.Values.Distinct().Count());
    }

    [Fact]
    public void OTrairaSoPegaAlguemDepoisDoPrimeiroIntervalo()
    {
        var partida = Nova();
        var vitima = Inocente(partida);

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => partida.Matar(Traira(partida), vitima, Inicio.AddMinutes(1)));
        Assert.Equal("Calma: você pega alguém de novo em 1:00.", erro.Message);

        partida.Matar(Traira(partida), vitima, Inicio + PartidaDoTraira.PrimeiroAtaque);

        Assert.DoesNotContain(vitima, partida.Vivos);
        var morte = partida.Eventos.Last();
        Assert.Equal(TipoDeEventoDoTraira.Morreu, morte.Tipo);
        Assert.Equal(partida.Palavras[vitima], morte.Palavra);
    }

    [Fact]
    public void DepoisDeUmaMorteOTrairaEsperaOIntervalo()
    {
        var partida = Nova();
        var agora = Inicio + PartidaDoTraira.PrimeiroAtaque;
        partida.Matar(Traira(partida), Inocente(partida), agora);

        Assert.Throws<AcaoNaoPermitidaException>(() => partida.Matar(Traira(partida), Inocente(partida), agora.AddMinutes(1)));
        partida.Matar(Traira(partida), Inocente(partida), agora + PartidaDoTraira.Intervalo);

        Assert.Equal(4, partida.Vivos.Count);
    }

    [Fact]
    public void SoOTrairaMataESoMataInocenteVivo()
    {
        var partida = Nova();
        var agora = Inicio + PartidaDoTraira.PrimeiroAtaque;

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => partida.Matar(Inocente(partida), Inocente(partida, 1), agora));
        Assert.Equal("Só o traíra faz isso.", erro.Message);
        Assert.Throws<AcaoNaoPermitidaException>(() => partida.Matar(Traira(partida), Traira(partida), agora));
    }

    [Fact]
    public void MissaoDeInocenteEnheABarraEADoTrairaEDisfarce()
    {
        var partida = Nova();
        var inocente = Inocente(partida);
        var antes = partida.Missoes[inocente];

        partida.CumprirMissao(inocente);
        partida.CumprirMissao(Traira(partida));

        Assert.Equal(1, partida.Progresso);
        Assert.NotEqual(antes, partida.Missoes[inocente]);
        Assert.Equal(5 * PartidaDoTraira.MissoesPorInocente, partida.Meta);
    }

    [Fact]
    public void ABarraCheiaDaAVitoriaAosInocentes()
    {
        var partida = Nova();
        var inocente = Inocente(partida);

        for (var i = 0; i < partida.Meta; i++) partida.CumprirMissao(inocente);

        Assert.Equal(FaseDoTraira.Fim, partida.Fase);
        Assert.Equal(LadoDoTraira.Inocentes, partida.Vencedor);
    }

    [Fact]
    public void NaReuniaoAMaioriaExpulsaEOJogoContaSeEraOTraira()
    {
        var partida = Nova();
        var traira = Traira(partida);
        partida.ChamarReuniao(Inocente(partida));
        Assert.Equal(FaseDoTraira.Reuniao, partida.Fase);

        foreach (var id in partida.Vivos.ToList()) partida.Votar(id, id == traira ? Inocente(partida) : traira);

        Assert.Equal(FaseDoTraira.Fim, partida.Fase);
        Assert.Equal(LadoDoTraira.Inocentes, partida.Vencedor);
        var expulso = partida.Eventos.Last(e => e.Tipo == TipoDeEventoDoTraira.Expulso);
        Assert.Equal(traira, expulso.JogadorId);
        Assert.True(expulso.EraTraira);
    }

    [Fact]
    public void EmpateOuPularGanhaENinguemSai()
    {
        var partida = Nova();
        partida.ChamarReuniao(Inocente(partida));

        foreach (var id in partida.Vivos.ToList()) partida.Votar(id, null);

        Assert.Equal(FaseDoTraira.Jogando, partida.Fase);
        Assert.Equal(6, partida.Vivos.Count);
        Assert.Equal(TipoDeEventoDoTraira.NinguemSaiu, partida.Eventos.Last().Tipo);
    }

    [Fact]
    public void ExpulsarInocenteDizQuemVotouNele()
    {
        var partida = Nova();
        var alvo = Inocente(partida);
        partida.ChamarReuniao(Inocente(partida, 1));

        foreach (var id in partida.Vivos.ToList()) partida.Votar(id, id == alvo ? null : alvo);

        var resultado = partida.UltimaReuniao!;
        Assert.Equal(alvo, resultado.Expulso);
        Assert.False(resultado.EraTraira);
        Assert.Equal(5, resultado.VotaramNoExpulso.Count);
    }

    [Fact]
    public void CadaUmChamaUmaReuniaoPorPartida()
    {
        var partida = Nova();
        var quem = Inocente(partida);
        partida.ChamarReuniao(quem);
        partida.EncerrarReuniao();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => partida.ChamarReuniao(quem));
        Assert.Equal("Você já chamou sua reunião nesta partida.", erro.Message);
    }

    [Fact]
    public void MortoNaoChamaReuniaoNemVotaMasCumpreMissao()
    {
        var partida = Nova();
        var morto = Inocente(partida);
        partida.Matar(Traira(partida), morto, Inicio + PartidaDoTraira.PrimeiroAtaque);

        Assert.Throws<AcaoNaoPermitidaException>(() => partida.ChamarReuniao(morto));
        partida.CumprirMissao(morto);
        Assert.Equal(1, partida.Progresso);
        partida.ChamarReuniao(Inocente(partida));
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => partida.Votar(morto, null));
        Assert.Equal("Fantasma não vota.", erro.Message);
    }

    [Fact]
    public void NaReuniaoNaoDaParaMatar()
    {
        var partida = Nova();
        partida.ChamarReuniao(Inocente(partida));

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() =>
            partida.Matar(Traira(partida), Inocente(partida), Inicio.AddHours(1)));
        Assert.Equal("Agora é reunião: ninguém pega ninguém.", erro.Message);
    }

    [Fact]
    public void OTrairaVenceQuandoEmpataEmNumeroComOsInocentes()
    {
        var partida = Nova(4);
        var traira = Traira(partida);
        var agora = Inicio + PartidaDoTraira.PrimeiroAtaque;

        partida.Matar(traira, Inocente(partida), agora);
        Assert.Equal(FaseDoTraira.Jogando, partida.Fase);
        partida.Matar(traira, Inocente(partida), agora + PartidaDoTraira.Intervalo);

        Assert.Equal(FaseDoTraira.Fim, partida.Fase);
        Assert.Equal(LadoDoTraira.Trairas, partida.Vencedor);
    }

    [Fact]
    public void QuemSaiDaSalaSaiDaPartida()
    {
        var partida = Nova(4);

        partida.Sair(Traira(partida));

        Assert.Equal(LadoDoTraira.Inocentes, partida.Vencedor);
    }

    [Fact]
    public void ABarraQueATurmaVeSoAtualizaNaReuniao()
    {
        // Ao vivo, quem olhasse a barra veria que a "missão" do traíra não mexe nada.
        var partida = Nova();
        partida.CumprirMissao(Inocente(partida));
        Assert.Equal(0, partida.ProgressoVisivel);

        partida.ChamarReuniao(Inocente(partida));

        Assert.Equal(1, partida.ProgressoVisivel);
    }

    [Fact]
    public void OResultadoDaReuniaoMostraOVotoDeCadaUm()
    {
        var partida = Nova();
        var alvo = Inocente(partida);
        partida.ChamarReuniao(alvo);

        foreach (var id in partida.Vivos.ToList()) partida.Votar(id, id == alvo ? null : alvo);

        Assert.Equal(6, partida.UltimaReuniao!.Votos.Count);
        Assert.Null(partida.UltimaReuniao.Votos[alvo]);
    }

    [Fact]
    public void FaltaParaOProximoAtaque()
    {
        var partida = Nova();

        Assert.Equal(PartidaDoTraira.PrimeiroAtaque, partida.FaltaParaAtacar(Traira(partida), Inicio));
        Assert.Equal(TimeSpan.Zero, partida.FaltaParaAtacar(Traira(partida), Inicio.AddHours(1)));
    }
}
