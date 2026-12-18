# First Shoot AR no Google Play

## Versão 0.4.0 (código 4) · 18 de dezembro de 2026

O [Play Console](https://play.google.com/console/) confirmou uma mudança enviada para revisão no teste fechado Alpha, com distribuição a 100% da faixa após aprovação. A versão ficou em análise com verificações rápidas em andamento. O Console confirmou o anexo de símbolos nativos, 1.815 telefones e 234 tablets compatíveis, sem perda de dispositivos na comparação. O único aviso de validação foi a ausência de arquivo de desofuscação R8/ProGuard.

- E2E no Unity com áudio desativado e salas privadas online. As 158 verificações passaram, incluindo o encaixe da Glock nos dois punhos de cada soldado, recarga, duelo, partida mista, cooperativo e alinhamento presencial com profundidade simulada. Evidências locais em `Build/E2E-4`. A execução usou controladores simulados, sem medir o desempenho físico de dois aparelhos.
- Pacote ARM64 com SDK de destino 36, assinatura conferida contra a versão 1 e validação pelo bundletool. SHA-256 `5E2B7DE6ADC9912AAE3F0824E43EC1D56DE98DAC8BD31B247693B2F956932CEA`. Os identificadores das bibliotecas nativas conferem com os símbolos em `FirstShootAR-4-symbols.zip`.

A política de privacidade foi atualizada no site da Dingous com os dados trocados no Presencial Beta e a indicação de que o Cooperativo usa a conexão online. O conteúdo público conferiu com o arquivo local, SHA-256 `04B26481C1D441D2DDA55C321EBC9AC5BE102AC2CAA0E8B75060F58538CFECA4`. As [notas da versão](pt-BR.md) descrevem os novos modos e os botões arredondados.

## Versão 0.3.0 (código 3) · 17 de dezembro de 2026

Em 18 de dezembro, o Console confirmou a versão 3 (0.3.0) disponível para os testadores selecionados no teste fechado Alpha.

O Google Play confirmou o envio de uma mudança para revisão em **Teste fechado – Alpha**. A tela indicou **Alterações em análise**, com lançamento completo para os testadores elegíveis após aprovação. Na consulta, a 0.2.0 continuava disponível. A cobertura de 1.816 telefones e 234 tablets foi mantida.

- AAB ARM64 validado com bundletool e assinatura conferida com a chave de upload anterior. SHA-256 `3ABFAEAAB7E463D775910AECADDD05DD336412A8B465F2BAD761C59EF95E9600`.
- Símbolos nativos conferidos com as duas bibliotecas e anexados à versão no Console. O único aviso foi sobre a ausência do arquivo de desofuscação R8/ProGuard.
- O E2E silencioso no Unity passou em 124 verificações. Incluiu a missão Eco com tempo acelerado em parte dos cenários, duelo e revanche com dois clientes simulados em UDP local e no serviço online, PvP, híbrido, entrada e saída de exploração e profundidade simulada em AR HARD. Para a revanche online o teste definiu o resultado final após tiros nas duas direções. O duelo local percorreu as cinco eliminações.
- A validação incluiu 90 combinações do HUD, importação e scripts Android. Evidências locais em `Build/E2E-3`. Permanecem sem medição nesta versão o desempenho sustentado no aparelho, a coleta física, a patrulha entre cômodos reais e o duelo entre duas pessoas em celulares distintos.

## Versão 0.2.0 (código 2) · 17 de dezembro de 2026

O Google Play confirmou uma mudança enviada para revisão na faixa de teste fechado Alpha, com lançamento para 100% dos testadores elegíveis após aprovação. A versão 1 já aparecia disponível para os testadores selecionados. A cobertura permaneceu em 1.816 modelos de telefone e 234 de tablet.

- SHA-256 do AAB assinado em ARM64 `AC46B670288DF296BC888BF1DACEEE257A3A08C20AFE5C79156E22B13742D64E`. O Console confirmou os símbolos nativos anexados. Restou o aviso de ausência de arquivo de desofuscação R8/ProGuard.
- E2E em simulação no Unity com áudio desativado, 56 verificações aprovadas. Evidências locais em `Build/E2E-2`. Sem validação de câmera ou profundidade em celulares físicos.
- A publicação do servidor Dingous incluiu o código `80b39745`. Dez verificações locais e cinco em uma sala privada no servidor público via WebSocket passaram com clientes simulados. A API e as páginas verificadas voltaram a responder após erros temporários durante a inicialização.
- [Notas da versão](pt-BR.md) e [política de privacidade atualizada](privacidade.html). A política publicada foi conferida com o arquivo local.

## Histórico da versão 0.1.0

Em 17 de dezembro de 2026, a Dingous enviou a versão Android 0.1.0 (código 1) para análise no teste fechado Alpha. O Console confirmou o envio para revisão. A aprovação e a disponibilidade para os testadores dependem do Google Play.

- Pacote `br.com.dingous.arenaar`, ARM64, Android API 26 a partir da instalação, SDK alvo 36. Exige ARCore e câmera, com profundidade opcional.
- Público de 16 a 17 anos e de 18 anos ou mais. ClassInd 16 anos por violência no Brasil e PEGI 16 na Europa.
- Sete grupos de teste autorizados e 178 países ou regiões. Sem convites diretos.
- [Participação de testadores elegíveis após liberação](https://play.google.com/apps/testing/br.com.dingous.arenaar)
- [Política de privacidade](https://www.dingous.com.br/Games/CapivaraWorld/first-shoot-ar-privacidade.html) hospedada como um arquivo HTML separado no diretório estático já servido pela Dingous. Ao trocar o diretório publicado de Capivara World, preservar esse arquivo e conferir que a URL continua servindo [o conteúdo original](privacidade.html).
- SHA-256 do AAB enviado `E8157B25E5815EBC351F1F55CBBD69D069E623D486097155A9485BFB01FA4D9B`.

O Play Console aceitou o pacote com avisos sobre símbolos nativos e arquivo de desofuscação. As capturas da ficha vieram da simulação Unity. A submissão não incluiu nova rodada de testes em celular.
