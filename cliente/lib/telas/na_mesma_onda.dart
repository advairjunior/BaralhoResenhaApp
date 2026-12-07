import 'package:flutter/material.dart';

import '../dominio/modelos.dart';
import '../tema/tema_baralho.dart';
import 'bebida.dart';
import 'sala.dart';
import 'visual.dart';

/// Até essa distância do alvo, o palpite pegou a onda (igual ao servidor).
const larguraDaOnda = 20;

/// Até essa distância, foi na mosca.
const naMoscaDaOnda = 3;

/// "Ana", "Ana e Bia", "Ana, Bia e Caio".
String juntarNomes(List<String> nomes) =>
    nomes.length <= 1 ? nomes.join() : '${nomes.sublist(0, nomes.length - 1).join(', ')} e ${nomes.last}';

/// A régua entre os dois lados. Com [alvo], mostra a faixa da onda; com [marcas], onde cada um cravou.
class ReguaDaOnda extends StatelessWidget {
  const ReguaDaOnda({super.key, required this.lados, this.alvo, this.marcas = const []});

  final List<String> lados;
  final int? alvo;
  final List<(Jogador, int)> marcas;

  @override
  Widget build(BuildContext context) {
    final alvo = this.alvo;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SizedBox(
          height: marcas.isEmpty ? 40 : 74,
          child: LayoutBuilder(builder: (context, medidas) {
            final largura = medidas.maxWidth;
            double x(num valor) => largura * valor.clamp(0, 100) / 100;
            return Stack(clipBehavior: Clip.none, children: [
              Positioned(
                left: 0,
                right: 0,
                top: 0,
                height: 40,
                child: DecoratedBox(
                  decoration: BoxDecoration(
                    borderRadius: BorderRadius.circular(20),
                    border: Border.all(color: CoresBaralho.borda),
                    gradient: const LinearGradient(colors: [Color(0xFF2A201B), Color(0xFF1F3B33)]),
                  ),
                ),
              ),
              if (alvo != null) ...[
                Positioned(
                  left: x(alvo - larguraDaOnda),
                  width: x(alvo + larguraDaOnda) - x(alvo - larguraDaOnda),
                  top: 0,
                  height: 40,
                  child: DecoratedBox(
                    decoration: BoxDecoration(
                      color: CoresBaralho.onda.withValues(alpha: 0.35),
                      borderRadius: BorderRadius.circular(8),
                    ),
                  ),
                ),
                Positioned(
                  left: x(alvo) - 2,
                  width: 4,
                  top: -4,
                  height: 48,
                  child: const DecoratedBox(decoration: BoxDecoration(color: CoresBaralho.onda)),
                ),
              ],
              for (final (jogador, valor) in marcas)
                Positioned(
                  left: x(valor) - 14,
                  top: 44,
                  child: AvatarDoJogador(jogador: jogador, tamanho: 28),
                ),
            ]);
          }),
        ),
        const SizedBox(height: EspacoBaralho.mini),
        Row(children: [
          Expanded(child: Text(lados.isNotEmpty ? lados.first : '', style: const TextStyle(fontWeight: FontWeight.w600))),
          Expanded(
            child: Text(
              lados.length > 1 ? lados[1] : '',
              textAlign: TextAlign.right,
              style: const TextStyle(fontWeight: FontWeight.w600),
            ),
          ),
        ]),
      ],
    );
  }
}

/// Quem dá a pista vê onde está o alvo. A turma não vê nada disso até a revelação.
class PistaDaOnda extends StatelessWidget {
  const PistaDaOnda({super.key, required this.rodada});

  final Rodada rodada;

  @override
  Widget build(BuildContext context) {
    final alvo = rodada.meuAlvo;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        ReguaDaOnda(key: const Key('regua-alvo'), lados: rodada.opcoes, alvo: alvo),
        if (alvo != null) ...[
          const SizedBox(height: EspacoBaralho.pequeno),
          const Text('Alvo', textAlign: TextAlign.center, style: TextStyle(color: CoresBaralho.textoSecundario)),
          Text(
            '$alvo',
            textAlign: TextAlign.center,
            style: const TextStyle(fontSize: 36, fontWeight: FontWeight.w800, color: CoresBaralho.onda),
          ),
        ],
        const SizedBox(height: EspacoBaralho.pequeno),
        const Text(
          'Diga uma coisa que caia aí na régua: um nome, uma comida, um lugar… '
          'Não vale dizer número nem o nome dos lados.',
          textAlign: TextAlign.center,
          style: TextStyle(color: CoresBaralho.textoApagado),
        ),
      ],
    );
  }
}

/// A turma arrasta o ponteiro entre os dois lados e crava em segredo.
class PalpitarNaOnda extends StatefulWidget {
  const PalpitarNaOnda({super.key, required this.rodada, required this.acoes});

  final Rodada rodada;
  final AcoesDaSala acoes;

  @override
  State<PalpitarNaOnda> createState() => _PalpitarNaOndaState();
}

class _PalpitarNaOndaState extends State<PalpitarNaOnda> {
  late double _ponteiro = double.tryParse(widget.rodada.minhaResposta ?? '') ?? 50;

  @override
  Widget build(BuildContext context) {
    final guardado = int.tryParse(widget.rodada.minhaResposta ?? '');
    final lados = widget.rodada.opcoes;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (guardado != null) ...[
          Text(
            'Seu palpite: $guardado',
            textAlign: TextAlign.center,
            style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w700, color: CoresBaralho.onda),
          ),
          const SizedBox(height: EspacoBaralho.pequeno),
        ],
        SliderTheme(
          data: SliderTheme.of(context).copyWith(
            trackHeight: 14,
            activeTrackColor: CoresBaralho.onda,
            inactiveTrackColor: CoresBaralho.superficieElevada,
            thumbColor: CoresBaralho.texto,
            thumbShape: const RoundSliderThumbShape(enabledThumbRadius: 16),
          ),
          child: Slider(
            key: const Key('palpite-onda'),
            value: _ponteiro,
            max: 100,
            divisions: 100,
            onChanged: (valor) => setState(() => _ponteiro = valor),
          ),
        ),
        Row(children: [
          Expanded(child: Text(lados.isNotEmpty ? lados.first : '', style: const TextStyle(fontWeight: FontWeight.w600))),
          Expanded(
            child: Text(
              lados.length > 1 ? lados[1] : '',
              textAlign: TextAlign.right,
              style: const TextStyle(fontWeight: FontWeight.w600),
            ),
          ),
        ]),
        const SizedBox(height: EspacoBaralho.medio),
        FilledButton(
          onPressed: () => widget.acoes.responder(_ponteiro.round().toString()),
          child: Text(guardado == null ? 'Cravar' : 'Trocar'),
        ),
      ],
    );
  }
}

/// O alvo aparece, cada um vê onde cravou e quem ficou longe da onda.
class RevelacaoDaOnda extends StatelessWidget {
  const RevelacaoDaOnda({super.key, required this.visao, required this.rodada, required this.revelacao});

  final VisaoDaSala visao;
  final Rodada rodada;
  final Revelacao revelacao;

  String _nomes(Iterable<String> ids) => juntarNomes([for (final id in ids) visao.jogador(id)?.nome ?? '?']);

  String get _resumo {
    final daVez = rodada.alvo;
    final longe = revelacao.perderam.where((id) => id != daVez).toList();
    final leva = longe.length == 1 ? 'leva' : 'levam';
    if (daVez != null && revelacao.perderam.contains(daVez)) {
      return 'Ninguém pegou a onda: ${_nomes(longe)} $leva 1 ponto, e ${_nomes([daVez])}, que deu a pista, também.';
    }
    if (longe.isEmpty) return 'Todo mundo pegou a onda: ninguém leva ponto.';
    return 'Longe da onda: ${_nomes(longe)} $leva 1 ponto';
  }

  @override
  Widget build(BuildContext context) {
    final alvo = revelacao.respostaCerta?.round();
    final naMosca = [
      for (final chute in revelacao.chutes)
        if (alvo != null && (chute.valor - alvo).abs() <= naMoscaDaOnda) chute.jogadorId,
    ];
    final ganharam = naMosca.where(rodada.ganharam.contains).toList();
    return Column(
      key: const Key('revelacao-onda'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const Text('O alvo estava em', textAlign: TextAlign.center, style: TextStyle(color: CoresBaralho.textoSecundario)),
        if (alvo != null)
          Text(
            '$alvo',
            textAlign: TextAlign.center,
            style: const TextStyle(fontSize: 44, fontWeight: FontWeight.w800, color: CoresBaralho.onda),
          ),
        const SizedBox(height: EspacoBaralho.pequeno),
        ReguaDaOnda(
          lados: rodada.opcoes,
          alvo: alvo,
          marcas: [
            for (final chute in revelacao.chutes)
              if (visao.jogador(chute.jogadorId) case final jogador?) (jogador, chute.valor.round()),
          ],
        ),
        if (naMosca.isNotEmpty)
          Padding(
            padding: const EdgeInsets.only(top: EspacoBaralho.medio),
            child: Text(
              ganharam.isNotEmpty
                  ? '🎯 Na mosca! ${_nomes(ganharam)} ${ganharam.length == 1 ? 'ganhou' : 'ganharam'} uma carta na manga.'
                  : '🎯 Na mosca, ${_nomes(naMosca)}!',
              textAlign: TextAlign.center,
              style: Theme.of(context).textTheme.titleMedium,
            ),
          ),
        const SizedBox(height: EspacoBaralho.base),
        for (final chute in revelacao.chutes)
          Container(
            margin: const EdgeInsets.only(bottom: EspacoBaralho.pequeno),
            padding: const EdgeInsets.symmetric(horizontal: EspacoBaralho.medio, vertical: EspacoBaralho.pequeno),
            decoration: BoxDecoration(
              color: CoresBaralho.superficie,
              borderRadius: BorderRadius.circular(14),
              border: Border.all(
                color: revelacao.perderam.contains(chute.jogadorId)
                    ? CoresBaralho.coral
                    : naMosca.contains(chute.jogadorId)
                        ? CoresBaralho.sucesso
                        : CoresBaralho.borda,
                width: revelacao.perderam.contains(chute.jogadorId) || naMosca.contains(chute.jogadorId) ? 2 : 1,
              ),
            ),
            child: Row(children: [
              if (visao.jogador(chute.jogadorId) case final jogador?) AvatarDoJogador(jogador: jogador, tamanho: 36),
              const SizedBox(width: EspacoBaralho.medio),
              Expanded(child: Text(visao.jogador(chute.jogadorId)?.nome ?? '?', style: const TextStyle(fontSize: 16))),
              Text('${chute.valor.round()}', style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
            ]),
          ),
        const SizedBox(height: EspacoBaralho.base),
        Text(paraASala(visao, _resumo), textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
      ],
    );
  }
}
