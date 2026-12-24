namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class RevogacaoDaDesignacaoNaBancaHandler
{
    private readonly IVerificadorDeAcesso _acesso;
    private readonly IUnidadeDasBancasNaVersaoVigente _fases;
    private readonly IComposicaoDaBancaRepository _repositorio;
    private readonly IUserContext _usuario;
    private readonly TimeProvider _relogio;
    private readonly IUnitOfWork _unitOfWork;

    public RevogacaoDaDesignacaoNaBancaHandler(IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases,
        IComposicaoDaBancaRepository repositorio, IUserContext usuario, TimeProvider relogio, IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        _acesso = acesso;
        _fases = fases;
        _repositorio = repositorio;
        _usuario = usuario;
        _relogio = relogio;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(RevogarDesignacaoNaBancaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Result resultadoDoAcesso = await AcessoAoProcesso.ExigirNaBancaAsync(
            (_acesso, _fases), (command.ProcessoId, command.FaseId, command.EtapaId, command.BancaId), PermissaoSelecao.BancasDesignar,
            ComposicaoDaBancaErrors.DesignacaoNaoEncontrada(command.DesignacaoId), cancellationToken).ConfigureAwait(false);
        if (resultadoDoAcesso.IsFailure) { return resultadoDoAcesso; }

        return await RevogarAposAcessoAsync(command, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> RevogarAposAcessoAsync(RevogarDesignacaoNaBancaCommand command, CancellationToken cancellationToken)
    {
        ComposicaoDaBanca? composicao = await _repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(
            command.ProcessoId, command.FaseId, command.EtapaId, command.BancaId, cancellationToken).ConfigureAwait(false);
        if (composicao is null)
        {
            return Result.Failure(ComposicaoDaBancaErrors.DesignacaoNaoEncontrada(command.DesignacaoId));
        }

        DateTimeOffset instante = _relogio.GetUtcNow();
        Result resultado = composicao.Revogar(command.DesignacaoId, GravacaoDaComposicao.Autor(_usuario), instante);
        return resultado.IsFailure ? resultado : await GravacaoDaComposicao.GravarAsync(_unitOfWork, cancellationToken).ConfigureAwait(false);
    }

}
