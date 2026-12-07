using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BaralhoResenhaApp.Api.Dominio;

namespace BaralhoResenhaApp.Api.Infraestrutura;

/// <summary>
/// 👎 Tira essa: a carta que a turma tirou fica anotada para a próxima revisão do baralho.
/// O servidor esquece tudo a cada deploy e quando dorme, então a anotação vai para fora.
/// Só sai o id e o texto-modelo da carta: nada da sala, nenhum nome.
/// </summary>
public interface IRegistroDeCartasTiradas
{
    Task Anotar(Carta carta);
}

/// <summary>Sem a chave do GitHub (local, testes): ninguém anota nada.</summary>
public sealed class SemRegistroDeTiradas : IRegistroDeCartasTiradas
{
    public Task Anotar(Carta carta) => Task.CompletedTask;
}

public static class RegistroDeCartasTiradas
{
    /// <summary>Com chave e repositório, anota no GitHub; sem, não faz nada.</summary>
    public static IRegistroDeCartasTiradas Criar(string? chave, string? repositorio, ILoggerFactory registros) =>
        string.IsNullOrWhiteSpace(chave) || string.IsNullOrWhiteSpace(repositorio)
            ? new SemRegistroDeTiradas()
            : new CartasTiradasNoGitHub(new HttpClient { Timeout = TimeSpan.FromSeconds(20) },
                repositorio, chave, registros.CreateLogger<CartasTiradasNoGitHub>());
}

/// <summary>
/// Cada carta tirada vira um comentário de uma linha numa issue aberta do repositório
/// ("👎 Cartas tiradas pela turma"), criada na primeira vez. A chave só precisa poder
/// escrever issues desse repositório.
/// </summary>
public sealed class CartasTiradasNoGitHub(
    HttpClient cliente, string repositorio, string chave, ILogger<CartasTiradasNoGitHub> registro)
    : IRegistroDeCartasTiradas
{
    public const string Titulo = "👎 Cartas tiradas pela turma";

    private static readonly Uri Api = new("https://api.github.com/");
    private readonly SemaphoreSlim _trava = new(1, 1);
    private int? _issue;

    public async Task Anotar(Carta carta)
    {
        try
        {
            var issue = await Issue();
            await Enviar(HttpMethod.Post, $"repos/{repositorio}/issues/{issue}/comments", new { body = Linha(carta) });
        }
        catch (Exception erro) when (erro is HttpRequestException or TaskCanceledException or JsonException)
        {
            // Anotar é bônus: a noite segue mesmo se o GitHub não responder.
            registro.LogWarning("Não consegui anotar a carta tirada {Id}: {Mensagem}", carta.Id, erro.Message);
        }
    }

    internal static string Linha(Carta carta) => $"`{carta.Id}` · {carta.Modo} · {carta.Nivel} · {carta.Texto}";

    private async Task<int> Issue()
    {
        await _trava.WaitAsync();
        try
        {
            if (_issue is { } conhecida) return conhecida;
            using var abertas = await Enviar(HttpMethod.Get, $"repos/{repositorio}/issues?state=open&per_page=100");
            foreach (var issue in abertas.RootElement.EnumerateArray())
                if (issue.GetProperty("title").GetString() == Titulo)
                    return (_issue = issue.GetProperty("number").GetInt32()).Value;

            using var criada = await Enviar(HttpMethod.Post, $"repos/{repositorio}/issues", new
            {
                title = Titulo,
                body = "Cada comentário é uma carta que a turma tirou com o 👎 Tira essa. " +
                       "Na próxima revisão do baralho, as cartas daqui saem ou são reescritas. " +
                       "Anotado sozinho pelo servidor: só o id e o texto da carta, sem nome de ninguém.",
            });
            return (_issue = criada.RootElement.GetProperty("number").GetInt32()).Value;
        }
        finally
        {
            _trava.Release();
        }
    }

    private async Task<JsonDocument> Enviar(HttpMethod metodo, string caminho, object? corpo = null)
    {
        using var requisicao = new HttpRequestMessage(metodo, new Uri(Api, caminho));
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", chave);
        requisicao.Headers.UserAgent.Add(new ProductInfoHeaderValue("BaralhoResenhaApp", "1.0"));
        requisicao.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        if (corpo is not null) requisicao.Content = JsonContent.Create(corpo);
        using var resposta = await cliente.SendAsync(requisicao);
        resposta.EnsureSuccessStatusCode();
        return await JsonDocument.ParseAsync(await resposta.Content.ReadAsStreamAsync());
    }
}
