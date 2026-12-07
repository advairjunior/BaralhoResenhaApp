using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BaralhoResenhaApp.Api.Dominio;

public enum FaseDoStop { Escrevendo, Conferindo }

/// <param name="Contestaram">Quem tocou em "não vale" nesta resposta.</param>
public sealed record RespostaDoStop(
    string Texto, int Pontos, bool ForaDaLetra, bool Repetida, bool Anulada, IReadOnlyList<Guid> Contestaram);

/// <summary>
/// ✋ Stop (adedanha). A carta traz as categorias; o servidor sorteia a letra. Cada um
/// preenche no próprio celular (o rascunho vai sendo guardado) e quem completou tudo
/// grita "Stop!": os outros têm <see cref="Tolerancia"/> para fechar a palavra. Na
/// conferência, resposta sozinha vale 10, repetida 5, vazia ou fora da letra 0, e a
/// maioria dos outros pode anular uma resposta que não vale.
/// </summary>
public sealed class RodadaDoStop
{
    /// <summary>Sem K, Q, U, W, X, Y, Z e H: com elas ninguém preenche nada.</summary>
    public const string Letras = "ABCDEFGIJLMNOPRSTV";

    public const int TamanhoDaResposta = 30;
    public const int PontosSozinha = 10;
    public const int PontosRepetida = 5;

    /// <summary>O tempo de fechar a palavra depois do grito.</summary>
    public static readonly TimeSpan Tolerancia = TimeSpan.FromSeconds(10);

    /// <summary>A rede atrasa: o fim do tempo vale um pouco antes para quem pede a conferência.</summary>
    private static readonly TimeSpan Folga = TimeSpan.FromSeconds(1.5);

    private readonly Dictionary<(Guid Autor, int Categoria), HashSet<Guid>> _contestacoes = [];

    public RodadaDoStop(char letra, IReadOnlyList<string> categorias)
    {
        Letra = letra;
        CategoriasDaCarta = categorias;
    }

    public char Letra { get; }
    public IReadOnlyList<string> CategoriasDaCarta { get; }
    public FaseDoStop Fase { get; private set; } = FaseDoStop.Escrevendo;
    public Guid? GritouStop { get; private set; }
    public DateTimeOffset? TerminaEm { get; private set; }

    /// <summary>A última versão de cada um, na ordem em que começaram a escrever.</summary>
    public Dictionary<Guid, string[]> Respostas { get; } = [];

    /// <summary>Quem escreveu alguma coisa: só esses entram na conta.</summary>
    public IReadOnlyList<Guid> Participantes =>
        Respostas.Where(r => r.Value.Any(texto => texto.Length > 0)).Select(r => r.Key).ToList();

    /// <summary>"Nome · Fruta · Cidade" vira as três categorias.</summary>
    public static IReadOnlyList<string> Categorias(string textoDaCarta) =>
        textoDaCarta.Split('·', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public static char SortearLetra(Random sorteio) => Letras[sorteio.Next(Letras.Length)];

    public void Escrever(Guid jogador, IReadOnlyList<string> respostas, bool gritar, DateTimeOffset agora)
    {
        if (Fase != FaseDoStop.Escrevendo || TerminaEm is { } fim && agora > fim + Folga)
            throw new AcaoNaoPermitidaException("O tempo acabou: agora é conferir.");
        if (respostas.Count != CategoriasDaCarta.Count)
            throw new AcaoNaoPermitidaException("Responda uma coisa para cada categoria.");
        var limpas = respostas.Select(r => Regex.Replace(r ?? string.Empty, @"\s+", " ").Trim()).ToArray();
        if (limpas.Any(r => new StringInfo(r).LengthInTextElements > TamanhoDaResposta))
            throw new AcaoNaoPermitidaException($"Resposta curta: até {TamanhoDaResposta} letras.");
        if (gritar && GritouStop is null)
        {
            if (!limpas.All(ComecaComALetra))
                throw new AcaoNaoPermitidaException($"Preencha tudo com a letra {Letra} antes do Stop.");
            GritouStop = jogador;
            TerminaEm = agora + Tolerancia;
        }
        Respostas[jogador] = limpas;
    }

    /// <summary>Acabou o tempo depois do grito: passa para a conferência.</summary>
    public bool Conferir(DateTimeOffset agora)
    {
        if (Fase != FaseDoStop.Escrevendo || TerminaEm is not { } fim || agora < fim - Folga) return false;
        Fase = FaseDoStop.Conferindo;
        return true;
    }

    /// <summary>"Não vale": tocar de novo desfaz.</summary>
    public void Contestar(Guid quem, Guid autor, int categoria)
    {
        if (Fase != FaseDoStop.Conferindo)
            throw new AcaoNaoPermitidaException("Espere o Stop para conferir.");
        if (quem == autor) throw new AcaoNaoPermitidaException("Essa é sua: deixe a turma julgar.");
        if (!Respostas.TryGetValue(autor, out var respostas) || categoria < 0 || categoria >= respostas.Length ||
            !ComecaComALetra(respostas[categoria]))
            throw new AcaoNaoPermitidaException("Essa resposta já não vale nada.");
        var quemContestou = _contestacoes.TryGetValue((autor, categoria), out var conjunto)
            ? conjunto
            : _contestacoes[(autor, categoria)] = [];
        if (!quemContestou.Remove(quem)) quemContestou.Add(quem);
    }

    public RespostaDoStop Avaliar(Guid autor, int categoria)
    {
        var texto = Respostas.TryGetValue(autor, out var respostas) ? respostas[categoria] : string.Empty;
        var contestaram = _contestacoes.TryGetValue((autor, categoria), out var conjunto) ? conjunto.ToList() : [];
        var foraDaLetra = texto.Length > 0 && !ComecaComALetra(texto);
        var anulada = !foraDaLetra && Anulada(autor, categoria);
        var vale = ComecaComALetra(texto) && !anulada;
        var repetida = vale && Respostas.Any(outro => outro.Key != autor && Vale(outro.Key, categoria) &&
            Normalizar(outro.Value[categoria]) == Normalizar(texto));
        var pontos = !vale ? 0 : repetida ? PontosRepetida : PontosSozinha;
        return new RespostaDoStop(texto, pontos, foraDaLetra, repetida, anulada, contestaram);
    }

    public int Pontos(Guid autor) => Enumerable.Range(0, CategoriasDaCarta.Count).Sum(c => Avaliar(autor, c).Pontos);

    private bool Vale(Guid autor, int categoria) =>
        ComecaComALetra(Respostas[autor][categoria]) && !Anulada(autor, categoria);

    /// <summary>Anula quando mais da metade dos outros participantes diz que não vale.</summary>
    private bool Anulada(Guid autor, int categoria)
    {
        var contra = _contestacoes.TryGetValue((autor, categoria), out var conjunto) ? conjunto.Count : 0;
        var outros = Participantes.Count(p => p != autor);
        return contra > 0 && contra * 2 > outros;
    }

    private bool ComecaComALetra(string texto) =>
        Normalizar(texto) is { Length: > 0 } normal && normal[0] == char.ToLowerInvariant(Letra);

    /// <summary>Sem acento, sem maiúscula e sem espaço sobrando: "Rio  de Janeiro" = "rio de janeiro".</summary>
    internal static string Normalizar(string texto)
    {
        var decomposto = Regex.Replace(texto, @"\s+", " ").Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var limpo = new StringBuilder();
        foreach (var letra in decomposto)
            if (CharUnicodeInfo.GetUnicodeCategory(letra) != UnicodeCategory.NonSpacingMark) limpo.Append(letra);
        return limpo.ToString().Normalize(NormalizationForm.FormC);
    }
}
