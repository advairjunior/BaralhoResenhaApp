import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'apoio.dart';

const _logado = {'sala_ABCD': 'tk'};

final _mesa = [
  jogadorJson('ana', 'Ana', anfitriao: true),
  jogadorJson('bia', 'Bia'),
  jogadorJson('caio', 'Caio'),
  jogadorJson('dani', 'Dani'),
  jogadorJson('edu', 'Edu'),
];

Map<String, dynamic> _truco({
  String euId = 'ana',
  String fase = 'Jogando',
  String? vez = 'ana',
  int valor = 1,
  List<int> pontos = const [0, 0],
  Map<String, dynamic>? pedido,
  List<String> minhaMao = const ['3♦', 'Q♣', '4♠'],
  int cartasComigo = 3,
  List<String> maoDoParceiro = const [],
  List<Map<String, String>> mesa = const [],
  int? venceuAMao,
  int pontosDaMao = 0,
  bool correu = false,
  bool maoDeFerro = false,
  int? timeNaMaoDeOnze,
  List<String> perderamAMao = const [],
  List<String> vencedores = const [],
  bool possoPedir = false,
  bool possoResponder = false,
  Map<String, dynamic>? revelacao,
}) =>
    visaoJson(
      euId: euId,
      souAnfitriao: euId == 'ana',
      fase: revelacao == null ? 'Carta' : 'Revelada',
      jogadores: _mesa,
      modos: const ['Truco'],
      rodada: {
        ...rodadaJson(modo: 'Truco', texto: 'Truco: de 2 ou em dupla.', revelacao: revelacao),
        'pedeResposta': false,
        'truco': {
          'fase': fase,
          'mao': 1,
          'vira': '7♥',
          'manilha': 'Q',
          'ordem': ['ana', 'bia', 'caio', 'dani'],
          'times': [
            ['ana', 'caio'],
            ['bia', 'dani'],
          ],
          'pontos': pontos,
          'valor': valor,
          'pedido': pedido,
          'distribuidor': 'dani',
          'vez': vez,
          'minhaMao': minhaMao,
          'cartasComigo': cartasComigo,
          'maoDoParceiro': maoDoParceiro,
          'mesa': mesa,
          'vazas': [],
          'venceuAMao': venceuAMao,
          'pontosDaMao': pontosDaMao,
          'correu': correu,
          'maoDeFerro': maoDeFerro,
          'timeNaMaoDeOnze': timeNaMaoDeOnze,
          'perderamAMao': perderamAMao,
          'vencedores': vencedores,
          'possoPedir': possoPedir,
          'possoResponder': possoResponder,
          'prendas': <String, dynamic>{},
        },
      },
    );

void main() {
  group('🃏 Truco', () {
    testWidgets('na minha vez jogo uma carta ou peço truco', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _truco(possoPedir: true, pontos: [3, 5])
        ..respostas['POST /api/salas/ABCD/truco/pedir'] =
            _truco(pedido: {'time': 0, 'por': 'ana', 'valor': 3}, pontos: [3, 5])
        ..respostas['POST /api/salas/ABCD/truco/carta'] = _truco(vez: 'bia', minhaMao: ['3♦', '4♠']);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('mesa-truco')));
      expect(find.text('Ana e Caio 3 × 5 Bia e Dani'), findsOneWidget);
      expect(find.textContaining('manilha Q', findRichText: true), findsOneWidget);
      expect(find.byKey(const Key('tira-essa')), findsNothing);
      await rolarAte(tester, find.byKey(const Key('pedir-truco')));
      expect(find.text('TRUCO!'), findsOneWidget);
      await tester.tap(find.byKey(const Key('pedir-truco')));
      await tester.pumpAndSettle();
      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/truco/pedir');
      expect(find.textContaining('Esperando Bia e Dani responderem'), findsOneWidget);

      servidor.respostas['GET /api/salas/ABCD'] = _truco(possoPedir: true);
      await tester.pump(const Duration(seconds: 7));
      await tester.pumpAndSettle();
      await rolarAte(tester, find.byKey(const Key('carta-Q♣')));
      await tester.tap(find.byKey(const Key('carta-Q♣')));
      await tester.pumpAndSettle();
      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/truco/carta');
      expect(servidor.recebidas.last.corpo, {'rodada': 1, 'carta': 1});
      await fecharApp(tester);
    });

    testWidgets('o outro time responde ao truco: aceita, corre ou pede seis', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _truco(
          euId: 'bia',
          vez: 'ana',
          pedido: {'time': 0, 'por': 'ana', 'valor': 3},
          possoResponder: true,
        )
        ..respostas['POST /api/salas/ABCD/truco/resposta'] = _truco(euId: 'bia', vez: 'ana', valor: 3);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('aumentar')));
      expect(find.text('Ana pediu TRUCO!'), findsOneWidget);
      expect(find.text('SEIS!'), findsOneWidget);
      await tester.tap(find.byKey(const Key('aumentar')));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/truco/resposta');
      expect(servidor.recebidas.last.corpo, {'rodada': 1, 'resposta': 'Aumentar'});
      await fecharApp(tester);
    });

    testWidgets('na mão de onze vejo a mão do parceiro e decido se jogamos', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _truco(
          fase: 'MaoDeOnze',
          pontos: [11, 7],
          timeNaMaoDeOnze: 0,
          maoDoParceiro: ['K♠', '2♥', '5♣'],
        )
        ..respostas['POST /api/salas/ABCD/truco/mao-de-onze'] = _truco(valor: 3, pontos: [11, 7]);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('jogar-onze')));
      expect(find.text('K♠'), findsOneWidget);
      expect(find.textContaining('Mão de onze'), findsWidgets);
      await tester.tap(find.byKey(const Key('jogar-onze')));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.corpo, {'rodada': 1, 'jogar': true});
      await fecharApp(tester);
    });

    testWidgets('na mão de ferro jogo no escuro', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _truco(maoDeFerro: true, minhaMao: [], pontos: [11, 11])
        ..respostas['POST /api/salas/ABCD/truco/carta'] = _truco(maoDeFerro: true, minhaMao: [], vez: 'bia');
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('carta-escura-2')));
      expect(find.textContaining('Mão de ferro'), findsWidgets);
      await tester.tap(find.byKey(const Key('carta-escura-2')));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.corpo, {'rodada': 1, 'carta': 2});
      await fecharApp(tester);
    });

    testWidgets('no fim da mão aparece quem levou e quem bebe, e quem criou a sala dá as cartas', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _truco(
          fase: 'FimDaMao',
          vez: null,
          pontos: [3, 0],
          venceuAMao: 0,
          pontosDaMao: 3,
          perderamAMao: ['bia', 'dani'],
          minhaMao: ['4♠'],
        )
        ..respostas['POST /api/salas/ABCD/truco/proxima-mao'] = _truco();
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('fim-da-mao-truco')));
      expect(find.text('Ana e Caio levaram a mão: +3'), findsOneWidget);
      expect(find.text('Bia e Dani bebem 2 goles'), findsOneWidget);
      await rolarAte(tester, find.text('Dar as cartas'));
      await tester.tap(find.text('Dar as cartas'));
      await tester.pumpAndSettle();
      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/truco/proxima-mao');
      await fecharApp(tester);
    });

    testWidgets('no fim da partida aparece quem venceu', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _truco(
          fase: 'Fim',
          vez: null,
          pontos: [12, 9],
          venceuAMao: 0,
          pontosDaMao: 1,
          perderamAMao: ['bia', 'dani'],
          vencedores: ['ana', 'caio'],
          revelacao: {
            'jaFizeram': [],
            'nuncaFizeram': [],
            'votos': [],
            'perderam': [],
            'contaAHistoria': null,
            'escolhidos': ['ana', 'caio'],
          },
        );
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.text('🏆 Ana e Caio venceram o Truco!'));
      expect(find.text('🏆 Ana e Caio venceram o Truco!'), findsOneWidget);
      await fecharApp(tester);
    });

    testWidgets('quem está de fora vê a mesa e espera a próxima', (tester) async {
      final servidor = ServidorFalso()..respostas['GET /api/salas/ABCD'] = _truco(euId: 'edu', minhaMao: [], cartasComigo: 0);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('mesa-truco')));
      expect(find.textContaining('Você está de fora desta partida'), findsOneWidget);
      await fecharApp(tester);
    });

    testWidgets('o Truco só joga sozinho', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = visaoJson()
        ..respostas['PUT /api/salas/ABCD/configuracao'] = visaoJson(modos: const ['Truco']);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      expect(find.byKey(const Key('modo-truco')), findsNothing);
      await rolarAte(tester, find.byKey(const Key('so-truco')));
      await tester.tap(find.byKey(const Key('so-truco')));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.corpo!['modos'], ['Truco']);
      await fecharApp(tester);
    });
  });
}
