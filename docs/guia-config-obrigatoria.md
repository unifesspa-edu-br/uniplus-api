# Configurações obrigatórias

Estas configurações não têm valor padrão no código. Sem elas, ou com valor inválido, a API não sobe. Cada ambiente informa os seus valores.

| Chave | Variável de ambiente | Onde é obrigatória | Significado | Valor no chart | Regra |
| --- | --- | --- | --- | --- | --- |
| `Configuracao:ConviteDeAssinante:BaseUrl` | `Configuracao__ConviteDeAssinante__BaseUrl` | Todo ambiente; em Development vem do arquivo de configuração de desenvolvimento | Endereço da tela de aceite do convite de assinante da fase; o e-mail acrescenta a referência. | Vazio; fora de Development, informe `conviteDeAssinante.baseUrl`: o chart recusa a geração sem ele. | Regra da API em `ValidadorDasOpcoesDoConviteDeAssinante`; o chart é mais estrito e exige https. |
| `Selecao:LimiteDeConsultasDeConta:Quantidade` | `Selecao__LimiteDeConsultasDeConta__Quantidade` | Sempre | Quantidade de consultas de conta permitidas por período. | `120`, alterável em `limiteDeConsultasDeConta.quantidade`. | Consulte o validador de limite de consultas indicado abaixo. |
| `Selecao:LimiteDeConsultasDeConta:Duracao` | `Selecao__LimiteDeConsultasDeConta__Duracao` | Sempre | Duração do período de consultas de conta. | `01:00:00`, alterável em `limiteDeConsultasDeConta.duracao`. | Consulte o validador de limite de consultas indicado abaixo. |

As regras dos limites de consultas estão em [LimiteDeConsultasDeContaOptionsValidator.cs](../src/selecao/Unifesspa.UniPlus.Selecao.Infrastructure/Persistence/Repositories/LimiteDeConsultasDeContaOptionsValidator.cs).

## Aviso da sessão da banca

`Selecao:AvisoDaSessao:EnderecoDosAgendamentos` é opcional na API. Sem ele, o aviso por e-mail não é enviado e a falta é registrada. Quando informado, use o endereço absoluto HTTP ou HTTPS da página, sem credenciais, parâmetros ou fragmento. Uma URL de sala do Meet é inválida e impede a subida. Em Development, a configuração aponta à página local. No Helm, defina `avisoDaSessao.enderecoDosAgendamentos` para habilitar o aviso.

## Como conferir o chart

Informe o endereço do convite ao conferir o chart:

```bash
helm lint infra/helm/uniplus --set conviteDeAssinante.baseUrl=https://uniplus-hml.unifesspa.edu.br/portal/assinantes/aceite
helm template x infra/helm/uniplus --set conviteDeAssinante.baseUrl=https://uniplus-hml.unifesspa.edu.br/portal/assinantes/aceite
```

Sem esse valor, os comandos falham de propósito na configuração padrão do chart, que usa Production. Para HML e produção, use o pacote do repositório de infraestrutura e configure o endereço correspondente ao ambiente.

Para configurações de cifragem, consulte o [guia de configuração de cifragem](guia-config-cifragem.md).
