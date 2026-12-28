# Conferência do e-mail da banca

Antes de implantar a versão com a migration, execute no banco do ambiente, com uma conta de leitura:

```sh
psql "$DATABASE_URL" -f scripts/implantacao/dado-do-email-da-banca/conferir.sql
```

- `igual`: prossiga; a migration preserva o cadastro e a aprovação.
- `falta`: prossiga; a migration cadastra o dado com proteção pendente.
- `difere no campo: ...`: interrompa a implantação e encaminhe os campos apontados para decisão; a migration recusará a alteração.
