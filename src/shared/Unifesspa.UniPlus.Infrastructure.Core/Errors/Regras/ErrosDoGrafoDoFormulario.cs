namespace Unifesspa.UniPlus.Infrastructure.Core.Errors.Regras;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>Códigos do grafo de dependências entre os campos do formulário.</summary>
internal static class ErrosDoGrafoDoFormulario
{
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Mapeamentos =
    [
        new(GrafoFormularioErrorCodes.DadoDuplicado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.grafo_formulario.dado_duplicado", "O dado aparece mais de uma vez no formulário")),
        new(GrafoFormularioErrorCodes.OrdemDuplicada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.grafo_formulario.ordem_duplicada", "A ordem de coleta do formulário precisa ser total")),
        new(GrafoFormularioErrorCodes.GrafoComCiclo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.grafo_formulario.grafo_com_ciclo", "As regras dos campos formam um ciclo")),
        new(GrafoFormularioErrorCodes.CitaDadoNaoConhecido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.grafo_formulario.cita_dado_nao_conhecido", "Uma regra do formulário cita dado que ele não conhece")),
        new(GrafoFormularioErrorCodes.CitaDadoPosterior, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.grafo_formulario.cita_dado_posterior", "Uma regra do formulário cita dado conhecido só depois dela")),
        new(GrafoFormularioErrorCodes.CitaAtributoDoCandidato, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.grafo_formulario.cita_atributo_do_candidato", "A regra do formulário cita dado calculado de atributos do candidato")),
        new(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.grafo_formulario.cita_dado_de_membro_fora_do_grupo", "A regra cita campo de grupo repetível fora do grupo")),
        new(GrafoFormularioErrorCodes.CitaDadoDeIntegracao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.grafo_formulario.cita_dado_de_integracao", "A regra do formulário cita dado de integração externa")),
    ];
}
