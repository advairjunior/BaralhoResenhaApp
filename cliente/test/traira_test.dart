import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'apoio.dart';

const _logado = {'sala_ABCD': 'tk'};

final _turma = [
  jogadorJson('ana', 'Ana', anfitriao: true),
  jogadorJson('bia', 'Bia'),
  jogadorJson('caio', 'Caio'),
  jogadorJson('dani', 'Dani'),
  jogadorJson('edu', 'Edu'),
];

const _jogadores = ['ana', 'bia', 'caio', 'dani'];

Map<String, dynamic> _sala({
  String euId = 'ana',
  String fase = 'Jogando',
  bool participo = true,
  bool souTraira = false,
  bool vivo = true,
  List<String> vivos = _jogadores,
  List<Map<String, dynamic>> alvos = const [],
  int podePegarEm = 0,
  String? minhaMissao = 'Faça um brinde com 2 pessoas',
  int progresso = 3,
  List<Map<String, dynamic>> fora = const [],
  String? reuniaoChamadaPor,
  List<String> votaram = const [],
  bool possoChamarReuniao = true,
  Map<String, dynamic>? ultimaReuniao,
  String? vencedor,
  List<String> trairas = const [],
  List<Map<String, dynamic>> palavras = const [],
  List<Map<String, dynamic>> avisos = const [
    {'numero': 1, 'texto': '🐍 Começou o Traíra: tem um traíra entre nós.', 'morreu': null},
  ],
}) =>
    {
      ...visaoJson(
        euId: euId,
        souAnfitriao: euId == 'ana',
        fase: 'Carta',
        jogadores: _turma,
        modos: const ['EuNunca'],
        rodada: rodadaJson(),
      ),
      'traira': {
        'fase': fase,
        'participo': participo,
        'souTraira': souTraira,
        'vivo': vivo,
        'jogadores': _jogadores,
        'vivos': vivos,
        'alvos': alvos,
        'podePegarEm': podePegarEm,
        'minhaMissao': minhaMissao,
        'progresso': progresso,
        'meta': 12,
        'fora': fora,
        'reuniaoChamadaPor': reuniaoChamadaPor,
        'votaram': votaram,
        'possoChamarReuniao': possoChamarReuniao,
        'ultimaReuniao': ultimaReuniao,
        'vencedor': vencedor,
        'trairas': trairas,
        'palavras': palavras,
        'avisos': avisos,
      },
    };

Future<void> _abrirPapel(WidgetTester tester) async {
  await rolarAte(tester, find.byKey(const Key('faixa-traira')));
  await tester.tap(find.byKey(const Key('faixa-traira')));
  await tester.pumpAndSettle();
}

void main() {
  group('🐍 Traíra', () {
    testWidgets('o papel fica escondido até tocar, e o inocente cumpre missão e chama reunião', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _sala()
        ..respostas['POST /api/salas/ABCD/traira/missao'] = _sala(minhaMissao: 'Conte uma piada para alguém')
        ..respostas['POST /api/salas/ABCD/traira/reuniao'] = _sala(fase: 'Reuniao', reuniaoChamadaPor: 'ana');
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('faixa-traira')));
      // Alguém pode estar olhando: fechado, não diz quem é o quê.
      expect(find.textContaining('inocente'), findsNothing);
      expect(find.text('3 de 12 missões'), findsOneWidget);
      await _abrirPapel(tester);
      expect(find.textContaining('Você é inocente'), findsOneWidget);
      expect(find.text('Faça um brinde com 2 pessoas'), findsOneWidget);

      await rolarAte(tester, find.byKey(const Key('cumpri-missao')));
      await tester.tap(find.byKey(const Key('cumpri-missao')));
      await tester.pumpAndSettle();
      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/traira/missao');
      expect(find.text('Conte uma piada para alguém'), findsOneWidget);

      await rolarAte(tester, find.byKey(const Key('chamar-reuniao')));
      await tester.tap(find.byKey(const Key('chamar-reuniao')));
      await tester.pumpAndSettle();
      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/traira/reuniao');
      await fecharApp(tester);
    });

    testWidgets('o traíra vê a palavra de cada um e marca quem falou', (tester) async {
      final alvos = [
        {'jogadorId': 'bia', 'palavra': 'piscina'},
        {'jogadorId': 'caio', 'palavra': 'segunda-feira'},
      ];
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _sala(souTraira: true, trairas: ['ana'], alvos: alvos)
        ..respostas['POST /api/salas/ABCD/traira/pegar'] =
            _sala(souTraira: true, trairas: ['ana'], alvos: alvos.sublist(1), podePegarEm: 240);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await _abrirPapel(tester);
      expect(find.textContaining('Você é o TRAÍRA'), findsOneWidget);
      expect(find.text('piscina'), findsOneWidget);
      await rolarAte(tester, find.byKey(const Key('pegar-bia')));
      await tester.tap(find.byKey(const Key('pegar-bia')));
      await tester.pumpAndSettle();
      // Confirma antes: um toque errado mataria alguém.
      await tester.tap(find.text('Falou! 💀'));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/traira/pegar');
      expect(servidor.recebidas.last.corpo, {'jogadorId': 'bia'});
      expect(find.textContaining('4:00'), findsOneWidget);
      await fecharApp(tester);
    });

    testWidgets('na reunião todo mundo vê e vota, e quem criou encerra', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _sala(fase: 'Reuniao', reuniaoChamadaPor: 'bia', votaram: ['bia'])
        ..respostas['POST /api/salas/ABCD/traira/voto'] =
            _sala(fase: 'Reuniao', reuniaoChamadaPor: 'bia', votaram: ['bia', 'ana'])
        ..respostas['POST /api/salas/ABCD/traira/encerrar-reuniao'] = _sala(
          ultimaReuniao: {
            'expulso': 'caio',
            'eraTraira': false,
            'votaram': ['ana', 'bia'],
            'votos': {'ana': 'caio', 'bia': 'caio', 'caio': null},
          },
        );
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      // A reunião não é segredo: aparece aberta.
      await rolarAte(tester, find.byKey(const Key('votar-caio')));
      expect(find.text('🚨 Bia chamou uma reunião!'), findsOneWidget);
      expect(find.text('1 de 4 votaram'), findsOneWidget);
      await tester.tap(find.byKey(const Key('votar-caio')));
      await tester.pumpAndSettle();
      expect(servidor.recebidas.last.corpo, {'jogadorId': 'caio'});
      expect(find.text('Seu voto foi. Esperando o resto...'), findsOneWidget);

      await rolarAte(tester, find.byKey(const Key('encerrar-reuniao')));
      await tester.tap(find.byKey(const Key('encerrar-reuniao')));
      await tester.pumpAndSettle();
      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/traira/encerrar-reuniao');
      await fecharApp(tester);
    });

    testWidgets('fantasma não vota', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _sala(
          euId: 'dani',
          vivo: false,
          vivos: ['ana', 'bia', 'caio'],
          fase: 'Reuniao',
          reuniaoChamadaPor: 'bia',
          fora: [
            {'tipo': 'Morreu', 'jogadorId': 'dani', 'palavra': 'pizza', 'eraTraira': null},
          ],
        );
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('faixa-traira')));
      expect(find.textContaining('Fantasma não vota'), findsOneWidget);
      expect(find.byKey(const Key('votar-caio')), findsNothing);
      await fecharApp(tester);
    });

    testWidgets('no fim aparece quem era o traíra e as palavras, e quem criou começa outra', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _sala(
          fase: 'Fim',
          minhaMissao: null,
          possoChamarReuniao: false,
          vencedor: 'Inocentes',
          trairas: ['caio'],
          palavras: [
            {'jogadorId': 'ana', 'palavra': 'chuva'},
            {'jogadorId': 'bia', 'palavra': 'piscina'},
          ],
        )
        ..respostas['POST /api/salas/ABCD/traira/comecar'] = _sala();
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('nova-partida-traira')));
      expect(find.text('🏆 Os inocentes venceram!'), findsOneWidget);
      expect(find.text('O traíra era Caio'), findsOneWidget);
      expect(find.text('Bia: piscina'), findsOneWidget);
      await tester.tap(find.byKey(const Key('nova-partida-traira')));
      await tester.pumpAndSettle();
      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/traira/comecar');
      await fecharApp(tester);
    });

    testWidgets('quem morre fica sabendo na hora', (tester) async {
      final servidor = ServidorFalso()..respostas['GET /api/salas/ABCD'] = _sala(euId: 'bia');
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      servidor.respostas['GET /api/salas/ABCD'] = _sala(
        euId: 'bia',
        vivo: false,
        vivos: ['ana', 'caio', 'dani'],
        fora: [
          {'tipo': 'Morreu', 'jogadorId': 'bia', 'palavra': 'piscina', 'eraTraira': null},
        ],
        avisos: [
          {'numero': 1, 'texto': '🐍 Começou o Traíra: tem um traíra entre nós.', 'morreu': null},
          {'numero': 2, 'texto': '💀 Bia falou "piscina" e morreu! Bia bebe 1.', 'morreu': 'bia'},
        ],
      );
      await tester.pump(const Duration(seconds: 7));
      await tester.pumpAndSettle();

      expect(find.text('💀 Você morreu'), findsOneWidget);
      expect(find.textContaining('"piscina"'), findsWidgets);
      await fecharApp(tester);
    });

    testWidgets('com o Traíra ligado, o resumo do jogo explica como ele funciona', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = {
          ...visaoJson(),
          'configuracao': {...visaoJson()['configuracao'] as Map<String, dynamic>, 'traira': true},
        };
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await tester.tap(find.byTooltip('Como funciona o jogo'));
      await tester.pumpAndSettle();
      await tester.scrollUntilVisible(find.text('🐍 Traíra'), 200, scrollable: find.byType(Scrollable).last);

      expect(find.textContaining('Ninguém sabe a própria palavra'), findsOneWidget);
      await fecharApp(tester);
    });

    testWidgets('quem criou a sala liga o Traíra na configuração', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = visaoJson()
        ..respostas['PUT /api/salas/ABCD/configuracao'] = visaoJson();
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('ligar-traira')));
      await tester.tap(find.byKey(const Key('ligar-traira')));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.corpo!['traira'], true);
      await fecharApp(tester);
    });
  });
}
