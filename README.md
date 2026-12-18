# First Shoot AR

Na 0.5.0, o X1 pausa ao perder contato com o adversário. Após a rodada, é possível rever até quatro disparos confirmados, com dano e vida restante. O resumo fica em memória e identifica intervalos com dados incompletos. O AR HARD procura coberturas alcançáveis e mantém um mapa local que acompanha o jogador. Consulte o [plano de validação](SUPER_PROMPT_0_5.md) e as [evidências por versão](Store/GooglePlay.md).

Protótipo de tiro em primeira pessoa para Android com ARCore. A câmera mostra o ambiente real e o jogo sobrepõe a Glock 17, soldados e drones. Os combates livres terminam em cinco eliminações. Na Operação Eco, defenda a base por 90 segundos.

## Como jogar

1. Abra a pasta no Unity 6000.4.5f1 com Android Build Support, SDK, NDK e OpenJDK. Abra a cena [Arena](Assets/Arena.unity). O jogo cria a câmera e os demais objetos ao entrar em Play.
2. No Android compatível com ARCore, permita a câmera. Jogue na vertical ou na horizontal com rotação automática. Em área livre e iluminada, fique parado e mire à frente na altura dos olhos para iniciar. Ao girar o celular, o laser aguarda uma nova leitura de profundidade. A rotação preserva a partida.
3. Escolha **Treino AR**, **Presencial**, **Online** ou **Cooperativo**. Em **Online** há Duelo 1x1, PvP Livre e Híbrido. Use o código de seis dígitos ou escolha Wi-Fi local. A partida rápida fica em PvP Livre. O híbrido reserva duas vagas para bots e todos competem entre si.
4. Gire o aparelho para mirar. Os soldados com identificação coral são bots. Os drones ciano representam outros jogadores. Toque em **Tiro** para disparar e no contador para recarregar. O carregador tem 17 disparos. A recarga automática leva 1,4 s. Três acertos eliminam um adversário com vida cheia. O retorno leva 2,5 s.
5. No Editor, arraste com o botão direito para mirar, use espaço para disparar e R para recarregar. A simulação usa fundo sólido.

## Qual modo usar com um amigo?

- **Mesma casa, mesma rede privada** — escolham **Presencial • Beta** para um duelo com posições relativas. Precisa de ARCore Depth nos dois celulares. Se não houver profundidade confiável, usem o Duelo 1x1 virtual.
- **Casas diferentes** — em **Online → Duelo 1x1**, um cria a sala e o outro digita o código. Os dois veem a mesma arena virtual orientada pela direção inicial de cada aparelho. Móveis e paredes locais não dão vantagem.
- **Contra os bots juntos** — em **Cooperativo**, criem uma sala privada online e entrem pelo mesmo modo. Mostrem o piso e mantenham o rastreamento. De dois a seis aliados enfrentam três ondas de dois bots. Eliminar os seis vence a missão. Na quarta morte da equipe os bots vencem. Não há fogo amigo. Com menos de dois aliados ativos o jogo aguarda a equipe.

### Duelo presencial

1. Usem a mesma versão, uma rede privada de confiança e um espaço bem iluminado. Escolham dois pontos fixos visíveis no mesmo piso, A e B, separados por 1 a 3 m. Fiquem parados em posições seguras de 1,5 a 7 m de distância entre si.
2. Um jogador cria a sala. O outro toca na sala encontrada ou informa o IP local e digita o PIN de seis números mostrado pelo anfitrião. O PIN evita entradas acidentais. Os pacotes UDP locais não têm criptografia nem autenticação forte.
3. Em cada tela, centralizem a mira em A, marquem e repitam em B. Confiram a ordem e as distâncias antes de confirmar. A define a origem e a direção A → B define a orientação. Uma diferença superior a 10 cm pausa a partida. Pontos invertidos podem ter o mesmo comprimento e exigem conferência visual.
4. Mirem apenas no drone virtual deslocado 82 cm para o lado do aparelho rival, nunca em pessoas. A profundidade no aparelho que dispara limita o alcance. Se faltar uma leitura válida, o tiro não causa dano. Cada celular comunica a visibilidade do drone ao parceiro. Não se compartilham imagens, malhas ou plantas da casa.
5. Em caso de desalinhamento, usem **Realinhar**. A perda do rastreamento ou da profundidade interrompe o combate. Essa calibração manual vale durante a sessão e não corrige automaticamente a deriva horizontal dos sensores.

## Operação Eco e ajustes

Em **Treino AR → Operação Eco**, mostre o chão, aguarde a leitura e toque em **Iniciar missão**. Fique parado, em área livre. A base tem três pontos de integridade. Acerte o bot indicado durante o aviso de dois segundos para interromper o ataque. O pulso inicial é gratuito. A cada 15 segundos você ganha uma unidade de energia, até duas. Gaste uma para destacar rastros visíveis por três segundos ou bloquear o próximo impacto em até cinco segundos. O relógio para quando o rastreamento necessário fica indisponível.

Em **Ajustes**, escolha o lado do tiro, reduza o movimento da arma e desligue o sangue. As preferências ficam no aparelho. Os sinais de pulso, alerta e vitória são três sequências originais de notas, controladas pelo botão de efeitos.

## Salas e partida rápida

Ao fim de um **Duelo 1x1**, os dois jogadores podem tocar em **Revanche** em até um minuto após o pedido. A nova rodada troca os lados virtuais e reinicia vida, munição e placar. Online, o jogo negocia uma nova sala privada porque a anterior já foi encerrada. Ambos precisam de uma versão com suporte a revanche.

Na aba **Online**, crie a sala e compartilhe o código de seis dígitos. No outro celular, digite o código e toque em **Entrar**. **Partida rápida** procura uma sala pública PvP ou abre uma para esperar outro jogador. As salas rápidas ficam separadas das privadas.

O modo online depende da implantação do serviço SignalR do Dingous em `wss://www.dingous.com.br/hubs/game/first-shoot`. O servidor identifica os participantes e retransmite pacotes AFS2 em JSON e Base64. Cada jogador recebe uma credencial temporária de reconexão na memória do aplicativo. O servidor reserva o lugar por 12 segundos após detectar a desconexão. As salas duram até 45 minutos em um único processo. Reiniciar o serviço encerra as salas. O anfitrião calcula os resultados, portanto uma versão adulterada do jogo pode afetar a partida.

Em **Wi-Fi local**, escolha uma sala detectada com as setas e toque no nome para entrar. Se o roteador bloquear a descoberta, informe o IPv4 do anfitrião. Use rede privada com comunicação entre dispositivos e UDP 38471 disponível. Este modo independe do servidor online.

## Arsenal e mira

No Android, toque em **Explorar e pegar armas**. Pare em um local livre, mostre o chão ou uma mesa e aguarde o reconhecimento de uma superfície horizontal. Mire na Glock a até 2,6 m e toque em **Pegar**. Volte ao menu para jogar com duas pistolas. Também é possível pegar uma durante a partida. As mãos alternam os disparos e compartilham o carregador de 17 tiros, a cadência e o dano. Sair da partida desfaz a coleta.

O jogo distribui até oito pontos de coleta conforme você mostra superfícies em diferentes cômodos, com pelo menos 2,7 m entre eles. São posições locais e temporárias. O jogo não classifica cômodos e não compartilha a planta da casa. Explore sem olhar para a tela ao caminhar e fique parado durante o combate.

**Laser ON/OFF** ativa a mira de profundidade. O ponto vermelho e a distância em metros dependem de uma leitura recente do ARCore Depth além do cano. A distância representa a superfície física na mira, mesmo quando há um adversário virtual na frente. A mira comum continua disponível sem profundidade no treino normal e no multiplayer. Só o treino HARD usa obstáculos para bloquear tiros. As faíscas âmbar acompanham os disparos, os impactos turquesa indicam dano confirmado em adversários e as partículas vermelhas nas bordas indicam dano recebido.

## Treino com mapeamento automático

No Android, escolha **Treino AR** e depois **Treino automático** ou **AR HARD** e mostre o chÃ£o e o espaÃ§o Ã  frente. A partida comeÃ§a automaticamente quando o AR encontra uma posiÃ§Ã£o livre. Os outros soldados entram conforme o espaÃ§o permite, atÃ© trÃªs. NÃ£o Ã© preciso tocar em Mapear, nivelar o aparelho ou voltar Ã  posiÃ§Ã£o de partida. Pare de mirar ao se deslocar. Jogue em um ambiente livre e iluminado, longe de escadas e de outras pessoas.

O AR avalia o piso até dez vezes por segundo. Para confirmar o primeiro plano, procura uma superfície horizontal de pelo menos 0,40 m², normalmente de 1,05 a 2,20 m abaixo da câmera, em três leituras consistentes. Os polígonos de piso adjacentes podem ser combinados. A altura dos olhos de cada soldado fica a 1,64 m do piso. Mesas, assentos e teto classificados são descartados, mas uma superfície elevada sem classificação ainda pode confundir o AR.

Mostre as passagens entre os cômodos para ampliar a área de patrulha. O jogo cria um mapa local temporário de um andar, com 34,56 m de lado, centrado no início da leitura. A grade de 18 cm considera oito faixas de altura. Cada observação alcança até 6 m. O mapa mantém áreas observadas fora da tela, respeita espaços desconhecidos e é descartado ao sair da partida ou quando o rastreamento perde a referência. Os bots procuram trajetos conectados, contornam superfícies e buscam abrigo ao receber dano. Só podem disparar depois de pelo menos 0,45 s com a linha de tiro livre.

O [ARCore Depth](https://developers.google.com/ar/develop/unity-arf/depth/developer-guide) informa a primeira superfície observada em cada direção. Vidro, reflexos, pouca luz, superfícies sem textura, objetos em movimento e áreas ainda não vistas limitam a detecção. No treino comum, após seis segundos sem profundidade, o jogo pode usar apenas o piso, sem oclusão de objetos. O AR HARD sempre exige profundidade. A partida pausa se a leitura necessária ficar desatualizada.

Na arena virtual, o PvP sem bots dispensa piso. Cada jogador de uma sala mista ou cooperativa precisa reconhecer o próprio chão e manter a câmera entre 1,22 e 2,06 m de altura, dentro dos 42 cm de deslocamento do protocolo. O jogo não compartilha mapas ou imagens da casa. Os bots patrulham cômodos apenas no treino individual.

## O que aparece em cada celular

O anfitrião é P1 e o primeiro convidado é P2. Cada jogador vê sua identificação no canto superior esquerdo e a do adversário sobre o avatar. Ao tocar em **Tiro**, o clarão e o recuo são locais. A mira muda para ciano somente após a confirmação do anfitrião.

Se P1 acerta P2 com a vida cheia, P1 vê **ACERTO EM P2 −34 • 66 DE VIDA**. P2 vê as bordas vermelhas, **P1 ATINGIU VOCÊ −34** e o contador de vida cai para 66. Os avisos exibem o último impacto de cada tipo. O golpe fatal informa a eliminação nos dois aparelhos. Quem morreu vê o sangue escorrer por 2,5 segundos e ouve uma composição original de 2,25 segundos. Use **MÚSICA ON/OFF** para alternar o áudio de derrota. A eliminação final também exibe a animação antes do placar.

Os dois celulares precisam da mesma versão do jogo. O protocolo binário AFS2 atende a arena virtual. Cada comando base ocupa 64 bytes e cada atualização de partida ocupa 20 bytes mais 80 por participante, antes dos cabeçalhos de rede. No X1 por Wi-Fi, o pareamento pode acrescentar 16 bytes para reconhecer a sessão. Use uma rede de confiança.

O cliente guarda até seis ações e repete a mais antiga com a mira e a origem do disparo até receber a atualização correspondente. Ações pendentes expiram em um segundo. O anfitrião envia o estado periodicamente e antecipa o envio após disparos aceitos, dano ou retorno. Ele ignora duplicatas e consulta o histórico de posições por até 150 ms. Se o registro já expirou, usa a posição atual. Atrasos maiores ou perdas prolongadas ainda podem afetar o resultado.

O presencial usa o protocolo AFS3 exclusivo da rede local. São 80 bytes por comando e 200 por atualização de dois participantes. O anfitrião calcula a interseção com o drone e usa a posição recente da rodada indicada pelo cliente. Descarta disparos remotos com referência vencida em vez de aplicar dano com uma posição nova. O alcance depende da leitura informada pelo aparelho que atirou. O cooperativo reutiliza o servidor de salas mistas e separa comandos e placar por marcadores no protocolo AFS2.

## Implementação e limites

O anfitrião calcula acertos, cadência, vida, retorno e resultado. Na arena virtual, os clientes enviam direção, deslocamento relativo limitado a 42 cm, comandos e números de sequência. A rede não transmite imagens da câmera. O protocolo UDP não tem autenticação nem criptografia. Use somente em rede confiável. A sala termina quando o anfitrião sai.

Cada jogador vê a arena virtual calibrada pela própria direção inicial. Os soldados se orientam para a câmera de cada participante. Nas salas virtuais não há âncora física compartilhada, detecção de pessoas ou oclusão por paredes reais. Os bots se deslocam lateralmente e atacam jogadores por probabilidade. A área de acerto aproxima cabeça, tronco e pernas. Inicie outra partida pelo menu para recalibrar a direção.

O projeto usa o renderizador integrado e Input Manager legado. A configuração de XR pode ser reaplicada pelo menu **Tools > Arena > Configurar ARCore**. O método de Editor `ImportCheck.Validate` confere a malha e o material e compila os scripts Android em Library/ArenaScripts sem criar APK. A validação em aparelhos físicos deve incluir permissão da câmera, rastreamento, enquadramento e partidas entre dispositivos.

## Som de combate

**SOM ON/OFF** controla os efeitos de combate separadamente da música de derrota e salva a preferência no aparelho. Há três variações de disparo, recarga de 1,4 s, coleta de arma, confirmação de acerto, eliminação, dois impactos de dano recebido e impacto contra cobertura no HARD. A Glock dupla alterna os lados do som. Os disparos dos adversários usam a posição do personagem virtual e a orientação da câmera. Fones estéreo ajudam a identificar a direção.

Os dez efeitos ficam em `Assets/Resources/CombatAudio` em PCM mono de 16 bits a 48 kHz. Para recriá-los, execute `python Tools/pack_combat_audio.py` com NumPy e SoundFile. O script recorta, filtra e combina as gravações de `Originals/CombatAudio`. Os sons da pistola são uma adaptação de disparos de calibre .22.

### Gravações originais

Os materiais abaixo foram disponibilizados no OpenGameArt sob [CC0](https://creativecommons.org/publicdomain/zero/1.0/).

- [Gunshots](https://opengameart.org/content/gunshots), de kurt, arquivo `22 Pistol.wav`.
- [Gun reload sounds](https://opengameart.org/content/gun-reload-sounds), de SpringySpringo, arquivo `gunreload1.wav`.
- [Gun Reload Sound Effects](https://opengameart.org/content/gun-reload-sound-effects), de Brian MacIntosh (BMacZero), arquivos `singlebullet1.wav` e `clipload2.wav`.
- [Metal Impact Sounds](https://opengameart.org/content/metal-impact-sounds), de BMacZero, arquivos `clink2.wav`, `thud2.wav` e `thud3.wav`.
- [37 hits/punches](https://opengameart.org/content/37-hitspunches), de Independent.nu, publicado por qubodup, arquivos `hit03.mp3.flac` e `hit06.mp3.flac`.

## Arte

[Glock-17 de rg.royalgaming1 no Meshy](https://www.meshy.ai/pt-BR/posts/019d4448-3c8b-7b72-933a-80dddd856d44), modelo comunitário indicado como CC0 na página em 17/12/2026. Foi reutilizado um modelo existente. A indicação CC0 se refere ao conteúdo do autor e não concede direitos sobre marcas de terceiros.

O [ZIP original](Originals/Meshy_AI_Glock_17_20260331_texture_fbx.zip) tem SHA-256 `AC1C5388770DF3101B5AA260AEC656C02A170A09C944B3C149C8A9BF8ACAD762`. O FBX está em Assets/Resources/Pistol.fbx e os mapas de cor, normal, metal e rugosidade em Assets/Resources/Glock. O importador limita as texturas a 1024 px. A montagem alinha o modelo à câmera e aplica recuo, clarão e movimento de recarga. Os drones e a interface são originais.

## Personagens do modo bots

Os bots 1 e 3 usam o soldado de BAMEN, com tonalidades diferentes. O bot 2 usa o traje de DanlyVostok. O treino inclui até três bots conforme o espaço livre e o modo misto inclui os dois primeiros. Os personagens usam a mesma pose de mira combinada com animações laterais. A Glock é posicionada na pose de mira com recuo e clarão a cada ataque.

Os arquivos originais vieram do [acervo de personagens do projeto 3d-fps](https://github.com/cktang88/3d-fps/tree/a419182a64e71af864233a0122cf9914eec34ec0/public/assets/models/characters), conforme os [créditos da distribuição](https://github.com/cktang88/3d-fps/blob/a419182a64e71af864233a0122cf9914eec34ec0/README.md#credits--licences).

- [Military Soldier](https://sketchfab.com/3d-models/free-military-soldier-rigged-e9c56308a67d4a3db62e914fafa4d198) de BAMEN, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). O [GLB com o esqueleto e clipes](Originals/Bots/soldier.glb) tem SHA-256 `6F229176B1CA49FF33605718EBFCCA7FCEE8F65D6D311CE3C86693DF9310D2D7`.
- [Military tactical suit](https://sketchfab.com/3d-models/military-tactical-suit-lowpolygameready-ef698ce36b1545a78ce592dd3db4c7ed) de DanlyVostok (1799danly), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). O [GLB do traje](Originals/Bots/soldier_tac.glb) tem SHA-256 `1E0AF96221EE96AC673CCA6A57B6E3CD70060E85A4F496A62EF8B0E03E204100`.
- O tronco usa a pose da Universal Animation Library de [Quaternius](https://quaternius.com), CC0. Os braços usam o trecho de arma erguida de Lower Weapon Look Raise, adaptado à Glock. A patrulha e o deslocamento lateral usam Quick Walk e Casual Walk. [Origem e adaptação dos três movimentos do Meshy](Originals/Bots/Meshy/README.md). Os modelos medem aproximadamente 1,80 m em posição de mira. Os movimentos 100STYLE de Ian Mason, Sebastian Starke e Taku Komura ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)) permanecem nos GLBs originais.

Para reconstruir `Assets/Resources/Operators.squad`, execute `python Tools/pack_bots.py` com Blender, NumPy e Pillow. A conversão adapta os pivôs e pesos ao esqueleto compartilhado e ajusta o contato das solas com o piso por uniforme. O importador gera duas malhas e oito clipes. A validação do Unity amostra cada clipe 48 vezes e verifica o comportamento diante de obstáculos simulados.

## E2E local no Unity

O método de editor `Arena.RunE2E` abre a cena do jogo em Play Mode, executa treino, sala mista e duelo com dois controladores no mesmo processo e sockets UDP em 127.0.0.1. Ele usa a porta 38471, requer um dispositivo gráfico e testa os comandos diretamente nos controladores. A captura da câmera e as verificações por pixel dos efeitos são independentes da interface de toque.

Em Windows, para uma execução autorizada, inicie o editor em baixa prioridade com afinidade de um núcleo, áudio desligado e os argumentos `-batchmode -force-d3d11 -noaudio -disableAudio -job-worker-count 1 -buildTarget Android -projectPath "<pasta do projeto>" -executeMethod Arena.RunE2E -logFile "<caminho do log>"`. O próprio teste encerra o editor. Não passe `-quit` ou `-nographics`. Confira a linha `[E2E] PASS`, o código de saída zero e as imagens em `Logs/`. A simulação não avalia ARCore físico, toques, latência entre aparelhos, reprodução de áudio ou desempenho em Android.

## Verificação por modo

Consulte o [prompt de revisão e acabamento](SUPER_PROMPT.md). A opção de ambiente `FSAR_PRIVATE_ONLINE=1` acrescenta ao E2E os cenários de duelo, PvP, híbrido e cooperativo em salas privadas no serviço Dingous. Essas partidas usam dois clientes do jogo e uma tentativa de entrada extra no duelo. Por padrão o teste não usa o servidor público.

## Empunhadura em primeira pessoa

O [superprompt de primeira pessoa](SUPER_PROMPT_PRIMEIRA_PESSOA.md) descreve a direção visual e os critérios de revisão. As luvas e mangas são adaptações do [Military tactical suit](https://sketchfab.com/3d-models/military-tactical-suit-lowpolygameready-ef698ce36b1545a78ce592dd3db4c7ed) de DanlyVostok, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Mantivemos o GLB original em `Originals/Bots/soldier_tac.glb`. A Glock continua usando o FBX do Meshy.

Para regenerar os recursos, use `python Tools/pack_grip.py` com NumPy e Pillow. O script extrai a luva direita e a manga, ajusta as falanges ao cabo, espelha a pose de apoio, recorta o atlas do traje e cria um carregador visual simplificado. O Unity importa cada arquivo `.grip` como uma malha. As articulações dos dedos ficam fixas em cada pose. A animação move o conjunto, a mão de apoio e o carregador pelo tempo de recarga da partida.
