using BaralhoResenhaApp.Api.Dominio;
using BaralhoResenhaApp.Api.Infraestrutura;
using Microsoft.Extensions.Time.Testing;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// ✋ Stop na sala: a carta traz as categorias e a sala sorteia a letra. Enquanto
/// escrevem, cada celular só vê as próprias respostas; na conferência, todas. Quem
/// criou a sala fecha a conta: quem fez menos pontos leva, quem fez mais ganha carta.
/// </summary>
public sealed class StopNaSalaTestes
{
    private static readonly Carta Categorias = new("st-1", ModoDeJogo.Stop, NivelDaCarta.Leve, "Nome · Fruta · Cidade");

    private sealed record Mesa(Sala Sala, Jogador Ana, Jogador Beto, Jogador Caio, FakeTimeProvider Relogio)
    {
        public int Rodada => Sala.Rodada!.Numero;
        public RodadaDoStop Stop => Sala.Rodada!.Stop!;
        public string Letra => Stop.Letra.ToString();
        public StopVisivel Visao(Jogador jogador) => Sala.Visao(jogador.Token).Rodada!.Stop!;
    }

    private static Mesa Montar()
    {
        var relogio = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var sala = new Sala("ABCD", new Baralho([Categorias]), new Random(3), relogio);
        var ana = sala.Entrar("Ana", false);
        var beto = sala.Entrar("Beto", false);
        var caio = sala.Entrar("Caio", false);
        sala.Configurar(ana.Token, new ConfiguracaoDoJogo(NivelDaCarta.Leve, [ModoDeJogo.Stop], ZonaSegura: true,
            PassarSozinho: false));
        sala.Comecar(ana.Token);
        return new Mesa(sala, ana, beto, caio, relogio);
    }

    /// <summary>Ana grita Stop com tudo certo; Beto repete o nome dela; Caio não escreve nada certo.</summary>
    private static void JogarAteConferir(Mesa mesa)
    {
        var l = mesa.Letra;
        mesa.Sala.EscreverNoStop(mesa.Beto.Token, mesa.Rodada, [$"{l}afa", "", ""], gritar: false);
        mesa.Sala.EscreverNoStop(mesa.Caio.Token, mesa.Rodada, ["Xuxa", "", ""], gritar: false);
        Assert.True(mesa.Sala.EscreverNoStop(mesa.Ana.Token, mesa.Rodada, [$"{l}afa", $"{l}x", $"{l}y"], gritar: true));
        mesa.Relogio.Advance(RodadaDoStop.Tolerancia);
        mesa.Sala.ConferirStop(mesa.Beto.Token, mesa.Rodada);
    }

    [Fact]
    public void ACartaTrazAsCategoriasEASalaSorteiaALetra()
    {
        var mesa = Montar();

        Assert.Equal(["Nome", "Fruta", "Cidade"], mesa.Stop.CategoriasDaCarta);
        Assert.Contains(mesa.Stop.Letra, RodadaDoStop.Letras);
        Assert.Equal(mesa.Letra, mesa.Visao(mesa.Beto).Letra);
    }

    [Fact]
    public void EnquantoEscrevemCadaUmSoVeASua()
    {
        var mesa = Montar();
        mesa.Sala.EscreverNoStop(mesa.Beto.Token, mesa.Rodada, ["Beto escreveu", "", ""], gritar: false);

        var daAna = mesa.Visao(mesa.Ana);
        Assert.Empty(daAna.Respostas);
        Assert.Equal(["", "", ""], daAna.MinhasRespostas);
        Assert.Equal([mesa.Beto.Id], daAna.Escrevendo);
        Assert.Equal(["Beto escreveu", "", ""], mesa.Visao(mesa.Beto).MinhasRespostas);
    }

    [Fact]
    public void ORascunhoNaoAvisaATurmaMasOGritoAvisa()
    {
        var mesa = Montar();

        Assert.False(mesa.Sala.EscreverNoStop(mesa.Beto.Token, mesa.Rodada, ["B", "", ""], gritar: false));
    }

    [Fact]
    public void DepoisDoTempoTodasAsRespostasAparecemComOsPontos()
    {
        var mesa = Montar();

        JogarAteConferir(mesa);

        var visao = mesa.Visao(mesa.Caio);
        Assert.Equal(FaseDoStop.Conferindo, visao.Fase);
        Assert.Equal(mesa.Ana.Id, visao.GritouStop);
        var daAna = visao.Respostas.Single(r => r.JogadorId == mesa.Ana.Id);
        Assert.Equal(25, daAna.Pontos);
        Assert.Equal(0, visao.Respostas.Single(r => r.JogadorId == mesa.Caio.Id).Pontos);
    }

    [Fact]
    public void NaoDaParaConferirAntesDoTempo()
    {
        var mesa = Montar();
        mesa.Sala.EscreverNoStop(mesa.Ana.Token, mesa.Rodada, [$"{mesa.Letra}a", $"{mesa.Letra}b", $"{mesa.Letra}c"], gritar: true);

        mesa.Sala.ConferirStop(mesa.Beto.Token, mesa.Rodada);

        Assert.Equal(FaseDoStop.Escrevendo, mesa.Stop.Fase);
        Assert.True(mesa.Visao(mesa.Beto).RestamSegundos > 5);
    }

    [Fact]
    public void ATurmaAnulaNoNaoVale()
    {
        var mesa = Montar();
        JogarAteConferir(mesa);

        mesa.Sala.ContestarNoStop(mesa.Beto.Token, mesa.Rodada, mesa.Ana.Id, 1);
        mesa.Sala.ContestarNoStop(mesa.Caio.Token, mesa.Rodada, mesa.Ana.Id, 1);

        Assert.True(mesa.Visao(mesa.Ana).Respostas.Single(r => r.JogadorId == mesa.Ana.Id).Respostas[1].Anulada);
    }

    [Fact]
    public void QuemCriouASalaFechaAContaQuemFezMenosLevaQuemFezMaisGanhaCarta()
    {
        var mesa = Montar();
        JogarAteConferir(mesa);

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.FecharStop(mesa.Beto.Token, mesa.Rodada));
        Assert.Equal("Só quem criou a sala fecha a conta.", erro.Message);
        mesa.Sala.FecharStop(mesa.Ana.Token, mesa.Rodada);

        Assert.Equal(FaseDaSala.Revelada, mesa.Sala.Fase);
        var revelacao = mesa.Sala.Rodada!.Revelacao!;
        Assert.Equal([mesa.Caio.Id], revelacao.Perderam);
        Assert.Equal([mesa.Ana.Id], revelacao.Escolhidos);
        Assert.Equal(1, mesa.Caio.Pontos);
        Assert.NotEmpty(mesa.Ana.Mao);
    }

    [Fact]
    public void SoFechaDepoisDaConferencia()
    {
        var mesa = Montar();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => mesa.Sala.FecharStop(mesa.Ana.Token, mesa.Rodada));
        Assert.Equal("Espere alguém gritar Stop e o tempo acabar.", erro.Message);
    }

    [Fact]
    public void OBancoTemCategoriasDeStopEmTodosOsNiveis()
    {
        var cartas = CatalogoDeCartas.Carregar().Cartas.Where(c => c.Modo == ModoDeJogo.Stop).ToList();

        Assert.All(Enum.GetValues<NivelDaCarta>(), nivel => Assert.Contains(cartas, c => c.Nivel == nivel));
        Assert.All(cartas, c => Assert.InRange(RodadaDoStop.Categorias(c.Texto).Count, 4, 6));
        Assert.All(cartas, c => Assert.StartsWith("st-", c.Id));
    }
}
