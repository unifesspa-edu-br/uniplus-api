namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>
/// Os documentos reenviados na forma do item do cadastro, na ordem dele. Do documento que quem consulta não pode abrir saem a exigência
/// e a situação, sem arquivo e sem o que o parecer e o reexame escreveram.
/// </summary>
public sealed class ItensDoReexameAberto(IReexamesDosRecursos reexames, ICifradorDoParecer cifrador)
{
    internal async Task<IReadOnlyList<ItemDoReexameDto>> MontarAsync(ReexameLido lido, CancellationToken cancellationToken)
    {
        Dictionary<Guid, DocumentoDoReexame> porItem = lido.PorItem();
        Dictionary<Guid, ItemDoParecer> recusas = await RecusasAsync(porItem, cancellationToken).ConfigureAwait(false);

        List<ItemDoReexameDto> itens = [];
        foreach ((Guid itemId, ItemDoCadastroDto doCadastro) in ItensReexaminados(lido, porItem))
        {
            DocumentoDoReexame documento = porItem[itemId];
            ItemDoReexameDto item = Item(itemId, doCadastro, documento);
            itens.Add(await AbertoAsync(item, lido, documento, recusas, cancellationToken).ConfigureAwait(false));
        }

        return itens;
    }

    // O identificador sai do documento lido: o item do cadastro só o traz quando há o que a banca decida nele.
    private static IEnumerable<(Guid ItemId, ItemDoCadastroDto Item)> ItensReexaminados(
        ReexameLido lido, Dictionary<Guid, DocumentoDoReexame> porItem) => lido.Cadastro.Lido.Documentos
        .Zip(lido.Cadastro.Itens, (documento, item) => (ItemId: lido.Cadastro.ItemDe(documento), Item: item))
        .Where(par => porItem.ContainsKey(par.ItemId));

    private async Task<Dictionary<Guid, ItemDoParecer>> RecusasAsync(
        Dictionary<Guid, DocumentoDoReexame> porItem, CancellationToken cancellationToken) =>
        (await reexames
            .ListarRecusasAsync([.. porItem.Values.Select(static documento => documento.Documento.ItemDoParecerId)], cancellationToken)
            .ConfigureAwait(false)).ToDictionary(static recusa => recusa.Id);

    private static ItemDoReexameDto SemAcesso(ItemDoReexameDto item) =>
        item with { Situacao = CodigoComRotulo<SituacaoDaEntrega>.De(SituacaoDaEntrega.EntregueSemAcesso) };

    private static ItemDoReexameDto Item(Guid itemId, ItemDoCadastroDto doCadastro, DocumentoDoReexame documento) =>
        new(itemId, doCadastro.Exigencia, doCadastro.FormularioCodigo)
        {
            Pessoa = doCadastro.Pessoa,
            DadosComprovados = doCadastro.DadosComprovados,
            PedeDataDeEmissao = doCadastro.PedeDataDeEmissao,
            PedeDataDeVencimento = doCadastro.PedeDataDeVencimento,
            Situacao = CodigoComRotulo<SituacaoDaEntrega>.De(SituacaoDaEntrega.Entregue),
            SituacaoDoReexame = CodigoComRotulo<SituacaoDoDocumentoNoReexame>.De(documento.Situacao),
        };

    private Task<ItemDoReexameDto> AbertoAsync(ItemDoReexameDto item, ReexameLido lido, DocumentoDoReexame documento,
        Dictionary<Guid, ItemDoParecer> recusas, CancellationToken cancellationToken) =>
        lido.ItensSemAcesso().Contains(item.ItemId)
            ? Task.FromResult(SemAcesso(item))
            : ComOConteudoAsync(item, lido, documento, recusas[documento.Documento.ItemDoParecerId], cancellationToken);

    private async Task<ItemDoReexameDto> ComOConteudoAsync(ItemDoReexameDto item, ReexameLido lido, DocumentoDoReexame documento,
        ItemDoParecer recusa, CancellationToken cancellationToken)
    {
        ConteudoDoItemDoParecer doParecer = await cifrador.DecifrarItemAsync(recusa.Id, recusa.Conteudo, cancellationToken)
            .ConfigureAwait(false);

        return item with
        {
            Arquivos = Arquivos(lido, documento),
            Recusa = new(Motivo(lido, doParecer.MotivoId), doParecer.Texto, doParecer.ItensDoEdital),
            Conclusao = await ConclusaoAsync(lido, documento, cancellationToken).ConfigureAwait(false),
        };
    }

    private async Task<ConclusaoDoDocumentoDto?> ConclusaoAsync(
        ReexameLido lido, DocumentoDoReexame documento, CancellationToken cancellationToken)
    {
        ReexameDeDocumento? conclusao = lido.Conclusoes.SingleOrDefault(concluido =>
            documento.Documento.EDoDocumento(concluido.ExigenciaId, concluido.OcorrenciaId));
        if (conclusao is null)
        {
            return null;
        }

        ConteudoDoItemDoParecer conteudo = await cifrador.DecifrarItemAsync(conclusao.Id, conclusao.Conteudo, cancellationToken)
            .ConfigureAwait(false);

        return Concluido(lido, conteudo);
    }

    private static ConclusaoDoDocumentoDto Concluido(ReexameLido lido, ConteudoDoItemDoParecer conteudo) =>
        new(conteudo.Resultado.Codigo(), Motivo(lido, conteudo.MotivoId), conteudo.Texto, conteudo.ItensDoEdital)
        {
            DataDeEmissao = conteudo.DataDeEmissao,
            DataDeVencimento = conteudo.DataDeVencimento,
        };

    private static ArquivoReenviadoDto[] Arquivos(ReexameLido lido, DocumentoDoReexame documento) =>
        [.. lido.ArquivosDe(documento).Select(reenviado => new ArquivoReenviadoDto(
            reenviado.Arquivo.Id,
            lido.RotuloDe(reenviado.Arquivo),
            CodigoComRotulo<FormatoPermitido>.De(reenviado.Arquivo.Formato),
            CodigoComRotulo<SituacaoDoArquivoNoReexame>.De(reenviado.Situacao))
        {
            TamanhoBytes = reenviado.Arquivo.TamanhoBytes,
        })];

    private static MotivoCitadoDto? Motivo(ReexameLido lido, Guid? motivoId) =>
        lido.Motivos.FirstOrDefault(motivo => motivo.MotivoDeDecisaoId == motivoId) is { } motivo
            ? new(motivo.MotivoDeDecisaoId, motivo.Codigo, motivo.Descricao)
            : null;
}
