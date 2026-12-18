# Movimentos dos soldados

FBXs originais da biblioteca de movimentos predefinidos do Meshy da conta do usuário. As caminhadas vêm do acervo local `CapivaraWorldGame/SourceAssets/Meshy/CapybaraMotions`, exportado em 27/10/2026. Em 18/12/2026 exportamos “Baixar arma, olhar, levantar” no rig Nilo. O arquivo `manifest.json` preserva os registros e seus SHA-256. Não há declaração de domínio público ou CC0. A origem é o acervo do titular da conta, sob os termos do Meshy. Os arquivos brutos ficam fora do pacote do jogo.

| Arquivo original, MeshyRig sem pele a 30 fps | Uso nos dois soldados |
| --- | --- |
| Quick_Walk.fbx | Marcha à frente para patrulha e passo à esquerda |
| Casual_Walk.fbx | Passo à direita |
| Lower_Weapon_Look_Raise.fbx | Trecho com a arma erguida para os braços em todas as poses |

As caminhadas originais avançam em linha reta. A adaptação lateral usa a trajetória dos tornozelos, a direção dos joelhos e a rotação dos pés dos FBXs. O tronco mantém a pose do soldado original. O trecho de arma erguida une o final e o início do clipe do Meshy. A trajetória do punho e as direções dos braços guiam a cinemática inversa. As falanges seguem os pontos da Glock definidos em `Tools/grip_points.py`. O jogo mantém apenas as curvas já adaptadas aos soldados, sem a malha dos personagens usados para exportar.

Na patrulha, `Forward` e `ScoutForward` mantêm a passada de `Quick_Walk` no eixo local +Z e o balanço lateral dos tornozelos, com amplitude ajustada às proporções de cada perna. A animação é executada no lugar. A navegação controla o deslocamento do soldado. Esses dois clipes vêm após os seis clipes de mira e deslocamento lateral no arquivo final.

Para reproduzir, instalar NumPy e Pillow no Python e disponibilizar Blender 4.5 no PATH ou indicar o executável na variável de ambiente `BLENDER`. Rodar `python Tools/pack_bots.py` da raiz. O script chama Blender em segundo plano sem áudio, extrai uma passada por arquivo, ajusta as articulações à proporção dos soldados e calcula o contato com o piso separadamente em cada malha. O resultado é `Assets/Resources/Operators.squad`. Os FBXs de origem são somente lidos.
