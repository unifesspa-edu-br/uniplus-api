namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>Responde, sem registrar acesso, em quais das bancas dadas a permissão de emitir o parecer é concedida.</summary>
internal static class CapacidadeDeEmitirParecer
{
    internal static async Task<Result<IReadOnlyList<BancaParaEmitirParecerDto>>> ConsultarAsync(
        IVerificadorDeAcesso verificador, Guid processoId, Result<IReadOnlyList<ContextoDaBanca>> bancas,
        PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        if (bancas.IsFailure) return Result<IReadOnlyList<BancaParaEmitirParecerDto>>.Failure(bancas.Error!);
        List<BancaParaEmitirParecerDto> permitidas = [];
        foreach (ContextoDaBanca banca in bancas.Value!)
        {
            ResultadoDoAcesso resultado = await CapacidadesNosAtosDoInep
                .PodeNoContextoAsync(verificador, processoId, banca.Ato, permissao, cancellationToken).ConfigureAwait(false);
            if (resultado is ResultadoDoAcesso.IdentidadeIncompleta) return Result<IReadOnlyList<BancaParaEmitirParecerDto>>.Failure(AcessoAoProcesso.Recusa(resultado));
            if (resultado is ResultadoDoAcesso.Permitido)
                permitidas.Add(new(banca.Ato.Fase.FaseId, banca.Ato.Vinculos.BancaId, banca.Banca.Citacao));
        }

        return Result<IReadOnlyList<BancaParaEmitirParecerDto>>.Success(permitidas);
    }
}
