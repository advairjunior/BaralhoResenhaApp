import 'package:flutter/material.dart';

import '../dominio/modelos.dart';
import '../tema/tema_baralho.dart';
import 'bebida.dart';
import 'noites_prontas.dart';
import 'visual.dart';

/// Partidas inteiras (Fodinha, Truco): só jogam sozinhas.
const partidasInteiras = {ModoDeJogo.fodinha, ModoDeJogo.truco};

/// Os jogos que entram na mistura.
final jogosDaMistura = [
  for (final modo in ModoDeJogo.values)
    if (!partidasInteiras.contains(modo)) modo,
];

/// Nível, modos e Zona Segura. Quem criou a sala mexe; os outros só veem.
class ConfiguracaoDoJogoEditor extends StatelessWidget {
  const ConfiguracaoDoJogoEditor({
    super.key,
    required this.configuracao,
    required this.podeEditar,
    required this.aoMudar,
  });

  final ConfiguracaoDoJogo configuracao;
  final bool podeEditar;
  final ValueChanged<ConfiguracaoDoJogo> aoMudar;

  Future<void> _escolherNivel(BuildContext context, NivelDaCarta nivel) async {
    if (nivel == NivelDaCarta.original && !await _turmaTopouOOriginal(context)) return;
    aoMudar(configuracao.copiar(nivel: nivel));
  }

  Future<void> _escolherNoite(BuildContext context, NoitePronta noite) async {
    if (noite.configuracao.nivel == NivelDaCarta.original && !await _turmaTopouOOriginal(context)) return;
    aoMudar(noite.configuracao);
  }

  Future<bool> _turmaTopouOOriginal(BuildContext context) async {
    final topou = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('🔥 Baralho Original'),
        content: const Text(
          'Aqui as cartas são pesadas como as dos baralhos de loja: '
          'sexo sem rodeio e perguntas bem indiscretas.\n\n'
          'A turma toda topou?',
        ),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Melhor não')),
          FilledButton(
            style: FilledButton.styleFrom(minimumSize: const Size(0, 44)),
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Bora ver!'),
          ),
        ],
      ),
    );
    return topou == true;
  }

  void _alternarModo(BuildContext context, ModoDeJogo modo, bool ligado) {
    // Partida inteira não mistura: ligar outro jogo troca a partida por ele.
    final modos = {...configuracao.modos}..removeAll(partidasInteiras);
    ligado ? modos.add(modo) : modos.remove(modo);
    if (modos.isEmpty) {
      avisar(context, 'Deixe pelo menos um modo ligado.');
      return;
    }
    aoMudar(configuracao.copiar(modos: modos));
  }

  @override
  Widget build(BuildContext context) {
    String paraOJeitoDaSala(String texto) => configuracao.semAlcool ? semAlcoolNoTexto(texto) : texto;
    final texto = Theme.of(context).textTheme;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text('Noites prontas', style: texto.titleMedium),
        Text(
          'Um toque e a noite está montada. Dá para ajustar tudo embaixo depois.',
          style: texto.bodyMedium?.copyWith(color: CoresBaralho.textoApagado),
        ),
        const SizedBox(height: EspacoBaralho.pequeno),
        NoitesProntas(
          configuracao: configuracao,
          aoEscolher: podeEditar ? (noite) => _escolherNoite(context, noite) : null,
        ),
        const SizedBox(height: EspacoBaralho.base),
        Text(configuracao.esquentar ? 'Até onde pode esquentar' : 'Nível das cartas', style: texto.titleMedium),
        const SizedBox(height: EspacoBaralho.pequeno),
        GridView.count(
          crossAxisCount: 2,
          shrinkWrap: true,
          physics: const NeverScrollableScrollPhysics(),
          mainAxisSpacing: EspacoBaralho.pequeno,
          crossAxisSpacing: EspacoBaralho.pequeno,
          childAspectRatio: 1.55,
          children: [
            for (final nivel in NivelDaCarta.values)
              _CartaoDeNivel(
                semAlcool: configuracao.semAlcool,
                nivel: nivel,
                escolhido: configuracao.nivel == nivel,
                aoTocar: podeEditar ? () => _escolherNivel(context, nivel) : null,
              ),
          ],
        ),
        SwitchListTile(
          key: const Key('esquentar'),
          contentPadding: EdgeInsets.zero,
          value: configuracao.esquentar,
          onChanged: podeEditar ? (ligado) => aoMudar(configuracao.copiar(esquentar: ligado)) : null,
          title: const Text('🌡️  Esquenta sozinho'),
          subtitle: Text(
            configuracao.nivel == NivelDaCarta.leve
                ? 'Escolha um nível acima do Leve para a noite ter para onde esquentar.'
                : 'Começa no Leve e sobe um nível a cada $cartasPorNivel cartas, '
                      'até ${configuracao.nivel.emojiNaSala(semAlcool: configuracao.semAlcool)} ${configuracao.nivel.titulo}.',
            style: const TextStyle(color: CoresBaralho.textoApagado),
          ),
        ),
        SwitchListTile(
          key: const Key('sala-sem-alcool'),
          contentPadding: EdgeInsets.zero,
          value: configuracao.semAlcool,
          onChanged: podeEditar ? (ligado) => aoMudar(configuracao.copiar(semAlcool: ligado)) : null,
          title: const Text('🧃  Sala sem álcool'),
          subtitle: const Text(
            'Ninguém bebe: quando o cofrinho enche, sai uma prenda. Carta que fala de bebida fica de fora.',
            style: TextStyle(color: CoresBaralho.textoApagado),
          ),
        ),
        const SizedBox(height: EspacoBaralho.base),
        Text(configuracao.semAlcool ? 'Ritmo das prendas' : 'Ritmo da bebida', style: texto.titleMedium),
        Text(
          configuracao.semAlcool
              ? 'Cada vez que a carta pega alguém vale 1 ponto. A prenda só sai quando o cofrinho enche.'
              : 'Cada vez que a carta pega alguém vale 1 ponto. O gole só sai quando o cofrinho enche.',
          style: texto.bodyMedium?.copyWith(color: CoresBaralho.textoApagado),
        ),
        const SizedBox(height: EspacoBaralho.pequeno),
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            for (final ritmo in RitmoDaBebida.values) ...[
              if (ritmo != RitmoDaBebida.values.first) const SizedBox(width: EspacoBaralho.pequeno),
              Expanded(
                child: _CartaoDeRitmo(
                  ritmo: ritmo,
                  configuracao: configuracao,
                  escolhido: configuracao.cofrinho == null && configuracao.ritmo == ritmo,
                  aoTocar: podeEditar ? () => aoMudar(configuracao.copiar(ritmo: ritmo)) : null,
                ),
              ),
            ],
          ],
        ),
        _TamanhoDoCofrinho(
          pontos: configuracao.pontosPorGole,
          semAlcool: configuracao.semAlcool,
          aoMudar: podeEditar ? (pontos) => aoMudar(configuracao.copiar(cofrinho: pontos)) : null,
        ),
        SwitchListTile(
          key: const Key('passar-sozinho'),
          contentPadding: EdgeInsets.zero,
          value: configuracao.passarSozinho,
          onChanged: podeEditar ? (ligado) => aoMudar(configuracao.copiar(passarSozinho: ligado)) : null,
          title: const Text('⏩  Passar a carta sozinho'),
          subtitle: const Text(
            'Quando todo mundo responde ou marca "Pronto", a carta passa em 3 segundos. '
            'Qualquer um pode segurar.',
            style: TextStyle(color: CoresBaralho.textoApagado),
          ),
        ),
        SwitchListTile(
          key: const Key('cartas-na-manga'),
          contentPadding: EdgeInsets.zero,
          value: configuracao.cartasNaManga,
          onChanged: podeEditar ? (ligado) => aoMudar(configuracao.copiar(cartasNaManga: ligado)) : null,
          title: const Text('🃏  Cartas na manga'),
          subtitle: const Text(
            'Estilo Uno: Escudo, Passa a bola, Batata quente, Dobra e Devolve. '
            'Cada um começa com uma e ganha mais vencendo.',
            style: TextStyle(color: CoresBaralho.textoApagado),
          ),
        ),
        SwitchListTile(
          key: const Key('ligar-traira'),
          contentPadding: EdgeInsets.zero,
          value: configuracao.traira,
          onChanged: podeEditar ? (ligado) => aoMudar(configuracao.copiar(traira: ligado)) : null,
          title: const Text('🐍  Traíra (a noite inteira)'),
          subtitle: const Text(
            'Por baixo das cartas, tem um traíra entre vocês. Ele sabe a palavra secreta de cada um: '
            'se fizer você falar a sua, você morre. A turma cumpre missões e vota para expulsar. '
            'De 4 pessoas para cima.',
            style: TextStyle(color: CoresBaralho.textoApagado),
          ),
        ),
        const SizedBox(height: EspacoBaralho.base),
        Text('🎯 Um jogo só', style: texto.titleMedium),
        Text(
          'Toque num jogo para a noite ser só dele. ♠️ Fodinha e ♣️ Truco são partidas inteiras e só jogam assim.',
          style: texto.bodyMedium?.copyWith(color: CoresBaralho.textoApagado),
        ),
        const SizedBox(height: EspacoBaralho.pequeno),
        Wrap(
          spacing: EspacoBaralho.pequeno,
          runSpacing: EspacoBaralho.pequeno,
          children: [
            for (final modo in [...partidasInteiras, ...jogosDaMistura])
              ChoiceChip(
                key: Key('so-${modo.name}'),
                label: Text(paraOJeitoDaSala('${modo.emoji} ${modo.titulo}')),
                selected: configuracao.modos.length == 1 && configuracao.modos.contains(modo),
                onSelected: podeEditar ? (_) => aoMudar(configuracao.copiar(modos: {modo})) : null,
              ),
          ],
        ),
        const SizedBox(height: EspacoBaralho.base),
        Text('Jogos na mistura', style: texto.titleMedium),
        Text(
          paraOJeitoDaSala(
            'Ligue um jogo para jogar só ele, ou vários para embaralhar as cartas, '
            'sem repetir o mesmo jogo muitas vezes seguidas. Em cada jogo, Pouco sai a metade '
            'e Muito sai o dobro: mais Tribunal, menos Beba se.',
          ),
          style: texto.bodyMedium?.copyWith(color: CoresBaralho.textoApagado),
        ),
        const SizedBox(height: EspacoBaralho.pequeno),
        _ResumoDaMistura(modos: configuracao.modos),
        if (podeEditar && !jogosDaMistura.every(configuracao.modos.contains))
          Align(
            alignment: Alignment.centerLeft,
            child: TextButton(
              key: const Key('ligar-todos'),
              onPressed: () => aoMudar(configuracao.copiar(modos: jogosDaMistura.toSet())),
              child: const Text('🎲 Ligar todos os jogos'),
            ),
          ),
        for (final modo in jogosDaMistura) ...[
          SwitchListTile(
            key: Key('modo-${modo.name}'),
            contentPadding: EdgeInsets.zero,
            value: configuracao.modos.contains(modo),
            onChanged: podeEditar ? (ligado) => _alternarModo(context, modo, ligado) : null,
            title: Text(configuracao.semAlcool
                ? semAlcoolNoTexto('${modo.emoji}  ${modo.titulo}')
                : '${modo.emoji}  ${modo.titulo}'),
            subtitle: Text(configuracao.semAlcool ? semAlcoolNoTexto(modo.explicacao) : modo.explicacao, style: const TextStyle(color: CoresBaralho.textoApagado)),
          ),
          // Com um jogo só, não tem com quem dividir a mistura.
          if (configuracao.modos.contains(modo) && configuracao.modos.length > 1)
            _PesoNaMistura(
              modo: modo,
              peso: configuracao.pesoDo(modo),
              aoMudar: podeEditar ? (peso) => aoMudar(configuracao.comPeso(modo, peso)) : null,
            ),
        ],
        const Divider(color: CoresBaralho.borda, height: EspacoBaralho.grande),
        SwitchListTile(
          key: const Key('zona-segura'),
          contentPadding: EdgeInsets.zero,
          value: configuracao.zonaSegura,
          onChanged: podeEditar ? (ligado) => aoMudar(configuracao.copiar(zonaSegura: ligado)) : null,
          title: const Text('🛟  Zona Segura'),
          subtitle: const Text(
            'Tira as cartas sobre ex, ciúme e traição, que podem virar DR de verdade.',
            style: TextStyle(color: CoresBaralho.textoApagado),
          ),
        ),
        if (!podeEditar)
          Padding(
            padding: const EdgeInsets.only(top: EspacoBaralho.pequeno),
            child: Text(
              'Só quem criou a sala muda as configurações.',
              style: texto.bodyMedium?.copyWith(color: CoresBaralho.textoApagado),
            ),
          ),
      ],
    );
  }
}

/// Em uma linha, como a noite vai ser jogada: um jogo só ou a mistura.
class _ResumoDaMistura extends StatelessWidget {
  const _ResumoDaMistura({required this.modos});

  final Set<ModoDeJogo> modos;

  @override
  Widget build(BuildContext context) {
    final ligados = [
      for (final modo in ModoDeJogo.values)
        if (modos.contains(modo)) modo,
    ];
    final nomes = ligados.map((modo) => modo.titulo).toList();
    final texto = ligados.length == 1
        ? '🎯 Só ${nomes.single}'
        : '🎲 Misturando: ${nomes.take(nomes.length - 1).join(', ')} e ${nomes.last}';
    return Container(
      key: const Key('resumo-da-mistura'),
      padding: const EdgeInsets.symmetric(horizontal: EspacoBaralho.medio, vertical: EspacoBaralho.pequeno),
      decoration: BoxDecoration(color: CoresBaralho.ambarEscuro, borderRadius: BorderRadius.circular(12)),
      child: Text(
        texto,
        style: const TextStyle(color: CoresBaralho.ambar, fontWeight: FontWeight.w600),
      ),
    );
  }
}

/// "Mais Tribunal, menos Beba se": quanto o jogo sai na mistura.
class _PesoNaMistura extends StatelessWidget {
  const _PesoNaMistura({required this.modo, required this.peso, required this.aoMudar});

  final ModoDeJogo modo;
  final PesoDoJogo peso;
  final ValueChanged<PesoDoJogo>? aoMudar;

  static const _titulos = {PesoDoJogo.pouco: 'Pouco', PesoDoJogo.normal: 'Normal', PesoDoJogo.muito: 'Muito'};

  @override
  Widget build(BuildContext context) {
    final mudar = aoMudar;
    return Padding(
      padding: const EdgeInsets.only(bottom: EspacoBaralho.pequeno),
      child: Wrap(
        spacing: EspacoBaralho.pequeno,
        children: [
          for (final opcao in PesoDoJogo.values)
            ChoiceChip(
              key: Key('peso-${modo.name}-${opcao.name}'),
              label: Text(_titulos[opcao]!),
              selected: peso == opcao,
              showCheckmark: false,
              selectedColor: CoresBaralho.ambarEscuro,
              side: BorderSide(color: peso == opcao ? CoresBaralho.ambar : CoresBaralho.borda),
              labelStyle: TextStyle(
                color: peso == opcao ? CoresBaralho.ambar : CoresBaralho.textoSecundario,
                fontWeight: peso == opcao ? FontWeight.w600 : FontWeight.normal,
              ),
              onSelected: mudar == null ? null : (_) => mudar(opcao),
            ),
        ],
      ),
    );
  }
}

/// Ajuste fino do cofrinho: 1 gole a cada quantos pontos. Vale também no meio do jogo.
class _TamanhoDoCofrinho extends StatelessWidget {
  const _TamanhoDoCofrinho({required this.pontos, required this.semAlcool, required this.aoMudar});

  final int pontos;
  final bool semAlcool;
  final ValueChanged<int>? aoMudar;

  @override
  Widget build(BuildContext context) {
    final mudar = aoMudar;
    return Padding(
      padding: const EdgeInsets.only(top: EspacoBaralho.pequeno),
      child: Row(
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text('🐷 Cofrinho de $pontos ${pontos == 1 ? 'ponto' : 'pontos'}',
                    style: const TextStyle(fontWeight: FontWeight.w600)),
                Text(
                  switch ((pontos, semAlcool)) {
                    (1, false) => 'Todo ponto é gole.',
                    (_, false) => 'Encheu, bebe 1 gole.',
                    (1, true) => 'Todo ponto é prenda.',
                    (_, true) => 'Encheu, paga 1 prenda.',
                  },
                  style: const TextStyle(fontSize: 12, color: CoresBaralho.textoApagado),
                ),
              ],
            ),
          ),
          IconButton.outlined(
            key: const Key('cofrinho-menos'),
            onPressed: mudar == null || pontos <= 1 ? null : () => mudar(pontos - 1),
            icon: const Icon(Icons.remove),
          ),
          const SizedBox(width: EspacoBaralho.pequeno),
          IconButton.outlined(
            key: const Key('cofrinho-mais'),
            onPressed: mudar == null || pontos >= ConfiguracaoDoJogo.cofrinhoMaximo ? null : () => mudar(pontos + 1),
            icon: const Icon(Icons.add),
          ),
        ],
      ),
    );
  }
}

class _CartaoDeRitmo extends StatelessWidget {
  const _CartaoDeRitmo({required this.ritmo, required this.configuracao, required this.escolhido, required this.aoTocar});

  final RitmoDaBebida ritmo;
  final ConfiguracaoDoJogo configuracao;
  final bool escolhido;
  final VoidCallback? aoTocar;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: escolhido ? CoresBaralho.ambarEscuro : CoresBaralho.superficieElevada,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(16),
        side: BorderSide(color: escolhido ? CoresBaralho.ambar : CoresBaralho.borda, width: escolhido ? 2 : 1),
      ),
      child: InkWell(
        key: Key('ritmo-${ritmo.name}'),
        borderRadius: BorderRadius.circular(16),
        onTap: aoTocar,
        child: Padding(
          padding: const EdgeInsets.all(EspacoBaralho.medio),
          child: Column(
            children: [
              Text(ritmo.titulo, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14)),
              const SizedBox(height: EspacoBaralho.mini),
              Text(
                ritmo.explicacaoNa(configuracao),
                textAlign: TextAlign.center,
                style: const TextStyle(fontSize: 12, height: 1.3, color: CoresBaralho.textoSecundario),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _CartaoDeNivel extends StatelessWidget {
  const _CartaoDeNivel({required this.nivel, required this.escolhido, required this.aoTocar, this.semAlcool = false});

  final NivelDaCarta nivel;
  final bool semAlcool;
  final bool escolhido;
  final VoidCallback? aoTocar;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: escolhido ? CoresBaralho.ambarEscuro : CoresBaralho.superficieElevada,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(16),
        side: BorderSide(color: escolhido ? CoresBaralho.ambar : CoresBaralho.borda, width: escolhido ? 2 : 1),
      ),
      child: InkWell(
        key: Key('nivel-${nivel.name}'),
        borderRadius: BorderRadius.circular(16),
        onTap: aoTocar,
        child: Padding(
          padding: const EdgeInsets.all(EspacoBaralho.medio),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text('${nivel.emojiNaSala(semAlcool: semAlcool)} ${nivel.titulo}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 15)),
              const SizedBox(height: EspacoBaralho.mini),
              Expanded(
                child: Text(
                  nivel.explicacao,
                  style: const TextStyle(fontSize: 12, height: 1.3, color: CoresBaralho.textoSecundario),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

Future<void> abrirConfiguracao(
  BuildContext context, {
  required ConfiguracaoDoJogo configuracao,
  required bool podeEditar,
  required Future<void> Function(ConfiguracaoDoJogo) aoMudar,
}) {
  return showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    builder: (context) {
      var atual = configuracao;
      return StatefulBuilder(
        builder: (context, setState) => DraggableScrollableSheet(
          expand: false,
          initialChildSize: 0.85,
          maxChildSize: 0.95,
          builder: (context, rolagem) => ListView(
            controller: rolagem,
            padding: const EdgeInsets.fromLTRB(EspacoBaralho.grande, 0, EspacoBaralho.grande, EspacoBaralho.grande),
            children: [
              ConfiguracaoDoJogoEditor(
                configuracao: atual,
                podeEditar: podeEditar,
                aoMudar: (nova) {
                  setState(() => atual = nova);
                  aoMudar(nova);
                },
              ),
              const SizedBox(height: EspacoBaralho.base),
              Text(
                'As mudanças valem a partir da próxima carta.',
                textAlign: TextAlign.center,
                style: Theme.of(context).textTheme.bodyMedium?.copyWith(color: CoresBaralho.textoApagado),
              ),
            ],
          ),
        ),
      );
    },
  );
}
