namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>Com o cadastro bloqueado, confere o parecer final e o grava como o que vale.</summary>
public sealed class ConclusaoPelaVotacao(SituacaoDoCadastroNaVotacao situacao, LeituraDosDocumentosEmVotacao documentos,
    PreparoDoParecerDaVotacao preparo, GravacaoDoParecer gravacao, IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    internal async Task<Result<ParecerDaVotacaoRegistradoDto>> ConcluirAsync(RegistrarParecerDaVotacaoCommand command,
        AvaliacaoEmVotacao lida, ParecerDaVotacaoLido parecer, AvaliacaoTravada travada, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<FieldError>> daSituacao = await situacao.RecusasAsync(command.AtoAutorizado, lida.Encaminhamento,
            parecer.Documentos.EnviouNestaConvocacao, travada.Atuacao.Instante, cancellationToken).ConfigureAwait(false);
        if (daSituacao.IsFailure) return Result<ParecerDaVotacaoRegistradoDto>.ValidationFailure(daSituacao.Errors);

        ParecerFinalPreparado? preparado = await PreparadoAsync(parecer, travada, cancellationToken).ConfigureAwait(false);
        Result<VotacaoDaAvaliacao> votacao = travada.Votacoes.ConferirParecerFinal(new(command.NumeroDaVotacao, parecer.Informado,
            parecer.Motivos, daSituacao.Value!, parecer.Documentos.Comprovantes, preparado, parecer.Vigente));
        DomainError? daVersao = await documentos
            .RecusaDaVersaoAsync(parecer.Documentos, travada.Avaliacao, command.Precondicao, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> recusas = Recusas(votacao.Errors, daVersao);
        return recusas.Count > 0
            ? Result<ParecerDaVotacaoRegistradoDto>.ValidationFailure(recusas)
            : await GravarAsync(votacao.Value!, parecer, preparado!, travada, cancellationToken).ConfigureAwait(false);
    }

    // A votação pode ter sido decidida depois do preparo: sem cifrar aqui, o parecer sem recusa chegaria sem a cifra.
    private async Task<ParecerFinalPreparado?> PreparadoAsync(
        ParecerDaVotacaoLido parecer, AvaliacaoTravada travada, CancellationToken cancellationToken) => parecer.Preparado
        ?? await preparo.CifrarAsync(parecer, travada.Votacoes.SentidoDaDecisao, cancellationToken).ConfigureAwait(false);

    // A repetição só se responde sozinha: com o cadastro em outra versão, o que se comparou pode não ser mais o que vale.
    private static IReadOnlyList<FieldError> Recusas(IReadOnlyList<FieldError> doDominio, DomainError? daVersao) => RecusasDoAto.Juntar(
        daVersao is null ? doDominio : [.. doDominio.Where(static recusa => recusa.Error.Code != ParecerDaBancaErrorCodes.Repetido)],
        daVersao);

    private async Task<Result<ParecerDaVotacaoRegistradoDto>> GravarAsync(VotacaoDaAvaliacao votacao, ParecerDaVotacaoLido parecer,
        ParecerFinalPreparado preparado, AvaliacaoTravada travada, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> comprovantes = parecer.Documentos.Comprovantes;
        Result<ParecerDaBanca> gravado = await gravacao.SalvarAsync(travada.Avaliacao.ConcluirPelaVotacao(votacao, travada.Designacao,
            preparado, comprovantes, parecer.Ultimo, travada.Atuacao.Instante), cancellationToken).ConfigureAwait(false);
        return gravado.IsFailure
            ? Result<ParecerDaVotacaoRegistradoDto>.ValidationFailure(gravado.Errors)
            : Result<ParecerDaVotacaoRegistradoDto>.Success(new(gravado.Value!.Id, votacao.Numero, gravado.Value!.RegistradoEm,
                RevisaoDoCadastro.ETagDe(
                    avaliacoes.ObterVersaoDaLinha(travada.Avaliacao), comprovantes, parecer.Documentos.EscolhaDaListaId)));
    }
}
