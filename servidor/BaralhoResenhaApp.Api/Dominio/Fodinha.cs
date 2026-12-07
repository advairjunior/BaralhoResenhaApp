namespace BaralhoResenhaApp.Api.Dominio;

/// <summary>Na ordem de força da manilha: ouros é a menor, paus (o zap) a maior.</summary>
public enum Naipe { Ouros, Espadas, Copas, Paus }

/// <summary>Uma carta do baralho de 40 (sem 8, 9 e 10), escrita como "7♥".</summary>
public sealed record CartaDeBaralho(string Valor, Naipe Naipe)
{
    /// <summary>Do mais fraco ao mais forte, como no truco.</summary>
    public static readonly IReadOnlyList<string> Valores = ["4", "5", "6", "7", "Q", "J", "K", "A", "2", "3"];

    /// <summary>Na ordem do <see cref="Naipe"/>.</summary>
    private const string Simbolos = "♦♠♥♣";

    public override string ToString() => Valor + Simbolos[(int)Naipe];

    public static CartaDeBaralho Ler(string texto)
    {
        var naipe = Simbolos.IndexOf(texto[^1]);
        var valor = texto[..^1];
        if (naipe < 0 || !Valores.Contains(valor)) throw new ArgumentException($"Carta desconhecida: {texto}");
        return new CartaDeBaralho(valor, (Naipe)naipe);
    }

    public static IReadOnlyList<CartaDeBaralho> Baralho() =>
        [.. from valor in Valores from naipe in Enum.GetValues<Naipe>() select new CartaDeBaralho(valor, naipe)];
}

public enum FaseDaFodinha { Apostando, Jogando, FimDaMao, Fim }

public sealed record CartaNaMesa(Guid JogadorId, string Carta);

/// <param name="Vencedor">Quem levou; nulo quando tudo melou.</param>
public sealed record VazaJogada(IReadOnlyList<CartaNaMesa> Cartas, Guid? Vencedor);

/// <summary>
/// 🃏 Fodinha, do jeito da turma. A cada mão, cada um recebe as cartas e vira-se uma:
/// a manilha é a seguinte a ela. Começando à esquerda de quem deu, cada um diz quantas
/// vazas vai fazer; quem deu é o pé e não pode fechar a conta (a soma das apostas não
/// pode dar o número de cartas). Fora a manilha, o naipe não importa; cartas iguais
/// melam e leva a maior que sobrou. Quem errar a aposta perde a diferença em vidas.
/// As mãos sobem de 1 até o máximo e descem; a de 1 carta vai na testa.
/// </summary>
public sealed class Fodinha
{
    public const int VidasIniciais = 3;

    /// <summary>Mão maior que isso demora demais na mesa.</summary>
    public const int MaximoDeCartas = 6;

    private readonly Random _sorteio;
    private readonly List<Guid> _jogadores;
    private bool _subindo = true;
    private Guid _abriuAVaza;

    public Fodinha(IEnumerable<Guid> jogadores, Random sorteio)
    {
        _jogadores = jogadores.ToList();
        if (_jogadores.Count < 2) throw new AcaoNaoPermitidaException("A Fodinha precisa de pelo menos 2 pessoas.");
        _sorteio = sorteio;
        foreach (var jogador in _jogadores) Vidas[jogador] = VidasIniciais;
        Distribuidor = _jogadores[sorteio.Next(_jogadores.Count)];
        Distribuir(1);
    }

    /// <summary>Todos da partida, na ordem da mesa.</summary>
    public IReadOnlyList<Guid> Jogadores => _jogadores;

    public Dictionary<Guid, int> Vidas { get; } = [];
    public IReadOnlyList<Guid> Vivos => _jogadores.Where(j => Vidas[j] > 0).ToList();

    /// <summary>Quantas mãos já foram dadas nesta partida.</summary>
    public int Mao { get; private set; }

    public int CartasNaMao { get; private set; }
    public CartaDeBaralho Vira { get; private set; } = null!;
    public string Manilha => Seguinte(Vira.Valor);
    public Guid Distribuidor { get; private set; }

    /// <summary>Quem joga esta mão: começa à esquerda de quem deu; quem deu é o pé.</summary>
    public IReadOnlyList<Guid> OrdemDaMao { get; private set; } = [];

    public Dictionary<Guid, List<CartaDeBaralho>> Maos { get; } = [];
    public Dictionary<Guid, int> Apostas { get; } = [];
    public Dictionary<Guid, int> Vazas { get; } = [];

    /// <summary>A vaza que está sendo jogada.</summary>
    public List<CartaNaMesa> Mesa { get; } = [];

    public VazaJogada? UltimaVaza { get; private set; }
    public Guid? Vez { get; private set; }
    public FaseDaFodinha Fase { get; private set; }

    /// <summary>Quantas vidas cada um perdeu na mão que acabou.</summary>
    public Dictionary<Guid, int> Perdas { get; } = [];

    public IReadOnlyList<Guid> Vencedores { get; private set; } = [];

    /// <summary>A mão de 1 carta: cada um vê a dos outros, menos a sua.</summary>
    public bool NaTesta => CartasNaMao == 1;

    /// <summary>O que o pé não pode apostar, na vez dele; nulo para os outros.</summary>
    public int? ApostaProibida
    {
        get
        {
            if (Fase != FaseDaFodinha.Apostando || OrdemDaMao.Count == 0 || Vez != OrdemDaMao[^1]) return null;
            var fecharia = CartasNaMao - Apostas.Values.Sum();
            return fecharia >= 0 ? fecharia : null;
        }
    }

    /// <summary>Até quantas cartas a mão chega com esta mesa: as 39 que sobram tirando a vira.</summary>
    private int MaximoNaMesa => Math.Max(1, Math.Min(MaximoDeCartas, 39 / Math.Max(1, Vivos.Count)));

    private void Distribuir(int cartas)
    {
        var monte = CartaDeBaralho.Baralho().OrderBy(_ => _sorteio.Next()).ToList();
        var ordem = OrdemDepoisDe(Distribuidor);
        var maos = new Dictionary<Guid, IReadOnlyList<CartaDeBaralho>>();
        for (var i = 0; i < ordem.Count; i++) maos[ordem[i]] = monte.Skip(i * cartas).Take(cartas).ToList();
        Dar(Distribuidor, monte[ordem.Count * cartas], maos);
    }

    /// <summary>Começa uma mão com estas cartas (os testes escolhem as cartas).</summary>
    internal void Dar(Guid distribuidor, CartaDeBaralho vira, IReadOnlyDictionary<Guid, IReadOnlyList<CartaDeBaralho>> maos)
    {
        Mao++;
        Distribuidor = distribuidor;
        Vira = vira;
        OrdemDaMao = OrdemDepoisDe(distribuidor).Where(maos.ContainsKey).ToList();
        CartasNaMao = maos.Values.First().Count;
        Maos.Clear();
        Apostas.Clear();
        Vazas.Clear();
        Mesa.Clear();
        Perdas.Clear();
        UltimaVaza = null;
        foreach (var (jogador, cartas) in maos)
        {
            Maos[jogador] = [.. cartas];
            Vazas[jogador] = 0;
        }
        Fase = FaseDaFodinha.Apostando;
        Vez = OrdemDaMao[0];
    }

    /// <summary>Os vivos, a partir do primeiro à esquerda de <paramref name="distribuidor"/>; ele fica por último.</summary>
    private List<Guid> OrdemDepoisDe(Guid distribuidor)
    {
        var inicio = _jogadores.IndexOf(distribuidor);
        return Enumerable.Range(1, _jogadores.Count)
            .Select(i => _jogadores[(inicio + i) % _jogadores.Count])
            .Where(j => Vidas[j] > 0)
            .ToList();
    }

    public void Apostar(Guid jogador, int vazas)
    {
        if (Fase != FaseDaFodinha.Apostando) throw new AcaoNaoPermitidaException("Agora não é hora de apostar.");
        if (Vez != jogador) throw new AcaoNaoPermitidaException("Espere a sua vez de apostar.");
        if (vazas < 0 || vazas > CartasNaMao) throw new AcaoNaoPermitidaException($"Aposte de 0 a {CartasNaMao}.");
        if (ApostaProibida == vazas)
            throw new AcaoNaoPermitidaException($"Você é o pé: não pode apostar {vazas}, senão a conta fecha.");
        Apostas[jogador] = vazas;
        var posicao = OrdemDaMao.ToList().IndexOf(jogador);
        if (posicao < OrdemDaMao.Count - 1)
        {
            Vez = OrdemDaMao[posicao + 1];
            return;
        }
        Fase = FaseDaFodinha.Jogando;
        Vez = _abriuAVaza = OrdemDaMao[0];
    }

    public void Jogar(Guid jogador, int indice)
    {
        if (Fase != FaseDaFodinha.Jogando) throw new AcaoNaoPermitidaException("Agora não é hora de jogar.");
        if (Vez != jogador) throw new AcaoNaoPermitidaException("Espere a sua vez de jogar.");
        var mao = Maos[jogador];
        if (indice < 0 || indice >= mao.Count) throw new AcaoNaoPermitidaException("Essa carta não está na sua mão.");
        var carta = mao[indice];
        mao.RemoveAt(indice);
        Mesa.Add(new CartaNaMesa(jogador, carta.ToString()));
        if (Mesa.Count < OrdemDaMao.Count)
        {
            Vez = OrdemDaMao[(OrdemDaMao.ToList().IndexOf(jogador) + 1) % OrdemDaMao.Count];
            return;
        }

        var vencedor = Vencedor(Mesa, Manilha);
        UltimaVaza = new VazaJogada([.. Mesa], vencedor);
        Mesa.Clear();
        if (vencedor is { } levou) Vazas[levou]++;
        if (Maos.Values.All(m => m.Count == 0))
        {
            FecharMao();
            return;
        }
        // Melou tudo: quem abriu esta vaza abre a próxima.
        Vez = _abriuAVaza = vencedor ?? _abriuAVaza;
    }

    private void FecharMao()
    {
        Vez = null;
        foreach (var jogador in OrdemDaMao)
        {
            var perda = Math.Abs(Apostas[jogador] - Vazas[jogador]);
            if (perda == 0) continue;
            Perdas[jogador] = perda;
            Vidas[jogador] -= perda;
        }
        Fase = FaseDaFodinha.FimDaMao;
        Encerrar(OrdemDaMao);
    }

    /// <summary>Sobrou um (ou nenhum): acabou. Se morreram todos juntos, vence quem ficou menos negativo.</summary>
    private void Encerrar(IReadOnlyList<Guid> daUltimaMao)
    {
        var vivos = Vivos;
        if (vivos.Count > 1) return;
        Vez = null;
        Fase = FaseDaFodinha.Fim;
        if (vivos.Count == 1)
        {
            Vencedores = vivos;
            return;
        }
        var candidatos = daUltimaMao.Count > 0 ? daUltimaMao : _jogadores;
        var melhor = candidatos.Max(j => Vidas[j]);
        Vencedores = candidatos.Where(j => Vidas[j] == melhor).ToList();
    }

    public void ProximaMao()
    {
        if (Fase != FaseDaFodinha.FimDaMao) throw new AcaoNaoPermitidaException("A mão ainda não acabou.");
        Distribuidor = OrdemDepoisDe(Distribuidor)[0];
        (var cartas, _subindo) = ProximoTamanho(CartasNaMao, _subindo, MaximoNaMesa);
        Distribuir(cartas);
    }

    /// <summary>Saiu da sala: está fora da partida. No meio de uma mão, ela é dada de novo.</summary>
    public void Sair(Guid jogador)
    {
        if (!Vidas.ContainsKey(jogador) || Fase == FaseDaFodinha.Fim) return;
        var estavaNaMao = OrdemDaMao.Contains(jogador);
        Vidas[jogador] = Math.Min(Vidas[jogador], 0);
        Encerrar(OrdemDaMao.Where(j => j != jogador).ToList());
        if (Fase == FaseDaFodinha.Fim || !estavaNaMao || Fase == FaseDaFodinha.FimDaMao) return;
        if (Distribuidor == jogador) Distribuidor = OrdemDepoisDe(jogador)[^1];
        Distribuir(Math.Min(CartasNaMao, MaximoNaMesa));
    }

    private static string Seguinte(string valor)
    {
        var posicao = CartaDeBaralho.Valores.ToList().IndexOf(valor);
        return CartaDeBaralho.Valores[(posicao + 1) % CartaDeBaralho.Valores.Count];
    }

    /// <summary>Manilha ganha de tudo (desempata pelo naipe); as outras, pela ordem do truco.</summary>
    private static int Forca(CartaDeBaralho carta, string manilha) =>
        carta.Valor == manilha ? 100 + (int)carta.Naipe : CartaDeBaralho.Valores.ToList().IndexOf(carta.Valor);

    /// <summary>Cartas iguais melam: leva a maior que ficou sozinha. Melou tudo, ninguém leva.</summary>
    internal static Guid? Vencedor(IReadOnlyList<CartaNaMesa> mesa, string manilha) =>
        mesa.GroupBy(c => Forca(CartaDeBaralho.Ler(c.Carta), manilha))
            .OrderByDescending(grupo => grupo.Key)
            .FirstOrDefault(grupo => grupo.Count() == 1)?
            .Single().JogadorId;

    /// <summary>Sobe de 1 até o máximo e desce até 1; aí sobe de novo.</summary>
    internal static (int Cartas, bool Subindo) ProximoTamanho(int atual, bool subindo, int maximo)
    {
        var (cartas, continua) = subindo
            ? atual + 1 <= maximo ? (atual + 1, true) : (atual - 1, false)
            : atual - 1 >= 1 ? (atual - 1, false) : (atual + 1, true);
        return (Math.Clamp(cartas, 1, Math.Max(1, maximo)), continua);
    }
}
