namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

internal static class ErrosDoFormularioDoRecurso
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(FormularioDoRecursoErrorCodes.NaoDeclarado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, FormularioDoRecursoErrorCodes.NaoDeclarado, "O recurso não indica o formulário que o candidato preenche")),
        new(FormularioDoRecursoErrorCodes.Inexistente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, FormularioDoRecursoErrorCodes.Inexistente, "O processo não tem o formulário indicado no recurso")),
        new(FormularioDoRecursoErrorCodes.DeOutraFase, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, FormularioDoRecursoErrorCodes.DeOutraFase, "O formulário do recurso é de outra fase")),
        new(FormularioDoRecursoErrorCodes.Obrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, FormularioDoRecursoErrorCodes.Obrigatorio, "O formulário do recurso não pode ser obrigatório")),
    ];
}
