import 'package:flutter/material.dart';

import '../dominio/modelos.dart';
import '../tema/tema_baralho.dart';
import 'na_mesma_onda.dart' show juntarNomes;
import 'sala.dart';
import 'visual.dart';

/// Texto com cartas, como "Vira 7♥". Os naipes vermelhos são desenhados: como caractere,
/// o navegador troca o ♥ e o ♦ pelos emojis, mesmo com o seletor de texto.
class TextoComNaipes extends StatelessWidget {
  const TextoComNaipes(this.texto, {super.key, this.estilo, this.corDeCopas});

  final String texto;
  final TextStyle? estilo;
  final Color? corDeCopas;

  @override
  Widget build(BuildContext context) {
    final estilo = DefaultTextStyle.of(context).style.merge(this.estilo);
    final tamanho = estilo.fontSize ?? 14;
    final cor = corDeCopas ?? estilo.color;
    return Text.rich(
      TextSpan(children: [
        for (final pedaco in RegExp('♥|♦|[^♥♦]+').allMatches(texto).map((m) => m.group(0)!))
          switch (pedaco) {
            '♥' => WidgetSpan(
                alignment: PlaceholderAlignment.middle,
                child: Icon(Icons.favorite, key: const Key('naipe-copas'), size: tamanho * 0.95, color: cor),
              ),
            '♦' => WidgetSpan(
                alignment: PlaceholderAlignment.middle,
                child: Padding(
                  key: const Key('naipe-ouros'),
                  padding: EdgeInsets.symmetric(horizontal: tamanho * 0.12),
                  child: Transform.rotate(
                    angle: 0.785398,
                    child: Container(
                      width: tamanho * 0.5,
                      height: tamanho * 0.5,
                      decoration: BoxDecoration(color: cor, borderRadius: BorderRadius.circular(tamanho * 0.05)),
                    ),
                  ),
                ),
              ),
            _ => TextSpan(text: pedaco),
          },
      ]),
      style: estilo,
      textAlign: TextAlign.center,
    );
  }
}

/// 🃏 A mesa da Fodinha: quem tem quantas vidas, a vira, a vaza na mesa e, embaixo,
/// o que eu tenho que fazer agora (apostar, jogar, ver quem perdeu vida).
class MesaDaFodinha extends StatelessWidget {
  const MesaDaFodinha({super.key, required this.visao, required this.rodada, required this.acoes});

  final VisaoDaSala visao;
  final Rodada rodada;
  final AcoesDaSala acoes;

  String _nome(String? id) => id == null ? '?' : visao.jogador(id)?.nome ?? '?';

  @override
  Widget build(BuildContext context) {
    final fodinha = rodada.fodinha;
    if (fodinha == null) return const SizedBox.shrink();
    final texto = Theme.of(context).textTheme;
    return Column(
      key: const Key('mesa-fodinha'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextoComNaipes(
          'Vira ${fodinha.vira} · manilha ${fodinha.manilha}',
          estilo: texto.titleLarge?.copyWith(fontWeight: FontWeight.w800),
          corDeCopas: const Color(0xFFF87171),
        ),
        Text(
          'Mão ${fodinha.mao} · ${fodinha.cartasNaMao} ${fodinha.cartasNaMao == 1 ? 'carta, na testa' : 'cartas'}',
          textAlign: TextAlign.center,
          style: const TextStyle(color: CoresBaralho.textoSecundario),
        ),
        const SizedBox(height: EspacoBaralho.medio),
        _Placar(visao: visao, fodinha: fodinha),
        const SizedBox(height: EspacoBaralho.medio),
        if (fodinha.mesa.isNotEmpty)
          _Vaza(visao: visao, cartas: fodinha.mesa, titulo: 'Na mesa')
        else if (fodinha.ultimaVaza.isNotEmpty)
          _Vaza(
            visao: visao,
            cartas: fodinha.ultimaVaza,
            titulo: fodinha.vencedorDaUltimaVaza == null
                ? 'Melou! Ninguém levou a última vaza'
                : '${_nome(fodinha.vencedorDaUltimaVaza)} levou a última vaza',
          ),
        if (fodinha.naTestaAgora) ...[
          _Vaza(
            visao: visao,
            cartas: [
              for (final id in fodinha.ordem)
                if (fodinha.naTesta[id] case final carta?) CartaNaMesa(id, carta),
            ],
            titulo: 'Na testa da turma',
          ),
          const Text(
            '🙈 A sua está na testa: só os outros veem.',
            textAlign: TextAlign.center,
            style: TextStyle(color: CoresBaralho.textoSecundario),
          ),
          const SizedBox(height: EspacoBaralho.medio),
        ],
        ..._acao(context, fodinha),
      ],
    );
  }

  List<Widget> _acao(BuildContext context, Fodinha fodinha) {
    final minhaVez = fodinha.vez == visao.euId;
    final destaque = Theme.of(context).textTheme.titleMedium;
    switch (fodinha.fase) {
      case FaseDaFodinha.apostando:
        return [
          if (minhaVez) ...[
            Text('Sua vez: quantas vazas você faz?', textAlign: TextAlign.center, style: destaque),
            const SizedBox(height: EspacoBaralho.pequeno),
            Wrap(
              alignment: WrapAlignment.center,
              spacing: EspacoBaralho.pequeno,
              runSpacing: EspacoBaralho.pequeno,
              children: [
                for (var vazas = 0; vazas <= fodinha.cartasNaMao; vazas++)
                  OutlinedButton(
                    key: Key('aposta-$vazas'),
                    onPressed: vazas == fodinha.apostaProibida ? null : () => acoes.apostarNaFodinha(vazas),
                    child: Text('$vazas', style: const TextStyle(fontSize: 20)),
                  ),
              ],
            ),
            if (fodinha.apostaProibida case final proibida?)
              Padding(
                padding: const EdgeInsets.only(top: EspacoBaralho.pequeno),
                child: Text(
                  'Você é o pé: não pode apostar $proibida, senão a conta fecha.',
                  textAlign: TextAlign.center,
                  style: const TextStyle(color: CoresBaralho.textoApagado),
                ),
              ),
          ] else
            Text('${_nome(fodinha.vez)} está apostando…', textAlign: TextAlign.center, style: destaque),
          const SizedBox(height: EspacoBaralho.medio),
          if (!fodinha.naTestaAgora) _MinhaMao(cartas: fodinha.minhaMao),
        ];
      case FaseDaFodinha.jogando:
        return [
          Text(
            minhaVez
                ? fodinha.naTestaAgora
                    ? 'Sua vez: jogue a carta da testa'
                    : 'Sua vez: toque numa carta para jogar'
                : '${_nome(fodinha.vez)} está jogando…',
            textAlign: TextAlign.center,
            style: destaque,
          ),
          const SizedBox(height: EspacoBaralho.pequeno),
          if (fodinha.naTestaAgora && minhaVez && fodinha.cartasComigo > 0)
            FilledButton(onPressed: () => acoes.jogarNaFodinha(0), child: const Text('Jogar a carta da testa'))
          else if (!fodinha.naTestaAgora)
            _MinhaMao(cartas: fodinha.minhaMao, aoJogar: minhaVez ? acoes.jogarNaFodinha : null),
        ];
      case FaseDaFodinha.fimDaMao:
        final anfitriao = visao.jogadores.where((j) => j.anfitriao).firstOrNull;
        return [
          _FimDaMao(visao: visao, fodinha: fodinha),
          const SizedBox(height: EspacoBaralho.medio),
          if (visao.souAnfitriao)
            FilledButton(onPressed: acoes.proximaMaoDaFodinha, child: const Text('Dar as cartas'))
          else
            Text(
              'Esperando ${anfitriao?.nome ?? 'quem criou a sala'} dar as cartas',
              textAlign: TextAlign.center,
              style: const TextStyle(color: CoresBaralho.textoApagado),
            ),
        ];
      case FaseDaFodinha.fim:
        final vencedores = [for (final id in fodinha.vencedores) _nome(id)];
        return [
          _FimDaMao(visao: visao, fodinha: fodinha),
          const SizedBox(height: EspacoBaralho.base),
          Text(
            '🏆 ${juntarNomes(vencedores)} ${vencedores.length == 1 ? 'venceu' : 'venceram'} a Fodinha!',
            textAlign: TextAlign.center,
            style: Theme.of(context).textTheme.headlineSmall?.copyWith(color: CoresBaralho.ambar),
          ),
          const SizedBox(height: EspacoBaralho.medio),
          if (visao.souAnfitriao) FilledButton(onPressed: acoes.proxima, child: const Text('Nova partida')),
        ];
    }
  }
}

/// Cada um da partida: vidas, aposta e vazas feitas. Quem deu as cartas leva o 🂠; quem está na vez, a borda.
class _Placar extends StatelessWidget {
  const _Placar({required this.visao, required this.fodinha});

  final VisaoDaSala visao;
  final Fodinha fodinha;

  @override
  Widget build(BuildContext context) {
    final fora = [for (final id in fodinha.vidas.keys) if (!fodinha.ordem.contains(id)) id];
    return Column(
      children: [
        for (final id in [...fodinha.ordem, ...fora])
          if (visao.jogador(id) case final jogador?)
            Container(
              margin: const EdgeInsets.only(bottom: EspacoBaralho.mini),
              padding: const EdgeInsets.symmetric(horizontal: EspacoBaralho.medio, vertical: EspacoBaralho.mini),
              decoration: BoxDecoration(
                color: CoresBaralho.superficie,
                borderRadius: BorderRadius.circular(14),
                border: Border.all(
                  color: fodinha.vez == id ? CoresBaralho.fodinha : CoresBaralho.borda,
                  width: fodinha.vez == id ? 2 : 1,
                ),
              ),
              child: Row(children: [
                Opacity(
                  opacity: (fodinha.vidas[id] ?? 0) > 0 ? 1 : 0.4,
                  child: AvatarDoJogador(jogador: jogador, tamanho: 32),
                ),
                const SizedBox(width: EspacoBaralho.pequeno),
                Expanded(
                  child: Text(
                    '${jogador.nome}${fodinha.distribuidor == id ? ' · deu' : ''}',
                    style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w600),
                  ),
                ),
                if (fodinha.apostas[id] case final aposta?)
                  Padding(
                    padding: const EdgeInsets.only(right: EspacoBaralho.pequeno),
                    child: Text(
                      'fez ${fodinha.vazas[id] ?? 0} de $aposta',
                      style: const TextStyle(color: CoresBaralho.textoSecundario),
                    ),
                  ),
                Text(_coracoes(fodinha.vidas[id] ?? 0)),
              ]),
            ),
      ],
    );
  }

  static String _coracoes(int vidas) => vidas <= 0 ? '💀' : '❤️' * vidas;
}

/// As cartas de uma vaza (ou da testa), cada uma com o nome de quem jogou.
class _Vaza extends StatelessWidget {
  const _Vaza({required this.visao, required this.cartas, required this.titulo});

  final VisaoDaSala visao;
  final List<CartaNaMesa> cartas;
  final String titulo;

  @override
  Widget build(BuildContext context) => Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(titulo, textAlign: TextAlign.center, style: const TextStyle(color: CoresBaralho.textoSecundario)),
          const SizedBox(height: EspacoBaralho.mini),
          Wrap(
            alignment: WrapAlignment.center,
            spacing: EspacoBaralho.medio,
            runSpacing: EspacoBaralho.pequeno,
            children: [
              for (final carta in cartas)
                Column(mainAxisSize: MainAxisSize.min, children: [
                  CartaDaFodinha(carta: carta.carta),
                  const SizedBox(height: 2),
                  Text(visao.jogador(carta.jogadorId)?.nome ?? '?', style: const TextStyle(fontSize: 12)),
                ]),
            ],
          ),
          const SizedBox(height: EspacoBaralho.medio),
        ],
      );
}

/// Minhas cartas. Com [aoJogar], tocar joga a carta.
class _MinhaMao extends StatelessWidget {
  const _MinhaMao({required this.cartas, this.aoJogar});

  final List<String> cartas;
  final void Function(int carta)? aoJogar;

  @override
  Widget build(BuildContext context) => Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const Text('Sua mão', textAlign: TextAlign.center, style: TextStyle(color: CoresBaralho.textoSecundario)),
          const SizedBox(height: EspacoBaralho.mini),
          Wrap(
            alignment: WrapAlignment.center,
            spacing: EspacoBaralho.pequeno,
            runSpacing: EspacoBaralho.pequeno,
            children: [
              for (final (indice, carta) in cartas.indexed)
                GestureDetector(
                  key: Key('carta-$carta'),
                  onTap: aoJogar == null ? null : () => aoJogar!(indice),
                  child: CartaDaFodinha(carta: carta, grande: true, destacada: aoJogar != null),
                ),
            ],
          ),
        ],
      );
}

/// Uma carta de baralho de verdade: valor e naipe, vermelha em copas e ouros.
class CartaDaFodinha extends StatelessWidget {
  const CartaDaFodinha({super.key, required this.carta, this.grande = false, this.destacada = false});

  final String carta;
  final bool grande;
  final bool destacada;

  @override
  Widget build(BuildContext context) {
    final vermelha = carta.endsWith('♥') || carta.endsWith('♦');
    return Container(
      width: grande ? 62 : 48,
      height: grande ? 88 : 68,
      alignment: Alignment.center,
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(8),
        border: Border.all(color: destacada ? CoresBaralho.fodinha : const Color(0xFFD6D3D1), width: destacada ? 3 : 1),
      ),
      child: TextoComNaipes(
        carta,
        estilo: TextStyle(
          fontSize: grande ? 22 : 18,
          fontWeight: FontWeight.w800,
          color: vermelha ? const Color(0xFFDC2626) : const Color(0xFF1C1917),
        ),
      ),
    );
  }
}

/// Quem acertou a aposta e quem perdeu vida (e quanto bebe ou que prenda paga).
class _FimDaMao extends StatelessWidget {
  const _FimDaMao({required this.visao, required this.fodinha});

  final VisaoDaSala visao;
  final Fodinha fodinha;

  String _castigo(Jogador jogador, int perda) {
    final vidas = '$perda ${perda == 1 ? 'vida' : 'vidas'}';
    if (visao.configuracao.semAlcool) return 'perde $vidas e paga $perda ${perda == 1 ? 'prenda' : 'prendas'}';
    if (jogador.semAlcool) return 'perde $vidas e leva $perda ${perda == 1 ? 'ponto' : 'pontos'}';
    return 'perde $vidas e bebe $perda ${perda == 1 ? 'gole' : 'goles'}';
  }

  @override
  Widget build(BuildContext context) => Column(
        key: const Key('fim-da-mao'),
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          for (final id in fodinha.ordem)
            if (visao.jogador(id) case final jogador?) ...[
              Text(
                switch (fodinha.perdas[id]) {
                  final perda? when perda > 0 =>
                    '${jogador.nome} apostou ${fodinha.apostas[id] ?? 0} e fez ${fodinha.vazas[id] ?? 0}: '
                        '${_castigo(jogador, perda)}',
                  _ => '${jogador.nome} acertou: apostou ${fodinha.apostas[id] ?? 0} e fez ${fodinha.vazas[id] ?? 0}',
                },
                textAlign: TextAlign.center,
                style: TextStyle(
                  fontSize: 15,
                  color: (fodinha.perdas[id] ?? 0) > 0 ? CoresBaralho.coral : CoresBaralho.sucesso,
                ),
              ),
              for (final prenda in fodinha.prendas[id] ?? const <String>[])
                Text('🎟️ $prenda', textAlign: TextAlign.center, style: const TextStyle(color: CoresBaralho.ambar)),
              const SizedBox(height: EspacoBaralho.mini),
            ],
        ],
      );
}
