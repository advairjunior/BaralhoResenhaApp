using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BaralhoResenhaApp.Testes;

public sealed class SalasApiTestes(WebApplicationFactory<Program> fabrica)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _cliente = fabrica.CreateClient();

    private sealed record Entrada(string Codigo, string Token);

    private async Task<Entrada> CriarSala(string nome)
    {
        var resposta = await _cliente.PostAsJsonAsync("/api/salas", new { nome });
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<Entrada>())!;
    }

    private async Task<Entrada> Entrar(string codigo, string nome)
    {
        var resposta = await _cliente.PostAsJsonAsync($"/api/salas/{codigo}/jogadores", new { nome });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<Entrada>())!;
    }

    private async Task<HttpResponseMessage> Enviar(
        HttpMethod metodo, string rota, string token, object? corpo = null)
    {
        var requisicao = new HttpRequestMessage(metodo, rota);
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (corpo is not null) requisicao.Content = JsonContent.Create(corpo);
        return await _cliente.SendAsync(requisicao);
    }

    private async Task<JsonElement> Visao(string codigo, string token)
    {
        var resposta = await Enviar(HttpMethod.Get, $"/api/salas/{codigo}", token);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await resposta.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task PesoPorJogoVaiEVoltaNaConfiguracao()
    {
        var ana = await CriarSala("Ana");

        await Enviar(HttpMethod.Put, $"/api/salas/{ana.Codigo}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "EuNunca", "BebaSe", "Tribunal" }, zonaSegura = true,
                muito = new[] { "Tribunal" }, pouco = new[] { "BebaSe" } });

        var configuracao = (await Visao(ana.Codigo, ana.Token)).GetProperty("configuracao");
        Assert.Equal(["Tribunal"], configuracao.GetProperty("muito").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(["BebaSe"], configuracao.GetProperty("pouco").EnumerateArray().Select(m => m.GetString()));
    }

    [Fact]
    public async Task SoAPessoaDaVezEscreveAsDuasVerdades()
    {
        var ana = await CriarSala("Ana");
        var turma = new[] { ana, await Entrar(ana.Codigo, "Bia"), await Entrar(ana.Codigo, "Caio") };
        var sala = $"/api/salas/{ana.Codigo}";
        await Enviar(HttpMethod.Put, $"{sala}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "DuasVerdades" }, zonaSegura = true });
        await Enviar(HttpMethod.Post, $"{sala}/comecar", ana.Token);
        var rodada = (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada");
        var alvo = rodada.GetProperty("alvo").GetString();
        var daVez = turma.Single(j => Visao(ana.Codigo, j.Token).Result.GetProperty("euId").GetString() == alvo);
        var outro = turma.First(j => j != daVez);
        var corpo = new { rodada = rodada.GetProperty("numero").GetInt32(), frases = new[] { "Um", "Dois", "Três" }, mentira = 2 };

        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"{sala}/duas-verdades", outro.Token, corpo)).StatusCode);
        var resposta = await Enviar(HttpMethod.Post, $"{sala}/duas-verdades", daVez.Token, corpo);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var visaoDoOutro = (await Visao(ana.Codigo, outro.Token)).GetProperty("rodada");
        Assert.Equal(["Um", "Dois", "Três"], visaoDoOutro.GetProperty("afirmacoes").EnumerateArray().Select(f => f.GetString()));
        Assert.Equal(JsonValueKind.Null, visaoDoOutro.GetProperty("minhaMentira").ValueKind);
    }

    [Fact]
    public async Task ASalaSemAlcoolChegaNoCelularComAsPrendas()
    {
        var ana = await CriarSala("Ana");
        await Entrar(ana.Codigo, "Bia");
        var sala = $"/api/salas/{ana.Codigo}";
        await Enviar(HttpMethod.Put, $"{sala}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "BebaSe" }, zonaSegura = true, ritmo = "Raiz", semAlcool = true });
        await Enviar(HttpMethod.Post, $"{sala}/comecar", ana.Token);
        var numero = (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada").GetProperty("numero").GetInt32();

        await Enviar(HttpMethod.Post, $"{sala}/bebi", ana.Token, new { rodada = numero });

        var visao = await Visao(ana.Codigo, ana.Token);
        Assert.True(visao.GetProperty("configuracao").GetProperty("semAlcool").GetBoolean());
        var euId = visao.GetProperty("euId").GetString()!;
        var prendas = visao.GetProperty("rodada").GetProperty("prendas").GetProperty(euId);
        Assert.Equal(1, prendas.GetArrayLength());
    }

    [Fact]
    public async Task NaFodinhaCadaUmApostaEJogaNaSuaVezENinguemVeACartaDosOutros()
    {
        var ana = await CriarSala("Ana");
        var turma = new[] { ana, await Entrar(ana.Codigo, "Bia"), await Entrar(ana.Codigo, "Caio") };
        var sala = $"/api/salas/{ana.Codigo}";
        await Enviar(HttpMethod.Put, $"{sala}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "Fodinha" }, zonaSegura = true, passarSozinho = false });
        await Enviar(HttpMethod.Post, $"{sala}/comecar", ana.Token);
        var rodada = (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada");
        var numero = rodada.GetProperty("numero").GetInt32();
        var fodinha = rodada.GetProperty("fodinha");
        Assert.Equal(0, fodinha.GetProperty("minhaMao").GetArrayLength());
        Assert.Equal(2, fodinha.GetProperty("naTesta").EnumerateObject().Count());

        async Task<(Entrada Quem, JsonElement Fodinha)> DaVez()
        {
            var vez = (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada").GetProperty("fodinha").GetProperty("vez").GetString();
            var quem = turma.Single(j => Visao(ana.Codigo, j.Token).Result.GetProperty("euId").GetString() == vez);
            return (quem, (await Visao(ana.Codigo, quem.Token)).GetProperty("rodada").GetProperty("fodinha"));
        }

        var (primeiro, _) = await DaVez();
        var outro = turma.First(j => j != primeiro);
        Assert.Equal(HttpStatusCode.Conflict,
            (await Enviar(HttpMethod.Post, $"{sala}/fodinha/aposta", outro.Token, new { rodada = numero, vazas = 0 })).StatusCode);
        for (var i = 0; i < 3; i++)
        {
            var (quem, visao) = await DaVez();
            var proibida = visao.GetProperty("apostaProibida");
            var vazas = proibida.ValueKind == JsonValueKind.Number && proibida.GetInt32() == 0 ? 1 : 0;
            Assert.Equal(HttpStatusCode.OK,
                (await Enviar(HttpMethod.Post, $"{sala}/fodinha/aposta", quem.Token, new { rodada = numero, vazas })).StatusCode);
        }
        for (var i = 0; i < 3; i++)
        {
            var (quem, _) = await DaVez();
            Assert.Equal(HttpStatusCode.OK,
                (await Enviar(HttpMethod.Post, $"{sala}/fodinha/carta", quem.Token, new { rodada = numero, carta = 0 })).StatusCode);
        }
        Assert.Equal("FimDaMao", (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada").GetProperty("fodinha").GetProperty("fase").GetString());

        Assert.Equal(HttpStatusCode.Conflict,
            (await Enviar(HttpMethod.Post, $"{sala}/fodinha/proxima-mao", turma[1].Token, new { rodada = numero })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await Enviar(HttpMethod.Post, $"{sala}/fodinha/proxima-mao", ana.Token, new { rodada = numero })).StatusCode);
        var minhaMao = (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada").GetProperty("fodinha").GetProperty("minhaMao");
        Assert.Equal(2, minhaMao.GetArrayLength());
    }

    [Fact]
    public async Task NoTrucoQuemEstaNaVezPedeEOOutroTimeResponde()
    {
        var ana = await CriarSala("Ana");
        var bia = await Entrar(ana.Codigo, "Bia");
        var turma = new[] { ana, bia };
        var sala = $"/api/salas/{ana.Codigo}";
        await Enviar(HttpMethod.Put, $"{sala}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "Truco" }, zonaSegura = true, passarSozinho = false });
        await Enviar(HttpMethod.Post, $"{sala}/comecar", ana.Token);
        var rodada = (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada");
        var numero = rodada.GetProperty("numero").GetInt32();
        var truco = rodada.GetProperty("truco");
        Assert.Equal(3, truco.GetProperty("minhaMao").GetArrayLength());
        var vez = truco.GetProperty("vez").GetString();
        var daVez = turma.Single(j => Visao(ana.Codigo, j.Token).Result.GetProperty("euId").GetString() == vez);
        var outro = turma.Single(j => j != daVez);

        Assert.Equal(HttpStatusCode.Conflict,
            (await Enviar(HttpMethod.Post, $"{sala}/truco/pedir", outro.Token, new { rodada = numero })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await Enviar(HttpMethod.Post, $"{sala}/truco/pedir", daVez.Token, new { rodada = numero })).StatusCode);
        Assert.True((await Visao(ana.Codigo, outro.Token)).GetProperty("rodada").GetProperty("truco").GetProperty("possoResponder").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Post, $"{sala}/truco/resposta", outro.Token,
            new { rodada = numero, resposta = "Aceitar" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await Enviar(HttpMethod.Post, $"{sala}/truco/carta", daVez.Token, new { rodada = numero, carta = 0 })).StatusCode);

        var visto = (await Visao(ana.Codigo, outro.Token)).GetProperty("rodada").GetProperty("truco");
        Assert.Equal(3, visto.GetProperty("valor").GetInt32());
        Assert.Equal(1, visto.GetProperty("mesa").GetArrayLength());
        Assert.Equal(3, visto.GetProperty("minhaMao").GetArrayLength());
    }

    [Fact]
    public async Task NoTrairaSoOTrairaVeAsPalavrasEAReuniaoVotaPeloCelular()
    {
        var ana = await CriarSala("Ana");
        var turma = new[] { ana, await Entrar(ana.Codigo, "Bia"), await Entrar(ana.Codigo, "Caio"), await Entrar(ana.Codigo, "Dani") };
        var sala = $"/api/salas/{ana.Codigo}";
        await Enviar(HttpMethod.Put, $"{sala}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "EuNunca" }, zonaSegura = true, passarSozinho = false, traira = true });
        await Enviar(HttpMethod.Post, $"{sala}/comecar", ana.Token);
        var visoes = turma.Select(j => (Jogador: j, Traira: Visao(ana.Codigo, j.Token).Result.GetProperty("traira"))).ToList();
        var traira = visoes.Single(v => v.Traira.GetProperty("souTraira").GetBoolean());
        Assert.Equal(3, traira.Traira.GetProperty("alvos").GetArrayLength());
        var inocentes = visoes.Where(v => v.Jogador != traira.Jogador).ToList();
        Assert.All(inocentes, v => Assert.Equal(0, v.Traira.GetProperty("alvos").GetArrayLength()));
        var inocente = inocentes[0].Jogador;

        // Ainda não deu o tempo: ninguém morre nos primeiros minutos.
        var alvo = traira.Traira.GetProperty("alvos")[0].GetProperty("jogadorId").GetString();
        Assert.Equal(HttpStatusCode.Conflict,
            (await Enviar(HttpMethod.Post, $"{sala}/traira/pegar", traira.Jogador.Token, new { jogadorId = alvo })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Post, $"{sala}/traira/missao", inocente.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Post, $"{sala}/traira/reuniao", inocente.Token)).StatusCode);
        Assert.Equal("Reuniao", (await Visao(ana.Codigo, ana.Token)).GetProperty("traira").GetProperty("fase").GetString());
        foreach (var jogador in turma.Skip(1))
            await Enviar(HttpMethod.Post, $"{sala}/traira/voto", jogador.Token, new { jogadorId = (string?)null });
        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Post, $"{sala}/traira/encerrar-reuniao", ana.Token)).StatusCode);

        var depois = (await Visao(ana.Codigo, ana.Token)).GetProperty("traira");
        Assert.Equal("Jogando", depois.GetProperty("fase").GetString());
        Assert.Equal(1, depois.GetProperty("progresso").GetInt32());
        Assert.Contains("Ninguém saiu", depois.GetProperty("avisos").EnumerateArray().Last().GetProperty("texto").GetString());
    }

    [Fact]
    public async Task NoStopORascunhoFicaGuardadoEOGritoAbreOTempoSemMostrarAsRespostasDosOutros()
    {
        var ana = await CriarSala("Ana");
        var bia = await Entrar(ana.Codigo, "Bia");
        var sala = $"/api/salas/{ana.Codigo}";
        await Enviar(HttpMethod.Put, $"{sala}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "Stop" }, zonaSegura = true, passarSozinho = false });
        await Enviar(HttpMethod.Post, $"{sala}/comecar", ana.Token);
        var rodada = (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada");
        var numero = rodada.GetProperty("numero").GetInt32();
        var stop = rodada.GetProperty("stop");
        var letra = stop.GetProperty("letra").GetString();
        var categorias = stop.GetProperty("categorias").GetArrayLength();
        var cheias = Enumerable.Range(0, categorias).Select(i => $"{letra}{i}").ToArray();

        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Post, $"{sala}/stop/respostas", bia.Token,
            new { rodada = numero, respostas = Enumerable.Repeat("", categorias).Prepend("Rascunho").Take(categorias), stop = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"{sala}/stop/fechar", ana.Token,
            new { rodada = numero })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Post, $"{sala}/stop/respostas", ana.Token,
            new { rodada = numero, respostas = cheias, stop = true })).StatusCode);

        var daBia = (await Visao(ana.Codigo, bia.Token)).GetProperty("rodada").GetProperty("stop");
        Assert.Equal("Rascunho", daBia.GetProperty("minhasRespostas")[0].GetString());
        Assert.True(daBia.GetProperty("restamSegundos").GetDouble() > 5);
        Assert.Equal(0, daBia.GetProperty("respostas").GetArrayLength());
        await Enviar(HttpMethod.Post, $"{sala}/stop/conferir", bia.Token, new { rodada = numero });
        Assert.Equal("Escrevendo",
            (await Visao(ana.Codigo, bia.Token)).GetProperty("rodada").GetProperty("stop").GetProperty("fase").GetString());
    }

    [Fact]
    public async Task SoQuemEstaComABatataPassaEOPavioNaoVaiParaOCelular()
    {
        var ana = await CriarSala("Ana");
        var turma = new[] { ana, await Entrar(ana.Codigo, "Bia"), await Entrar(ana.Codigo, "Caio") };
        var sala = $"/api/salas/{ana.Codigo}";
        await Enviar(HttpMethod.Put, $"{sala}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "BatataQuente" }, zonaSegura = true });
        await Enviar(HttpMethod.Post, $"{sala}/comecar", ana.Token);
        var rodada = (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada");
        var comABatata = rodada.GetProperty("comABatata").GetString();
        var daVez = turma.Single(j => Visao(ana.Codigo, j.Token).Result.GetProperty("euId").GetString() == comABatata);
        var outro = turma.First(j => j != daVez);
        var corpo = new { rodada = rodada.GetProperty("numero").GetInt32() };

        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"{sala}/batata", outro.Token, corpo)).StatusCode);
        var resposta = await Enviar(HttpMethod.Post, $"{sala}/batata", daVez.Token, corpo);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var depois = await resposta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("estoura", depois, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(comABatata,
            (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada").GetProperty("comABatata").GetString());
    }

    [Fact]
    public async Task CriarEntrarEJogarUmaRodadaDeEuNunca()
    {
        var ana = await CriarSala("Ana");
        var bia = await Entrar(ana.Codigo, "Bia");
        Assert.Matches("^[A-Z]{4}$", ana.Codigo);

        var configuracao = await Enviar(HttpMethod.Put, $"/api/salas/{ana.Codigo}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "EuNunca" }, zonaSegura = true });
        Assert.Equal(HttpStatusCode.OK, configuracao.StatusCode);
        var comecar = await Enviar(HttpMethod.Post, $"/api/salas/{ana.Codigo}/comecar", ana.Token);
        Assert.Equal(HttpStatusCode.OK, comecar.StatusCode);

        var visao = await Visao(ana.Codigo, bia.Token);
        Assert.Equal("Carta", visao.GetProperty("fase").GetString());
        var rodada = visao.GetProperty("rodada");
        Assert.Equal("EuNunca", rodada.GetProperty("modo").GetString());
        var numero = rodada.GetProperty("numero").GetInt32();

        await Enviar(HttpMethod.Post, $"/api/salas/{ana.Codigo}/respostas", ana.Token,
            new { rodada = numero, resposta = "ja" });
        var ultima = await Enviar(HttpMethod.Post, $"/api/salas/{ana.Codigo}/respostas", bia.Token,
            new { rodada = numero, resposta = "nunca" });
        var depois = await ultima.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("Revelada", depois.GetProperty("fase").GetString());
        var anaNaLista = depois.GetProperty("jogadores").EnumerateArray()
            .Single(j => j.GetProperty("nome").GetString() == "Ana");
        Assert.Equal(1, anaNaLista.GetProperty("pontos").GetInt32());
    }

    [Fact]
    public async Task CodigoInexistenteResponde404ComMensagem()
    {
        var resposta = await _cliente.PostAsJsonAsync("/api/salas/ZZZZ/jogadores", new { nome = "Ana" });

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Sala não encontrada.", corpo.GetProperty("mensagem").GetString());
    }

    [Fact]
    public async Task TokenDeOutraSalaNaoEnxergaASala()
    {
        var ana = await CriarSala("Ana");
        var outra = await CriarSala("Outra");

        var resposta = await Enviar(HttpMethod.Get, $"/api/salas/{ana.Codigo}", outra.Token);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task ConvidadoNaoPodeComecar()
    {
        var ana = await CriarSala("Ana");
        var bia = await Entrar(ana.Codigo, "Bia");

        var resposta = await Enviar(HttpMethod.Post, $"/api/salas/{ana.Codigo}/comecar", bia.Token);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task QuemEstaNoComandoPassaOComandoParaOutro()
    {
        var ana = await CriarSala("Ana");
        var bia = await Entrar(ana.Codigo, "Bia");
        var biaId = (await Visao(ana.Codigo, bia.Token)).GetProperty("euId").GetString();

        var resposta = await Enviar(HttpMethod.Post, $"/api/salas/{ana.Codigo}/comando", ana.Token,
            new { jogadorId = biaId });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.False((await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("souAnfitriao").GetBoolean());
        Assert.True((await Visao(ana.Codigo, bia.Token)).GetProperty("souAnfitriao").GetBoolean());
    }

    [Fact]
    public async Task ReacaoNaCartaApareceParaATurma()
    {
        var ana = await CriarSala("Ana");
        var bia = await Entrar(ana.Codigo, "Bia");
        await Enviar(HttpMethod.Post, $"/api/salas/{ana.Codigo}/comecar", ana.Token);
        var numero = (await Visao(ana.Codigo, bia.Token)).GetProperty("rodada").GetProperty("numero").GetInt32();

        var resposta = await Enviar(HttpMethod.Post, $"/api/salas/{ana.Codigo}/reacao", bia.Token,
            new { rodada = numero, emoji = "😂" });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var rodada = (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada");
        Assert.Equal(1, rodada.GetProperty("reacoes").GetProperty("😂").GetInt32());
    }

    [Fact]
    public async Task UltimoASairFechaASala()
    {
        var ana = await CriarSala("Ana");

        var saida = await Enviar(HttpMethod.Delete, $"/api/salas/{ana.Codigo}/jogadores/eu", ana.Token);
        Assert.Equal(HttpStatusCode.NoContent, saida.StatusCode);

        var entrada = await _cliente.PostAsJsonAsync($"/api/salas/{ana.Codigo}/jogadores", new { nome = "Bia" });
        Assert.Equal(HttpStatusCode.NotFound, entrada.StatusCode);
    }

    [Fact]
    public async Task QuemFoiPegoRegistraOMomentoEANoiteTerminaComPremios()
    {
        var ana = await CriarSala("Ana");
        var beto = await Entrar(ana.Codigo, "Beto");
        var sala = $"/api/salas/{ana.Codigo}";
        await Enviar(HttpMethod.Put, $"{sala}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "EuNunca" }, zonaSegura = true });
        await Enviar(HttpMethod.Post, $"{sala}/comecar", ana.Token);

        var numero = (await Visao(ana.Codigo, ana.Token)).GetProperty("rodada").GetProperty("numero").GetInt32();
        await Enviar(HttpMethod.Post, $"{sala}/respostas", ana.Token, new { rodada = numero, resposta = "ja" });
        await Enviar(HttpMethod.Post, $"{sala}/respostas", beto.Token, new { rodada = numero, resposta = "nunca" });

        var foto = new HttpRequestMessage(HttpMethod.Put, $"{sala}/momentos?rodada={numero}")
        {
            Content = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0])
        };
        foto.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ana.Token);
        Assert.Equal(HttpStatusCode.OK, (await _cliente.SendAsync(foto)).StatusCode);

        var fim = await Enviar(HttpMethod.Post, $"{sala}/encerrar", ana.Token);
        var visao = await fim.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Fim", visao.GetProperty("fase").GetString());
        Assert.Equal("Rei(nha) da noite", visao.GetProperty("premios")[0].GetProperty("titulo").GetString());
        Assert.Equal(1, visao.GetProperty("momentos").GetArrayLength());
    }

    [Fact]
    public async Task CasaisEmJogoSaiuDoApp()
    {
        var ana = await CriarSala("Ana");
        var beto = await Entrar(ana.Codigo, "Beto");
        var sala = $"/api/salas/{ana.Codigo}";
        var betoId = (await Visao(ana.Codigo, beto.Token)).GetProperty("euId").GetString();

        var configuracao = await Enviar(HttpMethod.Put, $"{sala}/configuracao", ana.Token,
            new { nivel = "Leve", modos = new[] { "CasaisEmJogo" }, zonaSegura = true });
        var par = await Enviar(HttpMethod.Put, $"{sala}/jogadores/eu/par", ana.Token, new { parId = betoId });

        Assert.Equal(HttpStatusCode.BadRequest, configuracao.StatusCode);
        // Sem a rota do par: sobra o "/jogadores/{id}" de tirar da sala, que não aceita PUT.
        Assert.Contains(par.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        var jogador = (await Visao(ana.Codigo, ana.Token)).GetProperty("jogadores")[0];
        Assert.False(jogador.TryGetProperty("parId", out _));
    }

    [Fact]
    public async Task SaudeRespondeOk()
    {
        var resposta = await _cliente.GetFromJsonAsync<JsonElement>("/api/saude");

        Assert.Equal("ok", resposta.GetProperty("status").GetString());
    }

    [Fact]
    public async Task AVisaoMostraQuemEstaConectado()
    {
        var ana = await CriarSala("Ana");
        await Entrar(ana.Codigo, "Bia");

        var jogadores = (await Visao(ana.Codigo, ana.Token)).GetProperty("jogadores").EnumerateArray();

        Assert.All(jogadores, j => Assert.True(j.GetProperty("conectado").GetBoolean()));
    }

    [Fact]
    public async Task SoQuemCriouASalaTiraAlguemESoQuemCaiu()
    {
        var ana = await CriarSala("Ana");
        var bia = await Entrar(ana.Codigo, "Bia");
        var caio = await Entrar(ana.Codigo, "Caio");
        var idDoCaio = (await Visao(ana.Codigo, caio.Token)).GetProperty("euId").GetString();

        var pelaBia = await Enviar(HttpMethod.Delete, $"/api/salas/{ana.Codigo}/jogadores/{idDoCaio}", bia.Token);
        Assert.Equal(HttpStatusCode.Conflict, pelaBia.StatusCode);

        var pelaAna = await Enviar(HttpMethod.Delete, $"/api/salas/{ana.Codigo}/jogadores/{idDoCaio}", ana.Token);
        Assert.Equal(HttpStatusCode.Conflict, pelaAna.StatusCode);
        Assert.Contains("ainda está conectado", await pelaAna.Content.ReadAsStringAsync());

        var semToken = await _cliente.DeleteAsync($"/api/salas/{ana.Codigo}/jogadores/{idDoCaio}");
        Assert.Equal(HttpStatusCode.Unauthorized, semToken.StatusCode);
    }
}
