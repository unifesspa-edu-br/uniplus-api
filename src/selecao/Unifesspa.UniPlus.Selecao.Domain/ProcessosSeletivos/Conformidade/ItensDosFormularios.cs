namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens do painel sobre os formulários, na ordem do gate.</summary>
internal static class ItensDosFormularios
{
    internal static IReadOnlyList<ItemConformidade> Avaliar(ConfiguracaoDeclarada configuracao) =>
    [
        new ItemConformidade("termo_exigido_sem_forma_de_aceite", DimensaoConformidade.ColetaDeDados, "Termos do formulário: toda versão escolhida tem forma de aceite definida", PendenciasDosFormularios.PendenciaDeTermoSemFormaDeAceite(configuracao) is null),
        new ItemConformidade("formulario_inscricao_ausente", DimensaoConformidade.ColetaDeDados, "Formulários: a inscrição pelo sistema tem formulário obrigatório na fase que coleta inscrição", PendenciasDosFormularios.PendenciasDaInscricao(configuracao).Count == 0),
        new ItemConformidade("formulario_inscricao_sem_conjunto_basico", DimensaoConformidade.ColetaDeDados, "Formulários: os da inscrição coletam o conjunto básico de dados do candidato", PendenciasDosFormularios.PendenciaDoConjuntoBasico(configuracao) is null),
        new ItemConformidade("formulario_inscricao_sem_edicao_enem", DimensaoConformidade.ColetaDeDados, "Formulários: com inscrição própria e cálculo local pelo ENEM, pedem as edições a todo candidato em campo de várias escolhas", PendenciasDosFormularios.PendenciaDaEdicaoDoEnem(configuracao) is null),
        new ItemConformidade("formulario_fase_incoerente", DimensaoConformidade.ColetaDeDados, "Formulários: cada um na fase do cronograma, com as páginas que a fase pede", PendenciasDosFormularios.PendenciaDaFaseDosFormularios(configuracao) is null),
        new ItemConformidade("formulario_prazo_de_envio_fora_da_fase", DimensaoConformidade.ColetaDeDados, "Formulários: o prazo de envio de cada um fica dentro do período da fase", !PrazosDeEnvioDosFormularios.Causas(configuracao).Any() && !PrazosDeEnvioDosFormularios.ComFaseSemJulgar(configuracao, configuracao.CronogramaLido())),
        new ItemConformidade("formulario_isencao_sem_taxa", DimensaoConformidade.ColetaDeDados, "Formulários: pedido de isenção da taxa só em processo que cobra taxa, e o que cobra tem ao menos um", PendenciasDosFormularios.PendenciasDaIsencao(configuracao).Count == 0),
        new ItemConformidade("formulario_chamadas_sem_obrigatorio", DimensaoConformidade.ColetaDeDados, "Formulários: toda fase organizada em chamadas tem ao menos um formulário obrigatório", PendenciasDosFormularios.PendenciasDasChamadas(configuracao).Count == 0),
        new ItemConformidade("formulario_pos_importacao_sem_obrigatorio", DimensaoConformidade.ColetaDeDados, "Formulários: no resultado importado, a primeira fase depois da importação tem formulário obrigatório", PendenciasDosFormularios.PendenciasDaPrimeiraFaseDepoisDaImportacao(configuracao).Count == 0),
        new ItemConformidade("formulario_item_fora_de_secao", DimensaoConformidade.ColetaDeDados, "Formulários: todo item numa seção, na ordem das seções", PendenciasDosFormularios.PendenciaDosItensForaDeSecao(configuracao) is null),
        new ItemConformidade("formulario_itens_em_excesso", DimensaoConformidade.ColetaDeDados, $"Formulários: no máximo {FormaDoItem.MaximoDeItens} itens cada", PendenciasDosFormularios.PendenciaDosItensEmExcesso(configuracao) is null),
    ];
}
