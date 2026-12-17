# Movimentos dos soldados

FBXs originais da biblioteca de movimentos predefinidos do Meshy da conta do usuário. Foram reutilizados do acervo local `CapivaraWorldGame/SourceAssets/Meshy/CapybaraMotions`, exportado em 27/10/2026. O arquivo `manifest.json` preserva os registros originais dos dois arquivos e seus SHA-256. Não há declaração de domínio público ou CC0. A origem é o acervo do titular da conta, sob os termos do Meshy. Os arquivos brutos ficam fora do pacote do jogo.

| Arquivo original, MeshyRig sem pele a 30 fps | Uso nos dois soldados |
| --- | --- |
| Quick_Walk.fbx | Marcha à frente para patrulha e passo à esquerda |
| Casual_Walk.fbx | Passo à direita |

As ações originais são caminhadas para frente. A adaptação lateral usa a trajetória dos tornozelos, a direção dos joelhos e a rotação dos pés dos FBXs. A pose de mira do tronco e a pose parada vêm do soldado original. Não foram importadas malhas de capivara.

Na patrulha, `Forward` e `ScoutForward` mantêm a passada de `Quick_Walk` no eixo local +Z e o balanço lateral dos tornozelos, com amplitude ajustada às proporções de cada perna. A animação é executada no lugar. A navegação controla o deslocamento do soldado. Esses dois clipes vêm após os seis clipes de mira e deslocamento lateral no arquivo final.

Para reproduzir, instalar NumPy e Pillow no Python e disponibilizar Blender 4.5 no PATH ou indicar o executável na variável de ambiente `BLENDER`. Rodar `python Tools/pack_bots.py` da raiz. O script chama Blender em segundo plano sem áudio, extrai uma passada por arquivo, ajusta as articulações à proporção dos soldados e calcula o contato com o piso separadamente em cada malha. O resultado é `Assets/Resources/Operators.squad`. Os FBXs de origem são somente lidos.
