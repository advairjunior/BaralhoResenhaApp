import 'package:flutter/material.dart';

import '../dominio/modelos.dart';
import '../tema/tema_baralho.dart';
import 'fodinha.dart' show CartaDaFodinha, TextoComNaipes;
import 'na_mesma_onda.dart' show juntarNomes;
import 'sala.dart';

/// O grito de cada aumento: o que se pede para a mão passar a valer [valor].
String gritoDoTruco(int valor) => switch (valor) {
      3 => 'TRUCO!',
      6 => 'SEIS!',
      9 => 'NOVE!',
      _ => 'DOZE!',
    };

/// 🃏 A mesa do Truco: o placar dos times, a vira, a vaza na mesa e, embaixo, o que eu
/// tenho que fazer agora (jogar, pedir truco, responder, decidir a mão de onze).
class MesaDoTruco extends StatelessWidget {
  const MesaDoTruco({super.key, required this.visao, required this.rodada, required this.acoes});

  final VisaoDaSala visao;
  final Rodada rodada;
  final AcoesDaSala acoes;

  String _nome(String? id) => id == null ? '?' : visao.jogador(id)?.nome ?? '?';

  String _time(Truco truco, int time) => juntarNomes([for (final id in truco.times[time]) _nome(id)]);

  @override
  Widget build(BuildContext context) {
    final truco = rodada.truco;
    if (truco == null) return const SizedBox.shrink();
    final texto = Theme.of(context).textTheme;
    final joga = truco.ordem.contains(visao.euId);
    return Column(
      key: const Key('mesa-truco'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          '${_time(truco, 0)} ${truco.pontos[0]} × ${truco.pontos[1]} ${_time(truco, 1)}',
          textAlign: TextAlign.center,
          style: texto.titleLarge?.copyWith(fontWeight: FontWeight.w800),
        ),
        const SizedBox(height: EspacoBaralho.mini),
        TextoComNaipes(
          'Vira ${truco.vira} · manilha ${truco.manilha} · vale ${truco.valor}',
          estilo: const TextStyle(fontSize: 16, color: CoresBaralho.textoSecundario),
          corDeCopas: const Color(0xFFF87171),
        ),
        Text(
          'Deu as cartas: ${_nome(truco.distribuidor)}',
          textAlign: TextAlign.center,
          style: const TextStyle(fontSize: 13, color: CoresBaralho.textoApagado),
        ),
        if (truco.maoDeFerro)
          const Padding(
            padding: EdgeInsets.only(top: EspacoBaralho.pequeno),
            child: Text(
              '🙈 Mão de ferro: 11 a 11, todo mundo joga no escuro e sem truco.',
              textAlign: TextAlign.center,
              style: TextStyle(color: CoresBaralho.ambar),
            ),
          ),
        const SizedBox(height: EspacoBaralho.medio),
        _Vazas(truco: truco, nomeDoTime: (t) => _time(truco, t)),
        if (truco.mesa.isNotEmpty) _Cartas(visao: visao, cartas: truco.mesa, titulo: 'Na mesa'),
        if (!joga)
          const Text(
            'Você está de fora desta partida: entra na próxima. Pode torcer!',
            textAlign: TextAlign.center,
            style: TextStyle(color: CoresBaralho.textoSecundario),
          ),
        ..._acao(context, truco, joga),
      ],
    );
  }

  List<Widget> _acao(BuildContext context, Truco truco, bool joga) {
    final destaque = Theme.of(context).textTheme.titleMedium;
    final meuTime = truco.timeDe(visao.euId);
    switch (truco.fase) {
      case FaseDoTruco.maoDeOnze:
        final time = truco.timeNaMaoDeOnze ?? 0;
        return [
          Text(
            'Mão de onze: ${_time(truco, time)} ${truco.times[time].length == 1 ? 'decide' : 'decidem'} se joga (vale 3) '
            'ou corre (o outro time leva 1).',
            textAlign: TextAlign.center,
            style: destaque,
          ),
          const SizedBox(height: EspacoBaralho.medio),
          if (joga) _MinhaMao(cartas: truco.minhaMao),
          if (truco.maoDoParceiro.isNotEmpty) ...[
            const SizedBox(height: EspacoBaralho.pequeno),
            _MinhaMao(cartas: truco.maoDoParceiro, titulo: 'Mão do parceiro'),
          ],
          if (meuTime == time) ...[
            const SizedBox(height: EspacoBaralho.medio),
            Row(children: [
              Expanded(
                child: OutlinedButton(
                  key: const Key('correr-onze'),
                  onPressed: () => acoes.decidirMaoDeOnze(jogar: false),
                  child: const Text('Correr'),
                ),
              ),
              const SizedBox(width: EspacoBaralho.pequeno),
              Expanded(
                child: FilledButton(
                  key: const Key('jogar-onze'),
                  onPressed: () => acoes.decidirMaoDeOnze(jogar: true),
                  child: const Text('Jogar'),
                ),
              ),
            ]),
          ],
        ];
      case FaseDoTruco.jogando:
        final pedido = truco.pedido;
        final minhaVez = truco.vez == visao.euId;
        return [
          if (pedido != null) ...[
            Text(
              '${_nome(pedido.por)} pediu ${gritoDoTruco(pedido.valor)}',
              textAlign: TextAlign.center,
              style: Theme.of(context).textTheme.headlineSmall?.copyWith(color: CoresBaralho.truco),
            ),
            const SizedBox(height: EspacoBaralho.pequeno),
            if (truco.possoResponder)
              Wrap(
                alignment: WrapAlignment.center,
                spacing: EspacoBaralho.pequeno,
                runSpacing: EspacoBaralho.pequeno,
                children: [
                  OutlinedButton(
                    key: const Key('correr'),
                    onPressed: () => acoes.responderAoTruco('Correr'),
                    child: const Text('Correr'),
                  ),
                  FilledButton(
                    key: const Key('aceitar'),
                    onPressed: () => acoes.responderAoTruco('Aceitar'),
                    child: const Text('Aceitar'),
                  ),
                  if (pedido.valor < 12)
                    FilledButton(
                      key: const Key('aumentar'),
                      style: FilledButton.styleFrom(backgroundColor: CoresBaralho.truco),
                      onPressed: () => acoes.responderAoTruco('Aumentar'),
                      child: Text(gritoDoTruco(pedido.valor + 3)),
                    ),
                ],
              )
            else
              Text(
                'Esperando ${_time(truco, 1 - pedido.time)} responderem',
                textAlign: TextAlign.center,
                style: const TextStyle(color: CoresBaralho.textoApagado),
              ),
            const SizedBox(height: EspacoBaralho.medio),
          ] else
            Text(
              minhaVez ? 'Sua vez: toque numa carta para jogar' : '${_nome(truco.vez)} está jogando…',
              textAlign: TextAlign.center,
              style: destaque,
            ),
          const SizedBox(height: EspacoBaralho.pequeno),
          if (joga && truco.maoDeFerro)
            _NoEscuro(cartas: truco.cartasComigo, aoJogar: minhaVez && pedido == null ? acoes.jogarNoTruco : null)
          else if (joga)
            _MinhaMao(cartas: truco.minhaMao, aoJogar: minhaVez && pedido == null ? acoes.jogarNoTruco : null),
          if (truco.possoPedir) ...[
            const SizedBox(height: EspacoBaralho.medio),
            FilledButton(
              key: const Key('pedir-truco'),
              style: FilledButton.styleFrom(backgroundColor: CoresBaralho.truco, minimumSize: const Size(0, 56)),
              onPressed: acoes.pedirTruco,
              child: Text(
                gritoDoTruco(truco.valor == 1 ? 3 : truco.valor + 3),
                style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w900),
              ),
            ),
          ],
        ];
      case FaseDoTruco.fimDaMao:
        final anfitriao = visao.jogadores.where((j) => j.anfitriao).firstOrNull;
        return [
          _FimDaMao(visao: visao, truco: truco, nomeDoTime: (t) => _time(truco, t)),
          const SizedBox(height: EspacoBaralho.medio),
          if (visao.souAnfitriao)
            FilledButton(onPressed: acoes.proximaMaoDoTruco, child: const Text('Dar as cartas'))
          else
            Text(
              'Esperando ${anfitriao?.nome ?? 'quem criou a sala'} dar as cartas',
              textAlign: TextAlign.center,
              style: const TextStyle(color: CoresBaralho.textoApagado),
            ),
        ];
      case FaseDoTruco.fim:
        final vencedores = [for (final id in truco.vencedores) _nome(id)];
        return [
          if (truco.venceuAMao != null) _FimDaMao(visao: visao, truco: truco, nomeDoTime: (t) => _time(truco, t)),
          const SizedBox(height: EspacoBaralho.base),
          Text(
            vencedores.isEmpty
                ? 'A partida acabou sem vencedor.'
                : '🏆 ${juntarNomes(vencedores)} ${vencedores.length == 1 ? 'venceu' : 'venceram'} o Truco!',
            textAlign: TextAlign.center,
            style: Theme.of(context).textTheme.headlineSmall?.copyWith(color: CoresBaralho.ambar),
          ),
          for (final MapEntry(:key, :value) in truco.prendas.entries)
            for (final prenda in value)
              Text('🎟️ ${_nome(key)}: $prenda', textAlign: TextAlign.center, style: const TextStyle(color: CoresBaralho.ambar)),
          const SizedBox(height: EspacoBaralho.medio),
          if (visao.souAnfitriao) FilledButton(onPressed: acoes.proxima, child: const Text('Nova partida')),
        ];
    }
  }
}

/// As vazas da mão: ✅ de quem levou, 🤝 quando empatou.
class _Vazas extends StatelessWidget {
  const _Vazas({required this.truco, required this.nomeDoTime});

  final Truco truco;
  final String Function(int time) nomeDoTime;

  @override
  Widget build(BuildContext context) {
    if (truco.vazas.isEmpty) return const SizedBox.shrink();
    return Padding(
      padding: const EdgeInsets.only(bottom: EspacoBaralho.medio),
      child: Column(children: [
        for (final (indice, vaza) in truco.vazas.indexed)
          Text(
            '${indice + 1}ª vaza: ${vaza.time == null ? '🤝 empatou' : '✅ ${nomeDoTime(vaza.time!)}'}',
            style: const TextStyle(color: CoresBaralho.textoSecundario),
          ),
      ]),
    );
  }
}

class _Cartas extends StatelessWidget {
  const _Cartas({required this.visao, required this.cartas, required this.titulo});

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

class _MinhaMao extends StatelessWidget {
  const _MinhaMao({required this.cartas, this.aoJogar, this.titulo = 'Sua mão'});

  final List<String> cartas;
  final void Function(int carta)? aoJogar;
  final String titulo;

  @override
  Widget build(BuildContext context) => Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(titulo, textAlign: TextAlign.center, style: const TextStyle(color: CoresBaralho.textoSecundario)),
          const SizedBox(height: EspacoBaralho.mini),
          Wrap(
            alignment: WrapAlignment.center,
            spacing: EspacoBaralho.pequeno,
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

/// Mão de ferro: as cartas viradas para baixo; tocar joga sem saber qual é.
class _NoEscuro extends StatelessWidget {
  const _NoEscuro({required this.cartas, this.aoJogar});

  final int cartas;
  final void Function(int carta)? aoJogar;

  @override
  Widget build(BuildContext context) => Wrap(
        alignment: WrapAlignment.center,
        spacing: EspacoBaralho.pequeno,
        children: [
          for (var indice = 0; indice < cartas; indice++)
            GestureDetector(
              key: Key('carta-escura-$indice'),
              onTap: aoJogar == null ? null : () => aoJogar!(indice),
              child: Container(
                width: 62,
                height: 88,
                alignment: Alignment.center,
                decoration: BoxDecoration(
                  color: const Color(0xFF86198F),
                  borderRadius: BorderRadius.circular(8),
                  border: Border.all(color: aoJogar != null ? CoresBaralho.truco : Colors.white24, width: 3),
                ),
                child: const Text('?', style: TextStyle(fontSize: 28, fontWeight: FontWeight.w900, color: Colors.white)),
              ),
            ),
        ],
      );
}

/// Quem levou a mão e quanto, e quem bebe.
class _FimDaMao extends StatelessWidget {
  const _FimDaMao({required this.visao, required this.truco, required this.nomeDoTime});

  final VisaoDaSala visao;
  final Truco truco;
  final String Function(int time) nomeDoTime;

  @override
  Widget build(BuildContext context) {
    final venceu = truco.venceuAMao;
    final perderam = juntarNomes([for (final id in truco.perderamAMao) visao.jogador(id)?.nome ?? '?']);
    final goles = truco.pontosDaMao >= 3 ? 2 : 1;
    final varios = truco.perderamAMao.length > 1;
    return Column(
      key: const Key('fim-da-mao-truco'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          venceu == null
              ? '🤝 Empatou tudo: ninguém leva a mão.'
              : truco.correu
                  ? '🏃 Correram! ${nomeDoTime(venceu)} ${truco.times[venceu].length == 1 ? 'leva' : 'levam'}: +${truco.pontosDaMao}'
                  : '${nomeDoTime(venceu)} ${truco.times[venceu].length == 1 ? 'levou' : 'levaram'} a mão: +${truco.pontosDaMao}',
          textAlign: TextAlign.center,
          style: Theme.of(context).textTheme.titleMedium?.copyWith(color: CoresBaralho.sucesso),
        ),
        if (truco.perderamAMao.isNotEmpty)
          Text(
            visao.configuracao.semAlcool
                ? '$perderam ${varios ? 'levam' : 'leva'} $goles ${goles == 1 ? 'ponto' : 'pontos'}'
                : '$perderam ${varios ? 'bebem' : 'bebe'} $goles ${goles == 1 ? 'gole' : 'goles'}',
            textAlign: TextAlign.center,
            style: const TextStyle(fontSize: 16, color: CoresBaralho.coral),
          ),
      ],
    );
  }
}
