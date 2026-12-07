namespace BaralhoResenhaApp.Api.Dominio;

/// <param name="Foto">Caminho da selfie na API; nulo para quem não tirou.</param>
public sealed record JogadorVisivel(
    Guid Id, string Nome, bool Anfitriao, bool SemAlcool, int Pontos, int Cofrinho, int Goles, bool Respondeu,
    string? Foto, int CartasNaManga, bool Conectado);

/// <param name="Alvo">De quem é a carta: o réu do Tribunal, quem está na foto do Correio, a pessoa da vez.</param>
public sealed record RodadaVisivel(
    int Numero,
    ModoDeJogo Modo,
    NivelDaCarta Nivel,
    string Texto,
    bool PedeResposta,
    string? MinhaResposta,
    int Respostas,
    bool EuBebi,
    IReadOnlyList<Guid> Beberam,
    Revelacao? Revelacao,
    Guid? Alvo,
    bool Votacao,
    bool Elogio,
    int? Favorito,
    IReadOnlyList<Guid> BebemAgora,
    IReadOnlyList<Guid> Vacilaram,
    IReadOnlyList<Guid> Duelistas,
    IReadOnlyList<TimeDaMimica> Times,
    string? Dica,
    int? Goles,
    bool Jokenpo,
    IReadOnlyList<string> Empates,
    int? CronometroSegundos,
    int? CronometroRestanteMs,
    IReadOnlyList<UsoDeCarta> Usos,
    IReadOnlyList<Guid> Ganharam,
    IReadOnlyList<Guid> Pegos,
    IReadOnlyList<Guid> Prontos,
    int? PassaEmMs,
    string? SeguradaPor,
    IReadOnlyList<Pendente> Pendentes,
    string CartaId,
    bool VezDaRegra,
    bool ContaEssa,
    IReadOnlyList<Guid> Fila,
    IReadOnlyList<Guid> Travaram,
    IReadOnlyDictionary<string, int> Reacoes,
    string? MinhaReacao,
    bool SouImpostor,
    bool Escrevendo,
    IReadOnlyList<string> Frases,
    int? MinhaFrase,
    IReadOnlyList<string> Afirmacoes,
    int? MinhaMentira,
    Guid? ComABatata,
    IReadOnlyDictionary<Guid, IReadOnlyList<string>> Prendas,
    string? PrendaParaDar,
    IReadOnlyList<string> Opcoes,
    IReadOnlyList<string> Proibidas,
    int? FraseEmJogo,
    int? MeuAlvo,
    FodinhaVisivel? Fodinha,
    StopVisivel? Stop,
    TrucoVisivel? Truco);

/// <summary>
/// O que um celular enxerga do Truco: a própria mão (na mão de ferro, nem ela) e, na mão
/// de onze, a do parceiro. Quem está de fora vê só a mesa.
/// </summary>
/// <param name="Times">Os dois times, cada um na ordem da mesa.</param>
/// <param name="PerderamAMao">Quem perdeu a mão que acabou (e bebe).</param>
public sealed record TrucoVisivel(
    FaseDoTruco Fase,
    int Mao,
    string Vira,
    string Manilha,
    IReadOnlyList<Guid> Ordem,
    IReadOnlyList<IReadOnlyList<Guid>> Times,
    IReadOnlyList<int> Pontos,
    int Valor,
    PedidoDeTruco? Pedido,
    Guid Distribuidor,
    Guid? Vez,
    IReadOnlyList<string> MinhaMao,
    int CartasComigo,
    IReadOnlyList<string> MaoDoParceiro,
    IReadOnlyList<CartaNaMesa> Mesa,
    IReadOnlyList<VazaDoTruco> Vazas,
    int? VenceuAMao,
    int PontosDaMao,
    bool Correu,
    bool MaoDeFerro,
    int? TimeNaMaoDeOnze,
    IReadOnlyList<Guid> PerderamAMao,
    IReadOnlyList<Guid> Vencedores,
    bool PossoPedir,
    bool PossoResponder,
    IReadOnlyDictionary<Guid, IReadOnlyList<string>> Prendas)
{
    internal static TrucoVisivel Montar(Truco truco, Rodada rodada, Guid eu)
    {
        var joga = truco.Ordem.Contains(eu);
        var meuTime = joga ? truco.TimeDe(eu) : -1;
        var minha = truco.Maos.GetValueOrDefault(eu) ?? [];
        var parceiro = joga && truco.Ordem.Count == 4 ? truco.Time(meuTime).Single(id => id != eu) : (Guid?)null;
        var noEscuro = truco.MaoDeFerro && truco.Fase == FaseDoTruco.Jogando;
        return new TrucoVisivel(
            truco.Fase,
            truco.Mao,
            truco.Vira.ToString(),
            truco.Manilha,
            truco.Ordem,
            [truco.Time(0), truco.Time(1)],
            [.. truco.Pontos],
            truco.Valor,
            truco.Pedido,
            truco.Distribuidor,
            truco.Vez,
            noEscuro ? [] : minha.Select(c => c.ToString()).ToList(),
            minha.Count,
            truco.Fase == FaseDoTruco.MaoDeOnze && truco.TimeNaMaoDeOnze == meuTime && parceiro is { } p
                ? truco.Maos[p].Select(c => c.ToString()).ToList()
                : [],
            [.. truco.Mesa],
            [.. truco.Vazas],
            truco.VenceuAMao,
            truco.PontosDaMao,
            truco.Correu,
            truco.MaoDeFerro,
            truco.TimeNaMaoDeOnze,
            truco.PerderamAMao,
            truco.Vencedores,
            truco.Fase == FaseDoTruco.Jogando && !truco.ValorTravado && truco.Pedido is null && truco.Vez == eu &&
                truco.UltimoAPedir != meuTime && truco.Valor < Truco.PontosParaGanhar,
            joga && truco.Pedido is { } pedido && pedido.Time != meuTime,
            rodada.PrendasDaMao.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)[.. p.Value]));
    }
}

/// <summary>
/// O que um celular enxerga do Stop: enquanto escrevem, só as próprias respostas e quem
/// já está escrevendo; na conferência, as de todo mundo, com os pontos.
/// </summary>
/// <param name="RestamSegundos">Depois do grito, quanto falta para fechar a palavra.</param>
public sealed record StopVisivel(
    string Letra,
    IReadOnlyList<string> Categorias,
    FaseDoStop Fase,
    Guid? GritouStop,
    double? RestamSegundos,
    IReadOnlyList<string> MinhasRespostas,
    IReadOnlyList<Guid> Escrevendo,
    IReadOnlyList<RespostasNoStop> Respostas);

public sealed record RespostasNoStop(Guid JogadorId, IReadOnlyList<RespostaDoStop> Respostas, int Pontos)
{
    internal static IReadOnlyList<RespostasNoStop> Montar(RodadaDoStop stop) =>
        stop.Participantes
            .Select(id => new RespostasNoStop(
                id,
                Enumerable.Range(0, stop.CategoriasDaCarta.Count).Select(c => stop.Avaliar(id, c)).ToList(),
                stop.Pontos(id)))
            .ToList();
}

/// <summary>
/// O que um celular enxerga da Fodinha: a própria mão e nunca a dos outros. Na mão de
/// 1 carta (na testa) é o contrário: vê a dos outros e não a sua.
/// </summary>
/// <param name="CartasComigo">Quantas cartas eu ainda tenho (na testa, sem saber qual).</param>
/// <param name="Perdas">Quantas vidas cada um perdeu na mão que acabou.</param>
/// <param name="Prendas">Sala sem álcool: a prenda de cada vida perdida na mão que acabou.</param>
public sealed record FodinhaVisivel(
    FaseDaFodinha Fase,
    int Mao,
    int CartasNaMao,
    string Vira,
    string Manilha,
    Guid Distribuidor,
    IReadOnlyList<Guid> Ordem,
    Guid? Vez,
    int? ApostaProibida,
    IReadOnlyList<string> MinhaMao,
    int CartasComigo,
    IReadOnlyDictionary<Guid, string> NaTesta,
    IReadOnlyDictionary<Guid, int> Apostas,
    IReadOnlyDictionary<Guid, int> Vazas,
    IReadOnlyDictionary<Guid, int> Vidas,
    IReadOnlyList<CartaNaMesa> Mesa,
    VazaJogada? UltimaVaza,
    IReadOnlyDictionary<Guid, int> Perdas,
    IReadOnlyDictionary<Guid, IReadOnlyList<string>> Prendas,
    IReadOnlyList<Guid> Vencedores)
{
    internal static FodinhaVisivel Montar(Fodinha fodinha, Rodada rodada, Guid eu)
    {
        var minha = fodinha.Maos.GetValueOrDefault(eu) ?? [];
        var naTesta = fodinha.NaTesta && fodinha.Fase is FaseDaFodinha.Apostando or FaseDaFodinha.Jogando;
        return new FodinhaVisivel(
            fodinha.Fase,
            fodinha.Mao,
            fodinha.CartasNaMao,
            fodinha.Vira.ToString(),
            fodinha.Manilha,
            fodinha.Distribuidor,
            [.. fodinha.OrdemDaMao],
            fodinha.Vez,
            fodinha.ApostaProibida,
            naTesta ? [] : minha.Select(carta => carta.ToString()).ToList(),
            minha.Count,
            naTesta
                ? fodinha.Maos.Where(m => m.Key != eu && m.Value.Count > 0).ToDictionary(m => m.Key, m => m.Value[0].ToString())
                : new Dictionary<Guid, string>(),
            new Dictionary<Guid, int>(fodinha.Apostas),
            new Dictionary<Guid, int>(fodinha.Vazas),
            new Dictionary<Guid, int>(fodinha.Vidas),
            [.. fodinha.Mesa],
            fodinha.UltimaVaza,
            new Dictionary<Guid, int>(fodinha.Perdas),
            rodada.PrendasDaMao.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)[.. p.Value]),
            fodinha.Vencedores);
    }
}

/// <summary>Esquenta sozinho: em que nível a noite está e quando sobe.</summary>
/// <param name="SobeEm">Cartas até subir; nulo quando já chegou ao limite.</param>
/// <param name="SubiuAgora">Esta é a primeira carta do nível novo.</param>
public sealed record EsquentaVisivel(NivelDaCarta Agora, NivelDaCarta Ate, int? SobeEm, bool SubiuAgora);

public sealed record MomentoVisivel(string Id, Guid JogadorId, string Nome, int Rodada, string Texto, string Foto);

/// <summary>
/// O que um celular enxerga da sala. As respostas dos outros só aparecem
/// depois da revelação: antes, cada um sabe apenas quem já respondeu.
/// </summary>
/// <param name="Premios">Só no fim da noite.</param>
public sealed record VisaoDaSala(
    string Codigo,
    FaseDaSala Fase,
    Guid EuId,
    bool SouAnfitriao,
    ConfiguracaoDoJogo Configuracao,
    IReadOnlyList<JogadorVisivel> Jogadores,
    RodadaVisivel? Rodada,
    RegraAtiva? Regra,
    IReadOnlyList<MomentoVisivel> Momentos,
    IReadOnlyList<Premio>? Premios,
    ResumoDaNoite? Resumo,
    EsquentaVisivel? Esquenta,
    string? CartaTiradaPor,
    IReadOnlyList<CartaNaManga> MinhaMao,
    MicoVisivel? Mico,
    TrairaVisivel? Traira)
{
    internal static VisaoDaSala Montar(Sala sala, Jogador eu, IReadOnlyList<Jogador> jogadores)
    {
        var rodada = sala.Rodada;
        var fim = sala.Fase == FaseDaSala.Fim;
        string Endereco(FotoDoJogador foto) => $"/api/salas/{sala.Codigo}/fotos/{foto.Id}";
        return new VisaoDaSala(
            sala.Codigo,
            sala.Fase,
            eu.Id,
            eu.Anfitriao,
            sala.Configuracao,
            jogadores.Select(j => new JogadorVisivel(
                j.Id, j.Nome, j.Anfitriao, sala.SoPontos(j), j.Pontos, j.Cofrinho, j.Goles,
                rodada is not null && (rodada.Escrevendo ? rodada.Frases : rodada.Respostas).ContainsKey(j.Id),
                j.Foto is null ? null : Endereco(j.Foto),
                j.Mao.Count,
                sala.Conectado(j))).ToList(),
            rodada is null || sala.Fase is FaseDaSala.Lobby or FaseDaSala.Fim
                ? null
                : new RodadaVisivel(
                    rodada.Numero,
                    rodada.Carta.Modo,
                    rodada.Carta.Nivel,
                    rodada.TextoPara(eu.Id, sala.Fase == FaseDaSala.Revelada),
                    rodada.PedeResposta,
                    // Termine a frase: enquanto escrevem, a resposta é a própria frase; depois, o voto.
                    (rodada.Escrevendo ? rodada.Frases : rodada.Respostas).GetValueOrDefault(eu.Id),
                    (rodada.Escrevendo ? rodada.Frases : rodada.Respostas).Count,
                    rodada.Beberam.Contains(eu.Id),
                    rodada.Beberam.ToList(),
                    sala.Fase == FaseDaSala.Revelada ? rodada.Revelacao : null,
                    rodada.Alvo,
                    rodada.Votacao,
                    rodada.Carta.Elogio,
                    rodada.Favorito,
                    rodada.BebemAgora.ToList(),
                    rodada.Vacilaram.ToList(),
                    rodada.Duelistas,
                    rodada.Times,
                    rodada.Dica,
                    rodada.Carta.Goles,
                    rodada.Carta.Jokenpo,
                    rodada.Empates.ToList(),
                    rodada.SegundosDoCronometro,
                    sala.RestanteDoCronometro(rodada),
                    rodada.Usos.ToList(),
                    rodada.Ganharam.ToList(),
                    rodada.Contas.Where(c => !c.Value.Vazia).Select(c => c.Key).ToList(),
                    rodada.Prontos.ToList(),
                    sala.RestanteParaPassar(rodada),
                    rodada.SeguradaPor,
                    sala.Pendentes(rodada),
                    rodada.Carta.Id,
                    rodada.VezDaRegra,
                    rodada.Carta.Conta,
                    rodada.Fila,
                    rodada.Travaram.ToList(),
                    Sala.ContarReacoes(rodada),
                    rodada.Reacoes.GetValueOrDefault(eu.Id),
                    // Cada um só sabe de si; quem era aparece na revelação.
                    rodada.Impostor == eu.Id,
                    rodada.Escrevendo,
                    Sala.FrasesParaVotar(rodada),
                    // Só para não votar na própria: ninguém mais sabe qual é.
                    rodada.OrdemDasFrases?.IndexOf(eu.Id) is >= 0 and var minha ? minha : null,
                    rodada.Afirmacoes,
                    // Qual é a mentira só quem escreveu sabe; a turma descobre na revelação.
                    rodada.Alvo == eu.Id ? rodada.Mentira : null,
                    rodada.ComABatata,
                    sala.PrendasDaCarta(rodada),
                    sala.PrendaParaDar(rodada),
                    rodada.Carta.Opcoes ?? [],
                    rodada.ProibidasPara(eu.Id, sala.Fase == FaseDaSala.Revelada),
                    rodada.FraseEmJogo,
                    // Na Mesma Onda: o alvo é segredo de quem dá a pista; a turma vê na revelação.
                    rodada.Alvo == eu.Id ? rodada.Onda : null,
                    rodada.Fodinha is { } fodinha ? FodinhaVisivel.Montar(fodinha, rodada, eu.Id) : null,
                    rodada.Stop is { } stop
                        ? new StopVisivel(
                            stop.Letra.ToString(),
                            stop.CategoriasDaCarta,
                            stop.Fase,
                            stop.GritouStop,
                            sala.RestanteDoStop(stop),
                            [.. stop.Respostas.GetValueOrDefault(eu.Id) ?? stop.CategoriasDaCarta.Select(_ => "").ToArray()],
                            stop.Participantes,
                            // As respostas dos outros só aparecem depois do tempo.
                            stop.Fase == FaseDoStop.Conferindo ? RespostasNoStop.Montar(stop) : [])
                        : null,
                    rodada.Truco is { } truco ? TrucoVisivel.Montar(truco, rodada, eu.Id) : null),
            sala.Regra is { } regra ? regra with { PodemVacilar = sala.QuemPodeVacilar(regra) } : null,
            sala.Momentos.Select(m => new MomentoVisivel(
                m.Id, m.JogadorId, m.NomeDoJogador, m.Rodada, m.Texto, Endereco(m.Foto))).ToList(),
            fim ? PremiosDaNoite.Calcular(jogadores, sala.Configuracao.SemAlcool) : null,
            fim ? PremiosDaNoite.Resumir(sala, jogadores) : null,
            Esquentando(sala),
            sala.CartaTiradaPor,
            eu.Mao.ToList(),
            sala.MicoPara(eu),
            TrairaVisivel.Montar(sala, eu, sala.Agora));
    }

    private static EsquentaVisivel? Esquentando(Sala sala)
    {
        var configuracao = sala.Configuracao;
        if (!configuracao.Esquentar || sala.Rodada is null || sala.Fase is FaseDaSala.Lobby or FaseDaSala.Fim)
            return null;
        var indice = sala.Rodada.Numero - 1;
        var agora = configuracao.NivelNaCarta(indice);
        return new EsquentaVisivel(
            agora,
            configuracao.Nivel,
            agora < configuracao.Nivel ? ConfiguracaoDoJogo.CartasPorNivel - indice % ConfiguracaoDoJogo.CartasPorNivel : null,
            indice > 0 && agora > configuracao.NivelNaCarta(indice - 1));
    }
}
