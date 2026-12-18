# First Shoot AR | Superprompt para a próxima versão

## Missão da equipe

Trabalhe como uma equipe de estúdio no projeto Unity Android existente. O objetivo da 0.5.0 proposta é que dois amigos entendam o resultado de cada tiro, que os bots usem a casa de forma convincente e que qualquer interrupção tenha uma saída clara. Comece pelos problemas que podem mudar o vencedor da partida. Preserve os modos atuais, a identidade visual, as preferências e as partidas salvas.

Use a versão 0.4.0 como referência. O E2E anterior passou em 158 verificações com controladores simulados. Ele não comprova o comportamento de duas câmeras físicas, o toque no Android nem o desempenho térmico. Os riscos abaixo vêm da leitura do código. Registre o que conseguir reproduzir e descarte hipóteses refutadas. As metas abaixo são propostas.

Coordene direção criativa, arte, design, programação, direção técnica, produção e Unity. Use os especialistas em Godot e Unreal apenas como consultores de animação e desempenho. Divida investigações independentes em paralelo e mantenha uma única integração. Antes de alterar código, confira a revisão atual e localize os métodos citados. Respeite o AGENTS.md e as autorizações da sessão. Não presuma autorização para testes, E2E ou publicação por causa deste documento.

## P0 · Cada disparo precisa de um resultado

### 1. Reproduza a perda de eventos

Leia `Arena.Fire`, `Arena.Reload`, `OnlineRoom.Queue`, `Match.Apply`, `Match.ApplySpatial`, `Packet.cs` e `Lan.cs`. O envio online substitui o quadro pendente. O receptor compara contadores e pode consumir um avanço de gatilho junto com uma recarga prioritária. O efeito local aparece antes da confirmação.

- Crie uma reprodução determinística com 16 balas. Faça um disparo válido e peça recarga imediatamente, antes do próximo envio. Depois retenha a saída por 500 ms enquanto dois tiros a 220 ms de intervalo miram alvos distintos. Repita com duplicação, atraso e reordenação no UDP. Teste o WebSocket com fila de saída congestionada.
- Distinga posição descartável de ações que precisam de confirmação. Para cada ação conserve identidade da rodada, vida, sequência, mira, origem e instante disponíveis no disparo. Use uma fila limitada e descarte explícito de ações vencidas. Não reconstrua vários disparos pela diferença entre contadores nem use a última mira para todos.
- O anfitrião decide cadência, munição, cobertura, dano e validade. Não aceite uma rajada instantânea quando a rede voltar. Resolva a ordem entre tiro e recarga, impeça repetição depois de morte ou revanche e explique no HUD quando a sessão perder sincronização.
- Preserve o protocolo atual se possível. Se precisar mudar o formato, revise a validação do serviço Dingous, os limites de pacote e o comportamento entre versões. Exiba uma mensagem clara para versões incompatíveis. Não publique um cliente que dependa de um servidor ainda indisponível.

**Aceite** — Para cada ação do ensaio, mostre o resultado confirmado ou o motivo da rejeição. Zero dano duplicado, zero tiro transferido para outra vida e placar idêntico. Compare os dois clientes com o registro do anfitrião. Um disparo seguido de recarga deve respeitar a ordem original.

### 2. Impeça um estranho de herdar o duelo

Inspecione `Match.Join`, a remoção de jogadores em `Match.cs` e `OnlineRoom.Poll`, a reserva de vaga do serviço e `DuelReplay.cs`. A remoção local libera uma vaga. Confirme se a camada de transporte já impede a substituição.

- Com placar 4 × 2, interrompa a rede do visitante. Tente entrar com um terceiro cliente. Recupere o visitante original dentro da reserva e repita depois de ela expirar. Cubra também saída explícita, perda do anfitrião e revanche.
- Durante a reserva, mostre “Reconectando” com tempo restante e bloqueie dano indevido. Restaure o mesmo jogador apenas com identidade validada. Se o duelo acabar por abandono, explique o resultado e ofereça nova sala. Uma nova dupla começa em 0 × 0.
- Não use somente o IP, o PIN ou o nome exibido para provar identidade. Não grave tokens nos registros.

**Aceite** — A mesma pessoa retoma a partida válida, ninguém herda 4 × 2, nenhuma sessão fica presa aguardando e os dois lados concordam sobre o resultado final.

## P1 · Bots que enxergam portas, móveis e jogadores

### 3. Escolha cobertura alcançável

Em `HardCover.Plan`, o melhor destino é escolhido antes da tentativa de rota. Se a melhor célula estiver isolada, outra cobertura útil pode ser ignorada. Construa um cenário com dois cômodos, uma porta fechada e uma segunda cobertura acessível.

- Avalie caminhos alcançáveis dentro de um orçamento por quadro. Reutilize uma busca de conectividade ou teste uma pequena lista ordenada de destinos. Evite repetir uma rota impossível até que o mapa mude.
- Mostre intenção visível. O bot patrulha, procura uma cobertura, inclina-se para observar, expõe a arma para atirar e troca de posição quando pressionado. Use apenas movimentos prontos licenciados e adapte-os ao rig atual. Preserve o encaixe nos dois punhos, a altura e o pé de apoio.
- Separe ocultação visual de proteção contra dano. Valide o caminho entre a boca da arma e o alvo. Uma parede deve impedir tanto o tiro do bot quanto o do jogador. Na dúvida sobre a profundidade, suspenda o tiro que depende dela.

**Aceite** — Ao bloquear a melhor rota, o bot procura outra sem atravessar a parede. Ao reabrir a porta, ele consegue voltar a usá-la. Registre tempo parado, custo de planejamento, origem do disparo e razão para a escolha da cobertura.

### 4. Mantenha o mapa útil quando o jogador sai da área inicial

`HouseMap` usa 192 × 192 células de 18 cm. A grade cobre 34,56 m por lado e a atualização do piso retorna quando a câmera fica fora dela. Reproduza num corredor virtual de 25 m, com ida e volta. Não exija que alguém caminhe olhando para a tela.

- Reposicione a grade em blocos antes de chegar à borda. Preserve a interseção em coordenadas do mundo. Invalide rotas, índices e leituras que saíram da janela. Evite expandir memória sem limite ou apagar o mapa inteiro a cada passo.
- Faça a área nova depender de observação real. Separe piso, mesa, degrau e região desconhecida. Em aparelhos sem profundidade, explique o limite da experiência e ofereça os modos compatíveis. Não anuncie reconhecimento semântico de móveis com base apenas no mapa de profundidade.
- Teste rotação da tela, perda de rastreamento e retomada após colocar o aplicativo em segundo plano. Se a referência espacial mudar, pause e peça realinhamento antes de permitir dano no Presencial.

**Aceite** — Nenhum teleporte, nenhum surgimento fora do piso confirmado, nenhuma passagem por obstáculo confirmado. Meça no dispositivo o erro do pé de apoio. Meta inicial de até 3 cm em 95% das amostras em piso plano.

## P1 · Controles, informação e conforto

### 5. Faça os dois jogadores entenderem o mesmo tiro

- Dê resposta local imediata ao toque. Reserve a marca ciano e a confirmação de acerto para o resultado do anfitrião. A vítima recebe direção, dano e vida restante. Use formas e texto além da cor. Diferencie bloqueio por cobertura de perda de rastreamento quando houver evidência suficiente.
- Em `Arena.Fire` e `Actors.AnimateWeapon`, o recuo reduzido de 0,15 fica abaixo do limiar de 0,72 do clarão. Separe a informação de disparo da intensidade do movimento. Ofereça um sinal discreto, estável e sem clarão forte a quem reduz movimento. Confira também partículas, vibração opcional, áudio desativado e efeitos de derrota.
- Em `RoomLoot.cs`, valide a coleta física da segunda Glock, a alternância entre mãos e a saída da exploração. Explique que as duas usam o mesmo carregador de 17 tiros. Teste recarga interrompida, morte, retorno, rotação e saída da partida. O E2E que chama a pose dupla diretamente não percorre a coleta real.
- Organize a entrada pela intenção do jogador. Treino solo, Presencial no mesmo local, Online à distância e Cooperativo devem mostrar requisitos antes da criação. Preserve o acesso à Operação Eco, ao híbrido e à exploração. Dê uma ação concreta em caso de falha, como “Realinhar piso” ou “Voltar à sala”.

**Aceite** — Em retrato e paisagem, com recorte de câmera e disparo à esquerda ou à direita, nenhum botão cobre a mira ou o indicador de vida. O jogador consegue disparar, recarregar e sair pelo toque. A partida não duplica eventos ao girar a tela.

## P2 · Uma melhoria que ajuda a voltar a jogar

Depois de estabilizar os itens anteriores, prototipe a **revisão do último duelo**. Mostre a sequência decisiva em um diagrama virtual simples, com disparos confirmados, cobertura, vida restante e tempo de resposta. Use somente dados da partida já conhecidos pelo jogador e do período permitido. Se faltarem dados, diga que a reconstrução está indisponível. Não capture imagens, áudio, localização ou planta da casa. Exiba depois da rodada, com opção de pular e solicitar revanche. Verifique com jogadores se a revisão esclarece por que perderam.

## Plano de validação e entrega

| Cenário | Evidência esperada |
| --- | --- |
| X1, PvP, híbrido e cooperativo | Dois clientes, troca de anfitrião entre rodadas de teste, terceiro cliente tentando entrar no X1 e placar comparado. Repetir com 150 ms de ida e volta e 3% de perda simulada. |
| Treino, Eco e AR HARD | Bot em movimento, cobertura dinâmica, piso irregular, interrupção do rastreamento, vitória, derrota e reinício. |
| Presencial Beta | Dois Android compatíveis no mesmo ambiente, PIN incorreto, pontos A e B, dano sincronizado, perda de profundidade e retorno seguro. Usar somente alvos virtuais. |
| Controles físicos | Toques reais, orientação, permissões de câmera, segundo plano, retomada e áudio desativado. |
| Desempenho | Registrar aparelho e condições. Medir 15 minutos por perfil. Meta de 95% dos quadros em até 33,3 ms no perfil estável. Medir alocações, aquecimento e custo de profundidade antes de otimizar. |

Trabalhe em etapas pequenas. Para cada falha, registre passos, resultado anterior, mudança mínima, evidência posterior e risco restante. Acrescente regressões ao E2E onde houver controle determinístico. Separe revisão estática, simulação, validação em Android e publicação. Se um recurso depender de acesso, hardware ou autorização indisponível, marque-o como pendente e continue os demais.

Não use créditos do Meshy, ferramentas pagas ou GitHub Actions. Faça builds autorizados em baixa prioridade, um por vez e sem áudio. Preserve originais e licenças. Integre as mudanças concluídas na master com [skip ci] e envie apenas ao remoto configurado, sem sobrescrever histórico. Com autorização específica de publicação, valide assinatura, símbolos, compatibilidade e faixa do Google Play. Informe separadamente envio, aprovação e disponibilidade.
