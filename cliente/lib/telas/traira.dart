import 'package:flutter/material.dart';

import '../dominio/modelos.dart';
import '../tema/tema_baralho.dart';
import 'sala.dart';
import 'visual.dart';

/// 💀 Meu celular avisa que morri: falei a palavra-gatilho.
void avisarQueMorri(BuildContext context, String texto) => showDialog<void>(
      context: context,
      builder: (contexto) => AlertDialog(
        title: const Text('💀 Você morreu'),
        content: Text(
          '$texto\n\nAgora você é fantasma: não vota e não conta nada do jogo para ninguém. '
          'Mas ainda cumpre missões, que ajudam a turma.',
        ),
        actions: [
          FilledButton(onPressed: () => Navigator.of(contexto).pop(), child: const Text('Anunciar minha morte')),
        ],
      ),
    );

/// 🐍 O Traíra fica por cima de qualquer carta. Fechada, a faixa não diz quem é o quê
/// (alguém pode estar olhando o celular); tocando, abre o papel, a missão e, para o
/// traíra, as palavras. Na reunião e no fim, aparece aberta para todo mundo.
class FaixaDoTraira extends StatefulWidget {
  const FaixaDoTraira({super.key, required this.visao, required this.acoes});

  final VisaoDaSala visao;
  final AcoesDaSala acoes;

  @override
  State<FaixaDoTraira> createState() => _FaixaDoTrairaState();
}

class _FaixaDoTrairaState extends State<FaixaDoTraira> {
  bool _aberta = false;

  @override
  Widget build(BuildContext context) {
    final traira = widget.visao.traira!;
    final aberta = traira.fase != FaseDoTraira.jogando || _aberta;
    final cor = traira.fase == FaseDoTraira.reuniao ? CoresBaralho.traira : CoresBaralho.borda;
    return Padding(
      padding: const EdgeInsets.only(bottom: EspacoBaralho.medio),
      child: Material(
        color: CoresBaralho.superficie,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(16),
          side: BorderSide(color: cor, width: traira.fase == FaseDoTraira.reuniao ? 2 : 1),
        ),
        clipBehavior: Clip.antiAlias,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            InkWell(
              key: const Key('faixa-traira'),
              onTap: traira.fase == FaseDoTraira.jogando ? () => setState(() => _aberta = !_aberta) : null,
              child: Padding(
                padding: const EdgeInsets.all(EspacoBaralho.medio),
                child: _Cabecalho(traira: traira, aberta: aberta),
              ),
            ),
            if (aberta)
              Padding(
                padding: const EdgeInsets.fromLTRB(
                    EspacoBaralho.medio, 0, EspacoBaralho.medio, EspacoBaralho.medio),
                child: switch (traira.fase) {
                  FaseDoTraira.jogando => _MeuPapel(visao: widget.visao, traira: traira, acoes: widget.acoes),
                  FaseDoTraira.reuniao => _Reuniao(visao: widget.visao, traira: traira, acoes: widget.acoes),
                  FaseDoTraira.fim => _FimDoTraira(visao: widget.visao, traira: traira, acoes: widget.acoes),
                },
              ),
          ],
        ),
      ),
    );
  }
}

class _Cabecalho extends StatelessWidget {
  const _Cabecalho({required this.traira, required this.aberta});

  final Traira traira;
  final bool aberta;

  @override
  Widget build(BuildContext context) {
    final texto = Theme.of(context).textTheme;
    return Row(
      children: [
        const Text('🐍', style: TextStyle(fontSize: 24)),
        const SizedBox(width: EspacoBaralho.pequeno),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text('Traíra', style: texto.titleMedium),
              Text(
                '${traira.progresso} de ${traira.meta} missões',
                style: texto.bodySmall?.copyWith(color: CoresBaralho.textoApagado),
              ),
              const SizedBox(height: EspacoBaralho.mini),
              ClipRRect(
                borderRadius: BorderRadius.circular(4),
                child: LinearProgressIndicator(
                  value: traira.meta == 0 ? 0 : traira.progresso / traira.meta,
                  minHeight: 6,
                  color: CoresBaralho.sucesso,
                  backgroundColor: CoresBaralho.superficieElevada,
                ),
              ),
            ],
          ),
        ),
        if (traira.fase == FaseDoTraira.jogando) ...[
          const SizedBox(width: EspacoBaralho.pequeno),
          Text(
            aberta ? 'Esconder' : 'Ver meu papel',
            style: texto.labelLarge?.copyWith(color: CoresBaralho.ambar),
          ),
        ],
      ],
    );
  }
}

/// O que só eu vejo: o papel, a missão e, para o traíra, as palavras de cada um.
class _MeuPapel extends StatelessWidget {
  const _MeuPapel({required this.visao, required this.traira, required this.acoes});

  final VisaoDaSala visao;
  final Traira traira;
  final AcoesDaSala acoes;

  String _nome(String id) => visao.jogador(id)?.nome ?? '?';

  @override
  Widget build(BuildContext context) {
    final texto = Theme.of(context).textTheme;
    if (!traira.participo) {
      return Text(
        'Você chegou depois: entra na próxima partida. Enquanto isso, desconfie de todo mundo.',
        style: texto.bodyMedium,
      );
    }
    final parceiros = traira.trairas.where((id) => id != visao.euId).map(_nome).toList();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (traira.souTraira) ...[
          Text('Você é o TRAÍRA 🐍', style: texto.titleLarge?.copyWith(color: CoresBaralho.traira)),
          if (parceiros.isNotEmpty) Text('Seu parceiro: ${parceiros.join(' e ')}', style: texto.bodyMedium),
          const SizedBox(height: EspacoBaralho.pequeno),
          if (traira.vivo) ...[
            Text(
              'Puxe conversa e faça a pessoa falar a palavra dela. Falou? Toque no nome.',
              style: texto.bodyMedium?.copyWith(color: CoresBaralho.textoSecundario),
            ),
            if (traira.podePegarEm > 0)
              Padding(
                padding: const EdgeInsets.only(top: EspacoBaralho.pequeno),
                child: Text(
                  '⏳ Você pega alguém de novo em ${_relogio(traira.podePegarEm)}',
                  style: texto.bodyMedium?.copyWith(color: CoresBaralho.ambar),
                ),
              ),
            const SizedBox(height: EspacoBaralho.pequeno),
            for (final alvo in traira.alvos)
              _AlvoDoTraira(
                nome: _nome(alvo.jogadorId),
                palavra: alvo.palavra,
                chave: Key('pegar-${alvo.jogadorId}'),
                aoPegar: traira.podePegarEm > 0 ? null : () => _confirmar(context, alvo),
              ),
          ] else
            Text('Te pegaram. Agora é torcer pelo seu parceiro.', style: texto.bodyMedium),
        ] else if (traira.vivo)
          Text('Você é inocente 😇', style: texto.titleLarge?.copyWith(color: CoresBaralho.sucesso))
        else
          Text('👻 Você é fantasma', style: texto.titleLarge),
        if (!traira.souTraira)
          Text(
            traira.vivo
                ? 'Tem uma palavra que você não pode falar, e só o traíra sabe qual é. Cuidado com o papo...'
                : 'Não vota e não conta nada, mas suas missões ainda ajudam a turma.',
            style: texto.bodyMedium?.copyWith(color: CoresBaralho.textoSecundario),
          ),
        if (traira.minhaMissao case final missao?) ...[
          const SizedBox(height: EspacoBaralho.base),
          Text(traira.souTraira ? '🎭 Missão de disfarce (não conta)' : '🎯 Sua missão', style: texto.labelLarge),
          Text(missao, style: texto.titleMedium),
          const SizedBox(height: EspacoBaralho.pequeno),
          OutlinedButton(
            key: const Key('cumpri-missao'),
            onPressed: acoes.cumprirMissaoDoTraira,
            child: const Text('Cumpri ✅'),
          ),
        ],
        if (traira.possoChamarReuniao) ...[
          const SizedBox(height: EspacoBaralho.pequeno),
          FilledButton(
            key: const Key('chamar-reuniao'),
            style: FilledButton.styleFrom(backgroundColor: CoresBaralho.traira, foregroundColor: CoresBaralho.texto),
            onPressed: acoes.chamarReuniaoDoTraira,
            child: const Text('🚨 Chamar reunião'),
          ),
        ],
        if (traira.fora.isNotEmpty) ...[
          const SizedBox(height: EspacoBaralho.base),
          _QuemSaiu(visao: visao, traira: traira),
        ],
      ],
    );
  }

  Future<void> _confirmar(BuildContext context, AlvoDoTraira alvo) async {
    final nome = _nome(alvo.jogadorId);
    final pegou = await showDialog<bool>(
      context: context,
      builder: (contexto) => AlertDialog(
        title: Text('$nome falou "${alvo.palavra}"?'),
        content: const Text('Só marque se falou mesmo: a turma vai saber a palavra.'),
        actions: [
          TextButton(onPressed: () => Navigator.of(contexto).pop(false), child: const Text('Ainda não')),
          FilledButton(onPressed: () => Navigator.of(contexto).pop(true), child: const Text('Falou! 💀')),
        ],
      ),
    );
    if (pegou == true) await acoes.pegarNoTraira(alvo.jogadorId);
  }
}

String _relogio(int segundos) => '${segundos ~/ 60}:${(segundos % 60).toString().padLeft(2, '0')}';

class _AlvoDoTraira extends StatelessWidget {
  const _AlvoDoTraira({required this.nome, required this.palavra, required this.chave, required this.aoPegar});

  final String nome;
  final String palavra;
  final Key chave;
  final VoidCallback? aoPegar;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: EspacoBaralho.mini),
        child: Row(
          children: [
            Expanded(child: Text(nome, style: Theme.of(context).textTheme.titleMedium)),
            Text(palavra, style: Theme.of(context).textTheme.titleMedium?.copyWith(color: CoresBaralho.ambar)),
            const SizedBox(width: EspacoBaralho.pequeno),
            OutlinedButton(
              key: chave,
              // O tema estica os botões na largura toda: numa linha, não dá.
              style: OutlinedButton.styleFrom(minimumSize: const Size(0, 44)),
              onPressed: aoPegar,
              child: const Text('Falou!'),
            ),
          ],
        ),
      );
}

/// Quem morreu (e a palavra que falou) e quem foi expulso (e se era traíra).
class _QuemSaiu extends StatelessWidget {
  const _QuemSaiu({required this.visao, required this.traira});

  final VisaoDaSala visao;
  final Traira traira;

  @override
  Widget build(BuildContext context) {
    final texto = Theme.of(context).textTheme.bodyMedium?.copyWith(color: CoresBaralho.textoSecundario);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        for (final saida in traira.fora)
          Text(
            saida.morreu
                ? '💀 ${visao.jogador(saida.jogadorId)?.nome ?? '?'} morreu: falou "${saida.palavra}"'
                : '🗳️ ${visao.jogador(saida.jogadorId)?.nome ?? '?'} foi expulso: '
                    '${saida.eraTraira ? 'era o traíra!' : 'era inocente'}',
            style: texto,
          ),
      ],
    );
  }
}

/// 🚨 A reunião não é segredo: todo mundo vê quem chamou e quantos votaram.
class _Reuniao extends StatelessWidget {
  const _Reuniao({required this.visao, required this.traira, required this.acoes});

  final VisaoDaSala visao;
  final Traira traira;
  final AcoesDaSala acoes;

  @override
  Widget build(BuildContext context) {
    final texto = Theme.of(context).textTheme;
    final chamou = visao.jogador(traira.reuniaoChamadaPor ?? '')?.nome ?? 'Alguém';
    final voteiJa = traira.votaram.contains(visao.euId);
    final possoVotar = traira.participo && traira.vivo;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text('🚨 $chamou chamou uma reunião!',
            style: texto.titleLarge?.copyWith(color: CoresBaralho.traira), textAlign: TextAlign.center),
        Text(
          'Larguem tudo: acusem, se defendam e votem em quem é o traíra.',
          style: texto.bodyMedium?.copyWith(color: CoresBaralho.textoSecundario),
          textAlign: TextAlign.center,
        ),
        const SizedBox(height: EspacoBaralho.pequeno),
        Text('${traira.votaram.length} de ${traira.vivos.length} votaram',
            style: texto.labelLarge, textAlign: TextAlign.center),
        const SizedBox(height: EspacoBaralho.pequeno),
        if (!possoVotar)
          Text(
            traira.participo ? '👻 Fantasma não vota: só assista (calado).' : 'Você entra na próxima partida.',
            textAlign: TextAlign.center,
          )
        else if (voteiJa)
          const Text('Seu voto foi. Esperando o resto...', textAlign: TextAlign.center)
        else ...[
          for (final id in traira.vivos.where((id) => id != visao.euId))
            Padding(
              padding: const EdgeInsets.only(bottom: EspacoBaralho.mini),
              child: OutlinedButton(
                key: Key('votar-$id'),
                onPressed: () => acoes.votarNoTraira(id),
                child: Text(visao.jogador(id)?.nome ?? '?'),
              ),
            ),
          TextButton(
            key: const Key('votar-pular'),
            onPressed: () => acoes.votarNoTraira(null),
            child: const Text('Pular (não tenho certeza)'),
          ),
        ],
        if (visao.souAnfitriao) ...[
          const SizedBox(height: EspacoBaralho.pequeno),
          TextButton(
            key: const Key('encerrar-reuniao'),
            onPressed: acoes.encerrarReuniaoDoTraira,
            child: const Text('Encerrar a votação com os votos que já tem'),
          ),
        ],
      ],
    );
  }
}

/// 🏆 No fim, tudo aparece: quem era o traíra e a palavra de cada um.
class _FimDoTraira extends StatelessWidget {
  const _FimDoTraira({required this.visao, required this.traira, required this.acoes});

  final VisaoDaSala visao;
  final Traira traira;
  final AcoesDaSala acoes;

  String _nome(String id) => visao.jogador(id)?.nome ?? '?';

  @override
  Widget build(BuildContext context) {
    final texto = Theme.of(context).textTheme;
    final trairas = traira.trairas.map(_nome).toList();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          traira.vencedor == LadoDoTraira.inocentes ? '🏆 Os inocentes venceram!' : '🐍 O traíra venceu!',
          style: texto.titleLarge,
          textAlign: TextAlign.center,
        ),
        Text(
          trairas.length == 1 ? 'O traíra era ${trairas.single}' : 'Os traíras eram ${trairas.join(' e ')}',
          style: texto.titleMedium?.copyWith(color: CoresBaralho.traira),
          textAlign: TextAlign.center,
        ),
        const SizedBox(height: EspacoBaralho.pequeno),
        Text('As palavras de cada um', style: texto.labelLarge, textAlign: TextAlign.center),
        for (final palavra in traira.palavras)
          Text('${_nome(palavra.jogadorId)}: ${palavra.palavra}', textAlign: TextAlign.center),
        if (visao.souAnfitriao) ...[
          const SizedBox(height: EspacoBaralho.base),
          FilledButton(
            key: const Key('nova-partida-traira'),
            onPressed: acoes.comecarTraira,
            child: const Text('🐍 Sortear outro traíra'),
          ),
        ],
      ],
    );
  }
}

/// Com o Traíra ligado e menos de 4 no começo, quem criou a sala começa quando chegar gente.
class ComecarOTraira extends StatelessWidget {
  const ComecarOTraira({super.key, required this.acoes});

  final AcoesDaSala acoes;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: EspacoBaralho.medio),
        child: OutlinedButton(
          key: const Key('comecar-traira'),
          onPressed: () async {
            try {
              await acoes.comecarTraira();
            } catch (erro) {
              if (context.mounted) avisar(context, erro);
            }
          },
          child: const Text('🐍 Começar o Traíra (4 ou mais)'),
        ),
      );
}
