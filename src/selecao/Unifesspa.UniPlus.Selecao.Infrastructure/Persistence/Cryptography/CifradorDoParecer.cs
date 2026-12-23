namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

using System.Text;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

internal sealed class CifradorDoParecer(IUniPlusEncryptionService cifra, IUniPlusBlindIndexService resumidor) : ICifradorDoParecer
{
    private const int TamanhoDoBloco = 1_024;

    // Cabe o conteúdo do voto com a maior observação, para todo voto ocupar um bloco só e o tamanho não dizer quanto se escreveu.
    private const int TamanhoDoBlocoDoVoto = 6 * TamanhoDoBloco;

    public async Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoParecer conteudo, CancellationToken cancellationToken) =>
        ConteudoCifradoDoParecer.Reidratar(await CifrarAsync(
            new CabecalhoDoParecer(conteudo.ParecerId, conteudo.Deferida, conteudo.MotivoId, conteudo.ItensDoEdital),
            BytesDoTexto(conteudo.Texto), cancellationToken).ConfigureAwait(false));

    public async Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoItemDoParecer conteudo, CancellationToken cancellationToken) =>
        ConteudoCifradoDoParecer.Reidratar(await CifrarAsync(
            new CabecalhoDoItem(conteudo.ItemDoParecerId, conteudo.Resultado, conteudo.MotivoId, conteudo.ItensDoEdital, conteudo.Arquivos,
                DataGravada.De(conteudo.DataDeEmissao), DataGravada.De(conteudo.DataDeVencimento)),
            BytesDoTexto(conteudo.Texto), cancellationToken).ConfigureAwait(false));

    public async Task<ConteudoCifradoDasMarcacoes> CifrarAsync(ConteudoDasMarcacoes conteudo, CancellationToken cancellationToken) =>
        ConteudoCifradoDasMarcacoes.Reidratar(await CifrarAsync(
            new CabecalhoDasMarcacoes(
                conteudo.RegistroId, [.. conteudo.Marcacoes.Select(MarcacaoGravada.De)], conteudo.EscolhaDaListaId),
            [], cancellationToken).ConfigureAwait(false));

    public async Task<TextoSensivelCifrado> CifrarAsync(ConteudoDaDevolucao conteudo, CancellationToken cancellationToken) =>
        TextoSensivelCifrado.Reidratar(await CifrarAsync(
            new CabecalhoDaDevolucao(conteudo.DevolucaoId),
            conteudo.Justificativa.ParaBytes(), cancellationToken).ConfigureAwait(false));

    public async Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoItemDoPedido conteudo, CancellationToken cancellationToken) =>
        ConteudoCifradoDoParecer.Reidratar(await CifrarAsync(
            new CabecalhoDoItemDoPedido(conteudo.ItemDoPedidoId, conteudo.MotivoId),
            BytesDoTexto(conteudo.Explicacao), cancellationToken).ConfigureAwait(false));

    public async Task<IReadOnlyList<DocumentoCifradoDaPreAnalise>> CifrarAsync(
        IReadOnlyList<DocumentoLidoNaPreAnalise> documentos, CancellationToken cancellationToken) =>
        await CifraEmParalelo.ExecutarAsync(documentos, CifrarLidoAsync, cancellationToken).ConfigureAwait(false);

    public Task<byte[]> ResumirAsync(Guid itemDoPedidoId, string? conteudo, CancellationToken cancellationToken) =>
        resumidor.ComputarAsync(
            SelecaoEncryptionKeys.SensiveisHmac,
            // A marca separa o item sem conteúdo do item com conteúdo vazio.
            Encoding.UTF8.GetBytes($"item-do-pedido:{itemDoPedidoId:D}:{(conteudo is null ? "ausente" : "presente:" + conteudo)}"),
            cancellationToken);

    public async Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoParecerPreliminar conteudo, CancellationToken cancellationToken) =>
        ConteudoCifradoDoParecer.Reidratar(await CifrarAsync(
            new CabecalhoDoParecerPreliminar(conteudo.ConclusaoId, conteudo.MotivoId),
            BytesDoTexto(conteudo.Texto), cancellationToken).ConfigureAwait(false));

    public async Task<ConteudoDoItemDoPedido> DecifrarItemDoPedidoAsync(
        Guid itemDoPedidoId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken)
    {
        (CabecalhoDoItemDoPedido cabecalho, byte[] texto) =
            await DecifrarAsync<CabecalhoDoItemDoPedido>(itemDoPedidoId, cifrado.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return new(cabecalho.Id, cabecalho.MotivoId, TextoOuNulo(texto));
    }

    public async Task<ConteudoDoParecerPreliminar> DecifrarParecerPreliminarAsync(
        Guid conclusaoId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken)
    {
        (CabecalhoDoParecerPreliminar cabecalho, byte[] texto) =
            await DecifrarAsync<CabecalhoDoParecerPreliminar>(conclusaoId, cifrado.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return new(cabecalho.Id, cabecalho.MotivoId, TextoOuNulo(texto));
    }

    public async Task<ConteudoCifradoDaConferencia> CifrarAsync(ConteudoDoRascunho conteudo, CancellationToken cancellationToken) =>
        ConteudoCifradoDaConferencia.Reidratar(await CifrarAsync(CabecalhoDoRascunho.De(conteudo), [], cancellationToken)
            .ConfigureAwait(false));

    public async Task<ConteudoDoRascunho> DecifrarRascunhoAsync(
        Guid rascunhoId, ConteudoCifradoDaConferencia cifrado, CancellationToken cancellationToken)
    {
        (CabecalhoDoRascunho cabecalho, _) =
            await DecifrarAsync<CabecalhoDoRascunho>(rascunhoId, cifrado.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return cabecalho.Ler();
    }

    public async Task<ParecerCifrado> CifrarAsync(ParecerEmClaro parecer, CancellationToken cancellationToken)
    {
        Task<ConteudoCifradoDoParecer> conteudo = CifrarAsync(parecer.Conteudo, cancellationToken);
        Task<ConteudoCifradoDasMarcacoes> marcacoes = CifrarAsync(parecer.Marcacoes, cancellationToken);
        Task<ItemCifradoDoParecer[]> documentos = CifraEmParalelo.ExecutarAsync(parecer.Documentos, CifrarDocumentoAsync, cancellationToken);
        await Task.WhenAll(conteudo, marcacoes, documentos).ConfigureAwait(false);
        return new(parecer.Conteudo.ParecerId, await conteudo.ConfigureAwait(false),
            await documentos.ConfigureAwait(false), await marcacoes.ConfigureAwait(false));
    }

    public async Task<VotoPreparado> CifrarAsync(VotoEmClaro voto, CancellationToken cancellationToken)
    {
        Task<TextoSensivelCifrado> conteudo = CifrarAsync(voto.Conteudo, cancellationToken);
        Task<ConteudoCifradoDasMarcacoes> marcacoes = CifrarAsync(voto.Marcacoes, cancellationToken);
        await Task.WhenAll(conteudo, marcacoes).ConfigureAwait(false);
        return new(voto, await conteudo.ConfigureAwait(false), await marcacoes.ConfigureAwait(false));
    }

    public async Task<TextoSensivelCifrado> CifrarAsync(ConteudoDaVotacao conteudo, CancellationToken cancellationToken) =>
        TextoSensivelCifrado.Reidratar(await CifrarAsync(
            new CabecalhoDaVotacao(conteudo.VotacaoId, conteudo.Resultado is { } resultado ? ResultadoGravado.De(resultado) : null),
            [], cancellationToken).ConfigureAwait(false));

    public async Task<ConteudoDaVotacao> DecifrarVotacaoAsync(
        Guid votacaoId, TextoSensivelCifrado cifrado, CancellationToken cancellationToken)
    {
        (CabecalhoDaVotacao cabecalho, _) =
            await DecifrarAsync<CabecalhoDaVotacao>(votacaoId, cifrado.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return new(cabecalho.Id, cabecalho.Resultado?.Ler());
    }

    public async Task<ParecerEmClaro> DecifrarAsync(ParecerDaBanca parecer, CancellationToken cancellationToken)
    {
        Task<ConteudoDoParecer> conteudo = DecifrarParecerAsync(parecer.Id, parecer.Conteudo, cancellationToken);
        Task<ConteudoDasMarcacoes> marcacoes = DecifrarMarcacoesAsync(parecer.Id, parecer.Marcacoes, cancellationToken);
        Task<DocumentoDecidido[]> documentos = CifraEmParalelo.ExecutarAsync<ItemDoParecer, DocumentoDecidido>(
            [.. parecer.Itens], (item, ct) => DecifrarDocumentoAsync(parecer.AvaliacaoId, item, ct), cancellationToken);
        await Task.WhenAll(conteudo, marcacoes, documentos).ConfigureAwait(false);
        return new(await conteudo.ConfigureAwait(false), await documentos.ConfigureAwait(false), await marcacoes.ConfigureAwait(false));
    }

    // O limite de chamadas ao mesmo tempo vale para todos os pareceres juntos, e não para cada um.
    public async Task<IReadOnlyList<DecisoesDoParecer>> DecifrarDecisoesAsync(IReadOnlyList<ParecerDaBanca> pareceres, CancellationToken cancellationToken)
    {
        ItemDoParecer[] itens = [.. pareceres.SelectMany(static parecer => parecer.Itens.OrderBy(static item => item.Id))];
        ConteudoDoParecer[] conteudos = await CifraEmParalelo.ExecutarAsync(
            pareceres, (parecer, ct) => DecifrarParecerAsync(parecer.Id, parecer.Conteudo, ct), cancellationToken).ConfigureAwait(false);
        ConteudoDoItemDoParecer[] documentos = await CifraEmParalelo.ExecutarAsync(
            itens, (item, ct) => DecifrarItemAsync(item.Id, item.Conteudo, ct), cancellationToken).ConfigureAwait(false);
        ILookup<Guid, ConteudoDoItemDoParecer> doParecer = itens.Zip(documentos)
            .ToLookup(static par => par.First.ParecerId, static par => par.Second);
        return [.. conteudos.Select(conteudo => new DecisoesDoParecer(conteudo, [.. doParecer[conteudo.ParecerId]]))];
    }

    public async Task<ConteudoDoParecer> DecifrarParecerAsync(
        Guid parecerId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken)
    {
        (CabecalhoDoParecer cabecalho, byte[] texto) =
            await DecifrarAsync<CabecalhoDoParecer>(parecerId, cifrado.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return new(cabecalho.Id, cabecalho.Deferida, cabecalho.MotivoId, TextoOuNulo(texto))
        {
            ItensDoEdital = cabecalho.ItensDoEdital is [_, ..] itens ? itens : [],
        };
    }

    public async Task<ConteudoDoItemDoParecer> DecifrarItemAsync(
        Guid itemDoParecerId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken)
    {
        (CabecalhoDoItem cabecalho, byte[] texto) =
            await DecifrarAsync<CabecalhoDoItem>(itemDoParecerId, cifrado.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return new(cabecalho.Id, cabecalho.Resultado, cabecalho.MotivoId, cabecalho.ItensDoEdital, TextoOuNulo(texto), cabecalho.Arquivos)
        {
            DataDeEmissao = DataGravada.Ler(cabecalho.DataDeEmissao),
            DataDeVencimento = DataGravada.Ler(cabecalho.DataDeVencimento),
        };
    }

    public async Task<ConteudoDasMarcacoes> DecifrarMarcacoesAsync(
        Guid registroId, ConteudoCifradoDasMarcacoes cifrado, CancellationToken cancellationToken)
    {
        (CabecalhoDasMarcacoes cabecalho, _) =
            await DecifrarAsync<CabecalhoDasMarcacoes>(registroId, cifrado.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return new(cabecalho.Id, cabecalho.EscolhaDaListaId, [.. cabecalho.Marcacoes.Select(static gravada => gravada.Ler())]);
    }

    public async Task<ConteudoDoVoto> DecifrarVotoAsync(
        Guid votoId, TextoSensivelCifrado cifrado, CancellationToken cancellationToken)
    {
        (CabecalhoDoVoto cabecalho, byte[] texto) =
            await DecifrarAsync<CabecalhoDoVoto>(votoId, cifrado.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return Enum.IsDefined((SentidoDoMotivo)cabecalho.Sentido) && TextoOuNulo(texto) is { } observacao
            ? new(cabecalho.Id, (SentidoDoMotivo)cabecalho.Sentido, observacao)
            : throw new InvalidOperationException("O conteúdo cifrado do voto não tem sentido que exista ou observação.");
    }

    public async Task<ConteudoDaDevolucao> DecifrarDevolucaoAsync(
        Guid devolucaoId, TextoSensivelCifrado cifrada, CancellationToken cancellationToken)
    {
        (CabecalhoDaDevolucao cabecalho, byte[] texto) =
            await DecifrarAsync<CabecalhoDaDevolucao>(devolucaoId, cifrada.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return new(cabecalho.Id, TextoSensivel.DeBytes(texto));
    }

    private async Task<TextoSensivelCifrado> CifrarAsync(ConteudoDoVoto conteudo, CancellationToken cancellationToken) =>
        TextoSensivelCifrado.Reidratar(await CifrarAsync(
            new CabecalhoDoVoto(conteudo.VotoId, (int)conteudo.Sentido),
            BytesDoTexto(conteudo.Observacao), TamanhoDoBlocoDoVoto, cancellationToken).ConfigureAwait(false));

    private async Task<ItemCifradoDoParecer> CifrarDocumentoAsync(DocumentoDecidido documento, CancellationToken cancellationToken) =>
        new(documento.Conteudo.ItemDoParecerId, documento.ItemId, documento.ComprovanteId,
            await CifrarAsync(documento.Conteudo, cancellationToken).ConfigureAwait(false));

    private async Task<DocumentoDecidido> DecifrarDocumentoAsync(Guid avaliacaoId, ItemDoParecer item, CancellationToken cancellationToken) =>
        new(ItemDaAnalise.IdentificadorDe(avaliacaoId, item.ExigenciaId, item.OcorrenciaId), item.ComprovanteId,
            await DecifrarItemAsync(item.Id, item.Conteudo, cancellationToken).ConfigureAwait(false));

    private async Task<DocumentoCifradoDaPreAnalise> CifrarLidoAsync(
        DocumentoLidoNaPreAnalise documento, CancellationToken cancellationToken) =>
        new(documento.Id, documento.ExigenciaId, documento.OcorrenciaId, documento.ComprovanteId,
            ConteudoCifradoDoParecer.Reidratar(await CifrarAsync(
                new CabecalhoDoDocumentoDaPreAnalise(documento.Id, documento.Arquivos), [], cancellationToken).ConfigureAwait(false)));

    private Task<byte[]> CifrarAsync<TCabecalho>(TCabecalho cabecalho, byte[] texto, CancellationToken cancellationToken)
        where TCabecalho : class, ICabecalhoCifrado =>
        CifrarAsync(cabecalho, texto, TamanhoDoBloco, cancellationToken);

    private Task<byte[]> CifrarAsync<TCabecalho>(
        TCabecalho cabecalho, byte[] texto, int tamanhoDoBloco, CancellationToken cancellationToken)
        where TCabecalho : class, ICabecalhoCifrado =>
        cifra.EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm,
            new ConteudoCompletadoEmBlocos(JsonDoCabecalho.Escrever(cabecalho), texto).ParaBytes(tamanhoDoBloco), cancellationToken);

    private async Task<(TCabecalho Cabecalho, byte[] Texto)> DecifrarAsync<TCabecalho>(
        Guid registroId, byte[] cifrado, CancellationToken cancellationToken)
        where TCabecalho : class, ICabecalhoCifrado
    {
        byte[] bytes = await cifra.DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, cifrado, cancellationToken).ConfigureAwait(false);
        ConteudoCompletadoEmBlocos conteudo = ObjetoDeValorGravado.DesserializarDocumento(
            () => ConteudoCompletadoEmBlocos.DeBytes(bytes), typeof(TCabecalho).Name);
        TCabecalho cabecalho = JsonDoCabecalho.Ler<TCabecalho>(conteudo.Cabecalho);
        return cabecalho.Id == registroId
            ? (cabecalho, conteudo.Texto)
            : throw new InvalidOperationException("O conteúdo cifrado pertence a outro registro.");
    }

    private static byte[] BytesDoTexto(string? texto) => Encoding.UTF8.GetBytes(texto ?? string.Empty);

    private static string? TextoOuNulo(byte[] texto) => texto.Length == 0 ? null : Encoding.UTF8.GetString(texto);
}
