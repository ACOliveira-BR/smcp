# Suno MCP Proof of Concept — Fase 2 (Portatil via GitHub Actions)

Projeto minimo em C# (.NET 10) usando o SDK oficial `ModelContextProtocol.Core` para:
1. Conectar em `https://api.suno.com/mcp` via Streamable HTTP.
2. Executar o fluxo oficial OAuth/PKCE no navegador padrao (sem pedir senha nem ler cookies).
3. Descobrir dinamicamente as ferramentas (`tools/list`) e salvar os esquemas reais em `mcp-poc-report.json`.
4. Opcionalmente executar uma chamada de consulta somente leitura para validar o retorno real do servidor.

## Como gerar o `.exe` portatil sem instalar .NET
1. Suba os arquivos deste ZIP para um repositorio no GitHub (incluindo a pasta `.github/workflows/build-poc.yml`).
2. Aguarde o workflow `Build Suno MCP PoC (Portable Single-File x64)` concluir na aba **Actions**.
3. Baixe `SunoMcpPoc_Portable_x64.zip` em **Actions -> Artifacts** ou em **Releases**.
4. Extraia o `SunoMcpPoc.exe` no PC do trabalho (se o Windows bloquear, clique direito -> Propriedades -> Desbloquear) e execute-o com duplo clique.
5. Ao finalizar, compartilhe o arquivo `mcp-poc-report.json` gerado ao lado do executavel.
