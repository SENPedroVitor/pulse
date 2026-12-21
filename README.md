# Pulso

Monitor de desempenho para jogos no Windows x64, em C# com Windows Forms.

## Compilar e usar

Com o compilador do .NET Framework 4.x disponível em Framework64, execute `build.cmd` e abra `Pulso.exe`. Abra o jogo, clique em **Atualizar**, selecione o processo e pressione **Start**. Use **Stop** para encerrar. Para iniciar automaticamente, cadastre o executável e mantenha o Pulso aberto ou minimizado na bandeja.

O histórico CSV e a lista de jogos ficam em `%LOCALAPPDATA%\PulsoFPS`. A busca opcional de requisitos envia o título e o ID selecionado à Steam. Alguns jogos não informam requisitos recomendados.

## Métricas e limitações

- CPU e RAM do processo são amostradas a cada segundo. GPU, VRAM e temperatura são globais da primeira GPU NVIDIA via NVML. Não há leitura de temperatura da CPU.
- FPS e frametime dependem do PresentMon em `C:\Program Files\NVIDIA Corporation\FrameViewSDK\bin\PresentMon_x64.exe` com suporte a `--v1_metrics`. Pode ser necessário usar **Modo admin**. A captura em jogo real ainda precisa de validação.
- O gráfico usa intervalos entre apresentações da cadeia mais ativa em cada lote. O P99 é por lote. Um traço na tela ou -1 no CSV indica dado ausente.
- Picos podem ter várias causas. Repita a mesma cena e altere uma configuração por vez. O programa não mede diretamente compilação de shaders ou transferências de texturas.
