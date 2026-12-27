namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Quem recorreu, o texto, as respostas e os documentos dos recursos do julgamento e, no recurso contra uma chamada ou contra a
/// classificação, o resultado contestado, para a banca que o julga. O CPF e os demais identificadores respondidos saem mascarados,
/// e o item sensível sem base legal não sai (ADR-0153).
/// </summary>
public sealed class MontagemDoConteudoDoRecursoDaBanca(ReexamesDoConteudoDaBanca reexames, DocumentosAReenviarDaPessoa aReenviar,
    PessoasDosDocumentosDoRecurso pessoas, MontagemDoResultadoContestado contestado,
    MontagemDoResultadoContestadoDaClassificacao daClassificacao)
{
    private const string TituloDaCandidata = "Pessoa candidata";

    internal async Task<Result<ConteudoDoRecursoParaABancaDto>> MontarAsync(
        RecursoAbertoPelaBanca aberto, CancellationToken cancellationToken)
    {
        Result<ConteudoReunido> lidos = await reexames.LerAsync(aberto.Julgamento, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) { return Result<ConteudoDoRecursoParaABancaDto>.Failure(lidos.Error!); }
        Result<IReadOnlyList<RecursoParaABancaDto>> recursos = await RecursosAsync(aberto, lidos.Value!, cancellationToken).ConfigureAwait(false);
        return recursos.IsFailure ? Result<ConteudoDoRecursoParaABancaDto>.Failure(recursos.Error!)
            : await ComQuemRecorreuAsync(aberto, RecursosReunidosNoJulgamento.DoUltimoAto(lidos.Value!.Recursos),
                recursos.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<RecursoParaABancaDto>>> RecursosAsync(
        RecursoAbertoPelaBanca aberto, ConteudoReunido lidos, CancellationToken cancellationToken)
    {
        DecisoesDaProjecao permissoes = aberto.Permissoes();
        List<RecursoParaABancaDto> recursos = [];
        foreach (RecursoReunido reunido in lidos.Recursos)
        {
            Result<IReadOnlyList<DocumentoDoRecursoParaABancaDto>> documentos = await DocumentosAsync(
                aberto.Julgamento.TipoDeDecisao, reunido, lidos, permissoes, cancellationToken).ConfigureAwait(false);
            if (documentos.IsFailure) { return Result<IReadOnlyList<RecursoParaABancaDto>>.Failure(documentos.Error!); }
            recursos.Add(new(reunido.Versao.Numero, reunido.Versao.ApresentadaEm, Secoes(reunido, permissoes),
                documentos.Value!));
        }

        return Result<IReadOnlyList<RecursoParaABancaDto>>.Success(recursos);
    }

    private async Task<Result<ConteudoDoRecursoParaABancaDto>> ComQuemRecorreuAsync(RecursoAbertoPelaBanca aberto,
        RecursoReunido ultimo, IReadOnlyList<RecursoParaABancaDto> recursos, CancellationToken cancellationToken)
    {
        PessoaQueRecorreuDto pessoa = await pessoas.QuemRecorreuAsync(aberto, ultimo, cancellationToken).ConfigureAwait(false);
        ConteudoDoRecursoParaABancaDto conteudo = new(pessoa, recursos);
        if (!TemResultadoContestado(aberto)) { return Result<ConteudoDoRecursoParaABancaDto>.Success(conteudo); }

        Result<ResultadoContestadoParaABancaDto> resultado = await MontarContestadoAsync(aberto, ultimo.Resultado, cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsFailure
            ? Result<ConteudoDoRecursoParaABancaDto>.Failure(resultado.Error!)
            : Result<ConteudoDoRecursoParaABancaDto>.Success(conteudo with { ResultadoContestado = resultado.Value });
    }

    // A classificação contestada tem resultado com ou sem chamada; as demais decisões, só quando tomadas numa chamada.
    private static bool TemResultadoContestado(RecursoAbertoPelaBanca aberto) =>
        aberto.Julgamento.TipoDeDecisao == TipoMotivoDeDecisao.Classificacao || aberto.ContestaDecisaoTomadaNaChamada;

    // A classificação é calculada, e não decidida num cadastro: tem montagem própria.
    private Task<Result<ResultadoContestadoParaABancaDto>> MontarContestadoAsync(
        RecursoAbertoPelaBanca aberto, ResultadoRecorrivel resultado, CancellationToken cancellationToken) =>
        aberto.Julgamento.TipoDeDecisao == TipoMotivoDeDecisao.Classificacao
            ? daClassificacao.MontarAsync(aberto, resultado.Prazo.AtoId, cancellationToken)
            : contestado.MontarAsync(aberto, resultado, cancellationToken);

    private static IReadOnlyList<SecaoDoComprovanteDto> Secoes(RecursoReunido reunido, DecisoesDaProjecao permissoes)
    {
        DadosDaVersao dados = RespostasDaVersaoDoRecurso.Dados(reunido.Resultado);
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = reunido.Versao.Conteudo.Grupos;
        return ItensDoComprovante.NoFormatoDoComprovante(
            ItensDaInscricao.Permitidas(ItensDaInscricao.Secoes(RespostasDaVersaoDoRecurso.De(reunido.Resultado, reunido.Versao),
                grupos, dados, podeRevelar: false, FormaDoIdentificador.Mascarado, permissoes), permissoes),
            TitulosDasOcorrencias.Dos(dados.Grupos, grupos, FormaDoIdentificador.Mascarado, TituloDaCandidata));
    }

    private async Task<Result<IReadOnlyList<DocumentoDoRecursoParaABancaDto>>> DocumentosAsync(
        TipoMotivoDeDecisao tipo, RecursoReunido reunido, ConteudoReunido lidos, DecisoesDaProjecao permissoes, CancellationToken cancellationToken)
    {
        Func<DocumentoNoRecurso, PessoaDoDocumentoNoRecursoDto?> pessoaDe = await pessoas
            .LerAsync(tipo, reunido, cancellationToken).ConfigureAwait(false);
        List<DocumentoDoRecursoParaABancaDto> documentos = [];
        foreach (DocumentoNoRecurso documento in reunido.Versao.Conteudo.Documentos)
        {
            Result<DocumentoDoRecursoParaABancaDto> item = await DocumentoAsync(
                reunido, documento, lidos, permissoes, pessoaDe(documento), cancellationToken).ConfigureAwait(false);
            if (item.IsFailure) { return Result<IReadOnlyList<DocumentoDoRecursoParaABancaDto>>.Failure(item.Error!); }
            documentos.Add(item.Value!);
        }

        return Result<IReadOnlyList<DocumentoDoRecursoParaABancaDto>>.Success(documentos);
    }

    private async Task<Result<DocumentoDoRecursoParaABancaDto>> DocumentoAsync(RecursoReunido reunido, DocumentoNoRecurso documento,
        ConteudoReunido lidos, DecisoesDaProjecao permissoes, PessoaDoDocumentoNoRecursoDto? pessoa, CancellationToken cancellationToken)
    {
        ArquivoDaApresentacao arquivo = reunido.Arquivos.ObterDaVersao(documento);
        DocumentoExigido exigencia = await aReenviar.ExigenciaAsync(reunido.Resultado, documento.ExigenciaId, cancellationToken)
            .ConfigureAwait(false);
        bool permite = AcessoAoConteudoDoCadastro.PermiteOArquivo(permissoes, exigencia);
        Result<IReadOnlyList<ReexameDoDocumentoParaABancaDto>?> doArquivo =
            await reexames.DoArquivoAsync(lidos, arquivo.Id, permite, cancellationToken).ConfigureAwait(false);
        return doArquivo.IsFailure ? Result<DocumentoDoRecursoParaABancaDto>.Failure(doArquivo.Error!)
            : Result<DocumentoDoRecursoParaABancaDto>.Success(new(arquivo.Id, documento.ExigenciaId, documento.NomeDoDocumento,
                reunido.Arquivos.RotuloDe(arquivo), pessoa, SituacaoDoArquivoNoRecurso.De(arquivo),
                PodeAbrir: arquivo.ChaveDefinitiva is not null && permite)
            { Reexames = doArquivo.Value });
    }
}
