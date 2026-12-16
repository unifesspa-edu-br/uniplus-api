namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Interfaces;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

public sealed class AcessoAoAcompanhamentoDoProcesso
{
    private readonly IProcessoSeletivoRepository _processos;
    private readonly IVerificadorDeAcesso _verificador;

    public AcessoAoAcompanhamentoDoProcesso(IProcessoSeletivoRepository processos, IVerificadorDeAcesso verificador)
    {
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(verificador);
        _processos = processos;
        _verificador = verificador;
    }

    public async Task<Result<EstadoDoProcesso>> ObterEstadoPermitidoAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        EstadoDoProcesso? estado = await _processos.ObterEstadoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (estado is null)
            return Result<EstadoDoProcesso>.Failure(AcessoAoProcesso.NaoEncontrado());

        ResultadoDoAcesso acesso = await AcessoAoProcesso.ExigirNaUnidadeAsync(
            _verificador,
            estado.UnidadeId,
            estado.EstaEmRascunho ? PermissaoSelecao.ProcessosConfigurar : PermissaoSelecao.ProcessosAcompanhar,
            unidade => AcessoAoProcesso.ResourceDoProcesso(unidade, processoSeletivoId),
            cancellationToken).ConfigureAwait(false);
        return acesso == ResultadoDoAcesso.Permitido
            ? Result<EstadoDoProcesso>.Success(estado)
            : Result<EstadoDoProcesso>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, AcessoAoProcesso.NaoEncontrado()));
    }
}
