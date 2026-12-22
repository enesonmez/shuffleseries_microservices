@AGENTS.md

# Claude Code'a Özel Notlar

Proje kurallarının tek kaynağı `AGENTS.md` ve `.agents/` klasörüdür. `.claude/` altındaki `rules`, `skills` ve `commands` yalnızca oraya giden symlink'lerdir; değişikliği daima `.agents/` altında yap.

* **Sandbox:** `AGENTS.md` içindeki `BypassSandbox: true`, Claude Code'da Bash aracının `dangerouslyDisableSandbox: true` parametresidir.
* **Oturum rozeti:** `session-monitor` kuralındaki 1M token kapasitesi Gemini içindir; rozette aktif Claude modelinin gerçek bağlam boyutunu kullan.
