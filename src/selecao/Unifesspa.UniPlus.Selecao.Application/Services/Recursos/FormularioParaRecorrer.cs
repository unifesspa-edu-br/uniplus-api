namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>Apresenta o formulário do recurso a quem pode recorrer, na versão do edital que rege o prazo.</summary>
public sealed class FormularioParaRecorrer(
    LeituraDosResultadosRecorriveis resultados, DireitoDaPessoaDeRecorrer direito, IRegistroCodecsEnvelope codecs)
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

        return contestaveis.IsFailure ? Result<FormularioDoRecursoDto>.Failure(contestaveis.Error!) : Projetar(resultado.Value!);
    }

    // O prazo do formulário sai vazio: a tela conta só o prazo do recurso.
    private Result<FormularioDoRecursoDto> Projetar(ResultadoRecorrivel resultado)
    {
        Result<FormularioApresentadoDoProcessoDto?> formulario = ProjecaoDoFormularioDaVersao.Projetar(
            resultado.Versao, resultado.Formulario.Codigo, codecs, acervoDaComprovacao: null);

        return formulario.IsFailure
            ? Result<FormularioDoRecursoDto>.Failure(formulario.Error!)
            : Result<FormularioDoRecursoDto>.Success(new(
                resultado.PrazoParaExibir(), formulario.Value! with { PrazoDeEnvio = new(null, null) }));
    }
}
