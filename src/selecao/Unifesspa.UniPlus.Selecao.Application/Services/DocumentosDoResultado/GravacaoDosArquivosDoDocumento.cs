namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using System.Security.Cryptography;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Grava no armazenamento os arquivos de um documento do resultado. A remoção de cada um é marcada antes da gravação e só é desmarcada
/// quando o documento fica pronto: o arquivo de uma geração que não terminou é apagado pela rotina de limpeza.
/// </summary>
public sealed class GravacaoDosArquivosDoDocumento(
    IArquivosAApagarRepository arquivosAApagar, IUnitOfWork unidadeDeTrabalho, IGeradorDePdf gerador,
    IArmazenamentoDosArquivosVerificados armazenamento, IDocumentoAPublicarRepository documentosAPublicar, TimeProvider relogio)
{
    /// <summary>Quanto o arquivo fica guardado depois do prazo da geração, se o documento não ficar pronto.</summary>
    internal static readonly TimeSpan EsperaParaApagar = TimeSpan.FromHours(24);

    /// <summary>Marca a remoção, converte o arquivo em PDF e o grava. Cada chamada usa uma chave nova. Exige que não haja transação aberta.</summary>
    internal async Task<ArquivoGerado> GravarAsync(DocumentoDoResultado documento, ArquivoAConverter arquivo, CancellationToken cancellationToken)
    {
        DocumentoAPublicar registro = DocumentoAPublicar.IniciarGerado(
            documento.ProcessoSeletivoId, arquivo.NomeDoArquivo, FormatoDeDocumento.Pdf, documento.PrazoAte);
        await arquivosAApagar.AgendarLimpezaAsync(registro.ObjectKey, documento.PrazoAte + EsperaParaApagar, cancellationToken).ConfigureAwait(false);
        await unidadeDeTrabalho.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        byte[] pdf = await gerador.GerarAsync(arquivo.MontarTabelas(), cancellationToken).ConfigureAwait(false);
        await GuardarAsync(registro, pdf, cancellationToken).ConfigureAwait(false);
        registro.RegistrarGerado(pdf.LongLength, Convert.ToHexStringLower(SHA256.HashData(pdf)), relogio.GetUtcNow());
        return new(arquivo.Anexo, arquivo.Parte, arquivo.Total, registro, arquivo.Inscricoes);
    }

    // Quem cancelou se vê no token, e não no tipo da exceção: o tempo esgotado do cliente HTTP também chega como cancelamento. A chave
    // recusada é erro do programa, não do armazenamento.
    private async Task GuardarAsync(DocumentoAPublicar registro, byte[] pdf, CancellationToken cancellationToken)
    {
        try
        {
            await armazenamento.GravarAsync(registro.ObjectKey, pdf, registro.TipoDeMidia, cancellationToken).ConfigureAwait(false);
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
