namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Abre para a banca um arquivo que consta da última versão de um recurso do julgamento ou dos documentos que o resultado contestado
/// avaliou, e nenhum outro. O que não existe, o de versão anterior, o que entrou depois da decisão, o de outra inscrição e o que a
/// pessoa não pode abrir têm a mesma recusa.
/// </summary>
/// <remarks>
/// A ordem: o acesso ao recurso, que registra a inscrição; o arquivo, entre os da última versão do recurso e, fora deles, entre os
/// avaliados, cuja leitura registra o acesso ao cadastro; a classe e a base legal da exigência; o registro do acesso ao arquivo; e
/// só então o endereço. O arquivo que não passa das conferências anteriores ao registro dele não é registrado, porque ninguém teve
/// acesso a ele.
/// </remarks>
public sealed class AberturaDoArquivoDoRecursoDaBanca(AcessoAoJulgamentoDaBanca acesso, RecursosReunidosNoJulgamento reunidos,
    DocumentosAReenviarDaPessoa aReenviar, MontagemDoResultadoContestado contestado, IDocumentoDaInscricaoRepository arquivos,
    EmissaoDoAcessoAoArquivo emissao)
{
    internal async Task<Result<AcessoArquivoDoCandidatoDto>> AbrirAsync(
        RecursoAbertoPelaBanca aberto, Guid arquivoId, FormaDeEntregaDoArquivo forma, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<RecursoReunido>> lidos = await reunidos.ListarAsync(aberto.Julgamento, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) { return Result<AcessoArquivoDoCandidatoDto>.Failure(lidos.Error!); }

        Result<ArquivoLiberado?> procurado = await ProcurarAsync(aberto, lidos.Value!, arquivoId, cancellationToken).ConfigureAwait(false);
        if (procurado.IsFailure) { return Result<AcessoArquivoDoCandidatoDto>.Failure(procurado.Error!); }
        if (procurado.Value is not { Arquivo: var arquivo, Chave: var chave, Rotulo: var rotulo }) { return NaoEncontrado(); }

        await acesso.RegistrarAberturaDoArquivoAsync(aberto, arquivo.Id, cancellationToken).ConfigureAwait(false);
        return await emissao.EmitirComORotuloAsync(arquivo, chave, rotulo, forma, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ArquivoLiberado?>> ProcurarAsync(
        RecursoAbertoPelaBanca aberto, IReadOnlyList<RecursoReunido> lidos, Guid arquivoId, CancellationToken cancellationToken)
    {
        ArquivoLiberado? doRecurso = await QuePodeAbrirAsync(aberto, lidos, arquivoId, cancellationToken).ConfigureAwait(false);

        return doRecurso is not null || !aberto.ContestaDecisaoTomadaNaChamada
            ? Result<ArquivoLiberado?>.Success(doRecurso)
            : await EntreOsAvaliadosAsync(aberto, lidos, arquivoId, cancellationToken).ConfigureAwait(false);
    }

    // O resultado contestado só lista o arquivo avaliado que a pessoa pode abrir.
    private async Task<Result<ArquivoLiberado?>> EntreOsAvaliadosAsync(
        RecursoAbertoPelaBanca aberto, IReadOnlyList<RecursoReunido> lidos, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<ResultadoContestadoParaABancaDto> resultado = await contestado
            .MontarAsync(aberto, RecursosReunidosNoJulgamento.DoUltimoAto(lidos).Resultado, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) { return Result<ArquivoLiberado?>.Failure(resultado.Error!); }

        ArquivoDoItemDto? avaliado = resultado.Value!.Documentos.SelectMany(static documento => documento.Arquivos)
            .FirstOrDefault(item => item.ArquivoId == arquivoId);
        ArquivoDaApresentacao? arquivo = avaliado is null
            ? null
            : await arquivos.ObterArquivoAsync(arquivoId, cancellationToken).ConfigureAwait(false);

        return Result<ArquivoLiberado?>.Success(arquivo?.InscricaoId == aberto.Julgamento.InscricaoId && arquivo.ChaveDefinitiva is { } chave
            ? new(arquivo, chave, avaliado!.Rotulo)
            : null);
    }

    // O arquivo de uma das últimas versões, verificado e que a pessoa pode abrir; nulo nos demais casos.
    private async Task<ArquivoLiberado?> QuePodeAbrirAsync(
        RecursoAbertoPelaBanca aberto, IReadOnlyList<RecursoReunido> lidos, Guid arquivoId, CancellationToken cancellationToken)
    {
        (RecursoReunido Reunido, DocumentoNoRecurso Documento) = lidos
            .SelectMany(static reunido => reunido.Versao.Conteudo.Documentos.Select(documento => (Reunido: reunido, Documento: documento)))
            .FirstOrDefault(par => par.Documento.ArquivoId == arquivoId);
        if (Documento is null) { return null; }

        ArquivoDaApresentacao arquivo = Reunido.Arquivos.ObterDaVersao(Documento);
        DocumentoExigido exigencia = await aReenviar
            .ExigenciaAsync(Reunido.Resultado, Documento.ExigenciaId, cancellationToken).ConfigureAwait(false);

        return arquivo.ChaveDefinitiva is { } chave && AcessoAoConteudoDoCadastro.PermiteOArquivo(aberto.Permissoes(), exigencia)
            ? new(arquivo, chave, Reunido.Arquivos.RotuloDe(arquivo))
            : null;
    }

    private static Result<AcessoArquivoDoCandidatoDto> NaoEncontrado() =>
        Result<AcessoArquivoDoCandidatoDto>.Failure(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);

    private sealed record ArquivoLiberado(ArquivoDaApresentacao Arquivo, string Chave, string Rotulo);
}
