# Protocolo USB do Womier SK80

Levantado a partir do código do programa original (Womier-SK80 Driver V1.0), para fazer o SK80 Studio conversar com o teclado. Só a leitura de cores (`04 F5`) foi vista funcionando em um teclado real até agora; o resto vem da leitura do código.

## Canais

USB `05AC:024F`, modelo interno RKGK890 (K870T), 81 teclas.

| Canal | Usage page | Uso |
|---|---|---|
| Controle | `0xFF13` | Feature reports de 64 bytes (65 com o report ID 0) |
| Telinha | `0xFF68` | Blocos de saída de 4096 bytes, resposta de 64 bytes |

Depois de cada comando, lê-se um feature report: byte 3 igual a 1 é confirmação e `0xFF` é ocupado (enviar de novo). Os dados seguem em pacotes de 64 bytes sem cabeçalho.

## Comandos

Todos começam com `04`. `[n]` é a posição do byte no pacote.

| Comando | Função | Parâmetros |
|---|---|---|
| `18` | Começar | |
| `02` | Encerrar | |
| `F0` | Aplicar | |
| `13` | Iluminação | `[8]`=1 |
| `23` | Gravar cor por tecla | `[8]`=9 |
| `20` | Cores ao vivo, sem gravar | `[8]`=8 |
| `F5` | Ler cores | `[8]`=9 |
| `11` / `27` | Teclas, camada normal / Fn | `[8]`=9 |
| `19`, depois `15` | Macros | `[8]`=pacotes |
| `17` | Ajustes | `[2]`=1, `[8]`=1 |
| `28` | Relógio | `[8]`=1 |
| `72` | Telinha | `[2]`=posição, `[8..9]`=blocos, little-endian |

Os comandos de atualização de firmware existem no programa original, mas não foram estudados e o SK80 Studio não os usa.

## Dados

Os blocos de controle terminam com `AA 55`.

**Iluminação.** `[0]` efeito, `[1..3]` RGB, `[8]` cores variadas, `[9]` brilho 0 a 5, `[10]` velocidade 0 a 5, `[11]` direção, `[14..15]` `AA 55`. Efeitos: 0 desligado, 1 Static, 2 SingleOn, 3 SingleOff, 4 Glittering, 5 Falling, 6 Colourful, 7 Breath, 8 Spectrum, 9 Outward, 10 Scrolling, 11 Rolling, 12 Rotating, 13 Explode, 14 Launch, 15 Ripples, 16 Flowing, 17 Pulsating, 18 Tilt, 19 Shuttle, `0x80` cor por tecla.

**Cor por tecla.** 576 bytes; em `índice × 4` ficam `{índice, R, G, B}`; `AA 55` em 574. No modo ao vivo as entradas vão em sequência, em 8 pacotes.

**Teclas.** 4 bytes em `índice × 4`; `AA 55` em 574; um pacote vazio no fim.

| Tipo | Significado | Bytes seguintes |
|---|---|---|
| 0 | Função de fábrica | |
| 1 | Mouse | ação |
| 2 | Tecla | modificadores, código HID |
| 3 | Multimídia | código, little-endian |
| 5 | Desativada | `03` |
| 6 | Macro | número, modo (0 a 2), repetições |

**Macros.** Tabela de 100 posições de 4 bytes, conteúdo a partir de 400, no máximo `0xE00` bytes no total. Cada macro tem 8 bytes de cabeçalho com o número de eventos, e cada evento tem 4: pausa (2 bytes, little-endian), código e ação (`B0` aperta tecla, `30` solta tecla, `90` aperta mouse, `10` solta mouse, `50` só pausa).

**Ajustes.** `[1]` modo jogo, `[2]` bloqueia Alt+Tab, `[3]` Alt+F4, `[4]` Win, `[5]` Fn liga e desliga, `[6]` descanso (0 nunca, 1 um minuto, 2 cinco, 3 trinta), `[8]` tempo de resposta 1 a 5, `AA 55` em 62.

**Relógio.** `00`, posição, `5A`, ano (dois dígitos), mês, dia, hora, minuto, segundo, `AA 55` em 62.

**Telinha.** Cabeçalho de 256 bytes preenchido com `FF`: `[0]` número de quadros (até 255), `[1+i]` tempo do quadro dividido por 2 ms. Depois, cada quadro com 160×96 pixels em RGB565 little-endian (30.720 bytes). O total é completado com `FF` até fechar blocos de 4096 bytes, e cada bloco tem a própria resposta. O programa original usa a posição na lista, a partir de 1; o SK80 Studio usa sempre a 1.
