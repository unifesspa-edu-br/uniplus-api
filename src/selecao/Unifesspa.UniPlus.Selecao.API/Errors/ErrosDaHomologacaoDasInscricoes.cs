namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;

/// <summary>
/// Recusas da regra de homologação das inscrições que a fase declara: o resultado que a regra aponta, a forma das
/// condições, a confirmação do INEP entre elas e a edição do exame que ela consulta. Os códigos são literais porque o
/// registro de erros só enxerga literal.
/// </summary>
internal static class ErrosDaHomologacaoDasInscricoes
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new("HomologacaoDasInscricoes.ItemNaoCorrespondeAoResultado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.item_nao_corresponde_ao_resultado", "O item informado não é o resultado da homologação")),
        new("HomologacaoDasInscricoes.CicloNaoVigente", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.ciclo_nao_vigente", "O ciclo informado não é o vigente do item na versão apurada")),
        new("HomologacaoDasInscricoes.EnquadramentoAindaNaoApurado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.enquadramento_ainda_nao_apurado", "O enquadramento da condição ainda não é apurado pelo sistema")),
        new("HomologacaoDasInscricoes.FaseSemRegra", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.fase_sem_regra", "Fase sem regra de homologação")),
        new("HomologacaoDasInscricoes.ResultadoNaoUnico", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.resultado_nao_unico", "Resultado da homologação não é único")),
        new("HomologacaoDasInscricoes.ResultadoNaoDeclarado", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.resultado_nao_declarado", "A regra de homologação das inscrições não aponta um resultado da fase")),
        new("HomologacaoDasInscricoes.CondicaoNaoDisponivel", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.condicao_nao_disponivel", "A condição de homologação ainda não é apurada pelo sistema")),
        new("HomologacaoDasInscricoes.EdicaoDoExameInvalida", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.edicao_do_exame_invalida", "A edição do exame da condição é inválida (de 1998 a 2100)")),
        new("HomologacaoDasInscricoes.EdicaoDoExameNaoDeclarada", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.edicao_do_exame_nao_declarada", "A edição do exame da condição não está entre as edições do ENEM que o processo declara")),
        new("HomologacaoDasInscricoes.AlternativaSemCondicao", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.alternativa_sem_condicao", "A alternativa da regra de homologação não tem condição")),
        new("HomologacaoDasInscricoes.ConfirmacaoDoInepAusente", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.confirmacao_do_inep_ausente", "A confirmação do INEP não está entre as condições da homologação")),
        new("HomologacaoDasInscricoes.ConfirmacaoDoInepSemNotaDoEnem", new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.homologacao_das_inscricoes.confirmacao_do_inep_sem_nota_do_enem", "A confirmação do INEP só vale em processo com a nota do ENEM")),
    ];
}
