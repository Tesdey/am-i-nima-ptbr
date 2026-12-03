# AM I NIMA em português do Brasil

Tradução de fãs para a edição Steam de **AM I NIMA** no **Windows de 64 bits**, build **27021442**. O instalador aplica a tradução à instalação existente. Depois, o botão **Jogar** da Steam abre essa mesma instalação.

## Download e instalação

1. Baixe [Am-I-Nima-PTBR-Steam-r23.zip](https://github.com/Tesdey/am-i-nima-ptbr/releases/download/r23/Am-I-Nima-PTBR-Steam-r23.zip). Veja [as notas e o resultado do teste na Release r23](https://github.com/Tesdey/am-i-nima-ptbr/releases/tag/r23).
2. Feche o jogo, extraia o ZIP e execute **Instalar-Am-I-Nima-PTBR-Steam.exe**.
3. Confira a pasta detectada e clique em **Instalar PT-BR e jogar**.
4. Nas próximas sessões, abra o jogo pela biblioteca da Steam. Se precisar escolher o idioma no menu, selecione **English** para exibir o português.

A cópia de segurança usa cerca de 790 MB. Reserve 1,7 GB livres para a instalação e a restauração, que também usam espaço temporário.

## Voltar ao original

Execute o mesmo instalador e clique em **Restaurar arquivos originais**. Uma atualização ou verificação de integridade pela Steam pode repor os arquivos originais. Confira a compatibilidade da build antes de aplicar o patch novamente.

## Código do instalador

Os três arquivos C# implementam a seleção da pasta, a interface e a aplicação ou restauração dos cinco arquivos modificados. O arquivo binário patch.gz contém as diferenças usadas pelo instalador. É necessária uma instalação compatível do jogo para aplicar a tradução.

Para compilar no Windows com o compilador do .NET Framework 4.x, abra o PowerShell na raiz do repositório e execute o comando abaixo.

~~~powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /out:Instalar-Am-I-Nima-PTBR-Steam.exe /resource:patch.gz,patch.gz /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Nucleo.cs Integrado.cs JanelaSteam.cs
~~~

Tradução não oficial. A revisão de todas as rotas ainda está em andamento. Ao relatar um erro, informe a cena ou inclua uma captura.