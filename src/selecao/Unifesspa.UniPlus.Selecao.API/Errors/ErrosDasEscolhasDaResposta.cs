namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ErrosDasEscolhasDaResposta
{
    public static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(InscricaoErrorCodes.OpcaoNaoPermitida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.opcao_nao_permitida", "Opção não permitida")),
        new(InscricaoErrorCodes.ValorRepetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.valor_repetido", "Valor repetido")),
        new(InscricaoErrorCodes.QuantidadeAbaixoDoMinimo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.quantidade_abaixo_do_minimo", "Quantidade abaixo do mínimo")),
        new(InscricaoErrorCodes.QuantidadeAcimaDoMaximo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.inscricao.quantidade_acima_do_maximo", "Quantidade acima do máximo")),
    ];
}
