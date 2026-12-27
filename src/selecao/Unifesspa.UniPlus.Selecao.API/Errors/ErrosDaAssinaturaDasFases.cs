namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

internal static class ErrosDaAssinaturaDasFases
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(AssinantesErrorCodes.Repetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.assinantes.repetido", "Pessoa repetida na lista da fase")),
        new(AssinantesErrorCodes.NaoCadastrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.assinantes.nao_cadastrado", "Assinante sem aceite confirmado ou fora do cadastro")),
        new(AssinantesErrorCodes.Inativo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.assinantes.inativo", "Pessoa inativa")),
        new(AssinantesErrorCodes.SemAceiteVigente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.assinantes.sem_aceite_vigente", "Pessoa sem aceite vigente")),
        new(AssinantesErrorCodes.SemAutoridadePelaUnidadeDaFase, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.assinantes.sem_autoridade_pela_unidade_da_fase", "Pessoa sem autoridade pela unidade da fase")),
        new(AssinantesErrorCodes.HierarquiaComCiclo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.assinantes.hierarquia_com_ciclo", "Hierarquia de unidades com ciclo")),
        new(AssinantesErrorCodes.EmissaoSemAssinantes, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.assinantes.emissao_sem_assinantes", "Ninguém da fase pode assinar o documento")),
        new(AssinantesErrorCodes.NomesAcimaDoLimiteDoAto, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.assinantes.nomes_acima_do_limite_do_ato", "Os nomes de quem assina não cabem no ato")),
    ];
}
