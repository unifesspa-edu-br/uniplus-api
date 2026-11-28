namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using Kernel.Results;

using Services;
using Services.Rascunhos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// A leitura do rascunho que a pessoa pode ver: o rascunho que não existe, o que já virou processo e o que a pessoa não configura
/// na unidade que ele tem agora recebem a mesma recusa, antes de qualquer leitura do documento.
/// </summary>
internal static class LeituraDoRascunhoAcessivel
{
    internal static async Task<Result<RascunhoDeProcessoSeletivo>> LerAsync(
        Guid id, IRascunhoDeProcessoSeletivoRepository rascunhos, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        RascunhoDeProcessoSeletivo? rascunho = await rascunhos.ObterAsync(id, cancellationToken).ConfigureAwait(false);
        if (rascunho is null)
        {
            return Result<RascunhoDeProcessoSeletivo>.Failure(AcessoAoProcesso.NaoEncontrado());
        }

        Result acesso = await AcessoAoProcesso
            .ExigirConfigurarNaUnidadeAtualAsync(verificador, rascunho.UnidadeAdministradoraOrigemId, id, cancellationToken)
            .ConfigureAwait(false);

        return acesso.IsFailure
            ? Result<RascunhoDeProcessoSeletivo>.Failure(acesso.Error!)
            : Result<RascunhoDeProcessoSeletivo>.Success(rascunho);
    }

    /// <summary>
    /// O rascunho acessível e a configuração que o documento dele entrega à primeira publicação, no instante lido uma só vez. O
    /// acesso é decidido antes do instante e da leitura do documento.
    /// </summary>
    internal static async Task<Result<ConfiguracaoDoRascunhoLida>> LerConfiguracaoAsync(
        Guid id,
        IRascunhoDeProcessoSeletivoRepository rascunhos,
        IVerificadorDeAcesso verificador,
        LeituraDoInstanteDoComando instantes,
        ConfiguracaoDoRascunhoAPublicar montagem,
        CancellationToken cancellationToken)
    {
        Result<RascunhoDeProcessoSeletivo> rascunho = await LerAsync(id, rascunhos, verificador, cancellationToken).ConfigureAwait(false);
        Result<InstanteDoComando> instante = rascunho.IsFailure ? Result<InstanteDoComando>.ValidationFailure(rascunho.Errors) : instantes.Ler();

        return instante.IsFailure
            ? Result<ConfiguracaoDoRascunhoLida>.ValidationFailure(instante.Errors)
            : await MontarAsync(rascunho.Value!, instante.Value, montagem, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ConfiguracaoDoRascunhoLida>> MontarAsync(
        RascunhoDeProcessoSeletivo rascunho, InstanteDoComando instante, ConfiguracaoDoRascunhoAPublicar montagem, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoDoRascunho> configuracao = await montagem.MontarAsync(rascunho, instante, cancellationToken).ConfigureAwait(false);

        return configuracao.IsFailure
            ? Result<ConfiguracaoDoRascunhoLida>.ValidationFailure(configuracao.Errors)
            : Result<ConfiguracaoDoRascunhoLida>.Success(new ConfiguracaoDoRascunhoLida(configuracao.Value!, rascunho.ETag));
    }
}

/// <summary>A configuração do rascunho com a revisão do rascunho de que ela foi lida.</summary>
internal sealed record ConfiguracaoDoRascunhoLida(ConfiguracaoDoRascunho Configuracao, string Revisao);
