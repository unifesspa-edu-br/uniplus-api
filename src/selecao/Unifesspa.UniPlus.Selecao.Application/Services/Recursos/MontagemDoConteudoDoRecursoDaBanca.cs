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
public sealed class MontagemDoConteudoDoRecursoDaBanca(RecursosReunidosNoJulgamento reunidos, DocumentosAReenviarDaPessoa aReenviar,
    PessoasDosDocumentosDoRecurso pessoas, MontagemDoResultadoContestado contestado,
    MontagemDoResultadoContestadoDaClassificacao daClassificacao)
{
    private const string TituloDaCandidata = "Pessoa candidata";

    internal async Task<Result<ConteudoDoRecursoParaABancaDto>> MontarAsync(
        RecursoAbertoPelaBanca aberto, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<RecursoReunido>> lidos = await reunidos.ListarAsync(aberto.Julgamento, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) { return Result<ConteudoDoRecursoParaABancaDto>.Failure(lidos.Error!); }

        return await ComQuemRecorreuAsync(aberto, RecursosReunidosNoJulgamento.DoUltimoAto(lidos.Value!),
            await RecursosAsync(aberto, lidos.Value!, cancellationToken).ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<RecursoParaABancaDto>> RecursosAsync(
        RecursoAbertoPelaBanca aberto, IReadOnlyList<RecursoReunido> lidos, CancellationToken cancellationToken)
    {
        DecisoesDaProjecao permissoes = aberto.Permissoes();
        List<RecursoParaABancaDto> recursos = [];
        foreach (RecursoReunido reunido in lidos)
        {
            recursos.Add(new(reunido.Versao.Numero, reunido.Versao.ApresentadaEm, Secoes(reunido, permissoes),
                await DocumentosAsync(aberto.Julgamento.TipoDeDecisao, reunido, permissoes, cancellationToken).ConfigureAwait(false)));
        }

        return recursos;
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

    private async Task<IReadOnlyList<DocumentoDoRecursoParaABancaDto>> DocumentosAsync(
        TipoMotivoDeDecisao tipo, RecursoReunido reunido, DecisoesDaProjecao permissoes, CancellationToken cancellationToken)
    {
        Func<DocumentoNoRecurso, PessoaDoDocumentoNoRecursoDto?> pessoaDe = await pessoas
            .LerAsync(tipo, reunido, cancellationToken).ConfigureAwait(false);
        List<DocumentoDoRecursoParaABancaDto> documentos = [];
        foreach (DocumentoNoRecurso documento in reunido.Versao.Conteudo.Documentos)
        {
            ArquivoDaApresentacao arquivo = reunido.Arquivos.ObterDaVersao(documento);
            DocumentoExigido exigencia = await aReenviar
                .ExigenciaAsync(reunido.Resultado, documento.ExigenciaId, cancellationToken).ConfigureAwait(false);
            documentos.Add(new(arquivo.Id, documento.ExigenciaId, documento.NomeDoDocumento, reunido.Arquivos.RotuloDe(arquivo),
                pessoaDe(documento), SituacaoDoArquivoNoRecurso.De(arquivo),
                PodeAbrir: arquivo.ChaveDefinitiva is not null && AcessoAoConteudoDoCadastro.PermiteOArquivo(permissoes, exigencia)));
        }

        return documentos;
    }
}
