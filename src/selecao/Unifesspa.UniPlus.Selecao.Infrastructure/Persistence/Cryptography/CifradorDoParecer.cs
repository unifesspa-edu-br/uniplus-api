namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

using System.Text;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class CifradorDoParecer(IUniPlusEncryptionService cifra) : ICifradorDoParecer
{
    private const int TamanhoDoBloco = 1_024;

    public async Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoParecer conteudo, CancellationToken cancellationToken) =>
        ConteudoCifradoDoParecer.Reidratar(await CifrarAsync(
            new CabecalhoDoParecer(conteudo.ParecerId, conteudo.Deferida, conteudo.MotivoId),
            BytesDoTexto(conteudo.Texto), cancellationToken).ConfigureAwait(false));

    public async Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoItemDoParecer conteudo, CancellationToken cancellationToken) =>
        ConteudoCifradoDoParecer.Reidratar(await CifrarAsync(
            new CabecalhoDoItem(conteudo.ItemDoParecerId, conteudo.Resultado, conteudo.MotivoId, conteudo.ItensDoEdital, conteudo.Arquivos,
                DataGravada.De(conteudo.DataDeEmissao), DataGravada.De(conteudo.DataDeVencimento)),
            BytesDoTexto(conteudo.Texto), cancellationToken).ConfigureAwait(false));

    public async Task<ConteudoCifradoDasMarcacoes> CifrarAsync(ConteudoDasMarcacoes conteudo, CancellationToken cancellationToken) =>
        ConteudoCifradoDasMarcacoes.Reidratar(await CifrarAsync(
            new CabecalhoDasMarcacoes(conteudo.RegistroId, [.. conteudo.Marcacoes.Select(MarcacaoGravada.De)]),
            [], cancellationToken).ConfigureAwait(false));

    public async Task<TextoSensivelCifrado> CifrarAsync(ConteudoDaDevolucao conteudo, CancellationToken cancellationToken) =>
        TextoSensivelCifrado.Reidratar(await CifrarAsync(
            new CabecalhoDaDevolucao(conteudo.DevolucaoId),
            conteudo.Justificativa.ParaBytes(), cancellationToken).ConfigureAwait(false));

    public async Task<ParecerCifrado> CifrarAsync(ParecerEmClaro parecer, CancellationToken cancellationToken)
    {
        Task<ConteudoCifradoDoParecer> conteudo = CifrarAsync(parecer.Conteudo, cancellationToken);
        Task<ConteudoCifradoDasMarcacoes> marcacoes = CifrarAsync(parecer.Marcacoes, cancellationToken);
        Task<ItemCifradoDoParecer[]> documentos = CifraEmParalelo.ExecutarAsync(parecer.Documentos, CifrarDocumentoAsync, cancellationToken);
        await Task.WhenAll(conteudo, marcacoes, documentos).ConfigureAwait(false);
        return new(parecer.Conteudo.ParecerId, await conteudo.ConfigureAwait(false),
            await documentos.ConfigureAwait(false), await marcacoes.ConfigureAwait(false));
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

    public async Task<ConteudoDoParecer> DecifrarParecerAsync(
        Guid parecerId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken)
    {
        (CabecalhoDoParecer cabecalho, byte[] texto) =
            await DecifrarAsync<CabecalhoDoParecer>(parecerId, cifrado.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return new(cabecalho.Id, cabecalho.Deferida, cabecalho.MotivoId, TextoOuNulo(texto));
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
        return new(cabecalho.Id, [.. cabecalho.Marcacoes.Select(static gravada => gravada.Ler())]);
    }

    public async Task<ConteudoDaDevolucao> DecifrarDevolucaoAsync(
        Guid devolucaoId, TextoSensivelCifrado cifrada, CancellationToken cancellationToken)
    {
        (CabecalhoDaDevolucao cabecalho, byte[] texto) =
            await DecifrarAsync<CabecalhoDaDevolucao>(devolucaoId, cifrada.ParaBytes(), cancellationToken).ConfigureAwait(false);
        return new(cabecalho.Id, TextoSensivel.DeBytes(texto));
    }

    private async Task<ItemCifradoDoParecer> CifrarDocumentoAsync(DocumentoDecidido documento, CancellationToken cancellationToken) =>
        new(documento.Conteudo.ItemDoParecerId, documento.ItemId, documento.ComprovanteId,
            await CifrarAsync(documento.Conteudo, cancellationToken).ConfigureAwait(false));

    private async Task<DocumentoDecidido> DecifrarDocumentoAsync(Guid avaliacaoId, ItemDoParecer item, CancellationToken cancellationToken) =>
        new(ItemDaAnalise.IdentificadorDe(avaliacaoId, item.ExigenciaId, item.OcorrenciaId), item.ComprovanteId,
            await DecifrarItemAsync(item.Id, item.Conteudo, cancellationToken).ConfigureAwait(false));

    private Task<byte[]> CifrarAsync<TCabecalho>(TCabecalho cabecalho, byte[] texto, CancellationToken cancellationToken)
        where TCabecalho : class, ICabecalhoCifrado =>
        cifra.EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm,
            new ConteudoCompletadoEmBlocos(JsonDoCabecalho.Escrever(cabecalho), texto).ParaBytes(TamanhoDoBloco), cancellationToken);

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
