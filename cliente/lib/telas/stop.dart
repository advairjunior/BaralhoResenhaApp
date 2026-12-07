import 'dart:async';

import 'package:flutter/material.dart';

import '../dominio/modelos.dart';
import '../tema/tema_baralho.dart';
import 'na_mesma_onda.dart' show juntarNomes;
import 'sala.dart';

/// Primeira letra sem acento e minúscula: "Ámbar" começa com "a".
String _inicial(String texto) {
  final limpo = texto.trim().toLowerCase();
  if (limpo.isEmpty) return '';
  const acentos = {
    'á': 'a', 'à': 'a', 'â': 'a', 'ã': 'a', 'ä': 'a', 'é': 'e', 'è': 'e', 'ê': 'e', 'ë': 'e', 'í': 'i', 'ì': 'i', //
    'î': 'i', 'ï': 'i', 'ó': 'o', 'ò': 'o', 'ô': 'o', 'õ': 'o', 'ö': 'o', 'ú': 'u', 'ù': 'u', 'û': 'u', 'ü': 'u',
    'ç': 'c',
  };
  final primeira = limpo[0];
  return acentos[primeira] ?? primeira;
}

/// ✋ A mesa do Stop: a letra, os campos de cada categoria e, depois do grito e do
/// tempo, a conferência com o "não vale".
class MesaDoStop extends StatefulWidget {
  const MesaDoStop({super.key, required this.visao, required this.rodada, required this.acoes});

  final VisaoDaSala visao;
  final Rodada rodada;
  final AcoesDaSala acoes;

  @override
  State<MesaDoStop> createState() => _MesaDoStopState();
}

class _MesaDoStopState extends State<MesaDoStop> {
  final _campos = <TextEditingController>[];
  int? _rodadaDosCampos;
  Timer? _rascunho;
  Timer? _relogio;

  /// Quanto falta depois do grito, contado pelos tiques deste celular.
  int? _restamMs;
  double? _restamRecebidos;
  bool _pediuConferencia = false;

  Stop get _stop => widget.rodada.stop!;

  @override
  void initState() {
    super.initState();
    _acompanhar();
  }

  @override
  void didUpdateWidget(MesaDoStop antigo) {
    super.didUpdateWidget(antigo);
    _acompanhar();
  }

  /// Campos novos a cada carta; o relógio do grito segue o que o servidor manda.
  void _acompanhar() {
    if (widget.rodada.stop == null) return;
    if (_rodadaDosCampos != widget.rodada.numero) {
      _rodadaDosCampos = widget.rodada.numero;
      for (final campo in _campos) {
        campo.dispose();
      }
      _campos
        ..clear()
        ..addAll([
          for (var i = 0; i < _stop.categorias.length; i++)
            TextEditingController(text: i < _stop.minhasRespostas.length ? _stop.minhasRespostas[i] : ''),
        ]);
      _restamMs = null;
      _restamRecebidos = null;
      _pediuConferencia = false;
    }
    final restam = _stop.restamSegundos;
    if (restam != null && restam != _restamRecebidos) {
      _restamRecebidos = restam;
      _restamMs = (restam * 1000).round();
      _relogio ??= Timer.periodic(const Duration(milliseconds: _tiqueMs), (_) => _tique());
    }
  }

  void _tique() {
    if (!mounted) return;
    if (_restamMs == null || _stop.fase != FaseDoStop.escrevendo || widget.rodada.revelacao != null) {
      _relogio?.cancel();
      _relogio = null;
      return;
    }
    setState(() => _restamMs = _restamMs! - _tiqueMs);
    if (!_pediuConferencia && _tempoAcabou) {
      _pediuConferencia = true;
      _entregarEConferir();
    }
  }

  Future<void> _entregarEConferir() async {
    _rascunho?.cancel();
    try {
      await widget.acoes.escreverNoStop(_respostas);
    } finally {
      await widget.acoes.conferirStop();
    }
  }

  List<String> get _respostas => [for (final campo in _campos) campo.text.trim()];

  bool get _tempoAcabou => _restamMs != null && _restamMs! <= 0;

  static const _tiqueMs = 250;

  void _mudou(String _) {
    setState(() {});
    _rascunho?.cancel();
    _rascunho = Timer(const Duration(milliseconds: 700), () => widget.acoes.escreverNoStop(_respostas));
  }

  bool get _podeGritar =>
      _campos.isNotEmpty && _respostas.every((r) => r.isNotEmpty && _inicial(r) == _stop.letra.toLowerCase());

  @override
  void dispose() {
    _rascunho?.cancel();
    _relogio?.cancel();
    for (final campo in _campos) {
      campo.dispose();
    }
    super.dispose();
  }

  String _nome(String? id) => id == null ? '?' : widget.visao.jogador(id)?.nome ?? '?';

  @override
  Widget build(BuildContext context) {
    final stop = widget.rodada.stop;
    if (stop == null) return const SizedBox.shrink();
    return Column(
      key: const Key('mesa-stop'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const Text('A letra é', textAlign: TextAlign.center, style: TextStyle(color: CoresBaralho.textoSecundario)),
        Text(
          stop.letra,
          textAlign: TextAlign.center,
          style: const TextStyle(fontSize: 64, fontWeight: FontWeight.w900, color: CoresBaralho.stop, height: 1.1),
        ),
        const SizedBox(height: EspacoBaralho.medio),
        if (widget.rodada.revelacao case final revelacao?)
          _Conferencia(visao: widget.visao, stop: stop, acoes: widget.acoes, revelacao: revelacao)
        else if (stop.fase == FaseDoStop.conferindo)
          _Conferencia(visao: widget.visao, stop: stop, acoes: widget.acoes)
        else
          ..._escrevendo(context, stop),
      ],
    );
  }

  List<Widget> _escrevendo(BuildContext context, Stop stop) {
    final gritou = stop.gritouStop;
    final restam = _restamMs == null ? null : (_restamMs!.clamp(0, 1 << 30) / 1000).ceil();
    final outros = [for (final id in stop.escrevendo) if (id != widget.visao.euId) _nome(id)];
    return [
      if (gritou != null)
        Container(
          padding: const EdgeInsets.all(EspacoBaralho.medio),
          margin: const EdgeInsets.only(bottom: EspacoBaralho.medio),
          decoration: BoxDecoration(
            color: CoresBaralho.stop.withValues(alpha: 0.15),
            borderRadius: BorderRadius.circular(14),
            border: Border.all(color: CoresBaralho.stop),
          ),
          child: Text(
            gritou == widget.visao.euId
                ? '✋ Você gritou STOP! A turma tem ${restam ?? 0} s para fechar a palavra.'
                : '✋ ${_nome(gritou)} gritou STOP! ${_tempoAcabou ? 'Acabou o tempo.' : 'Termine a palavra: ${restam ?? 0} s'}',
            textAlign: TextAlign.center,
            style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700),
          ),
        ),
      for (final (indice, categoria) in stop.categorias.indexed)
        Padding(
          padding: const EdgeInsets.only(bottom: EspacoBaralho.pequeno),
          child: TextField(
            key: Key('stop-campo-$indice'),
            controller: indice < _campos.length ? _campos[indice] : null,
            enabled: !_tempoAcabou,
            maxLength: 30,
            textCapitalization: TextCapitalization.sentences,
            onChanged: _mudou,
            decoration: InputDecoration(labelText: categoria, counterText: ''),
          ),
        ),
      const SizedBox(height: EspacoBaralho.pequeno),
      if (gritou == null)
        FilledButton(
          key: const Key('gritar-stop'),
          style: FilledButton.styleFrom(backgroundColor: CoresBaralho.stop, minimumSize: const Size(0, 56)),
          onPressed: _podeGritar
              ? () {
                  _rascunho?.cancel();
                  widget.acoes.escreverNoStop(_respostas, gritar: true);
                }
              : null,
          child: const Text('✋ STOP!', style: TextStyle(fontSize: 20, fontWeight: FontWeight.w900)),
        ),
      if (gritou == null)
        Padding(
          padding: const EdgeInsets.only(top: EspacoBaralho.pequeno),
          child: Text(
            _podeGritar
                ? 'Tudo preenchido: grita!'
                : 'Preencha tudo com a letra ${stop.letra} para gritar Stop.',
            textAlign: TextAlign.center,
            style: const TextStyle(color: CoresBaralho.textoApagado),
          ),
        ),
      if (outros.isNotEmpty)
        Padding(
          padding: const EdgeInsets.only(top: EspacoBaralho.pequeno),
          child: Text(
            '✍️ Escrevendo: ${juntarNomes(outros)}',
            textAlign: TextAlign.center,
            style: const TextStyle(color: CoresBaralho.textoSecundario),
          ),
        ),
    ];
  }
}

/// As respostas de todo mundo, categoria por categoria, com os pontos e o "não vale".
class _Conferencia extends StatelessWidget {
  const _Conferencia({required this.visao, required this.stop, required this.acoes, this.revelacao});

  final VisaoDaSala visao;
  final Stop stop;
  final AcoesDaSala acoes;

  /// Depois de fechada a conta: sem "não vale", com quem leva.
  final Revelacao? revelacao;

  String _nome(String id) => visao.jogador(id)?.nome ?? '?';

  String _selo(RespostaDoStop resposta) {
    if (resposta.texto.isEmpty) return 'em branco · 0';
    if (resposta.foraDaLetra) return 'fora da letra · 0';
    if (resposta.anulada) return 'não vale · 0';
    if (resposta.repetida) return 'repetida · +5';
    return '+${resposta.pontos}';
  }

  @override
  Widget build(BuildContext context) {
    final fechada = revelacao != null;
    final ranking = [...stop.respostas]..sort((a, b) => b.pontos.compareTo(a.pontos));
    final anfitriao = visao.jogadores.where((j) => j.anfitriao).firstOrNull;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (revelacao case final revelacao?) ...[
          if (revelacao.escolhidos.isNotEmpty)
            Text(
              '🏆 ${juntarNomes([for (final id in revelacao.escolhidos) _nome(id)])} '
              'fez mais pontos e ganhou uma carta na manga',
              textAlign: TextAlign.center,
              style: Theme.of(context).textTheme.titleMedium?.copyWith(color: CoresBaralho.ambar),
            ),
          if (revelacao.perderam.isNotEmpty)
            Text(
              '${juntarNomes([for (final id in revelacao.perderam) _nome(id)])} fez menos pontos: leva 1 ponto',
              textAlign: TextAlign.center,
              style: const TextStyle(fontSize: 16, color: CoresBaralho.coral),
            ),
          if (revelacao.escolhidos.isEmpty && revelacao.perderam.isEmpty)
            const Text('Empate geral: ninguém leva.', textAlign: TextAlign.center),
          const SizedBox(height: EspacoBaralho.medio),
        ],
        Text(
          [for (final r in ranking) '${_nome(r.jogadorId)} ${r.pontos}'].join(' · '),
          textAlign: TextAlign.center,
          style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700),
        ),
        if (!fechada)
          const Padding(
            padding: EdgeInsets.only(top: EspacoBaralho.mini),
            child: Text(
              'Alguma não vale? Toque em "não vale": se a maioria concordar, ela zera.',
              textAlign: TextAlign.center,
              style: TextStyle(color: CoresBaralho.textoApagado),
            ),
          ),
        const SizedBox(height: EspacoBaralho.medio),
        for (final (indice, categoria) in stop.categorias.indexed) ...[
          Text(categoria, style: Theme.of(context).textTheme.titleSmall?.copyWith(color: CoresBaralho.stop)),
          const SizedBox(height: EspacoBaralho.mini),
          for (final dele in stop.respostas)
            if (indice < dele.respostas.length)
              _Linha(
                nome: _nome(dele.jogadorId),
                resposta: dele.respostas[indice],
                selo: _selo(dele.respostas[indice]),
                botao: fechada ||
                        dele.jogadorId == visao.euId ||
                        dele.respostas[indice].texto.isEmpty ||
                        dele.respostas[indice].foraDaLetra
                    ? null
                    : TextButton(
                        key: Key('nao-vale-${dele.jogadorId}-$indice'),
                        onPressed: () => acoes.naoValeNoStop(dele.jogadorId, indice),
                        child: Text(
                          dele.respostas[indice].contestaram.contains(visao.euId) ? '↩︎ vale sim' : '👎 não vale',
                        ),
                      ),
              ),
          const SizedBox(height: EspacoBaralho.medio),
        ],
        if (!fechada)
          if (visao.souAnfitriao)
            FilledButton(
              key: const Key('fechar-stop'),
              onPressed: acoes.fecharStop,
              child: const Text('Fechar a conta'),
            )
          else
            Text(
              'Esperando ${anfitriao?.nome ?? 'quem criou a sala'} fechar a conta',
              textAlign: TextAlign.center,
              style: const TextStyle(color: CoresBaralho.textoApagado),
            ),
      ],
    );
  }
}

class _Linha extends StatelessWidget {
  const _Linha({required this.nome, required this.resposta, required this.selo, this.botao});

  final String nome;
  final RespostaDoStop resposta;
  final String selo;
  final Widget? botao;

  @override
  Widget build(BuildContext context) {
    final vale = resposta.pontos > 0;
    return Container(
      margin: const EdgeInsets.only(bottom: EspacoBaralho.mini),
      padding: const EdgeInsets.symmetric(horizontal: EspacoBaralho.medio, vertical: EspacoBaralho.mini),
      decoration: BoxDecoration(
        color: CoresBaralho.superficie,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: CoresBaralho.borda),
      ),
      child: Row(children: [
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(nome, style: const TextStyle(fontSize: 12, color: CoresBaralho.textoSecundario)),
            Text(
              resposta.texto.isEmpty ? '—' : resposta.texto,
              style: TextStyle(
                fontSize: 16,
                fontWeight: FontWeight.w600,
                decoration: vale ? null : TextDecoration.lineThrough,
              ),
            ),
            if (resposta.contestaram.isNotEmpty && !resposta.anulada)
              Text(
                '👎 ${resposta.contestaram.length}',
                style: const TextStyle(fontSize: 12, color: CoresBaralho.textoApagado),
              ),
          ]),
        ),
        Text(selo, style: TextStyle(color: vale ? CoresBaralho.sucesso : CoresBaralho.textoApagado)),
        ?botao,
      ]),
    );
  }
}
