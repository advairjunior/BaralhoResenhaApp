// Fotos do guia /como-jogar: uma noite de exemplo, jogo por jogo, com selfies de careta.
import puppeteer from 'puppeteer-core';

// Uso: com o servidor rodando na 5091 (ver docs/GUIA_COMO_JOGAR.md),
//   node capturar.mjs ../../servidor/BaralhoResenhaApp.Api/Paginas/como-jogar
// Para refazer só algumas fotos, passe os nomes separados por vírgula (o roteiro roda
// inteiro, mas só grava essas): node capturar.mjs <pasta> duelo,jurados,carta-BebaSe
const pasta = process.argv[2];
const somente = process.argv[3]?.split(',').map((n) => n.trim());
const grava = (nome) => !somente || somente.includes(nome);
const base = 'http://localhost:5091';
const espera = (ms) => new Promise((r) => setTimeout(r, ms));
async function api(metodo, rota, token, corpo, bytes) {
  const h = {}; if (token) h.Authorization = `Bearer ${token}`;
  let body;
  if (bytes) { h['Content-Type'] = 'image/jpeg'; body = Buffer.from(bytes); }
  else if (corpo !== undefined) { h['Content-Type'] = 'application/json'; body = JSON.stringify(corpo); }
  const r = await fetch(base + rota, { method: metodo, headers: h, body });
  const t = await r.text(); if (!r.ok) throw new Error(`${rota}: ${t}`); return t ? JSON.parse(t) : null;
}
await espera(2500);
const b = await puppeteer.launch({ executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe', headless: true });
const DICAS = ['euNunca', 'jokenpo', 'duelo', 'elogio', 'votacao', 'apontar', 'bebaSe', 'regra', 'tribunal', 'elogios', 'correio', 'mimica', 'jurados', 'musica', 'impostor', 'termineAFrase', 'duasVerdades', 'chutaAi', 'batataQuente', 'issoOuAquilo', 'quemSouEu', 'palavraProibida', 'quemEscreveu', 'naMesmaOnda', 'fodinha', 'stop', 'truco'];

const pagina = async () => {
  const p = await b.newPage();
  await p.setViewport({ width: 390, height: 844, deviceScaleFactor: 2, isMobile: true });
  await p.goto(base + '/', { waitUntil: 'load' });
  await espera(4500);
  return p;
};
const p0 = await pagina();
const selfie = (emoji, cor) => p0.evaluate(async (emoji, cor) => {
  const c = document.createElement('canvas'); c.width = c.height = 360;
  const g = c.getContext('2d'); g.fillStyle = cor; g.fillRect(0, 0, 360, 360);
  g.font = '230px "Segoe UI Emoji"'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(emoji, 180, 195);
  const bl = await new Promise((r) => c.toBlob(r, 'image/jpeg', 0.85));
  return [...new Uint8Array(await bl.arrayBuffer())];
}, emoji, cor);
const ROSTOS = { Advair: ['😎', '#3b82f6'], 'Júlia': ['😂', '#ec4899'], Caio: ['🥴', '#10b981'], Bruna: ['🤭', '#f59e0b'], Edu: ['🤠', '#8b5cf6'], Fabi: ['😜', '#ef4444'] };
const fotos = {};
for (const [n, [e, c]] of Object.entries(ROSTOS)) fotos[n] = await selfie(e, c);

/// Sala nova com fotos; devolve tokens e ids.
const novaSala = async (nomes = ['Advair', 'Júlia', 'Caio', 'Bruna']) => {
  const ana = await api('POST', '/api/salas', null, { nome: nomes[0] });
  const sala = `/api/salas/${ana.codigo}`;
  const turma = { [nomes[0]]: ana.token };
  for (const n of nomes.slice(1)) turma[n] = (await api('POST', `${sala}/jogadores`, null, { nome: n })).token;
  for (const n of nomes) await api('PUT', `${sala}/jogadores/eu/foto`, turma[n], undefined, fotos[n]);
  const ids = Object.fromEntries((await api('GET', sala, ana.token)).jogadores.map((j) => [j.nome, j.id]));
  return { codigo: ana.codigo, sala, turma, ids, nomes: Object.fromEntries(Object.entries(ids).map(([n, id]) => [id, n])) };
};
const comecar = async (s, config, condicao = () => true) => {
  await api('PUT', `${s.sala}/configuracao`, s.turma.Advair, { zonaSegura: true, ...config });
  let v = await api('POST', `${s.sala}/comecar`, s.turma.Advair);
  let n = 0;
  while (!condicao(v.rodada) && n++ < 200) v = await api('POST', `${s.sala}/tirar`, s.turma.Advair, { rodada: v.rodada.numero });
  return v;
};
const abrir = async (s, nome, ajuste) => {
  const p = await pagina();
  if (ajuste) {
    await p.setRequestInterception(true);
    p.on('request', async (req) => {
      if (req.method() !== 'GET' || new URL(req.url()).pathname !== s.sala) return req.continue();
      const visao = await (await fetch(req.url(), { headers: req.headers() })).json();
      ajuste(visao);
      req.respond({ status: 200, contentType: 'application/json', body: JSON.stringify(visao) });
    });
  }
  await p.evaluate((c, t, d) => {
    localStorage.setItem(`flutter.sala_${c}`, JSON.stringify(t));
    localStorage.setItem('flutter.dicas_vistas', JSON.stringify(d));
  }, s.codigo, s.turma[nome], DICAS);
  await p.goto(`${base}/#/sala/${s.codigo}`, { waitUntil: 'load' });
  await p.reload({ waitUntil: 'load' });
  await espera(4500);
  return p;
};
const rolar = async (p, px) => {
  await p.mouse.move(195, 500);
  for (let feito = 0; feito < px; feito += 300) { await p.mouse.wheel({ deltaY: Math.min(300, px - feito) }); await espera(120); }
  // O mouse sai de cima da carta: senão ela fica inclinada na foto.
  await p.mouse.move(2, 2);
  await espera(900);
};
const foto = async (p, nome) => { if (grava(nome)) await p.screenshot({ path: `${pasta}/${nome}.jpg`, type: 'jpeg', quality: 78 }); };

// Início.
await foto(p0, 'inicio');

// Sala de espera e noites prontas.
let s = await novaSala();
let p = await abrir(s, 'Advair');
await rolar(p, 300);
await foto(p, 'sala');
await rolar(p, 600);
await foto(p, 'noites');
await p.close();

// Eu Nunca: responder e "conta essa história".
let v = await comecar(s, { nivel: 'Resenha', modos: ['EuNunca'] });
p = await abrir(s, 'Júlia');
// A carta inteira, com os botões embaixo: é o primeiro passo da rodada no guia.
await rolar(p, 0);
await foto(p, 'eununca');
await api('POST', `${s.sala}/respostas`, s.turma.Caio, { rodada: v.rodada.numero, resposta: 'ja' });
for (const n of ['Advair', 'Júlia', 'Bruna']) await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: 'nunca' });
await espera(2500);
await rolar(p, 200);
await foto(p, 'historia');
await p.close();

// "Conta essa": cada um que já fez conta a sua, com a foto na tela.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['EuNunca'] }, (r) => r.contaEssa);
await api('POST', `${s.sala}/respostas`, s.turma.Advair, { rodada: v.rodada.numero, resposta: 'nunca' });
for (const n of ['Júlia', 'Caio', 'Bruna']) await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: 'ja' });
p = await abrir(s, 'Advair');
await rolar(p, 650);
await foto(p, 'contaessa');
await p.close();

// Votação: o suspense com a foto do mais votado.
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['MaisProvavel'] }, (r) => r.votacao && !r.elogio && !r.duelistas.length);
p = await abrir(s, 'Bruna');
for (const [n, alvo] of [['Advair', 'Caio'], ['Júlia', 'Caio'], ['Caio', 'Júlia'], ['Bruna', 'Caio']])
  await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: s.ids[alvo] });
await espera(4300);
await foto(p, 'votacao');
await p.close();

// Tribunal: o que quem vota vê.
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['Tribunal'] }, (r) => !r.elogio);
const jurado = Object.keys(s.turma).find((n) => s.ids[n] !== v.rodada.alvo);
p = await abrir(s, jurado);
await rolar(p, 0);
await foto(p, 'tribunal');
await p.close();

// Roda de Música: cada um canta na sua vez, com a foto na tela.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['Musica'] });
v = await api('POST', `${s.sala}/pronto`, s.turma[s.nomes[v.rodada.fila[0]]], { rodada: v.rodada.numero });
p = await abrir(s, 'Advair');
await rolar(p, 600);
await foto(p, 'musica');
await p.close();

// Impostor: o celular do impostor, só com o tema e a ordem das pistas.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['Impostor'] });
let doImpostor = 'Advair';
for (const n of Object.keys(s.turma)) if ((await api('GET', s.sala, s.turma[n])).rodada.souImpostor) doImpostor = n;
p = await abrir(s, doImpostor);
await rolar(p, 300);
await foto(p, 'impostor');
await p.close();

// Termine a frase: as frases sem autor, na hora de votar.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['TermineAFrase'] }, (r) => r.cartaId === 'tf-001');
for (const [n, frase] of [['Advair', 'na fila do INSS'], ['Júlia', 'no velório da tia'], ['Caio', 'no churrasco da sogra'], ['Bruna', 'no rodízio de sushi']])
  await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: frase });
p = await abrir(s, 'Bruna');
await rolar(p, 450);
await foto(p, 'frase');
await p.close();

// Duas verdades e uma mentira: as três frases da pessoa da vez, na hora de votar.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['DuasVerdades'] }, (r) => r.cartaId === 'dv-001');
const daVez = s.nomes[v.rodada.alvo];
await api('POST', `${s.sala}/duas-verdades`, s.turma[daVez], {
  rodada: v.rodada.numero, frases: ['Já perdi um voo dormindo', 'Já fui para o Japão', 'Já dormi no aeroporto'], mentira: 1,
});
p = await abrir(s, Object.keys(s.turma).find((n) => n !== daVez));
await rolar(p, 450);
await foto(p, 'mentira');
await p.close();

// Chuta aí: a resposta certa e os chutes, do mais perto ao mais longe.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['ChutaAi'] }, (r) => r.cartaId === 'ch-001');
for (const [n, chute] of [['Advair', '180'], ['Júlia', '250'], ['Caio', '500'], ['Bruna', '215']])
  await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: chute });
p = await abrir(s, 'Júlia');
await rolar(p, 750);
await foto(p, 'chute');
await p.close();

// Na Mesma Onda: a régua com o alvo no celular de quem dá a pista e a revelação.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['NaMesmaOnda'] }, (r) => r.cartaId === 'mo-001');
const daOnda = s.nomes[v.rodada.alvo];
p = await abrir(s, daOnda);
await rolar(p, 650);
await foto(p, 'onda-vez');
await p.close();
const alvoDaOnda = (await api('GET', s.sala, s.turma[daOnda])).rodada.meuAlvo;
const palpites = [2, -12, 31];
for (const [i, n] of Object.keys(s.turma).filter((n) => n !== daOnda).entries())
  await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: String(Math.max(0, Math.min(100, alvoDaOnda + (alvoDaOnda > 60 ? -1 : 1) * palpites[i % 3]))) });
p = await abrir(s, Object.keys(s.turma).find((n) => n !== daOnda));
await rolar(p, 650);
await foto(p, 'onda');
await p.close();

// Stop: o grito no celular de quem ainda escreve e a conferência com o "não vale".
// Respostas de verdade para a carta st-001 (Nome · Fruta · Cidade · Animal · Profissão).
const PALAVRAS = {
  A: ['Ana', 'Abacaxi', 'Aracaju', 'Abelha', 'Advogado', 'Arthur'],
  B: ['Bruno', 'Banana', 'Belém', 'Baleia', 'Bombeiro', 'Bianca'],
  C: ['Carla', 'Caju', 'Curitiba', 'Cavalo', 'Cozinheiro', 'Camila'],
  M: ['Marina', 'Manga', 'Manaus', 'Macaco', 'Médico', 'Mateus'],
  P: ['Paulo', 'Pera', 'Porto Alegre', 'Pato', 'Professor', 'Paula'],
  R: ['Rafael', 'Romã', 'Recife', 'Rato', 'Repórter', 'Renata'],
  S: ['Sofia', 'Siriguela', 'Salvador', 'Sapo', 'Sapateiro', 'Samuel'],
  T: ['Tiago', 'Tangerina', 'Teresina', 'Tatu', 'Taxista', 'Tânia'],
  L: ['Lucas', 'Limão', 'Londrina', 'Leão', 'Locutor', 'Larissa'],
  G: ['Gabriel', 'Goiaba', 'Goiânia', 'Gato', 'Garçom', 'Gustavo'],
};
s = await novaSala();
await api('PUT', `${s.sala}/configuracao`, s.turma.Advair, { nivel: 'Leve', modos: ['Stop'], zonaSegura: true, passarSozinho: false });
v = await api('POST', `${s.sala}/comecar`, s.turma.Advair);
for (let i = 0; i < 400 && !(v.rodada.cartaId === 'st-001' && PALAVRAS[v.rodada.stop.letra]); i++)
  v = await api('POST', `${s.sala}/proxima`, s.turma.Advair, { rodada: v.rodada.numero });
const [nome, fruta, cidade, animal, profissao, outroNome] = PALAVRAS[v.rodada.stop.letra];
const escrever = (quem, respostas, stop = false) =>
  api('POST', `${s.sala}/stop/respostas`, s.turma[quem], { rodada: v.rodada.numero, respostas, stop });
await escrever('Bruna', [outroNome, fruta, '', '', '']);
await escrever('Júlia', [nome, fruta, cidade, '', profissao]);
await escrever('Advair', [outroNome, 'Uva', cidade, animal, '']);
p = await abrir(s, 'Bruna');
await escrever('Caio', [nome, fruta, cidade, animal, profissao], true);
await espera(1500);
await rolar(p, 1080);
await foto(p, 'stop');
await p.close();
await espera(10000);
await api('POST', `${s.sala}/stop/conferir`, s.turma.Advair, { rodada: v.rodada.numero });
for (const quem of ['Júlia', 'Caio'])
  await api('POST', `${s.sala}/stop/nao-vale`, s.turma[quem], { rodada: v.rodada.numero, jogadorId: s.ids.Advair, categoria: 3 });
p = await abrir(s, 'Bruna');
await rolar(p, 1250);
await foto(p, 'stop-conferencia');
await p.close();

// Truco: dupla contra dupla, na vez de alguém (com o botão de truco) e o outro time respondendo.
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['Truco'], passarSozinho: false });
const daVezNoTruco = async () => s.nomes[(await api('GET', s.sala, s.turma.Advair)).rodada.truco.vez];
await api('POST', `${s.sala}/truco/carta`, s.turma[await daVezNoTruco()], { rodada: v.rodada.numero, carta: 0 });
const pedeTruco = await daVezNoTruco();
p = await abrir(s, pedeTruco);
await rolar(p, 420);
await foto(p, 'truco');
await p.close();
await api('POST', `${s.sala}/truco/pedir`, s.turma[pedeTruco], { rodada: v.rodada.numero });
const tv = (await api('GET', s.sala, s.turma.Advair)).rodada.truco;
p = await abrir(s, s.nomes[tv.times[1 - tv.pedido.time][0]]);
await rolar(p, 420);
await foto(p, 'truco-pedido');
await p.close();

// Traíra: o papel aberto no celular do traíra (com as palavras) e uma reunião no meio da votação.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['EuNunca'], passarSozinho: false, traira: true });
const papeis = await Promise.all(Object.keys(s.turma).map(async (n) => [n, (await api('GET', s.sala, s.turma[n])).traira]));
const traira = papeis.find(([, t]) => t.souTraira)[0];
const inocentes = papeis.filter(([, t]) => !t.souTraira).map(([n]) => n);
for (const n of inocentes) await api('POST', `${s.sala}/traira/missao`, s.turma[n]);
p = await abrir(s, traira);
// A faixa fechada não diz quem é o quê: toca para abrir.
await p.mouse.click(195, 110);
await espera(1200);
await foto(p, 'traira');
await p.close();
await api('POST', `${s.sala}/traira/reuniao`, s.turma[inocentes[0]]);
await api('POST', `${s.sala}/traira/voto`, s.turma[inocentes[0]], { jogadorId: s.ids[traira] });
await api('POST', `${s.sala}/traira/voto`, s.turma[traira], { jogadorId: s.ids[inocentes[0]] });
p = await abrir(s, inocentes[1]);
await foto(p, 'traira-reuniao');
await p.close();

// Fodinha: a mão de 1 carta (na testa) e uma mão de 2 cartas, na vez de alguém jogar.
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['Fodinha'], passarSozinho: false });
const daVezNaFodinha = async () => {
  const f = (await api('GET', s.sala, s.turma.Advair)).rodada.fodinha;
  return { f, nome: f.vez ? s.nomes[f.vez] : null };
};
let vez = await daVezNaFodinha();
p = await abrir(s, vez.nome);
await rolar(p, 420);
await foto(p, 'fodinha-testa');
await p.close();
const jogarAMao = async () => {
  for (vez = await daVezNaFodinha(); vez.f.fase === 'Apostando'; vez = await daVezNaFodinha())
    await api('POST', `${s.sala}/fodinha/aposta`, s.turma[vez.nome], { rodada: v.rodada.numero, vazas: vez.f.apostaProibida === 0 ? 1 : 0 });
  for (; vez.f.fase === 'Jogando'; vez = await daVezNaFodinha())
    await api('POST', `${s.sala}/fodinha/carta`, s.turma[vez.nome], { rodada: v.rodada.numero, carta: 0 });
};
await jogarAMao();
await api('POST', `${s.sala}/fodinha/proxima-mao`, s.turma.Advair, { rodada: v.rodada.numero });
for (vez = await daVezNaFodinha(); vez.f.fase === 'Apostando'; vez = await daVezNaFodinha())
  await api('POST', `${s.sala}/fodinha/aposta`, s.turma[vez.nome], { rodada: v.rodada.numero, vazas: vez.f.apostaProibida === 1 ? 0 : 1 });
await api('POST', `${s.sala}/fodinha/carta`, s.turma[vez.nome], { rodada: v.rodada.numero, carta: 0 });
vez = await daVezNaFodinha();
p = await abrir(s, vez.nome);
await rolar(p, 420);
await foto(p, 'fodinha');
await p.close();

// Batata quente: o botão "Falei!" no celular de quem está com a batata.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['BatataQuente'] }, (r) => r.cartaId === 'bq-001');
v = await api('POST', `${s.sala}/batata`, s.turma[s.nomes[v.rodada.comABatata]], { rodada: v.rodada.numero });
p = await abrir(s, s.nomes[v.rodada.comABatata]);
await rolar(p, 650);
await foto(p, 'batata');
await p.close();

// Isso ou aquilo: quem escolheu cada lado e quem ficou na minoria.
s = await novaSala();
// Sem pendência a carta passaria sozinha antes da foto.
v = await comecar(s, { nivel: 'Leve', modos: ['IssoOuAquilo'], passarSozinho: false });
for (const [n, lado] of [['Advair', '0'], ['Júlia', '0'], ['Caio', '1'], ['Bruna', '0']])
  await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: lado });
p = await abrir(s, 'Júlia');
await rolar(p, 1050);
await foto(p, 'isso-ou-aquilo');
await p.close();

// Quem sou eu?: a turma vê o segredo; a pessoa da vez só vê a categoria.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['QuemSouEu'] }, (r) => r.cartaId === 'qs-021');
p = await abrir(s, s.nomes[v.rodada.alvo] === 'Júlia' ? 'Caio' : 'Júlia');
await rolar(p, 650);
await foto(p, 'quem-sou-eu');
await p.close();
p = await abrir(s, s.nomes[v.rodada.alvo]);
await rolar(p, 650);
await foto(p, 'quem-sou-eu-vez');
await p.close();

// Palavra proibida: a tela de quem explica, com as proibidas.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['PalavraProibida'] }, (r) => r.cartaId === 'pp-001');
p = await abrir(s, s.nomes[v.rodada.times[0].mimico]);
await rolar(p, 650);
await foto(p, 'palavra-proibida');
await p.close();

// Quem escreveu?: a resposta do centro e a votação em quem escreveu.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['QuemEscreveu'] }, (r) => r.cartaId === 'qe-001');
for (const [n, resposta] of [['Advair', 'Formiga na Tailândia'], ['Júlia', 'Jacaré no Pantanal'], ['Caio', 'Escargot'], ['Bruna', 'Pizza de banana com canela']])
  await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta });
p = await abrir(s, 'Caio');
await rolar(p, 650);
await foto(p, 'quem-escreveu');
await p.close();

// Jurados: a média das estrelas, sem dizer quem deu qual nota.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['Jurados'] });
const jurados = Object.keys(s.turma).filter((n) => s.ids[n] !== v.rodada.alvo);
for (const [i, n] of jurados.entries()) await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: ['5', '4', '5'][i] });
p = await abrir(s, jurados[0]);
await rolar(p, 600);
await foto(p, 'jurados');
await p.close();

// Correio: escrever e ler os bilhetes.
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['Correio'] });
const alvoCorreio = s.nomes[v.rodada.alvo];
const escritores = Object.keys(s.turma).filter((n) => n !== alvoCorreio);
p = await abrir(s, escritores[0]);
await rolar(p, 650);
await foto(p, 'correio');
const bilhetes = ['Rei do churrasco', 'Tio do pavê 🥸', 'Sumido do grupo'];
for (const [i, n] of escritores.entries()) await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: bilhetes[i] });
await espera(2500);
await rolar(p, 200);
await foto(p, 'bilhetes');
await p.close();

// Pedra, papel e tesoura.
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['MaisProvavel'] }, (r) => r.jokenpo && !r.goles);
p = await abrir(s, s.nomes[v.rodada.duelistas[0]]);
await rolar(p, 600);
await foto(p, 'jokenpo');
await p.close();

// Duelo votado.
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['MaisProvavel'] }, (r) => r.duelistas.length && !r.jokenpo);
p = await abrir(s, Object.keys(s.turma).find((n) => !v.rodada.duelistas.includes(s.ids[n])));
await rolar(p, 600);
await foto(p, 'duelo');
await p.close();

// Imagem e Ação, com dois times (6 pessoas): a tela de quem faz a mímica.
s = await novaSala(['Advair', 'Júlia', 'Caio', 'Bruna', 'Edu', 'Fabi']);
v = await comecar(s, { nivel: 'Resenha', modos: ['ImagemEAcao'] });
p = await abrir(s, s.nomes[v.rodada.times[0].mimico]);
await rolar(p, 600);
await foto(p, 'mimica');
await p.close();

// Regra-relâmpago com entrevista.
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['RegraRelampago'] }, (r) => true);
let tentativas = 0;
while (v.regra?.desafio?.tipo !== 'Entrevista' && tentativas++ < 80) v = await api('POST', `${s.sala}/tirar`, s.turma.Advair, { rodada: v.rodada.numero });
// A pergunta vem na "vez da regra", depois de uma carta comum.
await api('PUT', `${s.sala}/configuracao`, s.turma.Advair, { nivel: 'Resenha', modos: ['BebaSe', 'RegraRelampago'], zonaSegura: true });
for (let i = 0; i < 2; i++) v = await api('POST', `${s.sala}/proxima`, s.turma.Advair, { rodada: v.rodada.numero });
p = await abrir(s, 'Advair');
await rolar(p, 550);
await foto(p, 'regra');
await p.close();

// Dose de verdade e a mão de cartas na manga.
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['BebaSe'] }, (r) => r.goles);
await api('POST', `${s.sala}/bebi`, s.turma.Advair, { rodada: v.rodada.numero });
p = await abrir(s, 'Advair', (visao) => { visao.minhaMao = ['Escudo', 'BatataQuente', 'Dobra']; });
await foto(p, 'dose');
await rolar(p, 900);
await foto(p, 'mao');
await p.close();

// Sala sem álcool: a prenda de quem a carta pegou, na tela de todo mundo.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['EuNunca'], ritmo: 'Raiz', semAlcool: true });
await api('POST', `${s.sala}/respostas`, s.turma.Caio, { rodada: v.rodada.numero, resposta: 'ja' });
for (const n of ['Advair', 'Júlia', 'Bruna']) await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: 'nunca' });
p = await abrir(s, 'Júlia');
await rolar(p, 650);
await foto(p, 'prenda');
await p.close();

// Mico da noite: a turma vota no mico de quem fechou com mais pontos.
s = await novaSala();
v = await comecar(s, { nivel: 'Leve', modos: ['EuNunca'], semAlcool: true });
for (let i = 0; i < 3; i++) {
  await api('POST', `${s.sala}/respostas`, s.turma.Caio, { rodada: v.rodada.numero, resposta: 'ja' });
  for (const n of ['Advair', 'Júlia', 'Bruna']) await api('POST', `${s.sala}/respostas`, s.turma[n], { rodada: v.rodada.numero, resposta: 'nunca' });
  v = await api('POST', `${s.sala}/proxima`, s.turma.Advair, { rodada: v.rodada.numero });
}
await api('POST', `${s.sala}/encerrar`, s.turma.Advair);
await api('POST', `${s.sala}/mico`, s.turma.Advair, { opcao: 0 });
p = await abrir(s, 'Bruna');
await rolar(p, 2100);
await foto(p, 'mico');
await p.close();

// As cartas: a carta de cada jogo, recortada, para a galeria do guia. Cada uma é
// fotografada por quem enxerga o segredo (a palavra da mímica, o famoso do Quem sou eu…).
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['EuNunca'], passarSozinho: false });
p = await abrir(s, 'Advair');
const MODOS = ['EuNunca', 'MaisProvavel', 'BebaSe', 'Tribunal', 'Elogios', 'Correio', 'ImagemEAcao', 'Jurados', 'Musica',
  'Impostor', 'TermineAFrase', 'DuasVerdades', 'ChutaAi', 'BatataQuente', 'IssoOuAquilo', 'QuemSouEu', 'PalavraProibida',
  'QuemEscreveu', 'NaMesmaOnda', 'Fodinha', 'Truco', 'Stop', 'RegraRelampago'];
const enxerga = (r, eu) => (!['Correio', 'QuemSouEu'].includes(r.modo) || r.alvo !== eu) &&
  (r.times.length === 0 || r.times.some((t) => t.mimico === eu)) && !r.souImpostor && r.duelistas.length === 0 && !r.goles;
for (const modo of MODOS) {
  await api('PUT', `${s.sala}/configuracao`, s.turma.Advair, { nivel: 'Resenha', modos: [modo], zonaSegura: true, passarSozinho: false });
  for (let tentativa = 0; tentativa < 12; tentativa++) {
    v = await api('GET', s.sala, s.turma.Advair);
    v = await api('POST', `${s.sala}/proxima`, s.turma.Advair, { rodada: v.rodada.numero });
    if (enxerga(v.rodada, v.euId)) break;
  }
  await p.mouse.move(2, 2);
  await espera(3200);
  if (grava(`carta-${modo}`)) await p.screenshot({ path: `${pasta}/carta-${modo}.jpg`, type: 'jpeg', quality: 76, clip: { x: 25, y: 64, width: 340, height: 475 } });
}
await p.close();

// Fim da noite: prêmios.
s = await novaSala();
v = await comecar(s, { nivel: 'Resenha', modos: ['BebaSe'] });
for (let i = 0; i < 4; i++) {
  await api('POST', `${s.sala}/bebi`, s.turma.Caio, { rodada: v.rodada.numero });
  if (i % 2 === 0) await api('POST', `${s.sala}/bebi`, s.turma['Júlia'], { rodada: v.rodada.numero });
  v = await api('POST', `${s.sala}/proxima`, s.turma.Advair, { rodada: v.rodada.numero });
}
await api('POST', `${s.sala}/encerrar`, s.turma.Advair);
p = await abrir(s, 'Bruna');
await foto(p, 'premios');
await p.close();

await b.close();
console.log('ok');
