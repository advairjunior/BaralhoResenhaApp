namespace BaralhoResenhaApp.Api.Dominio;

/// <summary>
/// ✋ Stop na sala (as regras ficam em <see cref="RodadaDoStop"/>). O rascunho de cada um
/// vai sendo guardado sem avisar a turma; o grito avisa todo mundo. Acabado o tempo,
/// qualquer celular pede a conferência. Quem criou a sala fecha a conta: quem fez menos
/// pontos leva, quem fez mais ganha uma carta na manga.
/// </summary>
public sealed partial class Sala
{
    /// <returns>Se a turma precisa ser avisada agora (alguém gritou Stop).</returns>
    public bool EscreverNoStop(string token, int numeroDaRodada, IReadOnlyList<string> respostas, bool gritar)
    {
        lock (_trinco)
        {
            if (NoStop(token, numeroDaRodada) is not var (jogador, stop)) return false;
            var antes = stop.GritouStop;
            stop.Escrever(jogador.Id, respostas, gritar, _relogio.GetUtcNow());
            UltimaAtividade = _relogio.GetUtcNow();
            return antes is null && stop.GritouStop is not null;
        }
    }

    public void ConferirStop(string token, int numeroDaRodada)
    {
        lock (_trinco)
        {
            if (NoStop(token, numeroDaRodada) is not var (_, stop)) return;
            if (stop.Conferir(_relogio.GetUtcNow())) Tocar();
        }
    }

    public void ContestarNoStop(string token, int numeroDaRodada, Guid autor, int categoria)
    {
        lock (_trinco)
        {
            if (NoStop(token, numeroDaRodada) is not var (jogador, stop)) return;
            stop.Contestar(jogador.Id, autor, categoria);
            Tocar();
        }
    }

    public void FecharStop(string token, int numeroDaRodada)
    {
        lock (_trinco)
        {
            ExigirAnfitriao(token, "Só quem criou a sala fecha a conta.");
            if (NoStop(token, numeroDaRodada) is not var (_, stop)) return;
            stop.Conferir(_relogio.GetUtcNow());
            if (stop.Fase != FaseDoStop.Conferindo)
                throw new AcaoNaoPermitidaException("Espere alguém gritar Stop e o tempo acabar.");
            var pontos = stop.Participantes
                .Where(id => _jogadores.Any(j => j.Id == id))
                .ToDictionary(id => id, stop.Pontos);
            // Todo mundo empatado: ninguém leva, ninguém ganha.
            var empate = pontos.Count < 2 || pontos.Values.Distinct().Count() == 1;
            var perderam = empate ? [] : pontos.Where(p => p.Value == pontos.Values.Min()).Select(p => p.Key).ToList();
            var venceram = empate ? [] : pontos.Where(p => p.Value == pontos.Values.Max()).Select(p => p.Key).ToList();
            foreach (var vencedor in _jogadores.Where(j => venceram.Contains(j.Id))) DarCarta(vencedor);
            foreach (var perdedor in _jogadores.Where(j => perderam.Contains(j.Id))) Punir(perdedor);
            Rodada!.Revelacao = new Revelacao([], [], [], perderam, null) { Escolhidos = venceram };
            Fase = FaseDaSala.Revelada;
            Tocar();
        }
    }

    /// <summary>Segundos até o fim do tempo depois do grito; nulo antes do grito.</summary>
    internal double? RestanteDoStop(RodadaDoStop stop) =>
        stop.TerminaEm is { } fim ? Math.Max(0, (fim - _relogio.GetUtcNow()).TotalSeconds) : null;

    private (Jogador Jogador, RodadaDoStop Stop)? NoStop(string token, int numeroDaRodada)
    {
        var jogador = Reconhecer(token);
        if (!RodadaEmAndamento(numeroDaRodada) || Fase != FaseDaSala.Carta) return null;
        var stop = Rodada!.Stop ?? throw new AcaoNaoPermitidaException("Esta carta não é o Stop.");
        return (jogador, stop);
    }
}
