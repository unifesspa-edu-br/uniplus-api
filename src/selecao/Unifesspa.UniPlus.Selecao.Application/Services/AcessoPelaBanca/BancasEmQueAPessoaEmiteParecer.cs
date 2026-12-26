namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>Responde, sem registrar acesso, em quais bancas do processo a permissão de emitir o parecer é concedida à pessoa.</summary>
public sealed class BancasEmQueAPessoaEmiteParecer(
    ResolvedorDoAtoDaBancaDaHomologacao homologacao,
    ResolvedorDoAtoDaBancaDaClassificacao classificacao,
    IVerificadorDeAcesso verificador)
{
    internal async Task<Result<IReadOnlyList<BancaParaEmitirParecerDto>>> DaHomologacaoAsync(Guid processoId, CancellationToken cancellationToken) =>
        await PermitidasAsync(
            processoId, await homologacao.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false),
            PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao, cancellationToken).ConfigureAwait(false);

    internal async Task<Result<IReadOnlyList<BancaParaEmitirParecerDto>>> DaClassificacaoAsync(Guid processoId, CancellationToken cancellationToken) =>
        await PermitidasAsync(
            processoId, await classificacao.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false),
            PermissaoSelecao.InscricoesEmitirParecerDeClassificacao, cancellationToken).ConfigureAwait(false);

    private async Task<Result<IReadOnlyList<BancaParaEmitirParecerDto>>> PermitidasAsync(
        Guid processoId, Result<IReadOnlyList<ContextoDaBanca>> bancas, PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        if (bancas.IsFailure) return Result<IReadOnlyList<BancaParaEmitirParecerDto>>.Failure(bancas.Error!);
        List<BancaParaEmitirParecerDto> permitidas = [];
        foreach (ContextoDaBanca banca in bancas.Value!)
        {
            ResultadoDoAcesso resultado = await CapacidadesNosAtosDoInep
                .PodeNoContextoAsync(verificador, processoId, banca.Ato, permissao, cancellationToken).ConfigureAwait(false);
            if (resultado is ResultadoDoAcesso.IdentidadeIncompleta) return Result<IReadOnlyList<BancaParaEmitirParecerDto>>.Failure(AcessoAoProcesso.Recusa(resultado));
            if (resultado is ResultadoDoAcesso.Permitido)
                permitidas.Add(new(banca.Ato.Fase.FaseId, banca.Ato.Vinculos.BancaId, banca.Nome));
        }

        return Result<IReadOnlyList<BancaParaEmitirParecerDto>>.Success(permitidas);
    }
}
