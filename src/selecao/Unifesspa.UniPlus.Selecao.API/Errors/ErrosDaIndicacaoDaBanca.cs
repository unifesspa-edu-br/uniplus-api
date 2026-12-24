namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas da indicação da banca pela unidade.</summary>
internal static class ErrosDaIndicacaoDaBanca
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() => [.. DoPedido(), .. DaConferencia()];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoPedido() =>
    [
        new(IndicacaoDaBancaErrorCodes.NenhumaInformada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.indicacao_de_banca.nenhuma_informada", "Nenhuma pessoa informada")),
        new(IndicacaoDaBancaErrorCodes.QuantidadeAcimaDoLimite, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.indicacao_de_banca.quantidade_acima_do_limite", "Pessoas demais no pedido")),
        new(IndicacaoDaBancaErrorCodes.Repetida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.indicacao_de_banca.repetida", "Pessoa repetida")),
        new(IndicacaoDaBancaErrorCodes.AnaliseInexistente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.indicacao_de_banca.analise_inexistente", "Análise inexistente")),
        new(IndicacaoDaBancaErrorCodes.AnaliseAutomatica, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.indicacao_de_banca.analise_automatica", "O sistema distribui esta análise")),
        new(IndicacaoDaBancaErrorCodes.FiltroDeSituacaoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.indicacao_de_banca.filtro_de_situacao_invalido", "Situação do filtro inválida")),
        new(IndicacaoDaBancaErrorCodes.FiltroDeDeficienciaNaoSeAplica, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.indicacao_de_banca.filtro_de_deficiencia_nao_se_aplica", "Filtro de deficiência não se aplica")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaConferencia() =>
    [
        new(IndicacaoDaBancaErrorCodes.BancaDeOutraAnalise, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.indicacao_de_banca.banca_de_outra_analise", "A banca é de outra análise")),
        new(IndicacaoDaBancaErrorCodes.BancaEncerrada, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.indicacao_de_banca.banca_encerrada", "A banca foi encerrada")),
        new(IndicacaoDaBancaErrorCodes.BancaNaoPronta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.indicacao_de_banca.banca_nao_pronta", "A banca não está pronta")),
        new(IndicacaoDaBancaErrorCodes.ConvocacaoDeOutraChamada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.indicacao_de_banca.convocacao_de_outra_chamada", "Pessoa de outra chamada")),
        new(IndicacaoDaBancaErrorCodes.JaTemBanca, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.indicacao_de_banca.ja_tem_banca", "A pessoa já tem banca")),
        new(IndicacaoDaBancaErrorCodes.EnvioNaoConcluido, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.indicacao_de_banca.envio_nao_concluido", "Envio não concluído")),
        new(IndicacaoDaBancaErrorCodes.NaoPassaPelaAnalise, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.indicacao_de_banca.nao_passa_pela_analise", "A análise não se aplica à pessoa")),
        new(IndicacaoDaBancaErrorCodes.DadoAusenteNaInscricao, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.indicacao_de_banca.dado_ausente_na_inscricao", "Falta um dado na inscrição")),
    ];
}
