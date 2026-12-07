namespace BaralhoResenhaApp.Api.Dominio;

/// <summary>
/// 🃏 Truco na sala (as regras ficam em <see cref="Truco"/>). Com 4 ou mais na sala, joga
/// uma dupla contra outra; com 2 ou 3, um contra um, e na partida seguinte entra quem
/// ficou de fora. Quem perde a mão bebe na hora: 1 gole, ou 2 se a mão valia 3 ou mais.
/// Na sala sem álcool, só ponto; no fim, quem perdeu a partida paga uma prenda.
/// </summary>
public sealed partial class Sala
{
    /// <summary>Quantas partidas de truco cada um já jogou: quem jogou menos entra primeiro.</summary>
    private readonly Dictionary<Guid, int> _partidasDeTruco = [];

    public void JogarNoTruco(string token, int numeroDaRodada, int carta) =>
        NoTruco(token, numeroDaRodada, (jogador, truco) => truco.Jogar(jogador.Id, carta));

    public void PedirTruco(string token, int numeroDaRodada) =>
        NoTruco(token, numeroDaRodada, (jogador, truco) => truco.PedirTruco(jogador.Id));

    public void ResponderAoTruco(string token, int numeroDaRodada, RespostaAoTruco resposta) =>
        NoTruco(token, numeroDaRodada, (jogador, truco) => truco.Responder(jogador.Id, resposta));

    public void DecidirMaoDeOnze(string token, int numeroDaRodada, bool jogar) =>
        NoTruco(token, numeroDaRodada, (jogador, truco) => truco.DecidirMaoDeOnze(jogador.Id, jogar));

    /// <summary>Dá as cartas da mão seguinte, depois de todo mundo ver quem levou.</summary>
    public void SeguirNoTruco(string token, int numeroDaRodada)
    {
        lock (_trinco)
        {
            ExigirAnfitriao(token, "Só quem criou a sala dá as cartas.");
            if (!RodadaEmAndamento(numeroDaRodada) || Fase != FaseDaSala.Carta) return;
            var truco = Rodada!.Truco ?? throw new AcaoNaoPermitidaException("Esta carta não é o Truco.");
            truco.ProximaMao();
            Tocar();
        }
    }

    private void NoTruco(string token, int numeroDaRodada, Action<Jogador, Truco> acao)
    {
        lock (_trinco)
        {
            var jogador = Reconhecer(token);
            if (!RodadaEmAndamento(numeroDaRodada) || Fase != FaseDaSala.Carta) return;
            var truco = Rodada!.Truco ?? throw new AcaoNaoPermitidaException("Esta carta não é o Truco.");
            if (!truco.Ordem.Contains(jogador.Id))
                throw new AcaoNaoPermitidaException("Você está de fora desta partida: entra na próxima.");
            var antes = truco.Fase;
            acao(jogador, truco);
            if (antes is not (FaseDoTruco.FimDaMao or FaseDoTruco.Fim) &&
                truco.Fase is FaseDoTruco.FimDaMao or FaseDoTruco.Fim)
                CobrarAMaoDoTruco(truco);
            Tocar();
        }
    }

    /// <summary>Monta a mesa: quem jogou menos partidas entra; os lugares são sorteados.</summary>
    private Truco NovaPartidaDeTruco(IReadOnlyList<Jogador> naMesa)
    {
        var candidatos = naMesa.Count >= 2 ? naMesa : _jogadores;
        var quantos = candidatos.Count >= 4 ? 4 : 2;
        var escolhidos = candidatos
            .OrderBy(j => _partidasDeTruco.GetValueOrDefault(j.Id))
            .ThenBy(_ => _sorteio.Next())
            .Take(quantos)
            .Select(j => j.Id)
            .OrderBy(_ => _sorteio.Next())
            .ToList();
        foreach (var id in escolhidos) _partidasDeTruco[id] = _partidasDeTruco.GetValueOrDefault(id) + 1;
        return new Truco(escolhidos, _sorteio);
    }

    private void CobrarAMaoDoTruco(Truco truco)
    {
        var goles = truco.PontosDaMao >= 3 ? 2 : 1;
        foreach (var jogador in _jogadores.Where(j => truco.PerderamAMao.Contains(j.Id)))
        {
            jogador.Pontos += goles;
            // Na sala sem álcool, gole conta prenda: aí a prenda é uma só, no fim da partida.
            if (!SoPontos(jogador) && !Configuracao.SemAlcool) jogador.Goles += goles;
        }
        if (truco.Fase == FaseDoTruco.Fim) TerminarOTruco(truco);
    }

    private void TerminarOTruco(Truco truco)
    {
        var rodada = Rodada!;
        if (Configuracao.SemAlcool)
            foreach (var jogador in _jogadores.Where(j => truco.Ordem.Contains(j.Id) && !truco.Vencedores.Contains(j.Id)))
            {
                rodada.PrendasDaMao[jogador.Id] = SortearPrendas(rodada, 1);
                jogador.Goles++;
            }
        rodada.Revelacao = new Revelacao([], [], [], [], null) { Escolhidos = truco.Vencedores };
        Fase = FaseDaSala.Revelada;
    }

    /// <summary>Saiu da sala no meio da partida: a partida acaba.</summary>
    private void TirarDoTruco(Jogador jogador)
    {
        if (Fase != FaseDaSala.Carta || Rodada?.Truco is not { } truco || !truco.Ordem.Contains(jogador.Id)) return;
        truco.Sair(jogador.Id);
        TerminarOTruco(truco);
    }
}
