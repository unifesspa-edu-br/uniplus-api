namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O cadastro lido antes dos bloqueios, com os envios contados de novo depois deles.</summary>
/// <param name="Encaminhamento">A convocação que a banca recebeu.</param>
/// <param name="Documentos">Os documentos lidos, com a informação de se chegou um envio depois.</param>
internal sealed record CadastroRelidoParaADevolucao(EncaminhamentoDaConvocacao Encaminhamento, DocumentosRelidos Documentos);

/// <summary>O cadastro que pode ser devolvido, com o que se grava.</summary>
internal sealed record DevolucaoLiberada(
    AvaliacaoDaConvocacao Avaliacao, DevolucaoPreparada Preparada, IReadOnlyCollection<Guid> Comprovantes);

/// <summary>
/// Confere, com os bloqueios já tomados, se o cadastro pode ser devolvido. A designação que mudou e o cadastro não encontrado impedem
/// o resto e saem sozinhos; as demais recusas saem juntas. O limite de cadastros em análise de quem avalia não impede a devolução.
/// </summary>
public sealed class ConferenciaDaDevolucao(IVerificadorDeAcesso verificador, BuscaDoCadastroSobTrava busca,
    LeituraDaSituacaoDaBanca situacaoDaBanca, ConferenciaDaInscricaoDoCadastro inscricao, IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    internal async Task<Result<DevolucaoLiberada>> ConferirAsync(DevolverCadastroCommand command, CadastroRelidoParaADevolucao relido,
        Result<DevolucaoPreparada> preparada, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, command.AtoAutorizado, command.ProcessoSeletivoId,
            PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken).ConfigureAwait(false))
        {
            return Result<DevolucaoLiberada>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        }

        AvaliacaoDaConvocacao? avaliacao = await busca.EncontrarAsync(
            command.AtoAutorizado, command.ProcessoSeletivoId, command.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        return avaliacao is null
            ? Result<DevolucaoLiberada>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada())
            : await ConferirCadastroAsync(command, relido, preparada, avaliacao, instante, cancellationToken).ConfigureAwait(false);
    }

    // A falha em ler a configuração ou a publicação sai sozinha: sem elas não se sabe o que recusar.
    private async Task<Result<DevolucaoLiberada>> ConferirCadastroAsync(DevolverCadastroCommand command,
        CadastroRelidoParaADevolucao relido, Result<DevolucaoPreparada> preparada, AvaliacaoDaConvocacao avaliacao, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        Result<SituacaoDaBancaNaChamada> daBanca = await situacaoDaBanca
            .LerAsync(command.AtoAutorizado, relido.Encaminhamento, instante, cancellationToken).ConfigureAwait(false);
        return daBanca.IsFailure
            ? Result<DevolucaoLiberada>.Failure(daBanca.Error!)
            : Decidir(relido, preparada, avaliacao,
            [
                daBanca.Value!.ConfiguracaoMudou,
                daBanca.Value!.RecusaPeloResultado(),
                avaliacao.RecusaParaDevolver(),
                await inscricao.RecusaDaCanceladaAsync(relido.Encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false),
                RevisaoRelida.Recusa(relido.Documentos, command.Precondicao, avaliacoes.ObterVersaoDaLinha(avaliacao)),
            ]);
    }

    private static Result<DevolucaoLiberada> Decidir(
        CadastroRelidoParaADevolucao relido, Result<DevolucaoPreparada> preparada, AvaliacaoDaConvocacao avaliacao,
        IReadOnlyList<DomainError?> daSituacao)
    {
        FieldError[] recusas = [.. daSituacao.OfType<DomainError>().Select(static recusa => new FieldError(null, recusa)),
            .. preparada.Errors];
        return recusas.Length == 0
            ? Result<DevolucaoLiberada>.Success(new(avaliacao, preparada.Value!, relido.Documentos.ComprovantesDaRevisao))
            : Result<DevolucaoLiberada>.ValidationFailure(recusas);
    }
}
