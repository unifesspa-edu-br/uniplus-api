---
status: "accepted"
date: "2026-05-19"
decision-makers:
  - "Tech Lead (CTIC)"
consulted: []
informed:
  - "Equipe Uni+"
---

# ADR-0066: Modelo de oferta em três níveis — Curso curricular, OfertaCurso regulatória e código e-MEC por campus

## Contexto e enunciado do problema

O wizard de Configuração de Edital precisa expressar **quais cursos têm vagas em quais locais, sob qual modalidade**. O protótipo legado misturava num único conceito de "curso" três coisas distintas: a matriz curricular, a instância regulatória (onde/como o curso é ofertado) e o registro nacional (código e-MEC). Essa mistura gera inconsistências reais: "Engenharia Civil" é ofertada em Marabá (instituto IGE) e em Santana do Araguaia (instituto IEA) — mesmo nome de curso, unidades ofertantes diferentes, e códigos e-MEC diferentes.

A deliberação precisou responder a duas perguntas acopladas:

1. Qual a granularidade do "curso" que o edital referencia — a matriz curricular ou a oferta concreta?
2. Onde vive o `codigo_emec` — é atributo estável do curso, ou varia por local de oferta?

Quatro fontes institucionais autoritativas (endereços e-MEC da IES 18440; campo `codigoIES` do COC; campos `cod_curso`/`nome_oficial`/`unidade` do SIGAA; campo `cod_emec` do registro de diploma) foram cruzadas em 2026-05-19. Elas provaram que o código e-MEC **varia por campus-sede** e é herdado pelos convênios: Engenharia Civil → `1262444` (Marabá/IGE) e `1276153` (Santana/IEA); História Licenciatura → `1262485` (Marabá) e `1270446` (Xinguara); Matemática Licenciatura → `12037` (Marabá) e `1270326` (Santana).

## Drivers da decisão

- **Consistência regulatória**: o edital deve apontar para uma oferta estável e auditável, não para um conceito ambíguo que confunde matriz, local e código.
- **Granularidade mista real**: a unidade ofertante (instituto acadêmico responsável) varia por local para o mesmo curso — isso é característica da oferta, não inconsistência do curso.
- **Evidência sobre inferência**: a localização do `codigo_emec` deve seguir as quatro fontes legadas, não suposição.
- **Forward-compat**: novos formatos pedagógicos, turnos e polos devem tocar apenas a oferta, mantendo a matriz curricular estável.

## Opções consideradas

- **Modelo de dois níveis** — `Curso` carregando local, modalidade e `codigo_emec`, com uma linha por combinação. Foi o ponto de partida do protótipo.
- **Modelo de três níveis com `codigo_emec` no Curso** — separar `Curso` (curricular) de `OfertaCurso` (regulatória), mantendo o código e-MEC como atributo único do curso.
- **Modelo de três níveis com `codigo_emec` na OfertaCurso** — separar curricular de regulatório e mover o código e-MEC para a oferta, refletindo a variação por campus comprovada nas fontes.

## Resultado da decisão

**Escolhida:** "Modelo de três níveis com `codigo_emec` na OfertaCurso" (`Curso → OfertaCurso → Turma`), porque é o único que reconcilia a granularidade mista observada (mesmo curso, institutos e códigos e-MEC diferentes por campus) com a estabilidade da matriz curricular.

Como catálogo cross-módulo, `Curso` e `OfertaCurso` vivem no módulo **Parametrizacao** ([ADR-0056](0056-modulo-configuracao-e-read-side-via-reader.md)). A referência de `OfertaCurso` à `Unidade` ofertante atravessa o bounded context `OrganizacaoInstitucional` ([ADR-0055](0055-organizacao-institucional-bounded-context.md)) e, por isso, segue o snapshot-copy da [ADR-0061](0061-referencia-cross-modulo-via-snapshot-copy.md) (cópia imutável dos dados relevantes da unidade, sem FK cross-banco).

**`Curso` — curricular puro (~40 entradas):**

- `Codigo`, `Nome`, `Grau`.
- Opcionalmente `TitulacaoFeminino`/`TitulacaoMasculino` (do SIGAA, para diploma e para a RN02 de `docs/visao-do-projeto.md` — nome social).
- `CargaHorariaTotal`, `DuracaoSemestresPadrao`, `DescricaoCurricular`, `Ativo`.
- **Sem `codigo_emec`.**

**`OfertaCurso` — instância regulatória (cerca de uma centena de entradas reais):**

- `CursoId` — referência à matriz curricular.
- `LocalOfertaId` — referência ao `LocalOferta` específico ([ADR-0065](0065-localoferta-flat-um-por-endereco-emec.md)).
- `UnidadeOfertante` — snapshot-copy ([ADR-0061](0061-referencia-cross-modulo-via-snapshot-copy.md)) do instituto/faculdade responsável (varia por campus — granularidade mista confirmada pelo campo `unidade` do SIGAA).
- `Modalidade` — `Regular`, `FormaPara`, `Parfor`, `Pronera`, `Pepeti`, `ConvenioOutro`, `Outro`.
- `FormatoPedagogico` — `Presencial` (default, não-nulo), `Semipresencial`, `Ead`.
- `Turno` — `Matutino`, `Vespertino`, `Noturno`, `Integral`. **Superseded pela [ADR-0126](0126-regime-de-turno-da-oferta-de-curso.md):** `Integral` deixou de ser turno, o campo virou `RegimeDeTurno` + coleção de `Turnos`, e o turno passou a ser obrigatório em todo formato pedagógico.
- `CodigoEmec` — código e-MEC **por campus-sede** (do registro de diploma/COC), herdado pelos convênios do mesmo campus.
- `CodigoNoSistemaAcademico` — código no sistema acadêmico (do `cod_curso` do SIGAA). Nome **vendor-neutral** (ver a convenção de nome na seção "Mais informações") para não acoplar o domínio ao SIGAA.
- `VagasAnuaisAutorizadas`.
- `BaseLegal` — **obrigatório quando `Modalidade != Regular`** (programa-mãe, ex.: "Convênio Forma Pará nº 004/2020").
- `AtoAutorizacaoMec` — **opcional** (ato específico da oferta, ex.: "Carta de aceite Prefeitura de Almeirim 2024").
- `VigenciaInicio`, `VigenciaFim`, `Ativo`.

**`Turma`** é o terceiro nível e ficava **fora do MVP** (integração SIGAA futura); superado pela Emenda 2, que cadastra as turmas de ingresso da oferta.

O edital referencia `OfertaCurso` (estável entre semestres), não `Curso`. A junção edital↔oferta carrega `VagasOfertadas ≤ OfertaCurso.VagasAnuaisAutorizadas`.

A pesquisa sobre os programas itinerantes confirmou um padrão **híbrido nos quatro** (Forma Pará, PARFOR, Pronera, Pepeti): sempre há um programa-mãe (guarda-chuva, em `BaseLegal`) mais um ato específico por oferta (opcional, em `AtoAutorizacaoMec`). O `codigo_emec` permanece atributo do registro nacional por campus; a oferta adiciona o local de funcionamento.

## Consequências

### Positivas

- A granularidade mista (institutos diferentes por campus para o mesmo curso) deixa de ser inconsistência e vira característica da oferta.
- O `codigo_emec` reflete as quatro fontes legadas (varia por campus-sede), eliminando a contradição de tratá-lo como único por curso.
- O edital aponta para algo estável (`OfertaCurso`); novos formatos/turnos/polos tocam só a oferta.
- As quatro fontes legadas cruzadas tornam-se base de migração de dados para produção.

### Negativas

- Migração dos dados legados exige separar cerca de 40 cursos curriculares das ofertas regulatórias, com matching COC↔SIGAA imperfeito (parte das ofertas ainda sem `CodigoNoSistemaAcademico`).
- Snapshot-copy da unidade ofertante ([ADR-0061](0061-referencia-cross-modulo-via-snapshot-copy.md)) exige disciplina de rebinding quando a unidade muda — trade-off já assumido pela ADR-0061.

### Neutras

- O terceiro nível (`Turma`) ficava reservado mas não implementado no MVP; superado pela Emenda 2, que cadastra as turmas de ingresso da oferta.

## Confirmação

- `codigo_emec` **não** existe em `Curso`; existe em `OfertaCurso`. Verificável por inspeção do modelo e por teste de migração que confirma códigos distintos para o mesmo curso em campi diferentes (ex.: Engenharia Civil `1262444` vs `1276153`).
- `BaseLegal` é obrigatório sempre que `Modalidade != Regular` — candidato a invariante validado no domínio.
- `OfertaCurso.UnidadeOfertante` é value object (snapshot), não FK cross-banco ([ADR-0061](0061-referencia-cross-modulo-via-snapshot-copy.md)).

## Mais informações

- **Convenção de nome vendor-neutral:** `codigo_emec` mantém nome próprio (registro nacional estável), mas `CodigoNoSistemaAcademico` é genérico para não acoplar o domínio ao SIGAA.
- Os sete cursos que a busca pública não localizou foram completados pelo registro de diploma (Biologia Lic. `1442854`, Jornalismo `1276154`, Engenharia Florestal `1457294`, Arquitetura `1483808`, Zootecnia `1276151`, Medicina Veterinária `1276152`).
- Refina a [ADR-0065](0065-localoferta-flat-um-por-endereco-emec.md): convênios de interiorização (Jacundá, Parauapebas, Canaã não-Pepeti) têm `LocalOferta.Tipo = ConvenioInteriorizacao`, com o vínculo acadêmico em `OfertaCurso.UnidadeOfertante`.
- **Pendências a confirmar com PROEG/Procuradoria (não bloqueiam):** granularidade exata da autorização PARFOR (turma vs lote de edital); Pronera (1 projeto = 1 ou N turmas); financiador do Pepeti.
- **Superseded parcialmente pela [ADR-0126](0126-regime-de-turno-da-oferta-de-curso.md)** no ponto de turno (`UNI-REQ-0137`). O modelo de três níveis, o snapshot-copy da unidade ofertante e o guard condicional da base legal seguem vigentes.
- **Citação da oferta:** o código e-MEC não identifica a oferta, porque varia por campus-sede e é herdado pelos convênios do mesmo campus. A oferta é citada pelo código informado pela gestão (ver a Emenda 1 ao fim).
- **Origem:** deliberação técnica de modelagem do Módulo Configuração de Edital conduzida pelo Tech Lead (2026-05-19), com confirmação operacional da equipe CTIC sobre os legados COC/UDOCS, validada contra quatro fontes institucionais (endereços e-MEC da IES 18440, COC, SIGAA, registro de diploma); rascunhos de trabalho não publicados.

## Emenda 1 (2026-11-16) — a oferta é citada pelo código informado pela gestão

**Contexto.** A oferta não tem chave natural única: a repetição de curso, local e unidade é admitida de propósito (turnos ou programas diferentes), o código e-MEC se repete entre a sede e os convênios do mesmo campus, e o código no sistema acadêmico é opcional e externo. Sem um nome estável, o documento de configuração e o edital não tinham como citar uma oferta sem ambiguidade; a primeira solução, resolver a referência pelas ofertas vivas que a satisfazem e recusar a ambígua, empurrava o problema para quem escreve o documento.

**Decisão.** Toda oferta de curso tem um código informado pela gestão, obrigatório e editável, com letra maiúscula seguida de letras maiúsculas, dígitos e sublinhado, de 2 a 50 caracteres. O código é único entre as ofertas vivas (índice único parcial, e o cadastro confere antes e responde 409 na repetição); a oferta removida libera o código. Quem cita a oferta usa esse código, e a identidade continua sendo o identificador: a decisão de negócio usa o `Id`, o código é o que se mostra a quem lê. A cópia congelada da oferta na Seleção guarda o código e o identificador de origem, e o envelope do processo traz os dois.

**Consequências.** Desaparece a referência ambígua, e com ela o resolvedor e os dois códigos de erro que existiam só para ele. Trocar o código no cadastro depois de publicado não altera a cópia congelada. Não há migração de dado: o código é obrigatório e as ofertas já cadastradas são recadastradas.

Emenda: as colunas passam a `codigo_emec` e `codigo_no_sistema_academico`; a decisão permanece inalterada.

## Emenda 2 (2026-12-17) — turma de ingresso e identificador do curso no sistema acadêmico

**Contexto.** O envio dos novos alunos ao sistema acadêmico (UNI-REQ-0351) precisa dizer em qual turma cada pessoa entra, e o sistema acadêmico não tem turma: ele guarda o curso, o currículo, o ano e o período de ingresso. A turma de ingresso, que a ADR reservava para depois, passa a ser cadastrada no Uni+, e a oferta ganha o identificador que o envio usa para citar o curso.

**Decisão.**

- A oferta de curso tem turmas de ingresso, cadastradas pela configuração. A turma existe só no Uni+ e diz quantas vagas há em cada entrada.
- Campos da turma: número (de 1 a 99, único na oferta e no ano, e recomeça a cada ano); nome (único na oferta, no ano e no período, sem diferenciar maiúsculas e acentos); ano de ingresso (de 2000 a 2100); período de ingresso (de 1 a 4, do calendário de 4 períodos do sistema acadêmico, em que o 2 e o 4 são os semestres regulares); total de vagas (no mínimo 1); e identificador do currículo no sistema acadêmico (até 50 caracteres), informado pela gestão, nunca deduzido e não conferido no cadastro.
- A soma das vagas das turmas de um mesmo ano não passa das vagas anuais autorizadas da oferta. Vagas anuais não informadas significam sem limite declarado; zero significa que nenhuma turma cabe. A regra vale também quando se altera a oferta: baixar as vagas anuais abaixo da maior soma de um ano é recusado.
- A oferta ganha `identificador_do_curso_no_sistema_academico` (texto de até 50 caracteres, opcional), que o envio usa para citar o curso. O `codigo_no_sistema_academico` continua com o código do curso.
- A distribuição das pessoas pelas turmas é regra de domínio do envio ao sistema acadêmico: as pessoas seguem a ordem da classificação geral e preenchem as turmas por ano, período e número, sem passar do total de vagas de cada uma; quem não cabe fica sem turma.

**Consequências.**

- A turma é excluída fisicamente: o número e o nome voltam a ficar livres. Fica com o envio decidir o bloqueio da exclusão de turma já usada, a cópia congelada da turma e a conferência do currículo no sistema acadêmico.
- A soma das vagas e a unicidade de número e de nome são garantidas contra cadastros simultâneos pela trava da linha da oferta, que faz os pedidos passarem um de cada vez; os índices únicos ficam como segunda barreira, e a violação responde conflito, nunca erro interno.
- A consulta das turmas é pública, como a da oferta; cadastrar, alterar e excluir exigem a permissão de manter as ofertas de curso.
