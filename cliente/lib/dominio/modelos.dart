enum ModoDeJogo { euNunca, maisProvavel, bebaSe, regraRelampago, tribunal, elogios, correio, imagemEAcao, jurados, musica, impostor, termineAFrase, duasVerdades, chutaAi, batataQuente, issoOuAquilo, quemSouEu, palavraProibida, quemEscreveu, naMesmaOnda, fodinha, stop, truco }

enum NivelDaCarta { leve, resenha, picante, original }

enum FaseDaSala { lobby, carta, revelada, fim }

/// Quantos pontos (vezes que a carta pegou) valem um gole de verdade.
enum RitmoDaBebida { devagar, normal, raiz }

/// Quanto um jogo ligado sai na mistura: Pouco é a metade, Muito é o dobro.
enum PesoDoJogo { pouco, normal, muito }

/// O que alguém ainda tem que fazer antes de a carta passar sozinha.
enum MotivoPendente { beber, historia, elogio, correio, cantar }

class Pendente {
  const Pendente(this.jogadorId, this.motivo);

  factory Pendente.deJson(Map<String, dynamic> json) =>
      Pendente(json['jogadorId'] as String, _enum(MotivoPendente.values, json['motivo']));

  final String jogadorId;
  final MotivoPendente motivo;
}

/// Cartas na manga, estilo Uno.
enum CartaNaManga { escudo, passaABola, devolve, batataQuente, dobra }

/// Alguém usou uma carta na manga nesta carta da mesa.
class UsoDeCarta {
  const UsoDeCarta({required this.quem, required this.carta, this.alvo, this.goles});

  factory UsoDeCarta.deJson(Map<String, dynamic> json) => UsoDeCarta(
        quem: json['quem'] as String,
        carta: _enum(CartaNaManga.values, json['carta']),
        alvo: json['alvo'] as String?,
        goles: json['goles'] as int?,
      );

  final String quem;
  final CartaNaManga carta;
  final String? alvo;

  /// Batata quente: com quantos goles chegou.
  final int? goles;
}

/// O servidor fala em PascalCase ("EuNunca"); o app em camelCase.
T _enum<T extends Enum>(List<T> valores, Object? texto) {
  final procurado = (texto as String).toLowerCase();
  return valores.firstWhere((valor) => valor.name.toLowerCase() == procurado);
}

String paraServidor(Enum valor) => valor.name[0].toUpperCase() + valor.name.substring(1);

class Entrada {
  const Entrada({required this.codigo, required this.token});

  factory Entrada.deJson(Map<String, dynamic> json) =>
      Entrada(codigo: json['codigo'] as String, token: json['token'] as String);

  final String codigo;
  final String token;
}

/// Cartas por nível no Esquenta sozinho (igual ao servidor).
const cartasPorNivel = 8;

class ConfiguracaoDoJogo {
  const ConfiguracaoDoJogo({
    required this.nivel,
    required this.modos,
    required this.zonaSegura,
    this.esquentar = false,
    this.ritmo = RitmoDaBebida.devagar,
    this.cartasNaManga = true,
    this.passarSozinho = true,
    this.cofrinho,
    this.muito = const {},
    this.pouco = const {},
    this.semAlcool = false,
    this.traira = false,
  });

  /// Maior cofrinho que dá para escolher (igual ao servidor).
  static const cofrinhoMaximo = 20;

  factory ConfiguracaoDoJogo.deJson(Map<String, dynamic> json) => ConfiguracaoDoJogo(
        nivel: _enum(NivelDaCarta.values, json['nivel']),
        modos: (json['modos'] as List).map((m) => _enum(ModoDeJogo.values, m)).toSet(),
        zonaSegura: json['zonaSegura'] as bool,
        esquentar: json['esquentar'] as bool? ?? false,
        ritmo: json['ritmo'] == null ? RitmoDaBebida.devagar : _enum(RitmoDaBebida.values, json['ritmo']),
        cartasNaManga: json['cartasNaManga'] as bool? ?? true,
        passarSozinho: json['passarSozinho'] as bool? ?? true,
        cofrinho: json['cofrinho'] as int?,
        muito: _modos(json['muito']),
        pouco: _modos(json['pouco']),
        semAlcool: json['semAlcool'] as bool? ?? false,
        traira: json['traira'] as bool? ?? false,
      );

  static Set<ModoDeJogo> _modos(Object? lista) =>
      ((lista as List?) ?? const []).map((m) => _enum(ModoDeJogo.values, m)).toSet();

  /// Com [esquentar], é até onde a noite pode chegar.
  final NivelDaCarta nivel;
  final Set<ModoDeJogo> modos;
  final bool zonaSegura;

  /// Começa no Leve e sobe um nível a cada [cartasPorNivel] cartas.
  final bool esquentar;

  /// Cofrinho de goles: quantos pontos valem um gole.
  final RitmoDaBebida ritmo;

  /// Cartas na manga, estilo Uno.
  final bool cartasNaManga;

  /// Com todo mundo pronto, a carta passa sozinha em 3 segundos.
  final bool passarSozinho;

  /// Tamanho do cofrinho escolhido na mão; nulo segue o [ritmo].
  final int? cofrinho;

  /// Jogos que saem o dobro ("mais Tribunal") e a metade ("menos Beba se").
  final Set<ModoDeJogo> muito;
  final Set<ModoDeJogo> pouco;

  /// A sala toda sem álcool: o cofrinho cheio vira prenda e carta de bebida não sai.
  final bool semAlcool;

  /// 🐍 Traíra: dedução social que roda a noite inteira, por baixo das cartas.
  final bool traira;

  PesoDoJogo pesoDo(ModoDeJogo modo) => muito.contains(modo)
      ? PesoDoJogo.muito
      : pouco.contains(modo)
          ? PesoDoJogo.pouco
          : PesoDoJogo.normal;

  ConfiguracaoDoJogo comPeso(ModoDeJogo modo, PesoDoJogo peso) => copiar(
        muito: {...muito.where((m) => m != modo), if (peso == PesoDoJogo.muito) modo},
        pouco: {...pouco.where((m) => m != modo), if (peso == PesoDoJogo.pouco) modo},
      );

  int get pontosPorGole =>
      cofrinho ??
      switch (ritmo) {
        RitmoDaBebida.devagar => 7,
        RitmoDaBebida.normal => 2,
        RitmoDaBebida.raiz => 1,
      };

  ConfiguracaoDoJogo copiar({
    NivelDaCarta? nivel,
    Set<ModoDeJogo>? modos,
    bool? zonaSegura,
    bool? esquentar,
    RitmoDaBebida? ritmo,
    bool? cartasNaManga,
    bool? passarSozinho,
    int? cofrinho,
    Set<ModoDeJogo>? muito,
    Set<ModoDeJogo>? pouco,
    bool? semAlcool,
    bool? traira,
  }) =>
      ConfiguracaoDoJogo(
        nivel: nivel ?? this.nivel,
        modos: modos ?? this.modos,
        zonaSegura: zonaSegura ?? this.zonaSegura,
        esquentar: esquentar ?? this.esquentar,
        ritmo: ritmo ?? this.ritmo,
        cartasNaManga: cartasNaManga ?? this.cartasNaManga,
        passarSozinho: passarSozinho ?? this.passarSozinho,
        // Escolher um ritmo volta o cofrinho para o tamanho dele.
        cofrinho: cofrinho ?? (ritmo != null ? null : this.cofrinho),
        muito: muito ?? this.muito,
        pouco: pouco ?? this.pouco,
        semAlcool: semAlcool ?? this.semAlcool,
        traira: traira ?? this.traira,
      );

  Map<String, dynamic> paraJson() => {
        'nivel': paraServidor(nivel),
        'modos': [for (final modo in ModoDeJogo.values) if (modos.contains(modo)) paraServidor(modo)],
        'zonaSegura': zonaSegura,
        'esquentar': esquentar,
        'ritmo': paraServidor(ritmo),
        'cartasNaManga': cartasNaManga,
        'passarSozinho': passarSozinho,
        if (cofrinho != null) 'cofrinho': cofrinho,
        if (muito.isNotEmpty) 'muito': [for (final modo in ModoDeJogo.values) if (muito.contains(modo)) paraServidor(modo)],
        if (pouco.isNotEmpty) 'pouco': [for (final modo in ModoDeJogo.values) if (pouco.contains(modo)) paraServidor(modo)],
        if (semAlcool) 'semAlcool': true,
        if (traira) 'traira': true,
      };
}

/// Esquenta sozinho durante o jogo.
class Esquenta {
  const Esquenta({required this.agora, required this.ate, required this.sobeEm, required this.subiuAgora});

  factory Esquenta.deJson(Map<String, dynamic> json) => Esquenta(
        agora: _enum(NivelDaCarta.values, json['agora']),
        ate: _enum(NivelDaCarta.values, json['ate']),
        sobeEm: json['sobeEm'] as int?,
        subiuAgora: json['subiuAgora'] as bool,
      );

  final NivelDaCarta agora;
  final NivelDaCarta ate;

  /// Cartas até subir; nulo quando já chegou ao limite.
  final int? sobeEm;

  /// Primeira carta do nível novo.
  final bool subiuAgora;
}

class Jogador {
  const Jogador({
    required this.id,
    required this.nome,
    required this.anfitriao,
    required this.semAlcool,
    required this.goles,
    required this.respondeu,
    this.pontos = 0,
    this.cofrinho = 0,
    this.cartasNaManga = 0,
    this.foto,
    this.conectado = true,
  });

  /// [enderecoBase] completa o caminho da selfie, que vem relativo da API.
  factory Jogador.deJson(Map<String, dynamic> json, {String enderecoBase = ''}) => Jogador(
        id: json['id'] as String,
        nome: json['nome'] as String,
        anfitriao: json['anfitriao'] as bool,
        semAlcool: json['semAlcool'] as bool,
        goles: json['goles'] as int,
        pontos: json['pontos'] as int? ?? 0,
        cofrinho: json['cofrinho'] as int? ?? 0,
        cartasNaManga: json['cartasNaManga'] as int? ?? 0,
        respondeu: json['respondeu'] as bool,
        foto: json['foto'] == null ? null : '$enderecoBase${json['foto']}',
        conectado: json['conectado'] as bool? ?? true,
      );

  final String id;
  final String nome;
  final bool anfitriao;
  final bool semAlcool;
  /// Goles de verdade: um a cada cofrinho cheio.
  final int goles;

  /// Vezes que a carta pegou a pessoa.
  final int pontos;

  /// Pontos guardados até virar gole.
  final int cofrinho;

  /// Quantas cartas na manga tem (quais, só o dono sabe).
  final int cartasNaManga;
  final bool respondeu;

  /// Endereço da selfie; nulo para quem entrou sem foto.
  final String? foto;

  /// Falso quando o celular está sem dar notícia há um minuto: a mesa não espera por ele.
  final bool conectado;

  /// Placar: quem joga sem álcool conta pontos; os outros, goles de verdade.
  String get placar => semAlcool
      ? (pontos == 1 ? '1 ponto' : '$pontos pontos')
      : (goles == 1 ? '1 gole' : '$goles goles');
}

class VotosRecebidos {
  const VotosRecebidos(this.jogadorId, this.votos);

  final String jogadorId;
  final int votos;
}

class Revelacao {
  const Revelacao({
    required this.jaFizeram,
    required this.nuncaFizeram,
    required this.votos,
    required this.perderam,
    required this.contaAHistoria,
    this.elogio = false,
    this.escolhidos = const [],
    this.bilhetes = const [],
    this.timeVencedor,
    this.jogadas = const {},
    this.minoriaLeva = false,
    this.contadores = const [],
    this.media,
    this.notas = const [],
    this.impostor,
    this.pegaram = false,
    this.frases = const [],
    this.mentira,
    this.votosNasAfirmacoes = const [],
    this.acertaram = const [],
    this.respostaCerta,
    this.chutes = const [],
    this.lados = const [],
  });

  factory Revelacao.deJson(Map<String, dynamic> json) => Revelacao(
        jaFizeram: List<String>.from(json['jaFizeram'] as List),
        nuncaFizeram: List<String>.from(json['nuncaFizeram'] as List),
        votos: [
          for (final voto in json['votos'] as List)
            VotosRecebidos(voto['jogadorId'] as String, voto['votos'] as int),
        ],
        perderam: List<String>.from(json['perderam'] as List),
        contaAHistoria: json['contaAHistoria'] as String?,
        elogio: json['elogio'] as bool? ?? false,
        escolhidos: List<String>.from((json['escolhidos'] as List?) ?? const []),
        bilhetes: List<String>.from((json['bilhetes'] as List?) ?? const []),
        timeVencedor: json['timeVencedor'] as int?,
        jogadas: Map<String, String>.from((json['jogadas'] as Map?) ?? const {}),
        minoriaLeva: json['minoriaLeva'] as bool? ?? false,
        contadores: List<String>.from((json['contadores'] as List?) ?? const []),
        media: (json['media'] as num?)?.toDouble(),
        notas: List<int>.from((json['notas'] as List?) ?? const []),
        impostor: json['impostor'] as String?,
        pegaram: json['pegaram'] as bool? ?? false,
        frases: [
          for (final frase in (json['frases'] as List?) ?? const [])
            FraseRevelada(frase['texto'] as String, frase['votos'] as int, frase['autor'] as String?),
        ],
        mentira: json['mentira'] as int?,
        votosNasAfirmacoes: List<int>.from((json['votosNasAfirmacoes'] as List?) ?? const []),
        acertaram: List<String>.from((json['acertaram'] as List?) ?? const []),
        respostaCerta: json['respostaCerta'] as num?,
        chutes: [
          for (final chute in (json['chutes'] as List?) ?? const [])
            ChuteRevelado(chute['jogadorId'] as String, chute['valor'] as num),
        ],
        lados: [for (final lado in (json['lados'] as List?) ?? const []) List<String>.from(lado as List)],
      );

  /// Termine a frase: da mais votada para a menos; autor só nas vencedoras.
  final List<FraseRevelada> frases;

  /// Duas verdades e uma mentira: qual era, os votos em cada frase e quem achou.
  final int? mentira;
  final List<int> votosNasAfirmacoes;
  final List<String> acertaram;

  /// Chuta aí: o número certo e os chutes, do mais perto para o mais longe.
  final num? respostaCerta;
  final List<ChuteRevelado> chutes;

  /// Isso ou aquilo: quem escolheu cada opção, na ordem das opções.
  final List<List<String>> lados;

  /// Jurados: a média das estrelas e as notas, sem dizer quem deu qual.
  final double? media;
  final List<int> notas;

  /// Impostor: quem era, e se a turma pegou.
  final String? impostor;
  final bool pegaram;

  /// "Conta essa": quem já fez, na ordem em que cada um conta a sua.
  final List<String> contadores;

  final List<String> jaFizeram;
  final List<String> nuncaFizeram;
  final List<VotosRecebidos> votos;
  final List<String> perderam;
  final String? contaAHistoria;

  /// Carta de elogio: quem a turma escolhe não bebe, distribui goles.
  final bool elogio;

  /// Quem a turma escolheu (mais votado ou réu condenado), bebendo ou não.
  final List<String> escolhidos;

  /// Correio da Resenha: os bilhetes, embaralhados e sem autor.
  final List<String> bilhetes;

  /// Imagem e Ação: o time que acertou; nulo quando ninguém acertou.
  final int? timeVencedor;

  /// Pedra, papel e tesoura: o que cada um dos dois jogou.
  final Map<String, String> jogadas;

  /// Eu Nunca: a maioria já fez, então leva quem nunca fez.
  final bool minoriaLeva;
}

class ChuteRevelado {
  const ChuteRevelado(this.jogadorId, this.valor);

  final String jogadorId;
  final num valor;
}

class FraseRevelada {
  const FraseRevelada(this.texto, this.votos, this.autor);

  final String texto;
  final int votos;
  final String? autor;
}

enum FaseDoTruco { maoDeOnze, jogando, fimDaMao, fim }

class PedidoDeTruco {
  const PedidoDeTruco(this.time, this.por, this.valor);

  factory PedidoDeTruco.deJson(Map<String, dynamic> json) =>
      PedidoDeTruco(json['time'] as int, json['por'] as String, json['valor'] as int);

  final int time;
  final String por;

  /// O que a mão passa a valer se o outro time aceitar.
  final int valor;
}

class VazaDoTruco {
  const VazaDoTruco(this.cartas, this.time);

  factory VazaDoTruco.deJson(Map<String, dynamic> json) => VazaDoTruco(
        [for (final c in json['cartas'] as List) CartaNaMesa.deJson(c as Map<String, dynamic>)],
        json['time'] as int?,
      );

  final List<CartaNaMesa> cartas;

  /// Nulo quando empatou.
  final int? time;
}

/// 🃏 Truco: o que este celular enxerga da partida.
class Truco {
  const Truco({
    required this.fase,
    required this.mao,
    required this.vira,
    required this.manilha,
    required this.ordem,
    required this.times,
    required this.pontos,
    required this.valor,
    required this.pedido,
    required this.distribuidor,
    required this.vez,
    required this.minhaMao,
    required this.cartasComigo,
    required this.maoDoParceiro,
    required this.mesa,
    required this.vazas,
    required this.venceuAMao,
    required this.pontosDaMao,
    required this.correu,
    required this.maoDeFerro,
    required this.timeNaMaoDeOnze,
    required this.perderamAMao,
    required this.vencedores,
    required this.possoPedir,
    required this.possoResponder,
    required this.prendas,
  });

  factory Truco.deJson(Map<String, dynamic> json) => Truco(
        fase: _enum(FaseDoTruco.values, json['fase']),
        mao: json['mao'] as int,
        vira: json['vira'] as String,
        manilha: json['manilha'] as String,
        ordem: List<String>.from(json['ordem'] as List),
        times: [for (final time in json['times'] as List) List<String>.from(time as List)],
        pontos: List<int>.from(json['pontos'] as List),
        valor: json['valor'] as int,
        pedido: json['pedido'] == null ? null : PedidoDeTruco.deJson(json['pedido'] as Map<String, dynamic>),
        distribuidor: json['distribuidor'] as String,
        vez: json['vez'] as String?,
        minhaMao: List<String>.from((json['minhaMao'] as List?) ?? const []),
        cartasComigo: json['cartasComigo'] as int? ?? 0,
        maoDoParceiro: List<String>.from((json['maoDoParceiro'] as List?) ?? const []),
        mesa: [for (final c in (json['mesa'] as List?) ?? const []) CartaNaMesa.deJson(c as Map<String, dynamic>)],
        vazas: [for (final v in (json['vazas'] as List?) ?? const []) VazaDoTruco.deJson(v as Map<String, dynamic>)],
        venceuAMao: json['venceuAMao'] as int?,
        pontosDaMao: json['pontosDaMao'] as int? ?? 0,
        correu: json['correu'] as bool? ?? false,
        maoDeFerro: json['maoDeFerro'] as bool? ?? false,
        timeNaMaoDeOnze: json['timeNaMaoDeOnze'] as int?,
        perderamAMao: List<String>.from((json['perderamAMao'] as List?) ?? const []),
        vencedores: List<String>.from((json['vencedores'] as List?) ?? const []),
        possoPedir: json['possoPedir'] as bool? ?? false,
        possoResponder: json['possoResponder'] as bool? ?? false,
        prendas: {
          for (final MapEntry(:key, :value) in ((json['prendas'] as Map?) ?? const {}).entries)
            key as String: List<String>.from(value as List),
        },
      );

  final FaseDoTruco fase;
  final int mao;
  final String vira;
  final String manilha;
  final List<String> ordem;
  final List<List<String>> times;
  final List<int> pontos;
  final int valor;
  final PedidoDeTruco? pedido;
  final String distribuidor;
  final String? vez;
  final List<String> minhaMao;
  final int cartasComigo;

  /// Mão de onze em dupla: a mão do parceiro, para decidir junto.
  final List<String> maoDoParceiro;
  final List<CartaNaMesa> mesa;
  final List<VazaDoTruco> vazas;
  final int? venceuAMao;
  final int pontosDaMao;
  final bool correu;
  final bool maoDeFerro;
  final int? timeNaMaoDeOnze;
  final List<String> perderamAMao;
  final List<String> vencedores;
  final bool possoPedir;
  final bool possoResponder;
  final Map<String, List<String>> prendas;

  int? timeDe(String id) {
    for (final (indice, time) in times.indexed) {
      if (time.contains(id)) return indice;
    }
    return null;
  }
}

enum FaseDoStop { escrevendo, conferindo }

class RespostaDoStop {
  const RespostaDoStop({
    required this.texto,
    required this.pontos,
    required this.foraDaLetra,
    required this.repetida,
    required this.anulada,
    required this.contestaram,
  });

  factory RespostaDoStop.deJson(Map<String, dynamic> json) => RespostaDoStop(
        texto: json['texto'] as String,
        pontos: json['pontos'] as int,
        foraDaLetra: json['foraDaLetra'] as bool? ?? false,
        repetida: json['repetida'] as bool? ?? false,
        anulada: json['anulada'] as bool? ?? false,
        contestaram: List<String>.from((json['contestaram'] as List?) ?? const []),
      );

  final String texto;
  final int pontos;
  final bool foraDaLetra;
  final bool repetida;
  final bool anulada;

  /// Quem tocou em "não vale".
  final List<String> contestaram;
}

class RespostasNoStop {
  const RespostasNoStop(this.jogadorId, this.respostas, this.pontos);

  factory RespostasNoStop.deJson(Map<String, dynamic> json) => RespostasNoStop(
        json['jogadorId'] as String,
        [for (final r in json['respostas'] as List) RespostaDoStop.deJson(r as Map<String, dynamic>)],
        json['pontos'] as int,
      );

  final String jogadorId;
  final List<RespostaDoStop> respostas;
  final int pontos;
}

/// ✋ Stop: enquanto escrevem, só as minhas respostas; na conferência, as de todo mundo.
class Stop {
  const Stop({
    required this.letra,
    required this.categorias,
    required this.fase,
    required this.gritouStop,
    required this.restamSegundos,
    required this.minhasRespostas,
    required this.escrevendo,
    required this.respostas,
  });

  factory Stop.deJson(Map<String, dynamic> json) => Stop(
        letra: json['letra'] as String,
        categorias: List<String>.from(json['categorias'] as List),
        fase: _enum(FaseDoStop.values, json['fase']),
        gritouStop: json['gritouStop'] as String?,
        restamSegundos: (json['restamSegundos'] as num?)?.toDouble(),
        minhasRespostas: List<String>.from((json['minhasRespostas'] as List?) ?? const []),
        escrevendo: List<String>.from((json['escrevendo'] as List?) ?? const []),
        respostas: [
          for (final r in (json['respostas'] as List?) ?? const []) RespostasNoStop.deJson(r as Map<String, dynamic>),
        ],
      );

  final String letra;
  final List<String> categorias;
  final FaseDoStop fase;
  final String? gritouStop;

  /// Depois do grito, quanto falta para fechar a palavra.
  final double? restamSegundos;
  final List<String> minhasRespostas;

  /// Quem já escreveu alguma coisa.
  final List<String> escrevendo;
  final List<RespostasNoStop> respostas;
}

enum FaseDaFodinha { apostando, jogando, fimDaMao, fim }

class CartaNaMesa {
  const CartaNaMesa(this.jogadorId, this.carta);

  factory CartaNaMesa.deJson(Map<String, dynamic> json) =>
      CartaNaMesa(json['jogadorId'] as String, json['carta'] as String);

  final String jogadorId;

  /// Como "7♥".
  final String carta;
}

/// 🃏 Fodinha: o que este celular enxerga da partida. A mão dos outros nunca vem; na
/// mão de 1 carta (na testa) é o contrário: vem a dos outros e não a minha.
class Fodinha {
  const Fodinha({
    required this.fase,
    required this.mao,
    required this.cartasNaMao,
    required this.vira,
    required this.manilha,
    required this.distribuidor,
    required this.ordem,
    required this.vez,
    required this.apostaProibida,
    required this.minhaMao,
    required this.cartasComigo,
    required this.naTesta,
    required this.apostas,
    required this.vazas,
    required this.vidas,
    required this.mesa,
    required this.ultimaVaza,
    required this.vencedorDaUltimaVaza,
    required this.perdas,
    required this.prendas,
    required this.vencedores,
  });

  factory Fodinha.deJson(Map<String, dynamic> json) {
    Map<String, int> numeros(String chave) => {
          for (final MapEntry(:key, :value) in ((json[chave] as Map?) ?? const {}).entries) key as String: value as int,
        };
    final ultima = json['ultimaVaza'] as Map<String, dynamic>?;
    return Fodinha(
      fase: _enum(FaseDaFodinha.values, json['fase']),
      mao: json['mao'] as int,
      cartasNaMao: json['cartasNaMao'] as int,
      vira: json['vira'] as String,
      manilha: json['manilha'] as String,
      distribuidor: json['distribuidor'] as String,
      ordem: List<String>.from(json['ordem'] as List),
      vez: json['vez'] as String?,
      apostaProibida: json['apostaProibida'] as int?,
      minhaMao: List<String>.from((json['minhaMao'] as List?) ?? const []),
      cartasComigo: json['cartasComigo'] as int? ?? 0,
      naTesta: Map<String, String>.from((json['naTesta'] as Map?) ?? const {}),
      apostas: numeros('apostas'),
      vazas: numeros('vazas'),
      vidas: numeros('vidas'),
      mesa: [
        for (final carta in (json['mesa'] as List?) ?? const []) CartaNaMesa.deJson(carta as Map<String, dynamic>),
      ],
      ultimaVaza: [
        for (final carta in (ultima?['cartas'] as List?) ?? const []) CartaNaMesa.deJson(carta as Map<String, dynamic>),
      ],
      vencedorDaUltimaVaza: ultima?['vencedor'] as String?,
      perdas: numeros('perdas'),
      prendas: {
        for (final MapEntry(:key, :value) in ((json['prendas'] as Map?) ?? const {}).entries)
          key as String: List<String>.from(value as List),
      },
      vencedores: List<String>.from((json['vencedores'] as List?) ?? const []),
    );
  }

  final FaseDaFodinha fase;

  /// Quantas mãos já foram dadas nesta partida.
  final int mao;
  final int cartasNaMao;
  final String vira;
  final String manilha;
  final String distribuidor;

  /// Quem joga esta mão: começa à esquerda de quem deu; quem deu é o pé.
  final List<String> ordem;
  final String? vez;

  /// O que o pé não pode apostar, para a conta não fechar.
  final int? apostaProibida;
  final List<String> minhaMao;
  final int cartasComigo;
  final Map<String, String> naTesta;
  final Map<String, int> apostas;
  final Map<String, int> vazas;
  final Map<String, int> vidas;
  final List<CartaNaMesa> mesa;
  final List<CartaNaMesa> ultimaVaza;

  /// Quem levou a última vaza; nulo quando melou tudo.
  final String? vencedorDaUltimaVaza;

  /// Quantas vidas cada um perdeu na mão que acabou.
  final Map<String, int> perdas;
  final Map<String, List<String>> prendas;
  final List<String> vencedores;

  bool get naTestaAgora => cartasNaMao == 1 && (fase == FaseDaFodinha.apostando || fase == FaseDaFodinha.jogando);
}

/// Imagem e Ação: quem faz a mímica e quem adivinha (o mímico está junto).
class TimeDaMimica {
  const TimeDaMimica({required this.mimico, required this.jogadores});

  factory TimeDaMimica.deJson(Map<String, dynamic> json) =>
      TimeDaMimica(mimico: json['mimico'] as String, jogadores: List<String>.from(json['jogadores'] as List));

  final String mimico;
  final List<String> jogadores;
}

class Rodada {
  const Rodada({
    required this.numero,
    required this.modo,
    required this.nivel,
    required this.texto,
    required this.pedeResposta,
    required this.minhaResposta,
    required this.respostas,
    required this.euBebi,
    required this.beberam,
    required this.revelacao,
    this.alvo,
    this.votacao = false,
    this.elogio = false,
    this.favorito,
    this.bebemAgora = const [],
    this.vacilaram = const [],
    this.duelistas = const [],
    this.times = const [],
    this.dica,
    this.goles,
    this.jokenpo = false,
    this.empates = const [],
    this.cronometroSegundos,
    this.cronometroRestanteMs,
    this.usos = const [],
    this.ganharam = const [],
    this.pegos = const [],
    this.prontos = const [],
    this.passaEmMs,
    this.seguradaPor,
    this.pendentes = const [],
    this.cartaId,
    this.vezDaRegra = false,
    this.contaEssa = false,
    this.fila = const [],
    this.travaram = const [],
    this.reacoes = const {},
    this.minhaReacao,
    this.souImpostor = false,
    this.escrevendo = false,
    this.frases = const [],
    this.minhaFrase,
    this.afirmacoes = const [],
    this.minhaMentira,
    this.comABatata,
    this.prendas = const {},
    this.prendaParaDar,
    this.opcoes = const [],
    this.proibidas = const [],
    this.fraseEmJogo,
    this.meuAlvo,
    this.fodinha,
    this.stop,
    this.truco,
  });

  factory Rodada.deJson(Map<String, dynamic> json) => Rodada(
        numero: json['numero'] as int,
        modo: _enum(ModoDeJogo.values, json['modo']),
        nivel: _enum(NivelDaCarta.values, json['nivel']),
        texto: json['texto'] as String,
        pedeResposta: json['pedeResposta'] as bool,
        minhaResposta: json['minhaResposta'] as String?,
        respostas: json['respostas'] as int,
        euBebi: json['euBebi'] as bool,
        beberam: List<String>.from(json['beberam'] as List),
        revelacao: json['revelacao'] == null
            ? null
            : Revelacao.deJson(json['revelacao'] as Map<String, dynamic>),
        alvo: json['alvo'] as String?,
        votacao: json['votacao'] as bool? ?? false,
        elogio: json['elogio'] as bool? ?? false,
        favorito: json['favorito'] as int?,
        bebemAgora: List<String>.from((json['bebemAgora'] as List?) ?? const []),
        vacilaram: List<String>.from((json['vacilaram'] as List?) ?? const []),
        duelistas: List<String>.from((json['duelistas'] as List?) ?? const []),
        times: [
          for (final time in (json['times'] as List?) ?? const [])
            TimeDaMimica.deJson(time as Map<String, dynamic>),
        ],
        dica: json['dica'] as String?,
        goles: json['goles'] as int?,
        jokenpo: json['jokenpo'] as bool? ?? false,
        empates: List<String>.from((json['empates'] as List?) ?? const []),
        cronometroSegundos: json['cronometroSegundos'] as int?,
        cronometroRestanteMs: json['cronometroRestanteMs'] as int?,
        usos: [
          for (final uso in (json['usos'] as List?) ?? const []) UsoDeCarta.deJson(uso as Map<String, dynamic>),
        ],
        ganharam: List<String>.from((json['ganharam'] as List?) ?? const []),
        pegos: List<String>.from((json['pegos'] as List?) ?? const []),
        prontos: List<String>.from((json['prontos'] as List?) ?? const []),
        passaEmMs: json['passaEmMs'] as int?,
        seguradaPor: json['seguradaPor'] as String?,
        pendentes: [
          for (final pendente in (json['pendentes'] as List?) ?? const [])
            Pendente.deJson(pendente as Map<String, dynamic>),
        ],
        cartaId: json['cartaId'] as String?,
        vezDaRegra: json['vezDaRegra'] as bool? ?? false,
        contaEssa: json['contaEssa'] as bool? ?? false,
        fila: List<String>.from((json['fila'] as List?) ?? const []),
        travaram: List<String>.from((json['travaram'] as List?) ?? const []),
        reacoes: Map<String, int>.from((json['reacoes'] as Map?) ?? const {}),
        minhaReacao: json['minhaReacao'] as String?,
        souImpostor: json['souImpostor'] as bool? ?? false,
        escrevendo: json['escrevendo'] as bool? ?? false,
        frases: List<String>.from((json['frases'] as List?) ?? const []),
        minhaFrase: json['minhaFrase'] as int?,
        afirmacoes: List<String>.from((json['afirmacoes'] as List?) ?? const []),
        minhaMentira: json['minhaMentira'] as int?,
        comABatata: json['comABatata'] as String?,
        prendas: {
          for (final MapEntry(:key, :value) in ((json['prendas'] as Map?) ?? const {}).entries)
            key as String: List<String>.from(value as List),
        },
        prendaParaDar: json['prendaParaDar'] as String?,
        opcoes: List<String>.from((json['opcoes'] as List?) ?? const []),
        proibidas: List<String>.from((json['proibidas'] as List?) ?? const []),
        fraseEmJogo: json['fraseEmJogo'] as int?,
        meuAlvo: json['meuAlvo'] as int?,
        fodinha: json['fodinha'] == null ? null : Fodinha.deJson(json['fodinha'] as Map<String, dynamic>),
        stop: json['stop'] == null ? null : Stop.deJson(json['stop'] as Map<String, dynamic>),
        truco: json['truco'] == null ? null : Truco.deJson(json['truco'] as Map<String, dynamic>),
      );

  final int numero;
  final ModoDeJogo modo;
  final NivelDaCarta nivel;
  final String texto;
  final bool pedeResposta;
  final String? minhaResposta;
  final int respostas;
  final bool euBebi;
  final List<String> beberam;
  final Revelacao? revelacao;

  /// De quem é a carta: o réu do Tribunal, quem está na foto do Correio, a pessoa da vez.
  final String? alvo;

  /// Quem é mais provável: votação no celular ou, sem ela, apontar no 3.
  final bool votacao;

  /// Carta de elogio (votação ou tribunal).
  final bool elogio;

  /// Correio: o bilhete de que quem está na foto mais gostou.
  final int? favorito;

  /// Quem encheu o cofrinho nesta carta: bebe agora.
  final List<String> bebemAgora;

  /// Quem quebrou a regra-relâmpago nesta carta.
  final List<String> vacilaram;

  /// Duelo: os dois da carta. Eles se apresentam e a turma vota.
  final List<String> duelistas;

  bool get duelo => duelistas.isNotEmpty;

  /// Imagem e Ação: os times (um só quando uma pessoa faz para todos).
  final List<TimeDaMimica> times;

  /// Imagem e Ação: o que o mímico pode dizer.
  final String? dica;

  /// "Bebe 2": gole de verdade, fora do cofrinho.
  final int? goles;

  /// Duelo de pedra, papel e tesoura.
  final bool jokenpo;

  /// Pedra, papel e tesoura: as jogadas que empataram.
  final List<String> empates;

  /// Cronômetro da carta: quanto dura e quanto falta (nulo antes do valendo).
  final int? cronometroSegundos;
  final int? cronometroRestanteMs;

  /// Cartas na manga usadas nesta carta da mesa.
  final List<UsoDeCarta> usos;

  /// Quem ganhou carta na manga nesta carta.
  final List<String> ganharam;

  /// Quem esta carta pegou (ponto ou dose ainda de pé).
  final List<String> pegos;

  /// Quem já respondeu ou marcou "Pronto".
  final List<String> prontos;

  /// Milissegundos até a carta passar sozinha; nulo sem contagem.
  final int? passaEmMs;

  /// Quem tocou em "Segura aí".
  final String? seguradaPor;

  /// Quem ainda tem que beber, contar a história… antes de a carta passar sozinha.
  final List<Pendente> pendentes;

  /// Id da carta no baralho: o celular lembra as que já saíram.
  final String? cartaId;

  /// Carta só com a pergunta (ou missão, piada…) da regra-relâmpago valendo.
  final bool vezDaRegra;

  /// Eu Nunca "conta essa": cada um que já fez conta a sua.
  final bool contaEssa;

  /// Roda de Música: a ordem em que cada um canta e quem travou.
  final List<String> fila;
  final List<String> travaram;

  /// Quantas reações de cada (😂 🔥 💀 😱) a carta já rendeu.
  final Map<String, int> reacoes;
  final String? minhaReacao;

  /// Impostor: este celular não recebeu a palavra.
  final bool souImpostor;

  /// Termine a frase: ainda escrevendo (a [minhaResposta] é a frase); depois, votando (é o voto).
  final bool escrevendo;

  /// Termine a frase: as frases para votar, sem autor, e qual delas é a minha.
  final List<String> frases;
  final int? minhaFrase;

  /// Duas verdades e uma mentira: as três frases da pessoa da vez (vazio até ela escrever)
  /// e, só no celular dela, qual é a mentira.
  final List<String> afirmacoes;
  final int? minhaMentira;

  /// Batata quente: quem está com a batata agora. Quando estoura é segredo do servidor.
  final String? comABatata;

  /// Sala sem álcool: a prenda de cada um que encheu o cofrinho (ou levou dose).
  final Map<String, List<String>> prendas;

  /// Sala sem álcool: no elogio, a prenda que quem a turma escolheu passa para alguém.
  final String? prendaParaDar;

  /// Isso ou aquilo: as duas opções, na ordem dos botões.
  final List<String> opcoes;

  /// Palavra proibida: o que quem explica não pode dizer (vazio para quem adivinha).
  final List<String> proibidas;

  /// Quem escreveu?: qual das [frases] está no centro, para a turma adivinhar o autor.
  final int? fraseEmJogo;

  /// Na Mesma Onda: onde está o alvo na régua (0 a 100). Só chega no celular de quem dá a pista.
  final int? meuAlvo;

  /// Fodinha: a partida, do jeito que este celular enxerga.
  final Fodinha? fodinha;

  /// Stop: a letra, as categorias e as respostas que este celular pode ver.
  final Stop? stop;

  /// Truco: a partida, do jeito que este celular enxerga.
  final Truco? truco;
}

class Momento {
  const Momento({
    required this.id,
    required this.jogadorId,
    required this.nome,
    required this.rodada,
    required this.texto,
    required this.foto,
  });

  factory Momento.deJson(Map<String, dynamic> json, {String enderecoBase = ''}) => Momento(
        id: json['id'] as String,
        jogadorId: json['jogadorId'] as String,
        nome: json['nome'] as String,
        rodada: json['rodada'] as int,
        texto: json['texto'] as String,
        foto: '$enderecoBase${json['foto']}',
      );

  final String id;
  final String jogadorId;
  final String nome;
  final int rodada;
  final String texto;
  final String foto;
}

class Premio {
  const Premio({required this.emoji, required this.titulo, required this.descricao, required this.jogadores});

  factory Premio.deJson(Map<String, dynamic> json) => Premio(
        emoji: json['emoji'] as String,
        titulo: json['titulo'] as String,
        descricao: json['descricao'] as String,
        jogadores: List<String>.from(json['jogadores'] as List),
      );

  final String emoji;
  final String titulo;
  final String descricao;
  final List<String> jogadores;
}

class ResumoDaNoite {
  const ResumoDaNoite(
      {required this.cartas, required this.minutos, required this.goles, required this.pontos, this.cartaDaNoite});

  factory ResumoDaNoite.deJson(Map<String, dynamic> json) => ResumoDaNoite(
        cartas: json['cartas'] as int,
        minutos: json['minutos'] as int,
        goles: json['goles'] as int,
        pontos: json['pontos'] as int,
        cartaDaNoite: json['cartaDaNoite'] == null
            ? null
            : CartaDaNoite.deJson(json['cartaDaNoite'] as Map<String, dynamic>),
      );

  final int cartas;
  final int minutos;
  final int goles;
  final int pontos;

  /// A carta que mais rendeu reação; nula sem reações.
  final CartaDaNoite? cartaDaNoite;
}

class CartaDaNoite {
  const CartaDaNoite({required this.texto, required this.reacoes});

  factory CartaDaNoite.deJson(Map<String, dynamic> json) => CartaDaNoite(
        texto: json['texto'] as String,
        reacoes: Map<String, int>.from(json['reacoes'] as Map),
      );

  final String texto;
  final Map<String, int> reacoes;
}

/// Como o jogo faz a regra-relâmpago acontecer a cada carta.
enum IscaDaRegra { nenhuma, entrevista, conversa, risada, mestre, piada }

/// A isca da carta: quem faz, para quem e o quê.
class DesafioDaRegra {
  const DesafioDaRegra({required this.tipo, required this.quem, required this.para, required this.textos});

  factory DesafioDaRegra.deJson(Map<String, dynamic> json) => DesafioDaRegra(
        tipo: _enum(IscaDaRegra.values, json['tipo']),
        quem: json['quem'] as String?,
        para: json['para'] as String?,
        textos: List<String>.from(json['textos'] as List),
      );

  final IscaDaRegra tipo;
  final String? quem;
  final String? para;
  final List<String> textos;
}

class RegraAtiva {
  const RegraAtiva(
    this.texto,
    this.rodadasRestantes, {
    this.alvo,
    this.desafio,
    this.podemVacilar = const [],
    this.isca = IscaDaRegra.nenhuma,
  });

  factory RegraAtiva.deJson(Map<String, dynamic> json) => RegraAtiva(
        json['texto'] as String,
        json['rodadasRestantes'] as int,
        alvo: json['alvo'] as String?,
        desafio: json['desafio'] == null
            ? null
            : DesafioDaRegra.deJson(json['desafio'] as Map<String, dynamic>),
        podemVacilar: List<String>.from((json['podemVacilar'] as List?) ?? const []),
        isca: json['isca'] == null ? IscaDaRegra.nenhuma : _enum(IscaDaRegra.values, json['isca']),
      );

  /// Com isca, a regra conta as vezes da regra (pergunta, missão…), não as cartas.
  final IscaDaRegra isca;

  /// O {jogador} da regra, se ela é sobre alguém.
  final String? alvo;

  /// A isca desta carta.
  final DesafioDaRegra? desafio;

  /// Quem pode vacilar: na regra de uma pessoa, só ela; na regra da mesa, todo mundo.
  final List<String> podemVacilar;

  final String texto;
  final int rodadasRestantes;
}

/// 🤡 Mico da noite: quem paga, as três opções e como está a votação.
class MicoDaNoite {
  const MicoDaNoite({
    required this.pagadores,
    required this.opcoes,
    required this.votaram,
    required this.eleitores,
    this.meuVoto,
    this.escolhido,
    this.votos = const [],
  });

  factory MicoDaNoite.deJson(Map<String, dynamic> json) => MicoDaNoite(
        pagadores: List<String>.from(json['pagadores'] as List),
        opcoes: List<String>.from(json['opcoes'] as List),
        votaram: json['votaram'] as int,
        eleitores: json['eleitores'] as int,
        meuVoto: json['meuVoto'] as int?,
        escolhido: json['escolhido'] as int?,
        votos: List<int>.from((json['votos'] as List?) ?? const []),
      );

  final List<String> pagadores;
  final List<String> opcoes;
  final int votaram;
  final int eleitores;
  final int? meuVoto;
  final int? escolhido;

  /// Votos em cada opção; vazio até a turma escolher.
  final List<int> votos;
}

enum FaseDoTraira { jogando, reuniao, fim }

enum LadoDoTraira { inocentes, trairas }

/// Um inocente e a palavra-gatilho dele (só o traíra vê, até o fim).
class AlvoDoTraira {
  const AlvoDoTraira({required this.jogadorId, required this.palavra});

  factory AlvoDoTraira.deJson(Map<String, dynamic> json) =>
      AlvoDoTraira(jogadorId: json['jogadorId'] as String, palavra: json['palavra'] as String);

  final String jogadorId;
  final String palavra;
}

/// Quem saiu da partida: morreu (com a palavra que falou) ou foi expulso (e se era traíra).
class SaidaDoTraira {
  const SaidaDoTraira({required this.jogadorId, required this.morreu, this.palavra, this.eraTraira = false});

  factory SaidaDoTraira.deJson(Map<String, dynamic> json) => SaidaDoTraira(
        jogadorId: json['jogadorId'] as String,
        morreu: json['tipo'] == 'Morreu',
        palavra: json['palavra'] as String?,
        eraTraira: json['eraTraira'] as bool? ?? false,
      );

  final String jogadorId;
  final bool morreu;
  final String? palavra;
  final bool eraTraira;
}

class ResultadoDaReuniao {
  const ResultadoDaReuniao({this.expulso, required this.eraTraira, required this.votos});

  factory ResultadoDaReuniao.deJson(Map<String, dynamic> json) => ResultadoDaReuniao(
        expulso: json['expulso'] as String?,
        eraTraira: json['eraTraira'] as bool? ?? false,
        votos: {
          for (final MapEntry(:key, :value) in ((json['votos'] as Map?) ?? const {}).entries)
            key as String: value as String?,
        },
      );

  final String? expulso;
  final bool eraTraira;

  /// O voto de cada um (nulo é pular).
  final Map<String, String?> votos;
}

class AvisoDoTraira {
  const AvisoDoTraira({required this.numero, required this.texto, this.morreu});

  factory AvisoDoTraira.deJson(Map<String, dynamic> json) => AvisoDoTraira(
        numero: json['numero'] as int,
        texto: json['texto'] as String,
        morreu: json['morreu'] as String?,
      );

  final int numero;
  final String texto;

  /// Quem morreu neste aviso: o celular dela vibra.
  final String? morreu;
}

/// 🐍 O Traíra como este celular vê: as palavras só chegam ao traíra.
class Traira {
  const Traira({
    required this.fase,
    required this.participo,
    required this.souTraira,
    required this.vivo,
    required this.jogadores,
    required this.vivos,
    this.alvos = const [],
    this.podePegarEm = 0,
    this.minhaMissao,
    required this.progresso,
    required this.meta,
    this.fora = const [],
    this.reuniaoChamadaPor,
    this.votaram = const [],
    this.possoChamarReuniao = false,
    this.ultimaReuniao,
    this.vencedor,
    this.trairas = const [],
    this.palavras = const [],
    this.avisos = const [],
  });

  factory Traira.deJson(Map<String, dynamic> json) => Traira(
        fase: _enum(FaseDoTraira.values, json['fase']),
        participo: json['participo'] as bool,
        souTraira: json['souTraira'] as bool,
        vivo: json['vivo'] as bool,
        jogadores: List<String>.from(json['jogadores'] as List),
        vivos: List<String>.from(json['vivos'] as List),
        alvos: [for (final a in (json['alvos'] as List?) ?? const []) AlvoDoTraira.deJson(a as Map<String, dynamic>)],
        podePegarEm: json['podePegarEm'] as int? ?? 0,
        minhaMissao: json['minhaMissao'] as String?,
        progresso: json['progresso'] as int,
        meta: json['meta'] as int,
        fora: [for (final s in (json['fora'] as List?) ?? const []) SaidaDoTraira.deJson(s as Map<String, dynamic>)],
        reuniaoChamadaPor: json['reuniaoChamadaPor'] as String?,
        votaram: List<String>.from((json['votaram'] as List?) ?? const []),
        possoChamarReuniao: json['possoChamarReuniao'] as bool? ?? false,
        ultimaReuniao: json['ultimaReuniao'] == null
            ? null
            : ResultadoDaReuniao.deJson(json['ultimaReuniao'] as Map<String, dynamic>),
        vencedor: json['vencedor'] == null ? null : _enum(LadoDoTraira.values, json['vencedor']),
        trairas: List<String>.from((json['trairas'] as List?) ?? const []),
        palavras: [for (final a in (json['palavras'] as List?) ?? const []) AlvoDoTraira.deJson(a as Map<String, dynamic>)],
        avisos: [for (final a in (json['avisos'] as List?) ?? const []) AvisoDoTraira.deJson(a as Map<String, dynamic>)],
      );

  final FaseDoTraira fase;

  /// Falso para quem entrou depois: joga a próxima partida.
  final bool participo;
  final bool souTraira;
  final bool vivo;
  final List<String> jogadores;
  final List<String> vivos;

  /// Só para o traíra vivo: os inocentes vivos e a palavra de cada um.
  final List<AlvoDoTraira> alvos;

  /// Só para o traíra: segundos até poder pegar alguém de novo.
  final int podePegarEm;
  final String? minhaMissao;

  /// A barra da turma: só atualiza nas reuniões.
  final int progresso;
  final int meta;
  final List<SaidaDoTraira> fora;
  final String? reuniaoChamadaPor;
  final List<String> votaram;
  final bool possoChamarReuniao;
  final ResultadoDaReuniao? ultimaReuniao;
  final LadoDoTraira? vencedor;

  /// Para o traíra, ele e o parceiro; para todo mundo, só no fim.
  final List<String> trairas;

  /// A palavra de cada inocente: só no fim.
  final List<AlvoDoTraira> palavras;
  final List<AvisoDoTraira> avisos;

  SaidaDoTraira? saidaDe(String id) {
    for (final saida in fora) {
      if (saida.jogadorId == id) return saida;
    }
    return null;
  }
}

class VisaoDaSala {
  const VisaoDaSala({
    required this.codigo,
    required this.fase,
    required this.euId,
    required this.souAnfitriao,
    required this.configuracao,
    required this.jogadores,
    required this.rodada,
    required this.regra,
    this.momentos = const [],
    this.premios,
    this.resumo,
    this.esquenta,
    this.cartaTiradaPor,
    this.minhaMao = const [],
    this.mico,
    this.traira,
  });

  factory VisaoDaSala.deJson(Map<String, dynamic> json, {String enderecoBase = ''}) => VisaoDaSala(
        codigo: json['codigo'] as String,
        fase: _enum(FaseDaSala.values, json['fase']),
        euId: json['euId'] as String,
        souAnfitriao: json['souAnfitriao'] as bool,
        configuracao: ConfiguracaoDoJogo.deJson(json['configuracao'] as Map<String, dynamic>),
        jogadores: [
          for (final jogador in json['jogadores'] as List) Jogador.deJson(jogador as Map<String, dynamic>, enderecoBase: enderecoBase),
        ],
        rodada: json['rodada'] == null ? null : Rodada.deJson(json['rodada'] as Map<String, dynamic>),
        regra: json['regra'] == null
            ? null
            : RegraAtiva.deJson(json['regra'] as Map<String, dynamic>),
        momentos: [
          for (final momento in (json['momentos'] as List?) ?? const [])
            Momento.deJson(momento as Map<String, dynamic>, enderecoBase: enderecoBase),
        ],
        premios: json['premios'] == null
            ? null
            : [for (final premio in json['premios'] as List) Premio.deJson(premio as Map<String, dynamic>)],
        resumo: json['resumo'] == null ? null : ResumoDaNoite.deJson(json['resumo'] as Map<String, dynamic>),
        esquenta: json['esquenta'] == null ? null : Esquenta.deJson(json['esquenta'] as Map<String, dynamic>),
        cartaTiradaPor: json['cartaTiradaPor'] as String?,
        minhaMao: [for (final carta in (json['minhaMao'] as List?) ?? const []) _enum(CartaNaManga.values, carta)],
        mico: json['mico'] == null ? null : MicoDaNoite.deJson(json['mico'] as Map<String, dynamic>),
        traira: json['traira'] == null ? null : Traira.deJson(json['traira'] as Map<String, dynamic>),
      );

  final String codigo;
  final FaseDaSala fase;
  final String euId;
  final bool souAnfitriao;
  final ConfiguracaoDoJogo configuracao;
  final List<Jogador> jogadores;
  final Rodada? rodada;
  final RegraAtiva? regra;
  final List<Momento> momentos;
  final List<Premio>? premios;
  final ResumoDaNoite? resumo;
  final Esquenta? esquenta;

  /// Quem tirou a carta anterior com o "Tira essa".
  final String? cartaTiradaPor;

  /// Sala sem álcool, no fim: o mico de quem mais pontuou.
  final MicoDaNoite? mico;

  /// Minhas cartas na manga (as dos outros são segredo).
  final List<CartaNaManga> minhaMao;

  /// 🐍 A partida do Traíra, se estiver ligado e rolando.
  final Traira? traira;

  Jogador? jogador(String id) {
    for (final jogador in jogadores) {
      if (jogador.id == id) return jogador;
    }
    return null;
  }

  Jogador get eu => jogador(euId)!;

  Jogador? get anfitriao {
    for (final jogador in jogadores) {
      if (jogador.anfitriao) return jogador;
    }
    return null;
  }
}
