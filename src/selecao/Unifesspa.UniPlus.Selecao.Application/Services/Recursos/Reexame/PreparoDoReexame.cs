namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A conclusão de um documento, conferida e cifrada, à espera dos bloqueios.</summary>
public sealed record ConclusaoPreparada(DocumentoReenviadoNoRecurso Documento, Guid Id, ConteudoCifradoDoParecer Conteudo);

/// <summary>Confere as decisões sobre os documentos pendentes, pelas regras do parecer, e cifra cada uma.</summary>
public sealed class PreparoDoReexame(ICifradorDoParecer cifrador)
{
    internal async Task<Result<IReadOnlyList<ConclusaoPreparada>>> PrepararAsync(
        ConcluirReexameDoRecursoCommand command, ReexameLido lido, CancellationToken cancellationToken)
    {
        Dictionary<Guid, DocumentoDoReexame> porItem = lido.PorItem();
        if (AguardaVerificacao(command.Decisoes, porItem))
        {
            return Result<IReadOnlyList<ConclusaoPreparada>>.Failure(ReexameDoRecursoErrors.ArquivoEmVerificacao());
        }

        Result<IReadOnlyList<DecisaoConferida>> conferidas = Conferir(command.Decisoes, lido, porItem);

        return conferidas.IsFailure
            ? Result<IReadOnlyList<ConclusaoPreparada>>.ValidationFailure(conferidas.Errors)
            : Result<IReadOnlyList<ConclusaoPreparada>>.Success(
                await CifrarAsync(conferidas.Value!, porItem, cancellationToken).ConfigureAwait(false));
    }

    // Recusa o pedido sobre documento cujo arquivo ainda se verifica, e o pedido quando nenhum outro documento está pendente.
    private static bool AguardaVerificacao(IReadOnlyList<DecisaoInformada> decisoes, Dictionary<Guid, DocumentoDoReexame> porItem) =>
        porItem.Values.All(static documento => documento.Situacao != SituacaoDoDocumentoNoReexame.Pendente)
        || decisoes.Any(decisao => decisao.ItemId is { } item && porItem.GetValueOrDefault(item)
            is { Situacao: SituacaoDoDocumentoNoReexame.AguardandoVerificacao });

    // Só os documentos pendentes se decidem, pelos itens que o cadastro mostra, inclusive o que a pessoa não pode abrir.
    private static Result<IReadOnlyList<DecisaoConferida>> Conferir(
        IReadOnlyList<DecisaoInformada> decisoes, ReexameLido lido, Dictionary<Guid, DocumentoDoReexame> porItem)
    {
        ItemDaAnalise[] pendentes = [.. lido.Cadastro.Analise.ADecidir.Where(item =>
            porItem.GetValueOrDefault(item.ItemId) is { Situacao: SituacaoDoDocumentoNoReexame.Pendente })];

        Guid[] foraDaLeitura = [.. porItem.Where(static par => par.Value.Situacao == SituacaoDoDocumentoNoReexame.Pendente)
            .Select(static par => par.Key).Except(pendentes.Select(static item => item.ItemId))];

        return ConferenciaDoReexame.Conferir(
            decisoes, pendentes, lido.ItensSemAcesso(), foraDaLeitura, ConteudoDoCadastro.ComoMotivosDoParecer(lido.Motivos));
    }

    private async Task<IReadOnlyList<ConclusaoPreparada>> CifrarAsync(
        IReadOnlyList<DecisaoConferida> decisoes, Dictionary<Guid, DocumentoDoReexame> porItem, CancellationToken cancellationToken)
    {
        List<ConclusaoPreparada> preparadas = [];
        foreach (DecisaoConferida decisao in decisoes)
        {
            DocumentoDoReexame documento = porItem[decisao.Item.ItemId];
            Guid id = Guid.CreateVersion7();
            ConteudoDoItemDoParecer conteudo = decisao.Conteudo(id, [.. documento.Verificados.Select(static arquivo => arquivo.HashSha256!)]);
            preparadas.Add(new(documento.Documento, id, await cifrador.CifrarAsync(conteudo, cancellationToken).ConfigureAwait(false)));
        }

        return preparadas;
    }
}
