namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ErrosDoCadastroDaBanca
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(CadastroDaBancaErrorCodes.NomeObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.nome_obrigatorio", "O nome da banca é obrigatório")),
        new(CadastroDaBancaErrorCodes.NomeAcimaDoLimite, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.nome_acima_do_limite", "O nome da banca é longo demais")),
        new(CadastroDaBancaErrorCodes.LocalAcimaDoLimite, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.local_acima_do_limite", "O local de trabalho da banca é longo demais")),
        new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.periodo_de_trabalho_invalido", "O período de trabalho da banca é inválido")),
        new(CadastroDaBancaErrorCodes.PeriodosDeTrabalhoSobrepostos, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.periodos_de_trabalho_sobrepostos", "Dois períodos de trabalho da banca coincidem em parte")),
        new(CadastroDaBancaErrorCodes.DuracaoDaEntrevistaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.duracao_da_entrevista_invalida", "A duração da entrevista é inválida")),
        new(CadastroDaBancaErrorCodes.BancaEncerrada, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.cadastro_de_bancas.banca_encerrada", "A banca foi encerrada")),
    ];
}
