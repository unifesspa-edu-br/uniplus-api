namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê e aplica ao processo as partes do documento usadas pela retificação.</summary>
public sealed class AplicacaoDoDocumentoDaRetificacao(LeituraDasExigenciasDaRetificacao leitura)
{
    internal async Task<Result<DocumentoAplicado>> AplicarAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        PeriodosRetificados periodos = documento.Periodos.SomenteDasPartesDe(configuracao);
        if (!documento.Alteracoes.MudamAsExigencias)
            return AplicarPeriodos(processo, configuracao, periodos, documento);
        Result<ExigenciasDaRetificacaoLidas> lidas = await leitura.LerAsync(documento, versaoBase, processo, configuracao, instante, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<DocumentoAplicado>.Failure(lidas.Error!);
        Result aplicada = processo.AplicarDocumentoDaRetificacao(new(periodos, lidas.Value!.Exigencias.Exigencias));
        return aplicada.IsFailure ? Result<DocumentoAplicado>.ValidationFailure(aplicada.Errors)
            : Result<DocumentoAplicado>.Success(new(lidas.Value!.Exigencias.Origem, lidas.Value.Alteracoes));
    }

    private static Result<DocumentoAplicado> AplicarPeriodos(ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, PeriodosRetificados periodos, DocumentoDaRetificacao documento)
    {
        Result aplicada = processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(periodos));
        return aplicada.IsFailure ? Result<DocumentoAplicado>.ValidationFailure(aplicada.Errors)
            : Result<DocumentoAplicado>.Success(new(ExigenciasDaRetificacao.OrigemDasPosicoes(documento.Declaracoes, configuracao), documento.Alteracoes));
    }
}

internal sealed record DocumentoAplicado(OrigemNoDocumento Origem, AlteracoesDoDocumento Alteracoes);
