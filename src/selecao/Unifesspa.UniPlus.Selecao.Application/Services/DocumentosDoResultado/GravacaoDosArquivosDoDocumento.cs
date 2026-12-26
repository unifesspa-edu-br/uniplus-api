namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using System.Security.Cryptography;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Grava no armazenamento os arquivos de um documento do resultado. A remoção de cada um é marcada antes da gravação e só é desmarcada
/// quando o documento fica pronto: o arquivo de uma geração que não terminou é apagado pela rotina de limpeza.
/// </summary>
public sealed class GravacaoDosArquivosDoDocumento(
    IArquivosAApagarRepository arquivosAApagar, IUnitOfWork unidadeDeTrabalho, IGeradorDePdf geradorDePdf, IGeradorDePlanilha geradorDePlanilha,
    IArmazenamentoDosArquivosVerificados armazenamento, IDocumentoAPublicarRepository documentosAPublicar, TimeProvider relogio)
{
    /// <summary>Quanto o arquivo fica guardado depois do prazo da geração, se o documento não ficar pronto.</summary>
    internal static readonly TimeSpan EsperaParaApagar = TimeSpan.FromHours(24);

    /// <summary>Marca a remoção, gera o arquivo e o grava. Cada chamada usa uma chave nova. Exige que não haja transação aberta.</summary>
    internal async Task<ArquivoGerado> GravarAsync(DocumentoDoResultado documento, ArquivoAConverter arquivo, CancellationToken cancellationToken)
    {
        DocumentoAPublicar registro = DocumentoAPublicar.IniciarGerado(
            documento.ProcessoSeletivoId, arquivo.NomeDoArquivo, arquivo.Formato, documento.PrazoAte);
        await arquivosAApagar.AgendarLimpezaAsync(registro.ObjectKey, documento.PrazoAte + EsperaParaApagar, cancellationToken).ConfigureAwait(false);
        await unidadeDeTrabalho.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        byte[] conteudo = await GerarConteudoAsync(arquivo, cancellationToken).ConfigureAwait(false);
        await GuardarAsync(registro, conteudo, cancellationToken).ConfigureAwait(false);
        registro.RegistrarGerado(conteudo.LongLength, Convert.ToHexStringLower(SHA256.HashData(conteudo)), relogio.GetUtcNow());
        return new(arquivo.Anexo, arquivo.Parte, arquivo.Total, registro, arquivo.Inscricoes);
    }

    private Task<byte[]> GerarConteudoAsync(ArquivoAConverter arquivo, CancellationToken cancellationToken) => arquivo switch
    {
        ArquivoPdfAConverter pdf => geradorDePdf.GerarAsync(pdf.MontarTabelas(), cancellationToken),
        ArquivoDePlanilhaAConverter planilha => Task.FromResult(geradorDePlanilha.Gerar(planilha.Planilha)),
        _ => throw new ArgumentOutOfRangeException(nameof(arquivo), arquivo.Formato, "Formato de arquivo sem gerador."),
    };

    // Quem cancelou se vê no token, e não no tipo da exceção: o tempo esgotado do cliente HTTP também chega como cancelamento. A chave
    // recusada é erro do programa, não do armazenamento.
    private async Task GuardarAsync(DocumentoAPublicar registro, byte[] conteudo, CancellationToken cancellationToken)
    {
        try
        {
            await armazenamento.GravarAsync(registro.ObjectKey, conteudo, registro.TipoDeMidia, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception causa) when (!cancellationToken.IsCancellationRequested && causa is not ArgumentException)
        {
            throw new FalhaAoGuardarArquivoGeradoException(causa);
        }
    }

    /// <returns>As remoções marcadas para os arquivos, ou nulo se falta a de algum: ele pode já ter sido apagado do armazenamento.</returns>
    internal async Task<IReadOnlyList<ArquivoAApagar>?> RemocoesMarcadasAsync(IReadOnlyList<ArquivoGerado> arquivos, CancellationToken cancellationToken)
    {
        string[] chaves = [.. arquivos.Select(static arquivo => arquivo.Documento.ObjectKey)];
        IReadOnlyList<ArquivoAApagar> marcadas = await arquivosAApagar.ListarDasChavesAsync(chaves, cancellationToken).ConfigureAwait(false);
        return marcadas.Count == chaves.Length ? marcadas : null;
    }

    /// <summary>Registra os arquivos do documento que ficou pronto e desmarca a remoção deles, na transação de quem chama.</summary>
    internal async Task ManterAsync(
        IReadOnlyList<ArquivoGerado> arquivos, IReadOnlyList<ArquivoAApagar> remocoes, CancellationToken cancellationToken)
    {
        foreach (ArquivoGerado arquivo in arquivos)
            await documentosAPublicar.AdicionarAsync(arquivo.Documento, cancellationToken).ConfigureAwait(false);
        foreach (ArquivoAApagar remocao in remocoes)
            await arquivosAApagar.RemoverChaveAgendadaAsync(remocao.Id, cancellationToken).ConfigureAwait(false);
    }
}
