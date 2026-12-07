using BaralhoResenhaApp.Api.Dominio;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// ✋ Stop (adedanha): sorteia uma letra, cada um preenche as categorias no celular e
/// quem termina grita "Stop!". Os outros têm uns segundos para fechar a palavra. Na
/// conferência, resposta sozinha vale 10, repetida 5, fora da letra 0; a maioria dos
/// outros pode anular uma resposta.
/// </summary>
public sealed class StopTestes
{
    private static readonly Guid Ana = Guid.NewGuid(), Beto = Guid.NewGuid(), Caio = Guid.NewGuid();
    private static readonly DateTimeOffset Agora = new(2026, 12, 7, 22, 0, 0, TimeSpan.Zero);

    private static RodadaDoStop Nova() => new('R', ["Nome", "Fruta", "Cidade"]);

    [Fact]
    public void SoGritaStopQuemPreencheuTudoComALetra()
    {
        var stop = Nova();

        var erro = Assert.Throws<AcaoNaoPermitidaException>(() =>
            stop.Escrever(Ana, ["Rafael", "", "Recife"], gritar: true, Agora));
        Assert.Equal("Preencha tudo com a letra R antes do Stop.", erro.Message);
        Assert.Throws<AcaoNaoPermitidaException>(() =>
            stop.Escrever(Ana, ["Rafael", "Banana", "Recife"], gritar: true, Agora));

        stop.Escrever(Ana, ["Rafael", "Romã", "Recife"], gritar: true, Agora);

        Assert.Equal(Ana, stop.GritouStop);
        Assert.Equal(Agora + RodadaDoStop.Tolerancia, stop.TerminaEm);
    }

    [Fact]
    public void DepoisDoStopOsOutrosAindaFechamAPalavraAteOTempoAcabar()
    {
        var stop = Nova();
        stop.Escrever(Beto, ["Ro", "", ""], gritar: false, Agora);
        stop.Escrever(Ana, ["Rafael", "Romã", "Recife"], gritar: true, Agora);

        stop.Escrever(Beto, ["Roberto", "", ""], gritar: false, Agora.AddSeconds(5));
        Assert.False(stop.Conferir(Agora.AddSeconds(5)));
        Assert.True(stop.Conferir(Agora + RodadaDoStop.Tolerancia));

        Assert.Equal(FaseDoStop.Conferindo, stop.Fase);
        Assert.Equal(["Roberto", "", ""], stop.Respostas[Beto]);
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() =>
            stop.Escrever(Beto, ["Roberto", "Rambutã", ""], gritar: false, Agora.AddSeconds(30)));
        Assert.Equal("O tempo acabou: agora é conferir.", erro.Message);
    }

    [Fact]
    public void SemStopNaoTemConferencia()
    {
        var stop = Nova();
        stop.Escrever(Ana, ["Rafael", "", ""], gritar: false, Agora);

        Assert.False(stop.Conferir(Agora.AddMinutes(10)));
        Assert.Equal(FaseDoStop.Escrevendo, stop.Fase);
    }

    [Fact]
    public void SozinhaValeDezRepetidaCincoForaDaLetraZero()
    {
        var stop = Nova();
        stop.Escrever(Beto, ["Rafael", "Banana", "rio de janeiro"], gritar: false, Agora);
        stop.Escrever(Caio, ["", "", ""], gritar: false, Agora);
        stop.Escrever(Ana, ["Rafaél", "Romã", "Rio  de Janeiro"], gritar: true, Agora);
        stop.Conferir(Agora + RodadaDoStop.Tolerancia);

        Assert.Equal(5, stop.Avaliar(Ana, 0).Pontos);
        Assert.True(stop.Avaliar(Ana, 0).Repetida);
        Assert.Equal(10, stop.Avaliar(Ana, 1).Pontos);
        Assert.Equal(0, stop.Avaliar(Beto, 1).Pontos);
        Assert.True(stop.Avaliar(Beto, 1).ForaDaLetra);
        Assert.Equal(5, stop.Avaliar(Beto, 2).Pontos);
        Assert.Equal(20, stop.Pontos(Ana));
        Assert.Equal(10, stop.Pontos(Beto));
        // Quem não escreveu nada não está na conta.
        Assert.Equal([Beto, Ana], stop.Participantes);
    }

    [Fact]
    public void AMaioriaDosOutrosAnulaUmaResposta()
    {
        var stop = Nova();
        stop.Escrever(Beto, ["Roberto", "Rambutã", "Roma"], gritar: false, Agora);
        stop.Escrever(Caio, ["Rui", "Rabanete", "Rio"], gritar: false, Agora);
        stop.Escrever(Ana, ["Rafael", "Romã", "Recife"], gritar: true, Agora);
        stop.Conferir(Agora + RodadaDoStop.Tolerancia);

        stop.Contestar(Ana, Caio, 1);
        Assert.Equal(10, stop.Avaliar(Caio, 1).Pontos);
        Assert.Equal([Ana], stop.Avaliar(Caio, 1).Contestaram);
        stop.Contestar(Beto, Caio, 1);
        Assert.True(stop.Avaliar(Caio, 1).Anulada);
        Assert.Equal(0, stop.Avaliar(Caio, 1).Pontos);

        // Tocar de novo desfaz.
        stop.Contestar(Beto, Caio, 1);
        Assert.False(stop.Avaliar(Caio, 1).Anulada);
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() => stop.Contestar(Caio, Caio, 0));
        Assert.Equal("Essa é sua: deixe a turma julgar.", erro.Message);
    }

    [Fact]
    public void RespostaAnuladaNaoDeixaAOutraRepetida()
    {
        var stop = Nova();
        stop.Escrever(Beto, ["Roberto", "Rambutã", "Roma"], gritar: false, Agora);
        stop.Escrever(Caio, ["Rui", "Romã", "Rio"], gritar: false, Agora);
        stop.Escrever(Ana, ["Rafael", "Romã", "Recife"], gritar: true, Agora);
        stop.Conferir(Agora + RodadaDoStop.Tolerancia);

        stop.Contestar(Ana, Caio, 1);
        stop.Contestar(Beto, Caio, 1);

        Assert.Equal(10, stop.Avaliar(Ana, 1).Pontos);
    }

    [Fact]
    public void ARespostaTemTamanhoEQuantidadeCertos()
    {
        var stop = Nova();

        Assert.Throws<AcaoNaoPermitidaException>(() => stop.Escrever(Ana, ["Rafael"], gritar: false, Agora));
        var erro = Assert.Throws<AcaoNaoPermitidaException>(() =>
            stop.Escrever(Ana, [new string('R', RodadaDoStop.TamanhoDaResposta + 1), "", ""], gritar: false, Agora));
        Assert.Equal($"Resposta curta: até {RodadaDoStop.TamanhoDaResposta} letras.", erro.Message);
    }

    [Fact]
    public void ACartaTrazAsCategoriasSeparadasPorPonto()
    {
        Assert.Equal(["Nome", "Fruta", "Desculpa para ir embora"],
            RodadaDoStop.Categorias("Nome · Fruta · Desculpa para ir embora"));
    }
}
