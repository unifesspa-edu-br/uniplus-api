namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;

public sealed class VersaoDaInscricaoResolver(

    IProcessoSeletivoRepository processoSeletivoRepository,
    IRegistroCodecsEnvelope registroCodecs)
{
    public async Task<Result<VersaoConfiguracao>> ResolverAsync(Inscricao inscricao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);

        if (!inscricao.EhRascunho)
        {
            return await VersaoFixadaDaInscricaoResolver
                .ResolverAsync(inscricao.Formulario.VersaoFormularioId, inscricao.ProcessoSeletivoId, processoSeletivoRepository, cancellationToken)
                .ConfigureAwait(false);
        }
        Result<VersaoConfiguracao> atual = await VersaoAtualDoProcessoResolver
            .ResolverAsync(inscricao.ProcessoSeletivoId, processoSeletivoRepository, cancellationToken)
            .ConfigureAwait(false);
        return atual;
    }

    /// <summary>
    /// Leva o rascunho à versão que vale (<see cref="Inscricao.AdotarVersao"/>), na memória: quem grava é o
    /// salvar e o enviar, e a leitura só projeta o rascunho já adotado. A inscrição enviada fica como está.
    /// </summary>
    public async Task<Result> AdotarAsync(Inscricao inscricao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);

        if (!inscricao.EhRascunho)
        {
            return Result.Success();
        }

        Result<VersaoConfiguracao> atual = await VersaoAtualDoProcessoResolver
            .ResolverAsync(inscricao.ProcessoSeletivoId, processoSeletivoRepository, cancellationToken)
            .ConfigureAwait(false);
        return atual.IsFailure ? Result.Failure(atual.Error!) : Adotar(inscricao, atual.Value!);
    }

    private Result Adotar(Inscricao inscricao, VersaoConfiguracao versao)
    {
        if (versao.Id == inscricao.Formulario.VersaoFormularioId)
        {
            return Result.Success();
        }

        Result<EnvelopeReidratado> reidratado = ContextoDaVersaoFixadaResolver.Reidratar(versao, registroCodecs);
        return reidratado.IsFailure
            ? Result.Failure(reidratado.Error!)
            : inscricao.AdotarVersao(versao.Id, ContextoDaVersaoFixadaResolver.Admitidas(reidratado.Value!.Configuracao));
    }
}
