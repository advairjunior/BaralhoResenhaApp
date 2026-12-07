using BaralhoResenhaApp.Api.Dominio;
using BaralhoResenhaApp.Api.Infraestrutura;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// 📡 Na Mesma Onda: a carta é uma régua entre dois lados ("Comida ruim ↔ Comida boa").
/// Só a pessoa da vez vê onde está o alvo, de 0 a 100, e dá uma pista em voz alta;
/// a turma arrasta o ponteiro em segredo. Quem ficou longe do alvo leva ponto.
/// </summary>
public sealed class NaMesmaOndaTestes
{
    private static readonly Carta Comida = new("mo-1", ModoDeJogo.NaMesmaOnda, NivelDaCarta.Leve,
        "Comida ruim ↔ Comida boa", Opcoes: ["Comida ruim", "Comida boa"]);

    private sealed record Mesa(Sala Sala, Jogador[] Todos)
    {
        public int Rodada => Sala.Rodada!.Numero;
        public RodadaVisivel Visao(Jogador jogador) => Sala.Visao(jogador.Token).Rodada!;
        public Jogador DaVez => Todos.Single(j => j.Id == Sala.Rodada!.Alvo);
        public Jogador[] Turma => Todos.Where(j => j.Id != Sala.Rodada!.Alvo).ToArray();
        public int Alvo => Visao(DaVez).MeuAlvo!.Value;
        public void Palpitar(Jogador jogador, int palpite) => Palpitar(jogador, palpite.ToString());
        public void Palpitar(Jogador jogador, string palpite) => Sala.Responder(jogador.Token, Rodada, palpite);

        /// <summary>Um palpite a <paramref name="distancia"/> do alvo, sempre dentro da régua.</summary>
        public int Longe(int distancia) => Alvo >= 50 ? Alvo - distancia : Alvo + distancia;
    }

    private static Mesa Montar(int semente = 8)
    {
        var sala = new Sala("ABCD", new Baralho([Comida]), new Random(semente));
        var todos = new[] { "Ana", "Beto", "Caio", "Duda" }.Select(n => sala.Entrar(n, false)).ToArray();
        sala.Configurar(todos[0].Token, new ConfiguracaoDoJogo(NivelDaCarta.Leve, [ModoDeJogo.NaMesmaOnda],
            ZonaSegura: true, Ritmo: RitmoDaBebida.Raiz));
        sala.Comecar(todos[0].Token);
        return new Mesa(sala, todos);
    }

    [Fact]
    public void SoAPessoaDaVezVeOAlvo()
    {
        var mesa = Montar();

        Assert.NotNull(mesa.Sala.Rodada!.Alvo);
        Assert.InRange(mesa.Alvo, 0, 100);
        Assert.All(mesa.Turma, j => Assert.Null(mesa.Visao(j).MeuAlvo));
        Assert.Equal(["Comida ruim", "Comida boa"], mesa.Visao(mesa.Turma[0]).Opcoes);
    }

    [Fact]
    public void OAlvoMudaDeUmaCartaParaOutra()
    {
        var alvos = Enumerable.Range(1, 12).Select(semente => Montar(semente).Alvo).Distinct().ToList();

        Assert.True(alvos.Count >= 6, $"só {alvos.Count} alvos diferentes");
    }

    [Fact]
    public void QuemDaAPistaNaoPalpita()
    {
        var mesa = Montar();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Palpitar(mesa.DaVez, 50));
        Assert.Equal("Você dá a pista: espere a turma.", erro.Message);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("101")]
    [InlineData("meio")]
    [InlineData("")]
    public void OPalpiteFicaNaRegua(string palpite)
    {
        var mesa = Montar();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Palpitar(mesa.Turma[0], palpite));
        Assert.Equal("Arraste o ponteiro de 0 a 100.", erro.Message);
    }

    [Fact]
    public void RevelaQuandoATurmaInteiraPalpitouSemEsperarAPessoaDaVez()
    {
        var mesa = Montar();

        foreach (var jogador in mesa.Turma.SkipLast(1)) mesa.Palpitar(jogador, 50);
        Assert.Equal(FaseDaSala.Carta, mesa.Sala.Fase);
        Assert.Null(mesa.Visao(mesa.Turma[0]).Revelacao);

        mesa.Palpitar(mesa.Turma[^1], 50);

        Assert.Equal(FaseDaSala.Revelada, mesa.Sala.Fase);
        var revelacao = mesa.Visao(mesa.Turma[0]).Revelacao!;
        Assert.Equal(mesa.Alvo, revelacao.RespostaCerta);
        Assert.Equal(3, revelacao.Chutes.Count);
    }

    [Fact]
    public void QuemFicouLongeDoAlvoLevaPontoENaMoscaGanhaCarta()
    {
        var mesa = Montar();
        var (perto, naMosca, longe) = (mesa.Turma[0], mesa.Turma[1], mesa.Turma[2]);

        mesa.Palpitar(perto, mesa.Longe(15));
        mesa.Palpitar(naMosca, mesa.Longe(2));
        mesa.Palpitar(longe, mesa.Longe(30));

        var revelacao = mesa.Visao(perto).Revelacao!;
        Assert.Equal([longe.Id], revelacao.Perderam);
        Assert.Equal([naMosca.Id, perto.Id, longe.Id], revelacao.Chutes.Select(c => c.JogadorId));
        Assert.Contains(naMosca.Id, mesa.Sala.Rodada!.Ganharam);
        Assert.DoesNotContain(mesa.DaVez.Id, revelacao.Perderam);
    }

    [Fact]
    public void NinguemNaOndaAPistaFoiRuimEQuemDeuTambemLeva()
    {
        var mesa = Montar();

        foreach (var jogador in mesa.Turma) mesa.Palpitar(jogador, mesa.Longe(25));

        var revelacao = mesa.Visao(mesa.Turma[0]).Revelacao!;
        Assert.Equal(mesa.Todos.Select(j => j.Id).Order(), revelacao.Perderam.Order());
    }

    [Fact]
    public void BancoTemReguasComDoisLados()
    {
        var cartas = CatalogoDeCartas.Carregar().Cartas.Where(c => c.Modo == ModoDeJogo.NaMesmaOnda).ToList();

        Assert.True(cartas.Count >= 30, $"só {cartas.Count} réguas");
        Assert.All(cartas, c =>
        {
            Assert.StartsWith("mo-", c.Id);
            Assert.Equal(2, c.Opcoes?.Count);
            Assert.All(c.Opcoes!, o => Assert.InRange(o.Length, 1, 24));
            Assert.Equal($"{c.Opcoes![0]} ↔ {c.Opcoes[1]}", c.Texto);
        });
    }
}
