namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class SituacaoDoTermoNaTela
{
    internal static SituacaoDoTermoDto? De(TermoAssinadoDaBanca? termo)
    {
        SituacaoDoArquivoDoCandidato? situacao = termo?.Situacao switch
        {
            SituacaoDoArquivoDoCandidato.EmVerificacao => SituacaoDoArquivoDoCandidato.EmVerificacao,
            SituacaoDoArquivoDoCandidato.Verificado => SituacaoDoArquivoDoCandidato.Verificado,
            SituacaoDoArquivoDoCandidato.Recusado or SituacaoDoArquivoDoCandidato.ReenvioNecessario => SituacaoDoArquivoDoCandidato.Recusado,
            _ => null,
        };
        if (situacao is not { } valor) return null;
        CodigoComRotulo<SituacaoDoArquivoDoCandidato> codigo = CodigoComRotulo<SituacaoDoArquivoDoCandidato>.De(valor);
        return new(codigo.Codigo, codigo.Rotulo);
    }
}
