# SK80 Studio

Programa para Windows que configura o teclado Womier SK80, incluindo a telinha. Substitui o programa original da Womier.

![Editor da telinha](docs/telinha-gif.png)

## O que faz

- **Telinha:** abre GIF, PNG, JPG ou BMP e recorta para encher os 160×96 pontos. Dá para aproximar em todos os modos, cortar o começo e o fim do GIF, mudar a velocidade, montar apresentações com várias imagens e criar textos.
- **Luz:** 19 efeitos com simulação no desenho do teclado, mais cores por tecla.
- **Teclas:** troca a função de cada tecla, no uso normal e com Fn.
- **Macros:** captura teclas e cliques com as pausas, e deixa editar cada passo.
- **Ajustes:** descanso da luz, modo jogo, Fn que liga e desliga, tempo de resposta e relógio da telinha.

![Efeitos de luz](docs/luz-efeito.png)

![Troca de teclas](docs/teclas.png)

## Como usar

Precisa de Windows 10 ou 11 e do [.NET 10 SDK](https://dotnet.microsoft.com/download) para compilar.

```powershell
dotnet publish src/App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o SK80Studio-app
```

Depois abra `SK80Studio-app/SK80Studio.exe`, com o teclado ligado pelo cabo e o programa da Womier fechado.

## Limites conhecidos

- Os efeitos mostrados na tela são uma simulação aproximada. O desenho exato fica dentro do teclado.
- O protocolo foi levantado a partir do programa original. [PROTOCOLO.md](PROTOCOLO.md) descreve os comandos e o que já foi visto em um teclado real.
- O programa não atualiza o firmware.

## Organização do código

| Pasta | Conteúdo |
|---|---|
| `src/Core` | Protocolo USB e comunicação com o teclado |
| `src/App` | Interface em WPF, sem bibliotecas de terceiros |
| `src/Tests` | Testes do protocolo: `dotnet run --project src/Tests` |
| `src/Shots` | Confere a interface e fotografa as telas |

Projeto independente, sem ligação com a Womier.
