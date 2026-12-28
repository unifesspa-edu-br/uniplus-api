namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class SituacaoDoTermoNaTela
{
    internal static SituacaoDoTermoDto? De(TermoAssinadoDaBanca? termo) => termo?.Situacao switch
    {
        SituacaoDoArquivoDoCandidato.EmVerificacao => new("EM_VERIFICACAO", "Em verificação"),
        SituacaoDoArquivoDoCandidato.Verificado => new("VERIFICADO", "Verificado"),
        SituacaoDoArquivoDoCandidato.Recusado or SituacaoDoArquivoDoCandidato.ReenvioNecessario => new("RECUSADO", "Recusado"),
        _ => null,
    };
}
