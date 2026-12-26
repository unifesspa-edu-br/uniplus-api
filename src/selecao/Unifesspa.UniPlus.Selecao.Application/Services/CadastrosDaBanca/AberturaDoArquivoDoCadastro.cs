namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// Abre para a banca um arquivo que o cadastro aberto mostra, inclusive o que ela só confere, e nenhum outro. O que não existe, o de outra
/// inscrição, o de exigência que não cabe à banca e o que a pessoa não pode abrir têm a mesma recusa.
/// </summary>
/// <remarks>
/// A ordem: o acesso ao cadastro; o arquivo, só pela inscrição e pela exigência dele; a classe e a base legal na versão que a chamada
/// segue; o registro do acesso ao arquivo; e só então os documentos do cadastro e o endereço. O arquivo que não passa das conferências
/// anteriores ao registro não é registrado, porque ninguém teve acesso a ele.
/// </remarks>
public sealed class AberturaDoArquivoDoCadastro(AcessoAoCadastro cadastros, IDocumentoDaInscricaoRepository documentos,
    AcessoAoConteudoDoCadastro conteudo, ItensDoCadastroAberto itens, EmissaoDoAcessoAoArquivo emissao)
{
    internal async Task<Result<AcessoArquivoDoCandidatoDto>> AbrirAsync(
        ObterAcessoAoArquivoDaAvaliacaoQuery query, CancellationToken cancellationToken)
    {
        Result<CadastroPermitido> permitido = await cadastros
            .ExigirAsync(query.AtoAutorizado, query.ProcessoSeletivoId, query.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        if (permitido.IsFailure) return Result<AcessoArquivoDoCandidatoDto>.Failure(permitido.Error!);

        LeitorDosCadastros leitor = permitido.Value!.Leitor;
        CadastroNaVersao cadastro = permitido.Value!.NaVersao;
        ArquivoDaApresentacao? arquivo = await QuePodeSerAbertoAsync(query.ArquivoId, cadastro, leitor, cancellationToken).ConfigureAwait(false);
        if (arquivo is null) return NaoEncontrado();

        await conteudo.RegistrarAberturaDoArquivoAsync(leitor.Decisao, arquivo.Id, cancellationToken).ConfigureAwait(false);
        return await EmitirAsync(arquivo, new(query.AvaliacaoId, cadastro), query.Forma, leitor, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ArquivoDaApresentacao?> QuePodeSerAbertoAsync(
        Guid arquivoId, CadastroNaVersao cadastro, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        ArquivoDaApresentacao? arquivo = await documentos.ObterArquivoAsync(arquivoId, cancellationToken).ConfigureAwait(false);
        if (arquivo?.ApresentacaoId is not { } documentoId || arquivo.InscricaoId != cadastro.Encaminhamento.InscricaoId) return null;

        ApresentacaoDeDocumento? documento = await documentos.ObterApresentacaoAsync(documentoId, cancellationToken).ConfigureAwait(false);
        return documento is not null
            && AcessoAoConteudoDoCadastro.PermiteOArquivoDeAlguma(leitor.Decisao, QueUsamOArquivoDe(documento.ExigenciaId, cadastro)) ? arquivo : null;
    }

    // O arquivo enviado numa exigência pode servir também a outra: valem a classe e a base legal da exigência que a banca abre.
    private static DocumentoExigido[] QueUsamOArquivoDe(Guid exigenciaDoEnvioId, CadastroNaVersao cadastro)
    {
        IReadOnlyCollection<DocumentoExigido> todas = cadastro.Versao.Configuracao.Exigencias.DocumentosExigidos;
        ExigenciasDaBanca daBanca = ExigenciasDaBanca.De(cadastro.Versao.Configuracao, cadastro.Banca);
        return [.. todas.Where(exigencia => daBanca.Abre(exigencia.Id)
            && EnvioDasExigencias.QueRecebeOArquivoDe(todas, exigencia).Id == exigenciaDoEnvioId)];
    }

    private async Task<Result<AcessoArquivoDoCandidatoDto>> EmitirAsync(ArquivoDaApresentacao arquivo,
        (Guid AvaliacaoId, CadastroNaVersao NaVersao) cadastro, FormaDeEntregaDoArquivo forma, LeitorDosCadastros leitor,
        CancellationToken cancellationToken)
    {
        Result<ItensDoCadastro> mostrados = await itens
            .ListarAsync(cadastro.AvaliacaoId, cadastro.NaVersao, leitor.Decisao, cancellationToken).ConfigureAwait(false);
        if (mostrados.IsFailure) return Result<AcessoArquivoDoCandidatoDto>.Failure(mostrados.Error!);

        ArquivoDoItemDto? mostrado = mostrados.Value!.Itens.SelectMany(static item => item.Arquivos ?? [])
            .FirstOrDefault(doItem => doItem.ArquivoId == arquivo.Id);
        return mostrado is not null && arquivo.ChaveDefinitiva is { } chave
            ? await emissao.EmitirComONomeAsync(chave, $"{mostrado.Rotulo}.{FormatosDoArquivoDoCandidato.Extensao(arquivo.Formato)}",
                arquivo.TipoDeMidia, forma, cancellationToken).ConfigureAwait(false)
            : NaoEncontrado();
    }

    private static Result<AcessoArquivoDoCandidatoDto> NaoEncontrado() =>
        Result<AcessoArquivoDoCandidatoDto>.Failure(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
}
