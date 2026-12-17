# First Shoot AR

Protótipo de tiro em primeira pessoa para Android com ARCore. A câmera mostra o ambiente real e o jogo sobrepõe a Glock 17 e os drones. A partida é individual, todos contra todos, até cinco eliminações.

## Como jogar

1. Abra a pasta no Unity 6000.4.5f1 com Android Build Support, SDK, NDK e OpenJDK. Abra a cena [Arena](Assets/Arena.unity). O jogo cria a câmera e os demais objetos ao entrar em Play.
2. No Android compatível com ARCore, permita a câmera. Mantenha o aparelho na horizontal, em área livre e iluminada. Fique parado, com a câmera voltada para um espaço vazio na altura dos olhos ao iniciar. Cada participante pode jogar de um local diferente na mesma rede.
3. Escolha **Iniciar treino** para enfrentar três bots. Para hospedar, escolha **Só jogadores** ou **Jogadores + bots**. Nos outros aparelhos, informe o IPv4 do anfitrião e toque em **Entrar**. Use uma rede Wi-Fi privada com comunicação entre dispositivos e UDP 38471 disponível. Há oito vagas ao todo, incluindo anfitrião e bots. O modo misto reserva duas para bots.
4. Gire o aparelho para mirar nos drones. Ciano identifica outros jogadores e coral identifica bots. Toque em **Tiro** para disparar e no contador para recarregar. O carregador tem 17 disparos. A recarga automática leva 1,4 s. Três acertos eliminam um drone com vida cheia. O retorno leva 2,5 s.
5. No Editor, arraste com o botão direito para mirar, use espaço para disparar e R para recarregar. A simulação usa fundo sólido.

## O que aparece em cada celular

O anfitrião é P1 e o primeiro convidado é P2. Cada jogador vê sua identificação no canto superior esquerdo e a do adversário sobre o drone. Ao tocar em **Tiro**, o clarão e o recuo são locais. A mira muda para ciano somente após a confirmação do anfitrião.

Se P1 acerta P2 com a vida cheia, P1 vê **ACERTO EM P2 −34 • 66 DE VIDA**. P2 vê as bordas vermelhas, **P1 ATINGIU VOCÊ −34** e o contador de vida cai para 66. Os avisos exibem o último impacto de cada tipo. O golpe fatal informa a eliminação nos dois aparelhos. Quem morreu vê o sangue escorrer por 2,5 segundos e ouve uma composição original de 2,25 segundos. Use **MÚSICA ON/OFF** para alternar o áudio de derrota. A eliminação final também exibe a animação antes do placar.

Os dois celulares precisam da mesma versão do jogo. O protocolo binário AFS2 substitui o anterior. Cada comando ocupa 64 bytes e cada atualização de partida ocupa 20 bytes mais 80 por participante, antes dos cabeçalhos de rede. O anfitrião envia o estado periodicamente e antecipa o envio após disparos aceitos, dano ou retorno. O comando repete o último disparo com sua mira e posição originais. O anfitrião ignora duplicatas e consulta o histórico de posições por até 150 ms. Se o registro já expirou, usa a posição atual. Atrasos maiores ou perdas prolongadas ainda podem afetar o resultado.

## Implementação e limites

O anfitrião calcula acertos, cadência, vida, retorno e resultado. Os clientes enviam direção, deslocamento relativo limitado a 42 cm, comandos e números de sequência. A rede não transmite imagens da câmera. O protocolo UDP não tem autenticação nem criptografia. Use somente em rede confiável. A sala termina quando o anfitrião sai.

Cada jogador vê a arena virtual calibrada pela própria direção inicial. Os drones representam os adversários. Não há âncora física compartilhada, detecção de pessoas, oclusão por paredes reais, pareamento pela internet ou servidor externo. Os bots oscilam e atacam jogadores por probabilidade. Inicie outra partida pelo menu para recalibrar.

O projeto usa o renderizador integrado e Input Manager legado. A configuração de XR pode ser reaplicada pelo menu **Tools > Arena > Configurar ARCore**. O método de Editor `ImportCheck.Validate` confere a malha e o material e compila os scripts Android em Library/ArenaScripts sem criar APK. A validação em aparelhos físicos deve incluir permissão da câmera, rastreamento, enquadramento e partidas entre dispositivos.

## Arte

[Glock-17 de rg.royalgaming1 no Meshy](https://www.meshy.ai/pt-BR/posts/019d4448-3c8b-7b72-933a-80dddd856d44), modelo comunitário indicado como CC0 na página em 17/12/2026. Foi reutilizado um modelo existente. A indicação CC0 se refere ao conteúdo do autor e não concede direitos sobre marcas de terceiros.

O [ZIP original](Originals/Meshy_AI_Glock_17_20260331_texture_fbx.zip) tem SHA-256 `AC1C5388770DF3101B5AA260AEC656C02A170A09C944B3C149C8A9BF8ACAD762`. O FBX está em Assets/Resources/Pistol.fbx e os mapas de cor, normal, metal e rugosidade em Assets/Resources/Glock. O importador limita as texturas a 1024 px. A montagem alinha o modelo à câmera e aplica recuo, clarão e movimento de recarga. Os drones e a interface são originais.
