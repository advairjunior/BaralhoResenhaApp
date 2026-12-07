import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'apoio.dart';

const _logado = {'sala_ABCD': 'tk'};

final _mesa = [
  jogadorJson('ana', 'Ana', anfitriao: true),
  jogadorJson('bia', 'Bia'),
  jogadorJson('caio', 'Caio'),
];

Map<String, dynamic> _onda({
  String euId = 'bia',
  int? meuAlvo,
  String? minhaResposta,
  Map<String, dynamic>? revelacao,
  List<String> ganharam = const [],
}) =>
    visaoJson(
      euId: euId,
      souAnfitriao: euId == 'ana',
      fase: revelacao == null ? 'Carta' : 'Revelada',
      jogadores: _mesa,
      rodada: {
        ...rodadaJson(
          modo: 'NaMesmaOnda',
          texto: 'Comida ruim ↔ Comida boa',
          minhaResposta: minhaResposta,
          revelacao: revelacao,
        ),
        'pedeResposta': true,
        'alvo': 'ana',
        'meuAlvo': meuAlvo,
        'opcoes': ['Comida ruim', 'Comida boa'],
        'ganharam': ganharam,
      },
    );

Map<String, dynamic> _revelacao({required List<String> perderam, required List<Map<String, Object>> chutes}) => {
      'jaFizeram': [],
      'nuncaFizeram': [],
      'votos': [],
      'perderam': perderam,
      'contaAHistoria': null,
      'respostaCerta': 72,
      'chutes': chutes,
    };

void main() {
  group('📡 Na Mesma Onda', () {
    testWidgets('a pessoa da vez vê o alvo na régua e dá a pista, sem palpitar', (tester) async {
      final servidor = ServidorFalso()..respostas['GET /api/salas/ABCD'] = _onda(euId: 'ana', meuAlvo: 72);
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('regua-alvo')));
      expect(find.textContaining('Só você vê o alvo'), findsOneWidget);
      expect(find.text('72'), findsOneWidget);
      expect(find.byKey(const Key('palpite-onda')), findsNothing);
      await fecharApp(tester);
    });

    testWidgets('a turma arrasta o ponteiro entre os dois lados e crava em segredo', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _onda()
        ..respostas['POST /api/salas/ABCD/respostas'] = _onda(minhaResposta: '50');
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('palpite-onda')));
      expect(find.text('Ouça a pista de Ana e arraste em segredo:'), findsOneWidget);
      expect(find.text('Comida ruim'), findsOneWidget);
      expect(find.text('Comida boa'), findsOneWidget);
      expect(find.byKey(const Key('regua-alvo')), findsNothing);
      await rolarAte(tester, find.text('Cravar'));
      await tester.tap(find.text('Cravar'));
      await tester.pumpAndSettle();

      expect(servidor.recebidas.last.rota, 'POST /api/salas/ABCD/respostas');
      expect(servidor.recebidas.last.corpo, {'rodada': 1, 'resposta': '50'});
      expect(find.text('Seu palpite: 50'), findsOneWidget);
      await fecharApp(tester);
    });

    testWidgets('na revelação aparecem o alvo, quem ficou longe e quem cravou na mosca', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _onda(
          revelacao: _revelacao(perderam: [
            'caio'
          ], chutes: [
            {'jogadorId': 'bia', 'valor': 70},
            {'jogadorId': 'caio', 'valor': 30},
          ]),
          ganharam: ['bia'],
        );
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('revelacao-onda')));
      expect(find.text('72'), findsOneWidget);
      expect(find.text('🎯 Na mosca! Bia ganhou uma carta na manga.'), findsOneWidget);
      expect(find.text('Longe da onda: Caio leva 1 ponto'), findsOneWidget);
      await fecharApp(tester);
    });

    testWidgets('ninguém pegou a onda: quem deu a pista leva junto', (tester) async {
      final servidor = ServidorFalso()
        ..respostas['GET /api/salas/ABCD'] = _onda(
          revelacao: _revelacao(perderam: [
            'bia',
            'caio',
            'ana'
          ], chutes: [
            {'jogadorId': 'bia', 'valor': 30},
            {'jogadorId': 'caio', 'valor': 20},
          ]),
        );
      await abrirApp(tester, servidor, rota: '/sala/ABCD', guardado: _logado);

      await rolarAte(tester, find.byKey(const Key('revelacao-onda')));
      expect(find.text('Ninguém pegou a onda: Bia e Caio levam 1 ponto, e Ana, que deu a pista, também.'),
          findsOneWidget);
      await fecharApp(tester);
    });
  });
}
