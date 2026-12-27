namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O texto, as respostas e os documentos dos recursos do julgamento, para a banca que o julga. O CPF e os demais identificadores
/// respondidos saem mascarados, e o item sensível sem base legal não sai (ADR-0153).
/// </summary>
public sealed class MontagemDoConteudoDoRecursoDaBanca(
    RecursosReunidosNoJulgamento reunidos, DocumentosAReenviarDaPessoa aReenviar, PessoasDosDocumentosDoRecurso pessoas)
{
    private const string TituloDaCandidata = "Pessoa candidata";

    internal async Task<Result<ConteudoDoRecursoParaABancaDto>> MontarAsync(
        RecursoAbertoPelaBanca aberto, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<RecursoReunido>> lidos = await reunidos.ListarAsync(aberto.Julgamento, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) { return Result<ConteudoDoRecursoParaABancaDto>.Failure(lidos.Error!); }

        DecisoesDaProjecao permissoes = aberto.Permissoes();
        List<RecursoParaABancaDto> recursos = [];
        foreach (RecursoReunido reunido in lidos.Value!)
        {
            recursos.Add(new(reunido.Versao.Numero, reunido.Versao.ApresentadaEm, Secoes(reunido, permissoes),
                await DocumentosAsync(reunido, permissoes, cancellationToken).ConfigureAwait(false)));
        }

        return Result<ConteudoDoRecursoParaABancaDto>.Success(new(recursos));
    }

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
        RecursoReunido reunido, DecisoesDaProjecao permissoes, CancellationToken cancellationToken)
    {
        Func<DocumentoNoRecurso, PessoaDoDocumentoNoRecursoDto?> pessoaDe = await pessoas
            .LerAsync(reunido, cancellationToken).ConfigureAwait(false);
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
