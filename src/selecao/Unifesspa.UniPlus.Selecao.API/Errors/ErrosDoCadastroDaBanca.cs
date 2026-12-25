namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ErrosDoCadastroDaBanca
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
        [.. DosDadosDaBanca(), .. DosParametrosDaEntrevista(), .. DaSituacaoDaBanca()];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosDadosDaBanca() =>
    [
        new(CadastroDaBancaErrorCodes.NomeObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.nome_obrigatorio", "O nome da banca é obrigatório")),
        new(CadastroDaBancaErrorCodes.NomeAcimaDoLimite, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.nome_acima_do_limite", "O nome da banca é longo demais")),
        new(CadastroDaBancaErrorCodes.LocalAcimaDoLimite, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.local_acima_do_limite", "O local de trabalho da banca é longo demais")),
        new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.periodo_de_trabalho_invalido", "O período de trabalho da banca é inválido")),
        new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoForaDoCronograma, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.periodo_de_trabalho_fora_do_cronograma", "O período de trabalho está fora do cronograma")),
        new(CadastroDaBancaErrorCodes.PeriodosDeTrabalhoSobrepostos, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.periodos_de_trabalho_sobrepostos", "Dois períodos de trabalho da banca coincidem em parte")),
        new(CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.integrante_com_horario_coincidente", "Integrante com horário coincidente em outra banca")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosParametrosDaEntrevista() =>
    [
        new(CadastroDaBancaErrorCodes.AnaliseSemEntrevista, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.analise_sem_entrevista", "A análise não tem entrevista")),
        new(CadastroDaBancaErrorCodes.DuracaoDaEntrevistaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.duracao_da_entrevista_invalida", "A duração da entrevista é inválida")),
        new(CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.tolerancia_de_atraso_invalida", "A tolerância de atraso é inválida")),
        new(CadastroDaBancaErrorCodes.AntecedenciaMinimaDeAvisoInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.antecedencia_minima_de_aviso_invalida", "A antecedência mínima do aviso é inválida")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaSituacaoDaBanca() =>
    [
        new(CadastroDaBancaErrorCodes.BancaEncerrada, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.cadastro_de_bancas.banca_encerrada", "A banca foi encerrada")),
        new(CadastroDaBancaErrorCodes.AnaliseNaoAceitaOutraBanca, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.analise_nao_aceita_outra_banca", "A análise não aceita outra banca")),
        new(CadastroDaBancaErrorCodes.BancaComPendencias, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.cadastro_de_bancas.banca_com_pendencias", "A banca ainda tem pendências")),
        new(CadastroDaBancaErrorCodes.RevisaoNaoInformada, new DomainErrorMapping(StatusCodes.Status428PreconditionRequired, "uniplus.selecao.cadastro_de_bancas.revisao_nao_informada", "Falta informar a versão lida do cadastro das bancas")),
        new(CadastroDaBancaErrorCodes.Desatualizado, new DomainErrorMapping(StatusCodes.Status412PreconditionFailed, "uniplus.selecao.cadastro_de_bancas.desatualizado", "O cadastro das bancas mudou depois da leitura")),
    ];
}
