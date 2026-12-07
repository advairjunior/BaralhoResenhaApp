namespace BaralhoResenhaApp.Api.Dominio;

public enum FaseDoTruco { MaoDeOnze, Jogando, FimDaMao, Fim }

public enum RespostaAoTruco { Aceitar, Correr, Aumentar }

/// <param name="Time">O time que pediu.</param>
/// <param name="Valor">O que a mão passa a valer se o outro time aceitar.</param>
public sealed record PedidoDeTruco(int Time, Guid Por, int Valor);

/// <param name="Time">O time que levou; nulo quando empatou.</param>
public sealed record VazaDoTruco(IReadOnlyList<CartaNaMesa> Cartas, int? Time);

/// <summary>
/// 🃏 Truco paulista, de 2 ou de 4 (em dupla, sentados alternados). Cada um recebe 3 cartas
/// e vira-se uma: a manilha é a seguinte a ela (entre manilhas, paus > copas > espadas > ouros).
/// A mão é a melhor de 3 vazas; vale 1, e pedindo truco vale 3, depois seis, nove e doze.
/// Quem corre entrega o que valia. A partida vai a 12. Na mão de onze, o time com 11 vê as
/// cartas (a do parceiro também) e decide se joga, valendo 3, ou corre (o outro leva 1);
/// 11 a 11 é mão de ferro: ninguém vê as próprias cartas e não tem truco.
/// </summary>
public sealed class Truco
{
    public const int PontosParaGanhar = 12;
    public const int CartasNaMao = 3;

    private readonly Random _sorteio;
    private readonly List<Guid> _ordem;
    private Guid _abriuAVaza;

    public Truco(IReadOnlyList<Guid> jogadores, Random sorteio)
    {
        if (jogadores.Count is not (2 or 4)) throw new AcaoNaoPermitidaException("O truco é de 2 ou de 4 (em dupla).");
        _ordem = [.. jogadores];
        _sorteio = sorteio;
        Distribuidor = _ordem[sorteio.Next(_ordem.Count)];
        Distribuir();
    }

    /// <summary>Na ordem da mesa: os times se alternam.</summary>
    public IReadOnlyList<Guid> Ordem => _ordem;

    public int TimeDe(Guid jogador) => _ordem.IndexOf(jogador) % 2;

    public IReadOnlyList<Guid> Time(int time) => _ordem.Where((_, i) => i % 2 == time).ToList();

    public int[] Pontos { get; } = [0, 0];

    public FaseDoTruco Fase { get; private set; }

    /// <summary>Quantas mãos já foram dadas.</summary>
    public int Mao { get; private set; }

    public Guid Distribuidor { get; private set; }
    public CartaDeBaralho Vira { get; private set; } = null!;
    public string Manilha => Seguinte(Vira.Valor);
    public Dictionary<Guid, List<CartaDeBaralho>> Maos { get; } = [];
    public List<CartaNaMesa> Mesa { get; } = [];
    public List<VazaDoTruco> Vazas { get; } = [];
    public Guid? Vez { get; private set; }

    /// <summary>Quanto vale a mão agora.</summary>
    public int Valor { get; private set; } = 1;

    public PedidoDeTruco? Pedido { get; private set; }

    /// <summary>O time que fez o último pedido aceito: o próximo aumento é do outro.</summary>
    public int? UltimoAPedir { get; private set; }

    /// <summary>Mão de onze ou de ferro: o valor não muda.</summary>
    public bool ValorTravado { get; private set; }

    public bool MaoDeFerro { get; private set; }

    /// <summary>O time que tem 11 e decide se joga.</summary>
    public int? TimeNaMaoDeOnze { get; private set; }

    /// <summary>Quem levou a mão que acabou; nulo quando empatou tudo.</summary>
    public int? VenceuAMao { get; private set; }

    public int PontosDaMao { get; private set; }

    /// <summary>A mão acabou porque alguém correu.</summary>
    public bool Correu { get; private set; }

    public IReadOnlyList<Guid> Vencedores { get; private set; } = [];

    /// <summary>O time que perdeu a mão que acabou: é quem bebe.</summary>
    public IReadOnlyList<Guid> PerderamAMao =>
        Fase is FaseDoTruco.FimDaMao or FaseDoTruco.Fim && VenceuAMao is { } time ? Time(1 - time) : [];

    public void Jogar(Guid jogador, int indice)
    {
        if (Fase != FaseDoTruco.Jogando) throw new AcaoNaoPermitidaException("Agora não é hora de jogar.");
        if (Pedido is not null) throw new AcaoNaoPermitidaException("Responda o truco primeiro.");
        if (Vez != jogador) throw new AcaoNaoPermitidaException("Espere a sua vez de jogar.");
        var mao = Maos[jogador];
        if (indice < 0 || indice >= mao.Count) throw new AcaoNaoPermitidaException("Essa carta não está na sua mão.");
        var carta = mao[indice];
        mao.RemoveAt(indice);
        Mesa.Add(new CartaNaMesa(jogador, carta.ToString()));
        if (Mesa.Count < _ordem.Count)
        {
            Vez = ProximoDe(jogador);
            return;
        }

        var time = VencedorDaVaza(Mesa, Manilha);
        Vazas.Add(new VazaDoTruco([.. Mesa], time));
        // Quem jogou a maior abre a próxima; empatou, quem abriu abre de novo.
        var abre = time is null
            ? _abriuAVaza
            : Mesa.Where(c => TimeDe(c.JogadorId) == time)
                .MaxBy(c => Forca(CartaDeBaralho.Ler(c.Carta), Manilha))!.JogadorId;
        Mesa.Clear();
        var (acabou, venceu) = VencedorDaMao(Vazas.Select(v => v.Time).ToList());
        if (acabou)
        {
            EncerrarAMao(venceu, Valor, correu: false);
            return;
        }
        _abriuAVaza = abre;
        Vez = abre;
    }

    public void PedirTruco(Guid jogador)
    {
        if (Fase != FaseDoTruco.Jogando) throw new AcaoNaoPermitidaException("Agora não é hora de pedir truco.");
        if (ValorTravado) throw new AcaoNaoPermitidaException("Na mão de onze não tem truco.");
        if (Pedido is not null) throw new AcaoNaoPermitidaException("Já tem um pedido esperando resposta.");
        if (Vez != jogador) throw new AcaoNaoPermitidaException("Peça truco na sua vez de jogar.");
        if (UltimoAPedir == TimeDe(jogador))
            throw new AcaoNaoPermitidaException("Seu time já pediu: agora é a vez do outro aumentar.");
        if (Valor >= PontosParaGanhar) throw new AcaoNaoPermitidaException("Doze é o máximo.");
        Pedido = new PedidoDeTruco(TimeDe(jogador), jogador, Aumento(Valor));
    }

    public void Responder(Guid jogador, RespostaAoTruco resposta)
    {
        if (Fase != FaseDoTruco.Jogando || Pedido is not { } pedido)
            throw new AcaoNaoPermitidaException("Ninguém pediu truco.");
        if (TimeDe(jogador) == pedido.Time) throw new AcaoNaoPermitidaException("Quem responde é o outro time.");
        switch (resposta)
        {
            case RespostaAoTruco.Correr:
                Pedido = null;
                EncerrarAMao(pedido.Time, Valor, correu: true);
                break;
            case RespostaAoTruco.Aceitar:
                Valor = pedido.Valor;
                UltimoAPedir = pedido.Time;
                Pedido = null;
                break;
            case RespostaAoTruco.Aumentar:
                if (pedido.Valor >= PontosParaGanhar) throw new AcaoNaoPermitidaException("Doze é o máximo.");
                // Aumentar já aceita o que foi pedido.
                Valor = pedido.Valor;
                UltimoAPedir = pedido.Time;
                Pedido = new PedidoDeTruco(TimeDe(jogador), jogador, Aumento(pedido.Valor));
                break;
        }
    }

    public void DecidirMaoDeOnze(Guid jogador, bool jogar)
    {
        if (Fase != FaseDoTruco.MaoDeOnze || TimeNaMaoDeOnze is not { } time)
            throw new AcaoNaoPermitidaException("Não é mão de onze.");
        if (TimeDe(jogador) != time)
            throw new AcaoNaoPermitidaException("Quem decide a mão de onze é o time que tem 11.");
        if (!jogar)
        {
            EncerrarAMao(1 - time, 1, correu: true);
            return;
        }
        Valor = 3;
        Fase = FaseDoTruco.Jogando;
    }

    public void ProximaMao()
    {
        if (Fase != FaseDoTruco.FimDaMao) throw new AcaoNaoPermitidaException("A mão ainda não acabou.");
        Distribuidor = ProximoDe(Distribuidor);
        Distribuir();
    }

    /// <summary>Saiu da sala no meio: a partida acaba, e vence o time de quem ficou na mesa.</summary>
    public void Sair(Guid jogador)
    {
        if (Fase == FaseDoTruco.Fim || !_ordem.Contains(jogador)) return;
        Vencedores = Time(1 - TimeDe(jogador));
        Pedido = null;
        Vez = null;
        Fase = FaseDoTruco.Fim;
    }

    /// <summary>Para os testes: dá cartas escolhidas.</summary>
    internal void Dar(Guid distribuidor, CartaDeBaralho vira, IReadOnlyDictionary<Guid, IReadOnlyList<CartaDeBaralho>> maos)
    {
        Distribuidor = distribuidor;
        Comecar(vira, maos);
    }

    private void Distribuir()
    {
        var baralho = CartaDeBaralho.Baralho().OrderBy(_ => _sorteio.Next()).ToList();
        var maos = _ordem.Select((id, i) => (id, cartas: (IReadOnlyList<CartaDeBaralho>)baralho.Skip(i * CartasNaMao).Take(CartasNaMao).ToList()))
            .ToDictionary(m => m.id, m => m.cartas);
        Mao++;
        Comecar(baralho[_ordem.Count * CartasNaMao], maos);
    }

    private void Comecar(CartaDeBaralho vira, IReadOnlyDictionary<Guid, IReadOnlyList<CartaDeBaralho>> maos)
    {
        if (Mao == 0) Mao = 1;
        Vira = vira;
        Maos.Clear();
        foreach (var (id, cartas) in maos) Maos[id] = [.. cartas];
        Mesa.Clear();
        Vazas.Clear();
        Pedido = null;
        UltimoAPedir = null;
        Valor = 1;
        VenceuAMao = null;
        PontosDaMao = 0;
        Correu = false;
        _abriuAVaza = ProximoDe(Distribuidor);
        Vez = _abriuAVaza;
        var comOnze = Enumerable.Range(0, 2).Where(t => Pontos[t] == PontosParaGanhar - 1).ToList();
        MaoDeFerro = comOnze.Count == 2;
        ValorTravado = comOnze.Count > 0;
        TimeNaMaoDeOnze = comOnze.Count == 1 ? comOnze[0] : null;
        Fase = TimeNaMaoDeOnze is null ? FaseDoTruco.Jogando : FaseDoTruco.MaoDeOnze;
    }

    private void EncerrarAMao(int? time, int pontos, bool correu)
    {
        VenceuAMao = time;
        PontosDaMao = time is null ? 0 : pontos;
        Correu = correu;
        Vez = null;
        if (time is { } t) Pontos[t] += pontos;
        if (time is { } vencedor && Pontos[vencedor] >= PontosParaGanhar)
        {
            Vencedores = Time(vencedor);
            Fase = FaseDoTruco.Fim;
        }
        else Fase = FaseDoTruco.FimDaMao;
    }

    private Guid ProximoDe(Guid jogador) => _ordem[(_ordem.IndexOf(jogador) + 1) % _ordem.Count];

    private static int Aumento(int valor) => valor == 1 ? 3 : valor + 3;

    private static string Seguinte(string valor)
    {
        var posicao = CartaDeBaralho.Valores.ToList().IndexOf(valor);
        return CartaDeBaralho.Valores[(posicao + 1) % CartaDeBaralho.Valores.Count];
    }

    private static int Forca(CartaDeBaralho carta, string manilha) =>
        carta.Valor == manilha ? 100 + (int)carta.Naipe : CartaDeBaralho.Valores.ToList().IndexOf(carta.Valor);

    /// <summary>A maior carta leva para o time de quem jogou; empate entre times diferentes, ninguém.</summary>
    private int? VencedorDaVaza(IReadOnlyList<CartaNaMesa> mesa, string manilha)
    {
        var maior = mesa.Max(c => Forca(CartaDeBaralho.Ler(c.Carta), manilha));
        var times = mesa.Where(c => Forca(CartaDeBaralho.Ler(c.Carta), manilha) == maior)
            .Select(c => TimeDe(c.JogadorId)).Distinct().ToList();
        return times.Count == 1 ? times[0] : null;
    }

    /// <summary>
    /// Melhor de 3. Empatou a primeira, leva quem ganhar a seguinte; empatou a segunda ou a
    /// terceira, leva quem fez a primeira; empatou as três, ninguém leva.
    /// </summary>
    internal static (bool Acabou, int? Time) VencedorDaMao(IReadOnlyList<int?> vazas)
    {
        if (vazas.Count < 2) return (false, null);
        var (primeira, segunda) = (vazas[0], vazas[1]);
        if (primeira is { } p)
        {
            if (segunda is null || segunda == p) return (true, p);
            return vazas.Count < 3 ? (false, null) : (true, vazas[2] ?? p);
        }
        if (segunda is { } s) return (true, s);
        return vazas.Count < 3 ? (false, null) : (true, vazas[2]);
    }
}
