---
status: "proposed"
date: "2026-12-12"
decision-makers:
  - "Líder técnico"
consulted:
  - "Representante do controlador"
  - "Proteção de dados"
informed:
  - "Equipe Seleção"
  - "Equipe Portal"
---

# ADR-0191: O Uni+ emite e valida declarações de participação em banca

## Contexto e enunciado do problema

Quem avalia em banca precisa comprovar sua participação. A unidade responsável pela fase designa os integrantes e informa a portaria. O edital declara quando cada banca pode emitir declarações. Quem recebe o documento precisa conseguir conferir sua autenticidade sem ter acesso às avaliações ou à composição da banca.

## Drivers da decisão

- A declaração comprova atuação registrada na banca e identifica a unidade que a emitiu.
- A verificação continua possível depois de alterações no cadastro ou na designação que originou o documento.
- A consulta pública atende à finalidade de comprovação com a menor exposição de dados pessoais possível.

## Opções consideradas

- A unidade emite fora do Uni+ e confere manualmente quando solicitada.
- O Uni+ emite e oferece busca pública por nome ou documento.
- O Uni+ emite em nome da unidade e permite conferir uma emissão específica por código.

## Resultado da decisão

O **Uni+ emite em nome da unidade responsável pela fase**, sem assinatura. Só o próprio integrante pode pedir sua declaração. Em dezembro de 2026, a emissão exige designação na banca, liberação por data atingida conforme a configuração publicada e pelo menos uma avaliação registrada por aquele integrante naquela banca. A liberação pelo marco `RESULTADO_DEFINITIVO_PUBLICADO` fica para fevereiro de 2027, com alcance a confirmar pelo PO. A pré-análise, que apenas confere e pede reenvio, não produz avaliação para essa finalidade. Ausência de liberação declarada deixa a emissão indisponível.

Na emissão, a Seleção registra e guarda o documento, o instante, a identificação do integrante, da banca, do processo e da unidade, a versão da configuração que fundamentou a liberação e a função na banca e a portaria copiadas da designação. A declaração traz a função na banca e a portaria. O registro guarda a referência da prova de atuação. A emissão fica verificável depois de mudanças de cadastro.

Quando o modelo da declaração exigir o CPF do integrante, a Seleção o inclui no PDF entregue ao titular. Na primeira emissão, confere se o emissor e a conta do solicitante autenticado correspondem à designação e usa o CPF válido dessa identidade (ADR-0020). Se o CPF for obrigatório e não puder ser confirmado, a emissão fica pendente de regularização. O código e o QR de validação não contêm o CPF.

Há uma declaração por designação: a primeira emissão confirmada ocupa a chave única da designação. A repetição do pedido, mesmo com outra chave de idempotência, devolve a mesma emissão, com o mesmo PDF, a mesma data e o mesmo código, após conferir o acesso ao pedido. A reemissão ou correção fica para decisão do PO.

O documento traz um código digitável e um QR que levam à mesma validação. O código é aleatório, imprevisível, gerado com fonte criptográfica e único por emissão. Serve à consulta daquela emissão. Para um código válido, a consulta pública devolve **nome do integrante, banca, processo seletivo e data da emissão**. CPF, mesmo mascarado, portaria, função na banca copiada da designação, documento completo, avaliações, pessoas convocadas e composição da banca ficam fora da resposta. O nome e a participação são dados pessoais. A projeção pública depende da aprovação prevista na emenda da ADR-0153.

A validação é por igualdade do código completo, sem pesquisa, listagem ou sugestões. Toda forma de código inválido recebe a mesma resposta pública, sem indicação do motivo ou da existência de uma emissão. A porta pública limita tentativas por origem e protege a capacidade total do serviço antes da consulta. Código e dados da emissão ficam fora de logs, telemetria e registros técnicos do navegador. A página e a resposta de validação usam TLS, `Cache-Control: no-store` e controles contra indexação. A página oferece entrada digitável com rótulo, uso por teclado e anúncio acessível do resultado, conforme WCAG 2.1 AA e e-MAG 3.1. A decisão sobre o período de disponibilidade da validação é posterior. [OWASP API3 — exposição de propriedades](https://api-security.owasp.org/editions/2023/en/0xa3-broken-object-property-level-authorization/) · [OWASP API4 — consumo de recursos](https://api-security.owasp.org/editions/2023/en/0xa4-unrestricted-resource-consumption/) · [OWASP API6 — abuso de fluxos](https://api-security.owasp.org/editions/2023/en/0xa6-unrestricted-access-to-sensitive-business-flows/)

## Consequências

- A unidade tem uma declaração verificável a partir da avaliação registrada. A consulta pública lê o registro da emissão, sem buscar dados atuais do integrante ou consultar avaliações.
- A geração, a referência ao arquivo privado e a gravação precisam tornar a emissão verificável como uma unidade. Qualquer falha anterior à conclusão da gravação impede a divulgação do código. A unicidade do código e da emissão por designação é garantida no banco, inclusive em pedidos concorrentes.
- A implantação inclui proteção da rota pública na borda, observabilidade sem dados pessoais e ensaio em homologação antes da promoção. O arquivo emitido fica no acesso protegido da Seleção.

## Confirmação

Provar a emissão pelo próprio integrante com avaliação registrada, a recusa sem avaliação ou antes da liberação, a repetição do pedido com a mesma e com outra chave de idempotência, inclusive em pedidos concorrentes, e o retorno do mesmo PDF, data e código para a designação. Verificar a função na banca e a portaria copiadas da designação, a validação após mudança de cadastro, a equivalência entre QR e digitação, a resposta uniforme a código inválido, o limite de tentativas e a ausência dos demais campos no contrato público, inclusive CPF. Verificar também que código e dados pessoais não aparecem nos registros técnicos e que a página funciona com teclado e leitor de tela.

## Mais informações

[A configuração da liberação é da api#3704](https://github.com/unifesspa-edu-br/uniplus-api/issues/3704) · [A emissão e a validação são da api#3717](https://github.com/unifesspa-edu-br/uniplus-api/issues/3717) · [Pedido do integrante na web#2294](https://github.com/unifesspa-edu-br/uniplus-web/issues/2294) · [Página pública na web#2295](https://github.com/unifesspa-edu-br/uniplus-web/issues/2295) · UNI-REQ-0663 e 0664 · [ADR-0153:47](0153-projecao-por-protecao.md#L47) · [ADR-0093:42](0093-rate-limiting-na-borda-para-reference-data-publico.md#L42)
