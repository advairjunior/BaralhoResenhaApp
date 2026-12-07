namespace BaralhoResenhaApp.Api.Dominio;

/// <summary>"👎 Tira essa": a carta sai do baralho da noite e vem outra.</summary>
public sealed partial class Sala
{
    private readonly HashSet<string> _tiradas = [];

    /// <summary>Quem tirou a carta anterior; aparece só na carta seguinte.</summary>
    public string? CartaTiradaPor { get; private set; }

    /// <returns>A carta que saiu, ou nulo se a rodada já tinha passado.</returns>
    public Carta? Tirar(string token, int numeroDaRodada)
    {
        lock (_trinco)
        {
            var jogador = ExigirAnfitriao(token, SoQuemCriouPuxaCarta);
            if (Fase is FaseDaSala.Lobby or FaseDaSala.Fim || !RodadaEmAndamento(numeroDaRodada)) return null;
            var carta = Rodada!.Carta;
            if (carta.Modo is ModoDeJogo.Fodinha or ModoDeJogo.Truco)
                throw new AcaoNaoPermitidaException(
                    $"{(carta.Modo == ModoDeJogo.Truco ? "O Truco" : "A Fodinha")} não sai do baralho: " +
                    "para parar, troque o jogo ou encerre a noite.");
            _tiradas.Add(carta.Id);
            jogador.Estatisticas.Tiradas++;
            // Regra-relâmpago tirada não vale mais.
            // Tirar a vez da regra pula só a pergunta.
            if (carta.Modo == ModoDeJogo.RegraRelampago && !Rodada.VezDaRegra) Regra = null;
            else GastarUmaCartaDaRegra();
            Distribuir();
            CartaTiradaPor = jogador.Nome;
            Tocar();
            return carta;
        }
    }
}
