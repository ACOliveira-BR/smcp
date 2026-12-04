# Suno MCP Proof of Concept v3 — Fase 2 (Fallback Manual sem Localhost)

Versao com fallback manual para redes corporativas que bloqueiam `127.0.0.1` / `localhost`:
- Sem timeout durante o login no navegador (`Timeout.InfiniteTimeSpan`).
- Se o redirecionamento para `127.0.0.1:48322` falhar no navegador, basta copiar a URL da barra de endereco (`http://127.0.0.1:48322/callback?code=...`) e colar direto no console.
