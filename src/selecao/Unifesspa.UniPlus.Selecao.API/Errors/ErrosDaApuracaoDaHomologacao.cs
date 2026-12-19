namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

internal static class ErrosDaApuracaoDaHomologacao
{
    private const string Prefixo = "uniplus.selecao.apuracao_da_homologacao.";

    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(FiltroPedidoDaApuracao.SugestaoInvalida, new(StatusCodes.Status400BadRequest, Prefixo + "filtro_de_sugestao_invalido", "Sugestão do filtro da apuração inválida")),
        new(FiltroPedidoDaApuracao.SituacaoDoParecerInvalida, new(StatusCodes.Status400BadRequest, Prefixo + "filtro_de_situacao_do_parecer_invalido", "Situação do parecer do filtro da apuração inválida")),
    ];
}
