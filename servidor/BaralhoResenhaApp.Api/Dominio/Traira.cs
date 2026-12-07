namespace BaralhoResenhaApp.Api.Dominio;

public enum FaseDoTraira { Jogando, Reuniao, Fim }

public enum LadoDoTraira { Inocentes, Trairas }

public enum TipoDeEventoDoTraira { Morreu, Reuniao, Expulso, NinguemSaiu }

/// <param name="Palavra">Morreu: a palavra-gatilho que a pessoa falou.</param>
/// <param name="EraTraira">Expulso: se era o traíra.</param>
public sealed record EventoDoTraira(TipoDeEventoDoTraira Tipo, Guid? JogadorId, string? Palavra = null, bool? EraTraira = null);

/// <param name="VotaramNoExpulso">Quem votou em quem saiu: se era inocente, bebe junto.</param>
/// <param name="Votos">O voto de cada um (nulo é pular): depois da reunião, todo mundo vê.</param>
public sealed record ResultadoDaReuniao(
    Guid? Expulso, bool EraTraira, IReadOnlyList<Guid> VotaramNoExpulso, IReadOnlyDictionary<Guid, Guid?> Votos);

/// <summary>
/// 🐍 Traíra: dedução social que roda a noite inteira, por baixo das cartas. O app sorteia
/// o traíra (dois a partir de 8 pessoas) e dá a cada inocente uma palavra-gatilho secreta,
/// que só o traíra conhece. Se o traíra fizer a pessoa falar a palavra numa conversa, marca
/// no celular e ela morre. Os inocentes cumprem missões presenciais para encher a barra e
/// chamam reuniões para expulsar alguém no voto. Inocentes vencem expulsando os traíras ou
/// enchendo a barra; o traíra vence quando fica em igual número com os inocentes vivos.
/// </summary>
public sealed class PartidaDoTraira
{
    public const int MinimoDeJogadores = 4;
    public const int MissoesPorInocente = 4;

    /// <summary>O começo é de conversa: ninguém morre nos primeiros minutos.</summary>
    public static readonly TimeSpan PrimeiroAtaque = TimeSpan.FromMinutes(2);

    /// <summary>Depois de pegar alguém, o traíra espera para pegar de novo.</summary>
    public static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(4);

    /// <summary>Palavras que aparecem numa conversa, mas não toda hora.</summary>
    public static readonly IReadOnlyList<string> Gatilhos =
    [
        "piscina", "segunda-feira", "aniversário", "cachorro", "gato", "chuva", "praia", "academia", "pizza",
        "futebol", "faculdade", "viagem", "dentista", "sorvete", "Natal", "carnaval", "churrasco", "vizinho",
        "geladeira", "avião", "ônibus", "Uber", "WhatsApp", "Instagram", "TikTok", "dieta", "café", "hambúrguer",
        "chocolate", "novela", "show", "cinema", "férias", "salário", "chefe", "irmão", "escola", "professor",
        "pijama", "celular", "bateria", "senha", "boleto", "mercado", "padaria", "fila", "trânsito", "calor",
        "frio", "sono", "tatuagem", "cabelo", "sapato", "mochila", "chave", "carro", "bicicleta", "shopping",
        "farmácia", "domingo", "sexta-feira", "madrugada", "almoço", "jantar", "Big Brother", "horóscopo",
    ];

    /// <summary>Missões presenciais: ninguém confere, a turma confia (e desconfia).</summary>
    public static readonly IReadOnlyList<string> MissoesDaNoite =
    [
        "Tire uma selfie com 3 pessoas da sala",
        "Faça alguém cantar um refrão",
        "Descubra a comida favorita de alguém",
        "Faça um brinde com 2 pessoas",
        "Elogie a roupa de alguém",
        "Faça alguém rir sem falar nada",
        "Descubra onde alguém nasceu",
        "Convença alguém a trocar de lugar com você",
        "Faça alguém te mostrar a última foto do celular",
        "Conte uma piada para alguém",
        "Descubra a música preferida de alguém",
        "Bata um high five com 3 pessoas",
        "Descubra qual foi a última viagem de alguém",
        "Faça alguém imitar um bicho",
        "Leve um copo d'água para alguém",
        "Descubra o nome do primeiro bichinho de alguém",
        "Faça alguém falar o nome de um filme",
        "Ensine um passo de dança para alguém",
        "Descubra como alguém conheceu quem criou a sala",
        "Combine um aperto de mão secreto com alguém",
        "Descubra quem é a pessoa mais velha da sala",
        "Faça alguém contar o maior mico da semana",
        "Descubra o time de alguém",
        "Faça duas pessoas apertarem as mãos",
        "Pergunte a alguém o que ela queria ser quando criança",
    ];

    private readonly Random _sorteio;
    private readonly List<Guid> _jogadores;
    private readonly HashSet<Guid> _vivos;
    private readonly Dictionary<Guid, DateTimeOffset> _podeAtacarEm = [];
    private readonly HashSet<Guid> _chamaramReuniao = [];

    public PartidaDoTraira(IReadOnlyList<Guid> jogadores, Random sorteio, DateTimeOffset agora)
    {
        if (jogadores.Count < MinimoDeJogadores)
            throw new AcaoNaoPermitidaException($"O Traíra precisa de pelo menos {MinimoDeJogadores} pessoas.");
        _sorteio = sorteio;
        _jogadores = [.. jogadores];
        _vivos = [.. jogadores];
        var quantos = jogadores.Count >= 8 ? 2 : 1;
        Trairas = jogadores.OrderBy(_ => sorteio.Next()).Take(quantos).ToHashSet();
        var palavras = Gatilhos.OrderBy(_ => sorteio.Next()).ToList();
        foreach (var (inocente, indice) in jogadores.Where(id => !Trairas.Contains(id)).Select((id, i) => (id, i)))
            Palavras[inocente] = palavras[indice % palavras.Count];
        foreach (var id in jogadores) Missoes[id] = SortearMissao(null);
        foreach (var traira in Trairas) _podeAtacarEm[traira] = agora + PrimeiroAtaque;
        Meta = Palavras.Count * MissoesPorInocente;
    }

    public IReadOnlyList<Guid> Jogadores => _jogadores;
    public IReadOnlySet<Guid> Trairas { get; }
    public IReadOnlyList<Guid> Vivos => _jogadores.Where(_vivos.Contains).ToList();

    /// <summary>A palavra-gatilho de cada inocente. Só o traíra vê; morreu, todo mundo vê.</summary>
    public Dictionary<Guid, string> Palavras { get; } = [];

    /// <summary>A missão da vez de cada um (a do traíra é só disfarce).</summary>
    public Dictionary<Guid, string> Missoes { get; } = [];

    public int Progresso { get; private set; }

    /// <summary>
    /// A barra que a turma vê: só atualiza quando alguém chama reunião. Ao vivo, quem
    /// olhasse veria que a "missão" do traíra não mexe a barra.
    /// </summary>
    public int ProgressoVisivel { get; private set; }
    public int Meta { get; }
    public FaseDoTraira Fase { get; private set; } = FaseDoTraira.Jogando;
    public LadoDoTraira? Vencedor { get; private set; }
    public List<EventoDoTraira> Eventos { get; } = [];

    /// <summary>Reunião em andamento: quem chamou e o voto de cada um (nulo é pular).</summary>
    public Guid? ReuniaoChamadaPor { get; private set; }

    public Dictionary<Guid, Guid?> Votos { get; } = [];
    public ResultadoDaReuniao? UltimaReuniao { get; private set; }

    public bool Vivo(Guid jogador) => _vivos.Contains(jogador);

    public bool JaChamouReuniao(Guid jogador) => _chamaramReuniao.Contains(jogador);

    public TimeSpan FaltaParaAtacar(Guid traira, DateTimeOffset agora) =>
        _podeAtacarEm.TryGetValue(traira, out var quando) && quando > agora ? quando - agora : TimeSpan.Zero;

    public void Matar(Guid traira, Guid vitima, DateTimeOffset agora)
    {
        if (!Trairas.Contains(traira)) throw new AcaoNaoPermitidaException("Só o traíra faz isso.");
        if (Fase == FaseDoTraira.Reuniao) throw new AcaoNaoPermitidaException("Agora é reunião: ninguém pega ninguém.");
        if (Fase != FaseDoTraira.Jogando || !Vivo(traira)) throw new AcaoNaoPermitidaException("Não dá mais para pegar ninguém.");
        if (!Vivo(vitima) || Trairas.Contains(vitima)) throw new AcaoNaoPermitidaException("Escolha um inocente vivo.");
        var falta = FaltaParaAtacar(traira, agora);
        if (falta > TimeSpan.Zero)
            throw new AcaoNaoPermitidaException($"Calma: você pega alguém de novo em {(int)falta.TotalMinutes}:{falta.Seconds:00}.");
        _vivos.Remove(vitima);
        _podeAtacarEm[traira] = agora + Intervalo;
        Eventos.Add(new EventoDoTraira(TipoDeEventoDoTraira.Morreu, vitima, Palavras[vitima]));
        ConferirFim();
    }

    /// <summary>Fantasma também cumpre: a barra é da turma. A do traíra não conta.</summary>
    public void CumprirMissao(Guid jogador)
    {
        if (Fase != FaseDoTraira.Jogando) throw new AcaoNaoPermitidaException("Missão só fora da reunião.");
        if (!Missoes.TryGetValue(jogador, out var atual)) throw new AcaoNaoPermitidaException("Você não está nesta partida.");
        if (!Trairas.Contains(jogador)) Progresso++;
        Missoes[jogador] = SortearMissao(atual);
        ConferirFim();
    }

    public void ChamarReuniao(Guid jogador)
    {
        if (Fase != FaseDoTraira.Jogando) throw new AcaoNaoPermitidaException("Agora não dá para chamar reunião.");
        if (!Vivo(jogador)) throw new AcaoNaoPermitidaException("Fantasma não chama reunião.");
        if (!_chamaramReuniao.Add(jogador))
            throw new AcaoNaoPermitidaException("Você já chamou sua reunião nesta partida.");
        Fase = FaseDoTraira.Reuniao;
        ReuniaoChamadaPor = jogador;
        ProgressoVisivel = Progresso;
        Votos.Clear();
        Eventos.Add(new EventoDoTraira(TipoDeEventoDoTraira.Reuniao, jogador));
    }

    /// <param name="alvo">Nulo é pular.</param>
    public void Votar(Guid jogador, Guid? alvo)
    {
        if (Fase != FaseDoTraira.Reuniao) throw new AcaoNaoPermitidaException("Não tem reunião agora.");
        if (!Vivo(jogador)) throw new AcaoNaoPermitidaException("Fantasma não vota.");
        if (alvo is { } quem && !Vivo(quem)) throw new AcaoNaoPermitidaException("Vote em alguém vivo (ou pule).");
        Votos[jogador] = alvo;
        if (Vivos.All(Votos.ContainsKey)) EncerrarReuniao();
    }

    /// <summary>
    /// Sai quem teve mais votos sozinho e mais que os "pular". Empate, ninguém sai.
    /// </summary>
    public ResultadoDaReuniao EncerrarReuniao()
    {
        if (Fase != FaseDoTraira.Reuniao) throw new AcaoNaoPermitidaException("Não tem reunião agora.");
        var contagem = Votos.Values.Where(v => v is not null).GroupBy(v => v!.Value)
            .Select(g => (Quem: g.Key, Votos: g.Count())).OrderByDescending(c => c.Votos).ToList();
        var pularam = Votos.Values.Count(v => v is null);
        var expulso = contagem.Count > 0 && contagem[0].Votos > pularam &&
            (contagem.Count == 1 || contagem[1].Votos < contagem[0].Votos)
                ? contagem[0].Quem
                : (Guid?)null;
        Fase = FaseDoTraira.Jogando;
        ReuniaoChamadaPor = null;
        if (expulso is { } saiu)
        {
            var eraTraira = Trairas.Contains(saiu);
            _vivos.Remove(saiu);
            UltimaReuniao = new ResultadoDaReuniao(saiu, eraTraira,
                Votos.Where(v => v.Value == saiu).Select(v => v.Key).ToList(), new Dictionary<Guid, Guid?>(Votos));
            Eventos.Add(new EventoDoTraira(TipoDeEventoDoTraira.Expulso, saiu, EraTraira: eraTraira));
        }
        else
        {
            UltimaReuniao = new ResultadoDaReuniao(null, false, [], new Dictionary<Guid, Guid?>(Votos));
            Eventos.Add(new EventoDoTraira(TipoDeEventoDoTraira.NinguemSaiu, null));
        }
        Votos.Clear();
        ConferirFim();
        return UltimaReuniao;
    }

    /// <summary>Saiu da sala: sai da partida, como se tivesse morrido.</summary>
    public void Sair(Guid jogador)
    {
        if (!_vivos.Remove(jogador)) return;
        Votos.Remove(jogador);
        if (Fase == FaseDoTraira.Reuniao && Vivos.All(Votos.ContainsKey)) EncerrarReuniao();
        else ConferirFim();
    }

    private void ConferirFim()
    {
        if (Fase == FaseDoTraira.Fim) return;
        var trairasVivos = Vivos.Count(Trairas.Contains);
        var inocentesVivos = Vivos.Count - trairasVivos;
        Vencedor = trairasVivos == 0 || Progresso >= Meta ? LadoDoTraira.Inocentes
            : trairasVivos >= inocentesVivos ? LadoDoTraira.Trairas
            : null;
        if (Vencedor is not null)
        {
            Fase = FaseDoTraira.Fim;
            ProgressoVisivel = Progresso;
            ReuniaoChamadaPor = null;
        }
    }

    private string SortearMissao(string? atual)
    {
        var opcoes = MissoesDaNoite.Where(m => m != atual).ToList();
        return opcoes[_sorteio.Next(opcoes.Count)];
    }
}
