namespace BaralhoResenhaApp.Api.Dominio;

/// <summary>
/// 📡 Na Mesma Onda: a carta é uma régua entre dois lados ("Comida ruim ↔ Comida boa").
/// O servidor sorteia o alvo, de 0 a 100, e só o celular da pessoa da vez recebe.
/// Ela dá uma pista em voz alta ("pastel de rodoviária") e a turma arrasta o ponteiro
/// em segredo. Quem ficou a mais de <see cref="LarguraDaOnda"/> do alvo leva ponto; se
/// ninguém pegou a onda, a pista foi ruim e quem deu leva junto. Na mosca, carta na manga.
/// </summary>
public sealed partial class Sala
{
    /// <summary>Até essa distância do alvo, o palpite pegou a onda.</summary>
    internal const int LarguraDaOnda = 20;

    /// <summary>Até essa distância, o palpite foi na mosca.</summary>
    internal const int NaMoscaDaOnda = 3;

    private static int SortearOnda(Random sorteio) => sorteio.Next(0, 101);

    private static string ValidarPalpiteNaOnda(Rodada rodada, Jogador jogador, string resposta)
    {
        if (jogador.Id == rodada.Alvo)
            throw new AcaoNaoPermitidaException("Você dá a pista: espere a turma.");
        if (!int.TryParse((resposta ?? string.Empty).Trim(), out var palpite) || palpite is < 0 or > 100)
            throw new AcaoNaoPermitidaException("Arraste o ponteiro de 0 a 100.");
        return palpite.ToString();
    }

    private Revelacao RevelarOnda(Rodada rodada, List<KeyValuePair<Guid, string>> respostas)
    {
        var alvo = rodada.Onda ?? 0;
        var palpites = respostas
            .Where(r => r.Key != rodada.Alvo)
            .Select(r => new ChuteRevelado(r.Key, int.Parse(r.Value)))
            .OrderBy(c => Math.Abs(c.Valor - alvo))
            .ToList();
        var longe = palpites.Where(c => Math.Abs(c.Valor - alvo) > LarguraDaOnda).Select(c => c.JogadorId).ToList();
        // Ninguém pegou a onda: a pista não levou ninguém até lá.
        var daVez = _jogadores.FirstOrDefault(j => j.Id == rodada.Alvo);
        if (daVez is not null && palpites.Count > 0 && longe.Count == palpites.Count) longe.Add(daVez.Id);
        foreach (var jogador in _jogadores.Where(j =>
                     palpites.Any(c => c.JogadorId == j.Id && Math.Abs(c.Valor - alvo) <= NaMoscaDaOnda)))
            DarCarta(jogador);
        return new Revelacao([], [], [], longe, null)
        {
            RespostaCerta = alvo,
            Chutes = palpites,
        };
    }
}
