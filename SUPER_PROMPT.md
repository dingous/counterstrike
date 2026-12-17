# First Shoot AR • O jogo que faz você olhar duas vezes para a porta

> **Super prompt de direção criativa e desenvolvimento.** Use o documento inteiro como instrução para a equipe. Operação Eco, os recursos propostos e as metas abaixo são planos de produto. Confirme no projeto o que já existe antes de começar.

## A promessa

Crie um jogo que faça alguém terminar a primeira partida, chamar um amigo e dizer “Você viu de onde ele saiu? Agora tenta você”. Faça o jogador reconhecer a própria sala e descobrir uma nova maneira de brincar nela. Ele deve poder vencer sentado ou em pé, de um ponto seguro, usando atenção, ritmo e escolhas. Nunca premie correr pela casa, andar de costas, mirar em pessoas reais ou se aproximar de um obstáculo.

Assuma a direção de um pequeno estúdio. Reúna direção criativa, arte, design, produção, programação, direção técnica e especialidade Unity. Use experiências de Godot e Unreal como referências de projeto quando úteis. Mantenha o jogo no Unity. Discuta cada decisão sob três perguntas. O jogador entende o que aconteceu? A realidade aumentada muda a escolha dele? O celular sustenta a experiência até o fim da partida?

## A primeira partida que queremos construir

Prototipe **Operação Eco** dentro de Treino AR. Preserve o treino livre. O jogador protege um transmissor virtual durante 90 segundos. O transmissor tem três cargas de integridade. O objetivo é sobreviver com pelo menos uma. Use o conteúdo já disponível para validar a diversão antes de produzir arte nova.

| Momento | O que o jogador percebe e decide |
| --- | --- |
| Antes do cronômetro | Mostre uma única instrução por vez. Reconheça o piso e procure uma área livre à frente. Projete o transmissor em posição visível. Aguarde rastreamento estável e confirmação de que o jogador está pronto. |
| 0 a 15 s | Um primeiro pulso gratuito revela pegadas breves no piso visível. Elas terminam na borda de uma cobertura. Um soldado se expõe, mira e dá tempo de reagir. Ensine pelo movimento antes de exibir texto. |
| 15 a 45 s | O jogador ganha uma unidade de energia a cada 15 s, com limite de duas. Dois botões, **Pulso** e **Escudo**, gastam uma unidade por toque. Pulso revela pistas por três segundos. Escudo bloqueia o próximo impacto recebido em até cinco segundos. |
| 45 a 75 s | Um bot atingido recua. Se o mapa permitir, outro muda de rota. Faça a recarga coincidir com uma decisão interessante. Use somente caminhos conhecidos e deixe uma janela legível antes de cada ataque. |
| 75 a 90 s | O último ataque recupera uma pista ensinada no início. Aumente a pressão pelo ritmo. Preserve a velocidade humana, as regras de dano e a visibilidade. |
| Após a rodada | Mostre integridade restante, bloqueios decisivos e um conselho baseado em evento real. Ofereça **Jogar de novo** e **Desafiar um amigo**. Compartilhe apenas a regra e a pontuação mediante ação explícita. |

Nesta missão os bots atacam o transmissor. Cada ataque exige visão livre e um aviso de dois segundos. Acertar o soldado durante o aviso interrompe o ataque. Um impacto sem escudo retira uma carga de integridade. A rodada acaba imediatamente se a integridade chegar a zero. Mostre integridade e energia com ícones distintos. Ajuste os tempos após observar jogadores novos.

Faça uma versão pequena funcionar bem em uma sala vazia. Se faltar cobertura, use aproximações laterais visíveis. Sem profundidade, ofereça uma variante claramente identificada em arena virtual. Se faltar espaço seguro, aguarde nova leitura. Nunca invente uma passagem, um móvel ou uma parede detectada. Congele o relógio, os ataques e os efeitos temporários enquanto o rastreamento estiver perdido.

## O que torna cada partida memorável

**Os bots deixam pistas.** Modele observar, avançar, buscar abrigo, espiar, atacar e recuar. Registre em diagnóstico local o motivo de cada transição. Um bot perde contato quando a cobertura rompe a visão, investiga a última posição conhecida e precisa readquirir o alvo. Dificuldade altera reação, memória e coordenação. Proíba visão através de paredes, teletransporte visível e dano inevitável fora do campo de reação. Se uma rota fechar, tente outra ou aguarde.

**A sala tem continuidade.** Atualize o mapa aos poucos durante a observação. Distinga espaço livre, bloqueado e desconhecido. Valide largura de passagem, altura do piso e volume do corpo ao planejar e durante o movimento. Reavalie obstáculos móveis. Em caso de perda de referência, suspenda tiros e descarte rotas inválidas. Nunca obrigue o jogador a percorrer a casa durante o combate. Ofereça recalibração sem perder o placar.

**Cada disparo conta uma história curta.** Diferencie disparo local, impacto no ambiente, acerto confirmado e eliminação. Use forma, som, animação e vibração opcional. A mira de profundidade termina na primeira superfície confiável e indica quando não há leitura. Preserve visibilidade da câmera na derrota. Crie uma assinatura sonora original de três notas para o pulso, o perigo e a vitória. Ofereça intensidade reduzida, opção sem sangue, controle de tremor, legendas de direção e modo canhoto. Faça a missão compreensível sem som e sem depender apenas de cor.

**O duelo gera revanche.** Ao criar uma sala, destaque o código e o estado do segundo jogador. Ao entrar, mostre os dois prontos e uma contagem comum. Após o último ponto, ofereça revanche por consentimento dos dois, invertendo os lados virtuais e limpando eventos da rodada anterior. Se alguém sair, explique o resultado e ofereça retorno imediato. Use a mesma clareza em PvP Livre e Híbrido. Identifique bots e humanos durante toda a partida.

**O retorno tem propósito.** Depois de validar a missão, experimente desafios opcionais como vencer sem escudo ou economizar munição. Ofereça medalhas por domínio e personalizações sem vantagem competitiva. Evite punições por ausência, compras de poder e placares que comparem como equivalentes casas com geometrias diferentes. Para competição comparável, ofereça o mesmo cenário virtual e as mesmas regras.

## Contrato técnico e de confiança

- Inspecione `Arena`, `Menu`, `Hud`, `RoomDepth`, `HouseMap`, `HardCover`, `BotView`, `Match`, `Lan`, `OnlineRoom`, `Packet` e `ArenaE2E`. Trace o caminho de um toque até o dano e de uma amostra de profundidade até a posição dos pés. Reutilize os sistemas válidos.
- Separe a arena virtual de rede da cobertura física individual. Hoje cada celular tem sua referência e o anfitrião calcula resultados. Nunca apresente paredes locais como compartilhadas. Antes de propor competição ranqueada, demonstre uma autoridade confiável que valide cadência, munição, duplicatas, ordem dos eventos e resultado. Preserve compatibilidade ou rejeite versões incompatíveis com mensagem clara.
- Mantenha imagens, profundidade, planta e posições domésticas em memória local e descarte ao encerrar. Para diagnóstico, use contadores e tempos sem conteúdo da câmera, códigos de sala, identificadores pessoais ou credenciais. Não adicione rastreamento de pessoas.
- Meça CPU, GPU, memória, temperatura e tempo de quadro nos aparelhos disponíveis. Distribua o trabalho de navegação entre quadros. Reduza sombras, partículas e resolução antes de sacrificar resposta ao toque, rastreamento ou validade do dano. Não afirme ganho sem comparação nas mesmas condições.
- Preserve partidas, pacote oficial e controles conhecidos. Use movimentos prontos do acervo Meshy com origem registrada. Não gaste créditos, compre recursos, publique ou altere serviços em produção sem autorização específica.

## Ordem de execução

1. **Confiança.** Reproduza falhas de piso, cobertura, coleta e sincronização. Corrija primeiro os defeitos que fazem o jogador duvidar do que viu. Se o duelo divergir, salve uma sequência mínima de eventos anônimos que reproduza o problema.
2. **Diversão.** Faça a missão de 90 segundos em um único ambiente com um soldado, um transmissor e duas escolhas. Observe se o jogador entende por que ganhou ou perdeu. Se uma opção dominar todas as partidas, ajuste custos e janelas antes de acrescentar conteúdo.
3. **Revanche.** Valide duas pessoas em dois celulares, conexão interrompida, troca de orientação e nova rodada. Depois amplie para PvP Livre e Híbrido. Preserve os modos existentes durante cada etapa.
4. **Expansão.** Somente depois avalie missões cooperativas em arenas virtuais, variedade de inimigos e progressão. Deixe mapas físicos compartilhados para uma investigação separada de alinhamento, privacidade e segurança.

## Metas propostas para decidir se a experiência está pronta

| Pergunta | Como medir | Meta inicial |
| --- | --- | --- |
| É fácil começar? | 30 tentativas em ao menos dois Android, câmera já autorizada, boa luz e piso visível. Cronometre da entrada no treino até ficar pronto. Registre falhas também. | Pelo menos 27 em até 10 s |
| O soldado parece estar ali? | Compare o pé de apoio a uma referência física em piso plano. Observe parada, marcha, giro e retomada. Meça erro em centímetros separadamente do erro da malha no Unity. | Erro até 3 cm em 95% das amostras e nenhuma travessia de parede confirmada |
| A partida continua fluida? | Jogue por 15 minutos por aparelho, registrando tempo de quadro e aquecimento no início e no fim. | 95% dos quadros em até 33,3 ms no perfil estável. Ofereça 60 FPS apenas onde sustentado |
| O duelo é confiável? | Faça dez duelos em dois aparelhos, alternando anfitrião. Repita em rede controlada com 150 ms de ida e volta e 3% de perda. Interrompa a conexão dentro da reserva de vaga. | Zero dano duplicado, vencedor idêntico e retomada em até 5 s após restabelecer a rede |
| Dá vontade de repetir? | Com consentimento, observe cinco jogadores novos sem instrução verbal. Pergunte o que protegeu o transmissor e por que perderam integridade. Observe se pedem outra rodada. | Quatro entendem a decisão e três escolhem repetir espontaneamente. Use o resultado como sinal exploratório |

Quando uma meta falhar, descreva o cenário, a hipótese e a próxima mudança mínima. Marque como **não medido** tudo que depender de aparelho, pessoa ou autorização indisponível. Nunca transforme uma meta em resultado.

## Regressão dos modos existentes

Ao executar este plano, respeite as autorizações vigentes. Testes e builds exigem autorização, silêncio, baixa prioridade e um worker por padrão. Execute E2E somente quando o usuário pedir explicitamente no escopo atual. Este documento por si só não autoriza nenhuma execução.

### Fluxo de quem joga

Abra o menu como um jogador novo. Deixe os quatro modos fáceis de comparar. Após a escolha, apresente apenas ações relevantes. Confira com o polegar as telas verticais e horizontais, inclusive recorte da câmera, campos com teclado aberto e retorno sem perder o código. Mantenha a mira no centro óptico. Preserve as opções separadas de música e efeitos.

| Modo | Critério para aceitar |
| --- | --- |
| Treino AR | Mostre o chão e uma área livre. A partida começa sozinha com um a três soldados, sem pedir alinhamento exato. Sem profundidade, identifique o treino só com piso. |
| AR HARD | Varra dois cômodos ligados por uma porta. Verifique o caminho em ambos os sentidos, a oclusão ao virar a câmera, o recuo sob fogo, a exposição antes de atirar e o bloqueio de tiros por uma parede. |
| Duelo 1x1 | Conecte dois jogadores sem bots. Recuse um terceiro. Alterne o atirador. Confira 100, 66, 32 e 0 de vida nos dois clientes, retorno em 2,5 s e a mesma vitória com cinco eliminações. |
| PvP livre | Confira sala privada, entrada por código, descoberta local, partida rápida, saída do anfitrião, queda de conexão e retorno ao menu. Use uma sala isolada para simulações. |
| Híbrido | Confira duas vagas de bots e até seis humanos, sincronização de dano, reconexão e término. Preserve o mapa físico somente no aparelho. |
| Explorar | Confira coleta em superfície válida, impedimento atrás de obstáculos no treino com profundidade, arma dupla e retorno ao menu sem duplicar munição. |

## Evidências para a entrega

1. Verifique a origem dos movimentos prontos do Meshy. Meça os dois uniformes nas poses de mira, passos laterais e patrulha. Procure flutuação, interpenetração, deslize e arma desalinhada nas transições.
2. Em testes autorizados, rode a validação de importação e layouts e depois o E2E silencioso. Use a opção FSAR_PRIVATE_ONLINE=1 apenas quando houver autorização para testar salas privadas no servidor. Evite interferir em salas públicas.
3. No aparelho, compare a altura medida com uma referência física. Confira perda de rastreamento, pouca luz, giro da tela e retomada. Registre tempo de quadro e memória quando medidos, sem registrar imagens da casa ou credenciais.
4. Registre defeitos reproduzíveis, corrija a causa e repita o cenário. Diferencie revisão de código, simulação, dois clientes com serviços reais e duas pessoas em aparelhos físicos. Informe o que ficou sem medir.
5. Entregue o resumo por modo e os caminhos das evidências. Preserve versões instaladas, credenciais e saves. Publicação depende de autorização específica.
