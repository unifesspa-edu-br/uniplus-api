namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using DTOs;

using Kernel.Results;

using ProcessosSeletivos;

using Services;
using Services.Rascunhos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Handler do <see cref="ObterConformidadeDoRascunhoQuery"/>. Confirma o acesso antes de ler o documento, lê o instante uma só vez,
/// forma o processo em memória com a configuração do documento e o avalia pelo mesmo painel do processo gravado. Os cadastros são
/// lidos sem bloqueio e nada é gravado; a revisão do rascunho vai junto, para quem consulta saber de qual revisão o painel veio.
/// </summary>
public static class ObterConformidadeDoRascunhoQueryHandler
{
    public static async Task<Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>>> Handle(
        ObterConformidadeDoRascunhoQuery query,
        IRascunhoDeProcessoSeletivoRepository rascunhos,
        IVerificadorDeAcesso verificador,
        LeituraDoInstanteDoComando instantes,
        ConfiguracaoDoRascunhoAPublicar montagem,
        AvaliacaoDaConformidade avaliacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(rascunhos);
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(instantes);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(avaliacao);

        return await CalcularAsync(query.Id, rascunhos, verificador, instantes, montagem, avaliacao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>>> CalcularAsync(
        Guid id,
        IRascunhoDeProcessoSeletivoRepository rascunhos,
        IVerificadorDeAcesso verificador,
        LeituraDoInstanteDoComando instantes,
        ConfiguracaoDoRascunhoAPublicar montagem,
        AvaliacaoDaConformidade avaliacao,
        CancellationToken cancellationToken)
    {
        Result<ConfiguracaoDoRascunhoLida> lida = await LeituraDoRascunhoAcessivel
            .LerConfiguracaoAsync(id, rascunhos, verificador, instantes, montagem, cancellationToken)
            .ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>>.ValidationFailure(lida.Errors);
        }

        ConformidadeProcessoSeletivoDto painel = await avaliacao
            .AvaliarAntesDaPrimeiraPublicacaoAsync(lida.Value!.Configuracao.Processo, lida.Value.Configuracao.Origem, cancellationToken)
            .ConfigureAwait(false);

        return Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>>.Success(new(painel, lida.Value.Revisao));
    }
}
