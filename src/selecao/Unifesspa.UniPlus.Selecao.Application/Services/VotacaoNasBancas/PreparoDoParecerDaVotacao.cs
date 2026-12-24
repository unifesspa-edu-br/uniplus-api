namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>O que o parecer final precisa e se lê fora dos votos.</summary>
/// <param name="Documentos">O que quem assina leu do cadastro.</param>
/// <param name="Informado">O parecer como foi enviado.</param>
/// <param name="Motivos">Os motivos que o edital dá à banca.</param>
/// <param name="Ultimo">O último parecer do cadastro; nulo quando não há.</param>
/// <param name="Vigente">O parecer que vale; nulo quando o cadastro não tem um.</param>
/// <param name="Preparado">O parecer cifrado; nulo enquanto não há sentido apurado ou quando o conteúdo tem recusa.</param>
internal sealed record ParecerDaVotacaoLido(DocumentosDaVotacao Documentos, ParecerFinalInformado Informado,
    IReadOnlyCollection<MotivoDoParecer> Motivos, ParecerDaBanca? Ultimo, ParecerVigente? Vigente, ParecerFinalPreparado? Preparado)
{
    public override string ToString() => nameof(ParecerDaVotacaoLido);
}

/// <summary>Confere e cifra o parecer final antes dos bloqueios, e lê o parecer que vale para recusar a repetição.</summary>
public sealed class PreparoDoParecerDaVotacao(
    ICifradorDoParecer cifrador, IAvaliacoesDaConvocacaoRepository avaliacoes, IVotacoesDaAvaliacaoRepository votacoes)
{
    internal async Task<ParecerDaVotacaoLido> PrepararAsync(ParecerFinalInformado informado, AvaliacaoDaConvocacao avaliacao,
        DocumentosDaVotacao documentos, CancellationToken cancellationToken)
    {
        ParecerDaBanca? ultimo = await avaliacoes.ObterUltimoParecerAsync(avaliacao.Id, cancellationToken).ConfigureAwait(false);
        ParecerVigente? vigente = ultimo is not null && ultimo.Id == avaliacao.ParecerVigenteId
            ? new(ultimo, await cifrador.DecifrarAsync(ultimo, cancellationToken).ConfigureAwait(false))
            : null;
        VotacoesDaAvaliacao votos = await votacoes.ObterAsync(avaliacao.Id, cancellationToken).ConfigureAwait(false);
        ParecerDaVotacaoLido lido = new(documentos, informado, documentos.Conteudo.MotivosDoParecer(), ultimo, vigente, null);
        return lido with { Preparado = await CifrarAsync(lido, votos.SentidoDaDecisao, cancellationToken).ConfigureAwait(false) };
    }

    /// <returns>Nulo sem sentido apurado ou com recusa do conteúdo, que o domínio responde.</returns>
    internal async Task<ParecerFinalPreparado?> CifrarAsync(
        ParecerDaVotacaoLido lido, SentidoDoMotivo? apurado, CancellationToken cancellationToken)
    {
        if (apurado is not { } sentido || lido.Informado.Recusas(lido.Motivos).Count > 0
            || lido.Informado.RecusasPeloSentido(lido.Motivos, sentido).Count > 0)
        {
            return null;
        }

        ParecerEmClaro emClaro = lido.Informado.EmClaro(lido.Motivos, sentido);
        return new(emClaro, await cifrador.CifrarAsync(emClaro, cancellationToken).ConfigureAwait(false));
    }
}
