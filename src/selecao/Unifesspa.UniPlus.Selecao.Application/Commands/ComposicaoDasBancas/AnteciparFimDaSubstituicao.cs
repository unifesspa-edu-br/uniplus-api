namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed record AnteciparFimDaSubstituicaoCommand(Guid ProcessoId, Guid FaseId, Guid? EtapaId,
    Guid BancaId, Guid SubstituicaoId) : ICommand<Result>;

public sealed class AntecipacaoDoFimDaSubstituicaoHandler(IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases,
    IComposicaoDaBancaRepository repositorio, TimeProvider relogio, IUnitOfWork unidade)
{
    public async Task<Result> Handle(AnteciparFimDaSubstituicaoCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result resultadoDoAcesso = await AcessoAoProcesso.ExigirNaBancaAsync(
            (acesso, fases), (comando.ProcessoId, comando.FaseId, comando.EtapaId, comando.BancaId), PermissaoSelecao.BancasDesignar,
            ComposicaoDaBancaErrors.SubstituicaoNaoEncontrada(comando.SubstituicaoId), cancellationToken).ConfigureAwait(false);
        if (resultadoDoAcesso.IsFailure) { return resultadoDoAcesso; }
        ComposicaoDaBanca? composicao = await repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(comando.ProcessoId, comando.FaseId,
            comando.EtapaId, comando.BancaId, cancellationToken).ConfigureAwait(false);
        if (composicao is null) { return Result.Failure(ComposicaoDaBancaErrors.SubstituicaoNaoEncontrada(comando.SubstituicaoId)); }
        Result resultado = composicao.AnteciparFimDaSubstituicao(comando.SubstituicaoId, relogio.GetUtcNow());
        if (resultado.IsFailure) { return resultado; }
        return await GravacaoDaComposicao.GravarAsync(unidade, cancellationToken).ConfigureAwait(false);
    }

}
