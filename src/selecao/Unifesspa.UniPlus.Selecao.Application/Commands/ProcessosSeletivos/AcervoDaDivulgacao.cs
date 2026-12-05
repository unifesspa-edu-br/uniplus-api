namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.Text.Json.Nodes;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.ArquivosEnviados;

/// <summary>
/// Copia para o acervo público o que a divulgação publica — o documento do edital, os anexos e os
/// modelos que a versão congelou, e os documentos de um ato do processo — e monta o ato divulgado,
/// com os endereços, que a linha do certame registra depois da cópia.
/// </summary>
/// <remarks>
/// O que se publica vem do envelope ou do registro do ato — nome, formato, tamanho e hash —, e do
/// cadastro só se lê onde está a cópia selada privada. Documento sem cópia selada, ou com outro
/// conteúdo, é dado inconsistente: divulgar o endereço de um arquivo que não é o congelado seria pior
/// que não divulgar.
/// </remarks>
public sealed class AcervoDaDivulgacao
{
    private readonly IDocumentoAPublicarRepository _documentos;
    private readonly IModeloDeDocumentoRepository _modelos;
    private readonly IAcervoPublico _acervo;
    private readonly IEnderecoNoAcervoPublico _endereco;

    public AcervoDaDivulgacao(
        IDocumentoAPublicarRepository documentos,
        IModeloDeDocumentoRepository modelos,
        IAcervoPublico acervo,
        IEnderecoNoAcervoPublico endereco)
    {
        _documentos = documentos;
        _modelos = modelos;
        _acervo = acervo;
        _endereco = endereco;
    }

    private Uri EnderecoDe(string chave) => _endereco.De(chave);

    /// <summary>
    /// Copia o edital, os anexos e os modelos para o acervo e devolve o ato divulgado.
    /// </summary>
    internal async Task<AtoDivulgado> CopiarVersaoAoAcervoAsync(
        VersaoConfiguracao versao,
        AtoDoProcesso ato,
        JsonObject envelope,
        CancellationToken cancellationToken)
    {
        DocumentoDivulgado principal = await CopiarEditalAoAcervoAsync(versao, AtoDaDivulgacao.De(ato), envelope, cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<DocumentoDivulgado> anexos = await CopiarAnexosAoAcervoAsync(versao, envelope, cancellationToken)
            .ConfigureAwait(false);
        await CopiarModelosAoAcervoAsync(versao, envelope, cancellationToken).ConfigureAwait(false);

        return new AtoDivulgado(versao.AtoCriadorId, versao.NumeroVersao, principal.UrlDownload, [principal, .. anexos]);
    }

    private async Task<DocumentoDivulgado> CopiarEditalAoAcervoAsync(
        VersaoConfiguracao versao,
        AtoDaDivulgacao ato,
        JsonObject envelope,
        CancellationToken cancellationToken)
    {
        EditalNoAcervo edital = LeituraDoCertameEdital.EditalCongeladoNoAcervo(envelope, ato, versao.ProcessoSeletivoId);
        DocumentoAPublicar documento = await ObterCopiaSeladaDoEditalAsync(versao, edital, cancellationToken).ConfigureAwait(false);
        DocumentoDivulgado divulgado = DivulgarEdital(edital, documento);

        await _acervo
            .CopiarAsync(
                documento.ObjectKeyConfirmado!,
                edital.Chave,
                new DocumentoNoAcervo(documento.TipoDeMidia, edital.NomeDeApresentacao, versao.AtoCriadorId, versao.ProcessoSeletivoId, edital.HashSha256),
                cancellationToken)
            .ConfigureAwait(false);

        return divulgado;
    }

    private DocumentoDivulgado DivulgarEdital(EditalNoAcervo edital, DocumentoAPublicar documento) => new(
        PapelDoDocumentoDivulgado.Principal,
        edital.NomeDeApresentacao,
        documento.TipoDeMidia,
        documento.TamanhoBytes ?? throw new InvalidOperationException(
            $"O documento do edital {edital.DocumentoEditalId} está confirmado e sem tamanho gravado."),
        edital.HashSha256,
        EnderecoDe(edital.Chave).OriginalString);

    private async Task<DocumentoAPublicar> ObterCopiaSeladaDoEditalAsync(
        VersaoConfiguracao versao, EditalNoAcervo edital, CancellationToken cancellationToken)
    {
        DocumentoAPublicar? documento = await _documentos
            .ObterPorIdAsync(edital.DocumentoEditalId, cancellationToken)
            .ConfigureAwait(false);

        return documento is not null
            && documento.ProcessoSeletivoId == versao.ProcessoSeletivoId
            && documento.ObjectKeyConfirmado is not null
            && string.Equals(documento.HashSha256, edital.HashSha256, StringComparison.Ordinal)
                ? documento
                : throw new InvalidOperationException(
                    $"O documento do edital {edital.DocumentoEditalId}, congelado na versão {versao.NumeroVersao} do processo {versao.ProcessoSeletivoId}, não tem cópia selada com o conteúdo congelado.");
    }

    private async Task<IReadOnlyList<DocumentoDivulgado>> CopiarAnexosAoAcervoAsync(
        VersaoConfiguracao versao, JsonObject envelope, CancellationToken cancellationToken)
    {
        List<AnexoDoEdital> anexos = LeituraDoCertameEdital.AnexosCongelados(envelope, versao.ProcessoSeletivoId);
        IReadOnlyList<DocumentoAPublicar> cadastrados = await ListarCadastrosDosAnexosAsync(versao, anexos, cancellationToken).ConfigureAwait(false);

        List<DocumentoDivulgado> divulgados = [];
        foreach (AnexoDoEdital anexo in anexos)
        {
            divulgados.Add(await CopiarAnexoAoAcervoAsync(versao, anexo, cadastrados, cancellationToken).ConfigureAwait(false));
        }

        return divulgados;
    }

    private async Task<IReadOnlyList<DocumentoAPublicar>> ListarCadastrosDosAnexosAsync(
        VersaoConfiguracao versao, List<AnexoDoEdital> anexos, CancellationToken cancellationToken) =>
        anexos.Count == 0 ? [] : await _documentos.ListarDoProcessoAsync(
            versao.ProcessoSeletivoId, [.. anexos.Select(static a => a.DocumentoId)], cancellationToken).ConfigureAwait(false);

    private async Task<DocumentoDivulgado> CopiarAnexoAoAcervoAsync(
        VersaoConfiguracao versao,
        AnexoDoEdital anexo,
        IReadOnlyList<DocumentoAPublicar> cadastrados,
        CancellationToken cancellationToken)
    {
        string chavePrivada = ChaveDaCopiaSeladaDoAnexo(versao, anexo, cadastrados);
        string chave = ChaveNoAcervoPublico.DoAnexo(versao.ProcessoSeletivoId, versao.AtoCriadorId, anexo);
        await _acervo
            .CopiarAsync(
                chavePrivada,
                chave,
                new DocumentoNoAcervo(anexo.TipoDeMidia, anexo.NomeArquivo, versao.AtoCriadorId, versao.ProcessoSeletivoId, anexo.HashSha256),
                cancellationToken)
            .ConfigureAwait(false);

        return anexo.DivulgadoEm(EnderecoDe(chave).OriginalString);
    }

    private static string ChaveDaCopiaSeladaDoAnexo(
        VersaoConfiguracao versao, AnexoDoEdital anexo, IReadOnlyList<DocumentoAPublicar> cadastrados)
    {
        DocumentoAPublicar? cadastrado = cadastrados.FirstOrDefault(d => d.Id == anexo.DocumentoId);
        return cadastrado?.ObjectKeyConfirmado is { } chave && string.Equals(cadastrado.HashSha256, anexo.HashSha256, StringComparison.Ordinal)
            ? chave
            : throw new InvalidOperationException(
                $"O anexo {anexo.Id} do edital, congelado na versão {versao.NumeroVersao} do processo {versao.ProcessoSeletivoId}, não tem cópia selada com o conteúdo congelado.");
    }

    private async Task CopiarModelosAoAcervoAsync(
        VersaoConfiguracao versao, JsonObject envelope, CancellationToken cancellationToken)
    {
        List<ModeloDaExigencia> modelos = LeituraDoCertameDocumentos.ModelosCongelados(envelope, versao.ProcessoSeletivoId);
        IReadOnlyList<ModeloDeDocumento> cadastrados = await ListarCadastrosDosModelosAsync(versao, modelos, cancellationToken).ConfigureAwait(false);

        foreach (ModeloDaExigencia modelo in modelos)
        {
            await CopiarModeloAoAcervoAsync(versao, modelo, cadastrados, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<IReadOnlyList<ModeloDeDocumento>> ListarCadastrosDosModelosAsync(
        VersaoConfiguracao versao, List<ModeloDaExigencia> modelos, CancellationToken cancellationToken) =>
        modelos.Count == 0 ? [] : await _modelos.ListarDoProcessoAsync(
            versao.ProcessoSeletivoId, [.. modelos.Select(static m => m.ModeloId)], cancellationToken).ConfigureAwait(false);

    private async Task CopiarModeloAoAcervoAsync(
        VersaoConfiguracao versao,
        ModeloDaExigencia modelo,
        IReadOnlyList<ModeloDeDocumento> cadastrados,
        CancellationToken cancellationToken)
    {
        string chavePrivada = ChaveDaCopiaSeladaDoModelo(versao, modelo, cadastrados);
        await _acervo
            .CopiarAsync(
                chavePrivada,
                ChaveNoAcervoPublico.DoModelo(versao.ProcessoSeletivoId, versao.AtoCriadorId, modelo),
                new DocumentoNoAcervo(
                    FormatosDeArquivo.TipoDeMidia(FormatosDeDocumento.ParaFormatoDeArquivo(modelo.Formato)),
                    modelo.NomeArquivo,
                    versao.AtoCriadorId,
                    versao.ProcessoSeletivoId,
                    modelo.HashSha256),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static string ChaveDaCopiaSeladaDoModelo(
        VersaoConfiguracao versao, ModeloDaExigencia modelo, IReadOnlyList<ModeloDeDocumento> cadastrados)
    {
        ModeloDeDocumento? cadastrado = cadastrados.FirstOrDefault(m => m.Id == modelo.ModeloId);
        return cadastrado?.ObjectKeyConfirmado is { } chave && string.Equals(cadastrado.HashSha256, modelo.HashSha256, StringComparison.Ordinal)
            ? chave
            : throw new InvalidOperationException(
                $"O modelo de documento {modelo.ModeloId}, congelado na versão {versao.NumeroVersao} do processo {versao.ProcessoSeletivoId}, não tem cópia selada com o conteúdo congelado.");
    }

    /// <summary>
    /// Copia o principal e os anexos do ato do processo para o acervo e devolve o ato divulgado.
    /// </summary>
    internal async Task<AtoDivulgado> CopiarAtoAoAcervoAsync(AtoDoProcesso ato, CancellationToken cancellationToken)
    {
        IReadOnlyList<DocumentoAPublicar> cadastrados = await ListarDocumentosDoAtoAsync(ato, cancellationToken).ConfigureAwait(false);

        DocumentoDivulgado principal = await CopiarPrincipalDoAtoAoAcervoAsync(
            ato, SeladoDoAto(ato, cadastrados, ato.DocumentoPrincipalId), cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<DocumentoDivulgado> anexos = await CopiarAnexosDoAtoAoAcervoAsync(ato, cadastrados, cancellationToken).ConfigureAwait(false);
        return new AtoDivulgado(ato.Id, null, principal.UrlDownload, [principal, .. anexos]);
    }

    private async Task<IReadOnlyList<DocumentoAPublicar>> ListarDocumentosDoAtoAsync(AtoDoProcesso ato, CancellationToken cancellationToken) =>
        await _documentos.ListarDoProcessoAsync(
            ato.ProcessoSeletivoId,
            [ato.DocumentoPrincipalId, .. ato.Anexos.Select(static a => a.DocumentoAPublicarId)],
            cancellationToken).ConfigureAwait(false);

    private async Task<IReadOnlyList<DocumentoDivulgado>> CopiarAnexosDoAtoAoAcervoAsync(
        AtoDoProcesso ato, IReadOnlyList<DocumentoAPublicar> cadastrados, CancellationToken cancellationToken)
    {
        List<DocumentoDivulgado> documentos = [];
        foreach (AnexoDoAtoDoProcesso anexo in ato.Anexos.OrderBy(static a => a.Ordem))
        {
            documentos.Add(await CopiarAnexoDoAtoAoAcervoAsync(
                ato, anexo, SeladoDoAto(ato, cadastrados, anexo.DocumentoAPublicarId), cancellationToken).ConfigureAwait(false));
        }

        return documentos;
    }

    private async Task<DocumentoDivulgado> CopiarPrincipalDoAtoAoAcervoAsync(
        AtoDoProcesso ato,
        DocumentoSelado documento,
        CancellationToken cancellationToken)
    {
        string chave = ChaveNoAcervoPublico.DoEdital(
            ato.DataDoAto.Year,
            ato.IdentificadorNoEnderecoWebDaUnidadeAdministradora,
            ato.TipoCodigo,
            ato.IdentificadorLegivelDoProcesso,
            ato.Id,
            documento.Hash,
            documento.Formato);
        string nome = $"{ato.IdentificadorLegivelDoProcesso}-{ChaveNoAcervoPublico.SegmentoDoTipo(ato.TipoCodigo)}.{FormatosDeArquivo.Extensao(FormatosDeDocumento.ParaFormatoDeArquivo(documento.Formato))}";

        return await CopiarDocumentoDoAtoAsync(
            PapelDoDocumentoDivulgado.Principal, nome, nome, chave, ato, documento, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<DocumentoDivulgado> CopiarAnexoDoAtoAoAcervoAsync(
        AtoDoProcesso ato,
        AnexoDoAtoDoProcesso anexo,
        DocumentoSelado documento,
        CancellationToken cancellationToken)
    {
        string chave = ChaveNoAcervoPublico.DoAnexo(ato.ProcessoSeletivoId, ato.Id, anexo.Id, documento.Hash, documento.Formato);

        // O rótulo exibido não carrega extensão; o nome de download precisa dela para o arquivo abrir
        // no programa certo.
        string extensao = FormatosDeArquivo.Extensao(FormatosDeDocumento.ParaFormatoDeArquivo(documento.Formato));
        string nomeDeDownload = anexo.NomeDeExibicao.EndsWith($".{extensao}", StringComparison.OrdinalIgnoreCase)
            ? anexo.NomeDeExibicao
            : $"{anexo.NomeDeExibicao}.{extensao}";

        return await CopiarDocumentoDoAtoAsync(
            PapelDoDocumentoDivulgado.Anexo, anexo.NomeDeExibicao, nomeDeDownload, chave, ato, documento, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<DocumentoDivulgado> CopiarDocumentoDoAtoAsync(
        string papel,
        string nome,
        string nomeDeDownload,
        string chave,
        AtoDoProcesso ato,
        DocumentoSelado documento,
        CancellationToken cancellationToken)
    {
        await _acervo
            .CopiarAsync(
                documento.ChavePrivada,
                chave,
                new DocumentoNoAcervo(documento.TipoDeMidia, nomeDeDownload, ato.Id, ato.ProcessoSeletivoId, documento.Hash),
                cancellationToken)
            .ConfigureAwait(false);

        return new DocumentoDivulgado(
            papel, nome, documento.TipoDeMidia, documento.TamanhoBytes, documento.Hash, EnderecoDe(chave).OriginalString);
    }

    /// <summary>
    /// O documento do ato com a cópia selada privada de onde o acervo o lê. Documento ausente, de
    /// outro processo ou sem cópia selada é dado inconsistente: divulgar o endereço de um arquivo que o
    /// ato não oficializou seria pior que não divulgar.
    /// </summary>
    private static DocumentoSelado SeladoDoAto(AtoDoProcesso ato, IReadOnlyList<DocumentoAPublicar> cadastrados, Guid documentoId)
    {
        DocumentoAPublicar? cadastrado = cadastrados.FirstOrDefault(d => d.Id == documentoId);

        return cadastrado is { ObjectKeyConfirmado: { } chavePrivada, HashSha256: { } hash, TamanhoBytes: { } tamanho }
            ? new DocumentoSelado(chavePrivada, hash, tamanho, cadastrado.Formato, cadastrado.TipoDeMidia)
            : throw new InvalidOperationException(
                $"O documento {documentoId} do ato {ato.Id} do processo {ato.ProcessoSeletivoId} não tem cópia selada confirmada.");
    }

    private sealed record DocumentoSelado(
        string ChavePrivada,
        string Hash,
        long TamanhoBytes,
        FormatoDeDocumento Formato,
        string TipoDeMidia);
}
