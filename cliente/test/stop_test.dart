import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'apoio.dart';

const _logado = {'sala_ABCD': 'tk'};

final _mesa = [
  jogadorJson('ana', 'Ana', anfitriao: true),
  jogadorJson('bia', 'Bia'),
  jogadorJson('caio', 'Caio'),
];

Map<String, dynamic> _resposta(String texto, int pontos,
        {bool fora = false, bool repetida = false, bool anulada = false, List<String> contestaram = const []}) =>
    {
      'texto': texto,
      'pontos': pontos,
      'foraDaLetra': fora,
      'repetida': repetida,
      'anulada': anulada,
      'contestaram': contestaram,
    };

Map<String, dynamic> _stop({
  String euId = 'ana',
  String fase = 'Escrevendo',
  String? gritouStop,
  double? restamSegundos,
  List<String> minhasRespostas = const ['', ''],
  List<String> escrevendo = const [],
  List<Map<String, dynamic>> respostas = const [],
  Map<String, dynamic>? revelacao,
}) =>
    visaoJson(
      euId: euId,
      souAnfitriao: euId == 'ana',
      fase: revelacao == null ? 'Carta' : 'Revelada',
      jogadores: _mesa,
      modos: const ['Stop'],
      rodada: {
        ...rodadaJson(modo: 'Stop', texto: 'Nome · Fruta', revelacao: revelacao),
        'pedeResposta': false,
        'stop': {
          'letra': 'R',
          'categorias': ['Nome', 'Fruta'],
          'fase': fase,
          'gritouStop': gritouStop,
          'restamSegundos': restamSegundos,
          'minhasRespostas': minhasRespostas,
          'escrevendo': escrevendo,
          'respostas': respostas,
        },
      },
    );

final _conferindo = [
  {
    'jogadorId': 'ana',
    'pontos': 15,
    'respostas': [_resposta('Rafael', 5, repetida: true), _resposta('Romã', 10)],
  },
  {
    'jogadorId': 'bia',
    'pontos': 5,
    'respostas': [_resposta('Rafael', 5, repetida: true), _resposta('Banana', 0, fora: true)],
  },
];

void main() {
  group('✋ Stop', () {
    testWidgets('preencho com a letra, o rascunho vai sozinho e o Stop só acende com tudo certo', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _stop()
        ..respostas['POST /api/salas/ABCD/stop/respostas'] = _stop(minhasRespostas: ['Rafael', 'Romã']);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('mesa-stop')));
      expect(find.text('R'), findsWidgets);
      await rolarAte(tester, find.byKey(const Key('stop-campo-1')));
      await tester.enterText(find.byKey(const Key('stop-campo-0')), 'Rafael');
      await tester.enterText(find.byKey(const Key('stop-campo-1')), 'Banana');
      await tester.pump(const Duration(seconds: 1));

      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/stop/respostas');
      expect(servidor.recebidas.last.corpo, {'rodada': 1, 'respostas': ['Rafael', 'Banana'], 'stop': false});
      await rolarAte(tester, find.byKey(const Key('gritar-stop')));
      expect(tester.widget<FilledButton>(find.byKey(const Key('gritar-stop'))).onPressed, isNull);

      await tester.enterText(find.byKey(const Key('stop-campo-1')), 'Romã');
      await tester.pump();
      await tester.tap(find.byKey(const Key('gritar-stop')));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.corpo, {'rodada': 1, 'respostas': ['Rafael', 'Romã'], 'stop': true});
      await fecharApp(tester);
    });

    testWidgets('quando alguém grita, aparece quem foi e o tempo para fechar a palavra', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _stop(euId: 'caio', gritouStop: 'bia', restamSegundos: 8, escrevendo: ['bia']);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado, esperarAcalmar: false);
      await tester.pump(const Duration(seconds: 1));

      expect(find.textContaining('Bia gritou STOP!'), findsOneWidget);
      await fecharApp(tester);
    });

    testWidgets('acabado o tempo, o celular pede a conferência', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _stop(euId: 'caio', gritouStop: 'bia', restamSegundos: 1)
        ..respostas['POST /api/salas/ABCD/stop/respostas'] = _stop(euId: 'caio', gritouStop: 'bia', restamSegundos: 0)
        ..respostas['POST /api/salas/ABCD/stop/conferir'] =
            _stop(euId: 'caio', fase: 'Conferindo', gritouStop: 'bia', respostas: _conferindo);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado, esperarAcalmar: false);
      for (var i = 0; i < 30; i++) {
        await tester.pump(const Duration(milliseconds: 200));
      }

      expect(servidor.recebidas.map((r) => r.rota), contains('POST /api/salas/ABCD/stop/conferir'));
      await fecharApp(tester);
    });

    testWidgets('na conferência, toco em "não vale" e quem criou a sala fecha a conta', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _stop(fase: 'Conferindo', gritouStop: 'ana', respostas: _conferindo)
        ..respostas['POST /api/salas/ABCD/stop/nao-vale'] =
            _stop(fase: 'Conferindo', gritouStop: 'ana', respostas: _conferindo)
        ..respostas['POST /api/salas/ABCD/stop/fechar'] = _stop(
          fase: 'Conferindo',
          respostas: _conferindo,
          revelacao: {
            'jaFizeram': [],
            'nuncaFizeram': [],
            'votos': [],
            'perderam': ['bia'],
            'contaAHistoria': null,
            'escolhidos': ['ana'],
          },
        );
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('nao-vale-bia-0')));
      expect(find.text('Banana'), findsOneWidget);
      expect(find.textContaining('fora da letra'), findsOneWidget);
      // A fora da letra já não vale nada: não tem o que contestar.
      expect(find.byKey(const Key('nao-vale-bia-1')), findsNothing);
      // A minha a turma julga.
      expect(find.byKey(const Key('nao-vale-ana-0')), findsNothing);
      await tester.tap(find.byKey(const Key('nao-vale-bia-0')));
      await tester.pumpAndSettle();
      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/stop/nao-vale');
      expect(servidor.recebidas.last.corpo, {'rodada': 1, 'jogadorId': 'bia', 'categoria': 0});

      await rolarAte(tester, find.byKey(const Key('fechar-stop')));
      servidor.respostas['GET /api/salas/ABCD'] = servidor.respostas['POST /api/salas/ABCD/stop/fechar']!;
      await tester.tap(find.byKey(const Key('fechar-stop')));
      await tester.pumpAndSettle();
      expect(servidor.recebidas.map((r) => r.rota), contains('POST /api/salas/ABCD/stop/fechar'));
      await rolarAte(tester, find.textContaining('Bia fez menos pontos'));
      expect(find.textContaining('Ana fez mais pontos'), findsOneWidget);
      await fecharApp(tester);
    });
  });
}
