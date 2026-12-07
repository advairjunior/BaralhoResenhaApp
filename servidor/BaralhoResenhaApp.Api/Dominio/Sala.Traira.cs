namespace BaralhoResenhaApp.Api.Dominio;

/// <param name="Morreu">Quem morreu neste aviso: o celular dela vibra e mostra "Você morreu".</param>
public sealed record AvisoDoTraira(int Numero, string Texto, Guid? Morreu = null);

/// <summary>
/// 🐍 Traíra na sala (as regras ficam em <see cref="PartidaDoTraira"/>). Ligado na
/// configuração, começa junto com a noite, com 4 ou mais, e roda por baixo das cartas.
/// Bebida: quem morre bebe 1; inocente expulso bebe 2 e quem votou nele, 1; traíra
/// expulso bebe uma dose (3); no fim, o lado que perdeu bebe 1. Na sala sem álcool,
/// quem morre ou é expulso paga uma prenda.
/// </summary>
public sealed partial class Sala
{
    public const int AvisosDoTrairaVisiveis = 6;

    public PartidaDoTraira? Traira { get; private set; }

    private readonly List<AvisoDoTraira> _avisosDoTraira = [];

    internal IReadOnlyList<AvisoDoTraira> AvisosDoTraira => _avisosDoTraira;

    internal DateTimeOffset Agora => _relogio.GetUtcNow();

    public void ComecarTraira(string token)
    {
        lock (_trinco)
        {
            ExigirAnfitriao(token, "Só quem criou a sala começa o Traíra.");
            if (!Configuracao.Traira) throw new AcaoNaoPermitidaException("Ligue o Traíra na configuração.");
            if (Fase is FaseDaSala.Lobby or FaseDaSala.Fim)
                throw new AcaoNaoPermitidaException("O Traíra roda durante a noite.");
            if (Traira is { Fase: not FaseDoTraira.Fim })
                throw new AcaoNaoPermitidaException("Já tem uma partida do Traíra rolando.");
            IniciarTraira();
            Tocar();
        }
    }

    /// <summary>Marca que a vítima falou a palavra-gatilho: ela morre.</summary>
    public void PegarNoTraira(string token, Guid vitimaId) =>
        NoTraira(token, (eu, partida) =>
        {
            var vitima = _jogadores.SingleOrDefault(j => j.Id == vitimaId)
                ?? throw new AcaoNaoPermitidaException("Escolha um inocente vivo.");
            partida.Matar(eu.Id, vitimaId, _relogio.GetUtcNow());
            var palavra = partida.Palavras[vitimaId];
            Avisar($"💀 {vitima.Nome} falou \"{palavra}\" e morreu! {Conta(vitima, 1)}.", vitimaId);
        });

    public void CumprirMissaoDoTraira(string token) =>
        NoTraira(token, (eu, partida) => partida.CumprirMissao(eu.Id));

    public void ChamarReuniaoDoTraira(string token) =>
        NoTraira(token, (eu, partida) =>
        {
            partida.ChamarReuniao(eu.Id);
            Avisar($"🚨 {eu.Nome} chamou uma reunião! Larguem tudo: discutam e votem.");
        });

    /// <param name="alvo">Nulo é pular.</param>
    public void VotarNoTraira(string token, Guid? alvo) =>
        NoTraira(token, (eu, partida) => partida.Votar(eu.Id, alvo));

    /// <summary>Alguém sumiu da votação: quem criou a sala conta os votos que já tem.</summary>
    public void EncerrarReuniaoDoTraira(string token)
    {
        lock (_trinco)
        {
            ExigirAnfitriao(token, "Só quem criou a sala encerra a votação.");
            if (Traira is not { Fase: FaseDoTraira.Reuniao } partida) return;
            var (eventos, fase) = (partida.Eventos.Count, partida.Fase);
            partida.EncerrarReuniao();
            ContarOQueAconteceu(partida, eventos, fase);
            Tocar();
        }
    }

    private void NoTraira(string token, Action<Jogador, PartidaDoTraira> acao)
    {
        lock (_trinco)
        {
            var eu = Reconhecer(token);
            var partida = Traira ?? throw new AcaoNaoPermitidaException("Não tem Traíra nesta noite.");
            if (!partida.Jogadores.Contains(eu.Id))
                throw new AcaoNaoPermitidaException("Você está de fora desta partida: entra na próxima.");
            if (partida.Fase == FaseDoTraira.Fim) throw new AcaoNaoPermitidaException("Esta partida do Traíra acabou.");
            var (eventos, fase) = (partida.Eventos.Count, partida.Fase);
            acao(eu, partida);
            ContarOQueAconteceu(partida, eventos, fase);
            Tocar();
        }
    }

    /// <summary>Começou a noite com o Traíra ligado: com 4 ou mais na mesa, já sorteia.</summary>
    private void ComecarTrairaComANoite()
    {
        if (Configuracao.Traira && NaMesa.Count() >= PartidaDoTraira.MinimoDeJogadores) IniciarTraira();
    }

    private void IniciarTraira()
    {
        var naMesa = NaMesa.Select(j => j.Id).ToList();
        Traira = new PartidaDoTraira(naMesa.Count >= 2 ? naMesa : _jogadores.Select(j => j.Id).ToList(),
            _sorteio, _relogio.GetUtcNow());
        var quantos = Traira.Trairas.Count == 1 ? "um traíra" : "dois traíras";
        Avisar($"🐍 Começou o Traíra: tem {quantos} entre nós. Veja seu papel no celular, sem mostrar a ninguém.");
    }

    /// <summary>Desligou na configuração: a partida acaba sem vencedor.</summary>
    private void DesligarTraira()
    {
        if (Configuracao.Traira || Traira is null) return;
        Traira = null;
        _avisosDoTraira.Clear();
    }

    /// <summary>Saiu da sala: sai da partida, como se tivesse morrido.</summary>
    private void TirarDoTraira(Jogador jogador)
    {
        if (Traira is not { Fase: not FaseDoTraira.Fim } partida || !partida.Vivo(jogador.Id)) return;
        var (eventos, fase) = (partida.Eventos.Count, partida.Fase);
        partida.Sair(jogador.Id);
        ContarOQueAconteceu(partida, eventos, fase);
    }

    /// <summary>Cobra a bebida da reunião que acabou e avisa se a partida terminou.</summary>
    private void ContarOQueAconteceu(PartidaDoTraira partida, int eventosAntes, FaseDoTraira faseAntes)
    {
        foreach (var evento in partida.Eventos.Skip(eventosAntes))
        {
            switch (evento.Tipo)
            {
                case TipoDeEventoDoTraira.Expulso when Nome(evento.JogadorId) is { } expulso:
                    if (evento.EraTraira == true)
                    {
                        Avisar($"🐍 {expulso.Nome} foi expulso e ERA o traíra! {Conta(expulso, 3)}.");
                    }
                    else
                    {
                        var votaram = _jogadores.Where(j => partida.UltimaReuniao!.VotaramNoExpulso.Contains(j.Id)).ToList();
                        foreach (var jogador in votaram) Beber(jogador, 1, prenda: false);
                        var quem = votaram.Count == 0 ? "" : " Quem votou nele bebe 1.";
                        Avisar($"🗳️ {expulso.Nome} foi expulso... e era inocente! {Conta(expulso, 2)}.{quem}");
                    }
                    break;
                case TipoDeEventoDoTraira.NinguemSaiu:
                    Avisar("🗳️ Ninguém saiu na votação. O traíra continua entre nós...");
                    break;
            }
        }
        if (faseAntes != FaseDoTraira.Fim && partida.Fase == FaseDoTraira.Fim) AvisarFimDoTraira(partida);
    }

    private void AvisarFimDoTraira(PartidaDoTraira partida)
    {
        var trairas = string.Join(" e ", _jogadores.Where(j => partida.Trairas.Contains(j.Id)).Select(j => j.Nome));
        if (trairas.Length == 0) trairas = "quem saiu da sala";
        // Quem foi expulso já pagou na votação: não bebe de novo.
        var expulsos = partida.Eventos.Where(e => e.Tipo == TipoDeEventoDoTraira.Expulso).Select(e => e.JogadorId).ToHashSet();
        var perderam = _jogadores.Where(j => partida.Jogadores.Contains(j.Id) && !expulsos.Contains(j.Id) &&
            partida.Trairas.Contains(j.Id) == (partida.Vencedor == LadoDoTraira.Inocentes)).ToList();
        foreach (var jogador in perderam) Beber(jogador, 1, prenda: false);
        var bebem = perderam.Count == 0 ? ""
            : perderam.Count == 1 ? $" {perderam[0].Nome} bebe 1."
            : $" {string.Join(", ", perderam.SkipLast(1).Select(j => j.Nome))} e {perderam[^1].Nome} bebem 1.";
        Avisar(partida.Vencedor == LadoDoTraira.Inocentes
            ? $"🏆 Os inocentes venceram! O traíra era {trairas}.{bebem}"
            : $"🐍 O traíra venceu! Era {trairas}.{bebem}");
    }

    private Jogador? Nome(Guid? id) => _jogadores.SingleOrDefault(j => j.Id == id);

    /// <summary>"Caio bebe 2" ou, na sala sem álcool, "Caio paga uma prenda: …".</summary>
    private string Conta(Jogador jogador, int goles)
    {
        Beber(jogador, goles, prenda: true);
        if (!Configuracao.SemAlcool) return $"{jogador.Nome} bebe {goles}";
        var prenda = Rodada is { } rodada ? SortearPrendas(rodada, 1).FirstOrDefault() : null;
        return prenda is null ? $"{jogador.Nome} paga uma prenda" : $"{jogador.Nome} paga uma prenda: {prenda}";
    }

    /// <summary>Gole de verdade, fora da carta. Na sala sem álcool, gole conta prenda.</summary>
    private void Beber(Jogador jogador, int goles, bool prenda)
    {
        jogador.Pontos += goles;
        if (Configuracao.SemAlcool)
        {
            if (prenda) jogador.Goles++;
        }
        else if (!SoPontos(jogador))
        {
            jogador.Goles += goles;
        }
    }

    /// <summary>O número nunca recomeça: o celular sabe quais avisos já mostrou.</summary>
    private int _numeroDoAviso;

    private void Avisar(string texto, Guid? morreu = null) =>
        _avisosDoTraira.Add(new AvisoDoTraira(++_numeroDoAviso, texto, morreu));
}

public sealed record AlvoDoTraira(Guid JogadorId, string Palavra);

/// <summary>
/// O Traíra como cada celular vê. As palavras-gatilho só vão para o traíra (e para todo
/// mundo no fim); quem é traíra, só para ele mesmo e o parceiro. A palavra de quem morreu
/// fica pública: a turma lembra quem estava falando disso com a pessoa.
/// </summary>
/// <param name="Alvos">Só para o traíra vivo: os inocentes vivos e a palavra de cada um.</param>
/// <param name="PodePegarEm">Só para o traíra: segundos até poder pegar alguém de novo.</param>
/// <param name="Fora">Quem morreu (com a palavra) e quem foi expulso (e se era traíra).</param>
/// <param name="Votaram">Quem já votou na reunião (em quem, só depois).</param>
/// <param name="Trairas">Para o traíra, ele e o parceiro; para todo mundo, só no fim.</param>
/// <param name="Palavras">A palavra de cada inocente: só no fim.</param>
public sealed record TrairaVisivel(
    FaseDoTraira Fase,
    bool Participo,
    bool SouTraira,
    bool Vivo,
    IReadOnlyList<Guid> Jogadores,
    IReadOnlyList<Guid> Vivos,
    IReadOnlyList<AlvoDoTraira> Alvos,
    int PodePegarEm,
    string? MinhaMissao,
    int Progresso,
    int Meta,
    IReadOnlyList<EventoDoTraira> Fora,
    Guid? ReuniaoChamadaPor,
    IReadOnlyList<Guid> Votaram,
    bool PossoChamarReuniao,
    ResultadoDaReuniao? UltimaReuniao,
    LadoDoTraira? Vencedor,
    IReadOnlyList<Guid> Trairas,
    IReadOnlyList<AlvoDoTraira> Palavras,
    IReadOnlyList<AvisoDoTraira> Avisos)
{
    internal static TrairaVisivel? Montar(Sala sala, Jogador eu, DateTimeOffset agora)
    {
        if (sala.Traira is not { } partida) return null;
        var participo = partida.Jogadores.Contains(eu.Id);
        var souTraira = partida.Trairas.Contains(eu.Id);
        var vivo = partida.Vivo(eu.Id);
        var fim = partida.Fase == FaseDoTraira.Fim;
        var vivos = partida.Vivos;
        return new TrairaVisivel(
            partida.Fase,
            participo,
            souTraira,
            vivo,
            partida.Jogadores,
            vivos,
            souTraira && vivo && !fim
                ? vivos.Where(partida.Palavras.ContainsKey).Select(id => new AlvoDoTraira(id, partida.Palavras[id])).ToList()
                : [],
            souTraira && !fim ? (int)Math.Ceiling(partida.FaltaParaAtacar(eu.Id, agora).TotalSeconds) : 0,
            participo && !fim ? partida.Missoes[eu.Id] : null,
            partida.ProgressoVisivel,
            partida.Meta,
            partida.Eventos.Where(e => e.Tipo is TipoDeEventoDoTraira.Morreu or TipoDeEventoDoTraira.Expulso).ToList(),
            partida.ReuniaoChamadaPor,
            partida.Votos.Keys.ToList(),
            participo && vivo && partida.Fase == FaseDoTraira.Jogando && !partida.JaChamouReuniao(eu.Id),
            partida.UltimaReuniao,
            partida.Vencedor,
            fim || souTraira ? partida.Trairas.ToList() : [],
            fim ? partida.Palavras.Select(p => new AlvoDoTraira(p.Key, p.Value)).ToList() : [],
            sala.AvisosDoTraira.TakeLast(Sala.AvisosDoTrairaVisiveis).ToList());
    }
}
