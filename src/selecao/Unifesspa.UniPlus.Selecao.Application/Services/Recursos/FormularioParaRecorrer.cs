namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// Apresenta o formulário do recurso a quem pode recorrer, na versão do edital que rege o prazo, com os documentos que a pessoa já enviou.
/// </summary>
public sealed class FormularioParaRecorrer(
    LeituraDosResultadosRecorriveis resultados, DireitoDaPessoaDeRecorrer direito, IRegistroCodecsEnvelope codecs,
    IRecursosApresentados recursos, IDocumentosDoRecurso documentos, TimeProvider relogio)
{
    public async Task<Result<FormularioDoRecursoDto>> ObterAsync(Inscricao inscricao, Guid prazoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        Result<ResultadoRecorrivel> resultado = await resultados
            .ObterAsync(inscricao.ProcessoSeletivoId, prazoId, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return Result<FormularioDoRecursoDto>.Failure(resultado.Error!);
        }

        Result<IReadOnlyList<DecisaoContestada>> contestaveis = await direito
            .ConferirAsync(resultado.Value!, inscricao, cancellationToken).ConfigureAwait(false);

        return contestaveis.IsFailure
            ? Result<FormularioDoRecursoDto>.Failure(contestaveis.Error!)
            : await MontarAsync(inscricao.Id, resultado.Value!, cancellationToken).ConfigureAwait(false);
    }

    // O prazo do formulário sai vazio: a tela conta só o prazo do recurso.
    private async Task<Result<FormularioDoRecursoDto>> MontarAsync(
        Guid inscricaoId, ResultadoRecorrivel resultado, CancellationToken cancellationToken)
    {
        Result<FormularioApresentadoDoProcessoDto?> formulario = ProjecaoDoFormularioDaVersao.Projetar(
            resultado.Versao, resultado.Formulario.Codigo, codecs, acervoDaComprovacao: null);

        return formulario.IsFailure
            ? Result<FormularioDoRecursoDto>.Failure(formulario.Error!)
            : Result<FormularioDoRecursoDto>.Success(new(
                resultado.PrazoParaExibir(), formulario.Value! with { PrazoDeEnvio = new(null, null) },
                [.. ExigenciasDoRecurso.Aceitas(resultado).Select(DocumentoAceitoNoRecursoDto.De)],
                await DocumentosEnviadosAsync(inscricaoId, resultado.Prazo, cancellationToken).ConfigureAwait(false)));
    }

    private async Task<IReadOnlyList<DocumentoDoRecursoDto>> DocumentosEnviadosAsync(
        Guid inscricaoId, PrazoDeRecurso prazo, CancellationToken cancellationToken)
    {
        RecursoApresentado? apresentado = await recursos.ObterAsync(inscricaoId, prazo.Id, cancellationToken).ConfigureAwait(false);
        ArquivosDoRecurso arquivos = await documentos.ListarArquivosDoPrazoAsync(inscricaoId, prazo.Id, cancellationToken).ConfigureAwait(false);

        return ProjecaoDosDocumentosDoRecurso.Atuais(apresentado?.VersaoAtual.Conteudo.Documentos ?? [], arquivos, prazo, relogio.GetUtcNow());
    }
}
