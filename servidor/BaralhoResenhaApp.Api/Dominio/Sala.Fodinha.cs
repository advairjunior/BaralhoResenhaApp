namespace BaralhoResenhaApp.Api.Dominio;

/// <summary>
/// 🃏 Fodinha na sala: a carta é a partida inteira (as regras ficam em <see cref="Fodinha"/>).
/// Cada um aposta e joga do próprio celular, na sua vez. Quem criou a sala dá as cartas
/// da mão seguinte. Vida perdida é gole de verdade, na hora (na sala sem álcool, uma
/// prenda por vida). Quando sobra um vivo, a carta se revela com quem venceu.
/// </summary>
public sealed partial class Sala
{
    public void ApostarNaFodinha(string token, int numeroDaRodada, int vazas)
    {
        lock (_trinco)
        {
            if (NaFodinha(token, numeroDaRodada) is not var (jogador, fodinha)) return;
            fodinha.Apostar(jogador.Id, vazas);
            Tocar();
        }
    }

    /// <param name="carta">A posição da carta na mão (na testa, sempre 0).</param>
    public void JogarNaFodinha(string token, int numeroDaRodada, int carta)
    {
        lock (_trinco)
        {
            if (NaFodinha(token, numeroDaRodada) is not var (jogador, fodinha)) return;
            fodinha.Jogar(jogador.Id, carta);
            if (fodinha.Fase is FaseDaFodinha.FimDaMao or FaseDaFodinha.Fim) CobrarAMao(fodinha);
            Tocar();
        }
    }

    /// <summary>Dá as cartas da mão seguinte, depois de todo mundo ver quem perdeu vida.</summary>
    public void SeguirNaFodinha(string token, int numeroDaRodada)
    {
        lock (_trinco)
        {
            ExigirAnfitriao(token, "Só quem criou a sala dá as cartas.");
            if (NaFodinha(token, numeroDaRodada) is not var (_, fodinha)) return;
            fodinha.ProximaMao();
            Rodada!.PrendasDaMao.Clear();
            Tocar();
        }
    }

    private (Jogador Jogador, Fodinha Fodinha)? NaFodinha(string token, int numeroDaRodada)
    {
        var jogador = Reconhecer(token);
        if (!RodadaEmAndamento(numeroDaRodada) || Fase != FaseDaSala.Carta) return null;
        var fodinha = Rodada!.Fodinha ?? throw new AcaoNaoPermitidaException("Esta carta não é a Fodinha.");
        if (!fodinha.Vidas.ContainsKey(jogador.Id))
            throw new AcaoNaoPermitidaException("Você chegou depois: entra na próxima partida.");
        return (jogador, fodinha);
    }

    /// <summary>Cada vida perdida é um gole de verdade (ou uma prenda, na sala sem álcool).</summary>
    private void CobrarAMao(Fodinha fodinha)
    {
        var rodada = Rodada!;
        foreach (var (id, perda) in fodinha.Perdas)
        {
            if (_jogadores.FirstOrDefault(j => j.Id == id) is not { } jogador) continue;
            jogador.Pontos += perda;
            if (!SoPontos(jogador)) jogador.Goles += perda;
            if (Configuracao.SemAlcool) rodada.PrendasDaMao[id] = SortearPrendas(rodada, perda);
        }
        if (fodinha.Fase == FaseDaFodinha.Fim) TerminarAFodinha(fodinha);
    }

    private void TerminarAFodinha(Fodinha fodinha)
    {
        Rodada!.Revelacao = new Revelacao([], [], [], [], null) { Escolhidos = fodinha.Vencedores };
        Fase = FaseDaSala.Revelada;
    }

    /// <summary>Saiu da sala no meio da partida: sai da Fodinha também.</summary>
    private void TirarDaFodinha(Jogador jogador)
    {
        if (Fase != FaseDaSala.Carta || Rodada?.Fodinha is not { } fodinha) return;
        fodinha.Sair(jogador.Id);
        if (fodinha.Fase == FaseDaFodinha.Fim) TerminarAFodinha(fodinha);
    }
}
