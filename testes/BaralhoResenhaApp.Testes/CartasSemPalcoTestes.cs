using System.Text.RegularExpressions;
using BaralhoResenhaApp.Api.Dominio;
using BaralhoResenhaApp.Api.Infraestrutura;

namespace BaralhoResenhaApp.Testes;

/// <summary>
/// Nem todo mundo topa subir no palco: a carta da resenha pede conversa, voto e história,
/// nunca que uma pessoa sozinha imite, narre, cante, dance ou faça pose para a mesa.
/// Quem quer brincadeira de palco liga a mímica, a Palavra proibida ou a Roda de Música.
/// </summary>
public sealed class CartasSemPalcoTestes
{
    private static readonly Regex Palco = new(
        @"imit|narr|sotaque|cantando|canta o começo|trecho de música|dancinha|dança de festa|desfil|\bpose\b|" +
        @"serenata|locutor|telejornal|voz de|rimando|coach motivacional|stand-up|comercial de TV|" +
        @"declaração de amor|discurso de padrinho|político|mostra agora|solta uma|canta um pedacinho",
        RegexOptions.IgnoreCase);

    /// <summary>Jogos em que se apresentar é a própria brincadeira, e a turma escolhe ligar.</summary>
    private static readonly ModoDeJogo[] JogosDePalco =
        [ModoDeJogo.ImagemEAcao, ModoDeJogo.PalavraProibida, ModoDeJogo.Musica];

    [Fact]
    public void NenhumaCartaPedeNumeroDePalcoSozinho()
    {
        var comPalco = CatalogoDeCartas.Carregar().Cartas
            .Where(c => !JogosDePalco.Contains(c.Modo) && Palco.IsMatch(c.Texto))
            .Select(c => $"{c.Id}: {c.Texto}")
            .ToList();

        Assert.True(comPalco.Count == 0, "Cartas de palco:\n" + string.Join("\n", comPalco));
    }

    [Fact]
    public void AMissaoDeFazerRirEConversaNaoApresentacao()
    {
        var comPalco = CatalogoDeCartas.Carregar().Iscas.Risadas
            .Where(m => Palco.IsMatch(m) || Regex.IsMatch(m, @"cant|danç|robô|animal|propaganda|apresentador", RegexOptions.IgnoreCase))
            .ToList();

        Assert.True(comPalco.Count == 0, "Missões de palco:\n" + string.Join("\n", comPalco));
        Assert.True(CatalogoDeCartas.Carregar().Iscas.Risadas.Count >= 8);
    }

    [Fact]
    public void PrendaEMicoDaSalaSemAlcoolNaoSaoPalco()
    {
        // Na sala sem álcool, a prenda é o gole de quem não bebe: contar, mostrar o celular,
        // fazer um favor para a turma. Nada de cantar, dançar ou imitar na frente de todos.
        var prendas = CatalogoDeCartas.Carregar().Prendas;
        string[] todas = [.. prendas.Leve, .. prendas.Resenha, .. prendas.Picante, .. prendas.Micos];
        var comPalco = todas
            .Where(p => Palco.IsMatch(p) || Regex.IsMatch(p,
                @"\bcant(e|ar|ando|a o)\b|\bdan[cç]|imite|\brap\b|discurso|declame|polichinelo|leilão|trailer|cantada para",
                RegexOptions.IgnoreCase))
            .ToList();

        Assert.True(comPalco.Count == 0, "Prendas de palco:\n" + string.Join("\n", comPalco));
    }
}
