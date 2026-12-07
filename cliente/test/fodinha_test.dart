import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'apoio.dart';

const _logado = {'sala_ABCD': 'tk'};

final _mesa = [
  jogadorJson('ana', 'Ana', anfitriao: true),
  jogadorJson('bia', 'Bia'),
  jogadorJson('caio', 'Caio'),
];

Map<String, dynamic> _fodinha({
  String euId = 'ana',
  String fase = 'Apostando',
  int cartasNaMao = 1,
  String? vez = 'ana',
  int? apostaProibida,
  List<String> minhaMao = const [],
  Map<String, String> naTesta = const {},
  Map<String, int> apostas = const {},
  Map<String, int> vazas = const {'ana': 0, 'bia': 0, 'caio': 0},
  Map<String, int> vidas = const {'ana': 3, 'bia': 3, 'caio': 3},
  List<Map<String, String>> mesa = const [],
  Map<String, int> perdas = const {},
  List<String> vencedores = const [],
  Map<String, dynamic>? revelacao,
}) =>
    visaoJson(
      euId: euId,
      souAnfitriao: euId == 'ana',
      fase: revelacao == null ? 'Carta' : 'Revelada',
      jogadores: _mesa,
      modos: const ['Fodinha'],
      rodada: {
        ...rodadaJson(modo: 'Fodinha', texto: 'Fodinha: 3 vidas e manilha da virada.', revelacao: revelacao),
        'pedeResposta': false,
        'fodinha': {
          'fase': fase,
          'mao': 1,
          'cartasNaMao': cartasNaMao,
          'vira': '7♥',
          'manilha': 'Q',
          'distribuidor': 'caio',
          'ordem': ['ana', 'bia', 'caio'],
          'vez': vez,
          'apostaProibida': apostaProibida,
          'minhaMao': minhaMao,
          'cartasComigo': cartasNaMao,
          'naTesta': naTesta,
          'apostas': apostas,
          'vazas': vazas,
          'vidas': vidas,
          'mesa': mesa,
          'ultimaVaza': null,
          'perdas': perdas,
          'prendas': <String, dynamic>{},
          'vencedores': vencedores,
        },
      },
    );

void main() {
  group('🃏 Fodinha', () {
    testWidgets('na testa vejo a carta dos outros, não a minha, e aposto na minha vez', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _fodinha(naTesta: {'bia': 'K♣', 'caio': '4♦'})
        ..respostas['POST /api/salas/ABCD/fodinha/aposta'] = _fodinha(vez: 'bia', apostas: {'ana': 0});
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('mesa-fodinha')));
      // O ♥ é desenhado: como caractere, o navegador troca pelo emoji ❤️.
      expect(find.textContaining('manilha Q', findRichText: true), findsOneWidget);
      expect(find.textContaining('♥', findRichText: true), findsNothing);
      expect(find.byKey(const Key('naipe-copas')), findsOneWidget);
      expect(find.byKey(const Key('tira-essa')), findsNothing);
      expect(find.text('K♣'), findsOneWidget);
      // Os naipes vermelhos são desenhados (como caractere, o navegador troca pelo emoji).
      expect(find.byKey(const Key('naipe-ouros')), findsOneWidget);
      expect(find.textContaining('A sua está na testa'), findsOneWidget);
      await rolarAte(tester, find.byKey(const Key('aposta-0')));
      await tester.tap(find.byKey(const Key('aposta-0')));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/fodinha/aposta');
      expect(servidor.recebidas.last.corpo, {'rodada': 1, 'vazas': 0});
      expect(find.text('Bia está apostando…'), findsOneWidget);
      await fecharApp(tester);
    });

    testWidgets('o pé não pode fechar a conta: a aposta proibida fica apagada', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _fodinha(
          euId: 'caio',
          vez: 'caio',
          apostaProibida: 1,
          naTesta: {'ana': 'K♣', 'bia': '4♦'},
          apostas: {'ana': 0, 'bia': 0},
        );
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('aposta-1')));
      expect(tester.widget<OutlinedButton>(find.byKey(const Key('aposta-1'))).onPressed, isNull);
      expect(find.textContaining('Você é o pé: não pode apostar 1'), findsOneWidget);
      await fecharApp(tester);
    });

    testWidgets('na minha vez de jogar, toco na carta da mão', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _fodinha(
          fase: 'Jogando',
          cartasNaMao: 2,
          minhaMao: ['3♦', 'Q♣'],
          apostas: {'ana': 1, 'bia': 0, 'caio': 0},
          mesa: [],
        )
        ..respostas['POST /api/salas/ABCD/fodinha/carta'] = _fodinha(fase: 'Jogando', cartasNaMao: 2, vez: 'bia');
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('carta-Q♣')));
      expect(find.text('Sua vez: toque numa carta para jogar'), findsOneWidget);
      await tester.tap(find.byKey(const Key('carta-Q♣')));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/fodinha/carta');
      expect(servidor.recebidas.last.corpo, {'rodada': 1, 'carta': 1});
      await fecharApp(tester);
    });

    testWidgets('no fim da mão aparece quem perdeu vida, e quem criou a sala dá as cartas', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _fodinha(
          fase: 'FimDaMao',
          vez: null,
          apostas: {'ana': 0, 'bia': 1, 'caio': 0},
          vazas: {'ana': 1, 'bia': 0, 'caio': 0},
          vidas: {'ana': 2, 'bia': 2, 'caio': 3},
          perdas: {'ana': 1, 'bia': 1},
        )
        ..respostas['POST /api/salas/ABCD/fodinha/proxima-mao'] = _fodinha(cartasNaMao: 2, minhaMao: ['3♦', 'Q♣']);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('fim-da-mao')));
      expect(find.text('Ana apostou 0 e fez 1: perde 1 vida e bebe 1 gole'), findsOneWidget);
      expect(find.text('Bia apostou 1 e fez 0: perde 1 vida e bebe 1 gole'), findsOneWidget);
      await rolarAte(tester, find.text('Dar as cartas'));
      await tester.tap(find.text('Dar as cartas'));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/fodinha/proxima-mao');
      await fecharApp(tester);
    });

    testWidgets('quando sobra um vivo, aparece quem venceu', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _fodinha(
          fase: 'Fim',
          vez: null,
          vidas: {'ana': 0, 'bia': 1, 'caio': -1},
          vencedores: ['bia'],
          revelacao: {
            'jaFizeram': [],
            'nuncaFizeram': [],
            'votos': [],
            'perderam': [],
            'contaAHistoria': null,
            'escolhidos': ['bia'],
          },
        );
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.text('🏆 Bia venceu a Fodinha!'));
      expect(find.text('🏆 Bia venceu a Fodinha!'), findsOneWidget);
      await fecharApp(tester);
    });

    testWidgets('um toque escolhe jogar só um jogo, e a Fodinha só joga assim', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = visaoJson()
        ..respostas['PUT /api/salas/ABCD/configuracao'] = visaoJson(modos: const ['Fodinha']);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      expect(find.byKey(const Key('modo-fodinha')), findsNothing);
      await rolarAte(tester, find.byKey(const Key('so-fodinha')));
      await tester.tap(find.byKey(const Key('so-fodinha')));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.rota, 'PUT /api/salas/ABCD/configuracao');
      expect(servidor.recebidas.last.corpo!['modos'], ['Fodinha']);
      await fecharApp(tester);
    });

    testWidgets('ligar todos os jogos não liga a Fodinha', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = visaoJson()
        ..respostas['PUT /api/salas/ABCD/configuracao'] = visaoJson();
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('ligar-todos')));
      await tester.tap(find.byKey(const Key('ligar-todos')));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.corpo!['modos'], isNot(contains('Fodinha')));
      await fecharApp(tester);
    });
  });
}
