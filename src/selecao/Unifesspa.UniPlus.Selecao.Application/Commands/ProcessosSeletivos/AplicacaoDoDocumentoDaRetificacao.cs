namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê e aplica ao processo as partes do documento usadas pela retificação.</summary>
public sealed class AplicacaoDoDocumentoDaRetificacao(LeituraDosCadastrosCitados cadastros,
    ExigenciasJaPublicadas identidades, ComparacaoComAVersaoBase comparacao)
{
    internal async Task<Result<DocumentoAplicado>> AplicarAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        PeriodosRetificados periodos = documento.Periodos.SomenteDasPartesDe(configuracao);
        if (!documento.Alteracoes.MudamAsExigencias)
            return AplicarPeriodos(processo, configuracao, periodos, documento);
        Result<CadastrosCitadosNoDocumento> lidos = await cadastros.LerAsync(CodigosCitadosNoDocumento.NasExigencias(documento.Declaracoes), instante, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<DocumentoAplicado>.Failure(lidos.Error!);
        Result<IReadOnlyDictionary<string, ExigenciaJaPublicada>> publicadas = await identidades.LerAsync(processo.Id, cancellationToken).ConfigureAwait(false);
        if (publicadas.IsFailure) return Result<DocumentoAplicado>.Failure(publicadas.Error!);
        AlteracoesDoDocumento alteracoes = documento.Alteracoes.ChavesDasExigencias(TipoDaAlteracao.ParteIncluida).Count > 0
            ? comparacao.CompararComAsJaPublicadas(versaoBase, documento.Enviado, publicadas.Value!, documento.Alteracoes) : documento.Alteracoes;
        ExigenciasLidas exigencias = ExigenciasDaRetificacao.Ler(documento.Declaracoes, lidos.Value!, configuracao,
            publicadas.Value!.ToDictionary(static item => item.Key, static item => item.Value.ExigenciaId, StringComparer.Ordinal));
        Result aplicada = processo.AplicarDocumentoDaRetificacao(new(periodos, exigencias.Exigencias));
        return aplicada.IsFailure ? Result<DocumentoAplicado>.ValidationFailure(aplicada.Errors) : Result<DocumentoAplicado>.Success(new(exigencias.Origem, alteracoes));
    }

    private static Result<DocumentoAplicado> AplicarPeriodos(ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, PeriodosRetificados periodos, DocumentoDaRetificacao documento)
    {
        Result aplicada = processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(periodos));
        return aplicada.IsFailure ? Result<DocumentoAplicado>.ValidationFailure(aplicada.Errors)
            : Result<DocumentoAplicado>.Success(new(ExigenciasDaRetificacao.OrigemDasPosicoes(documento.Declaracoes, configuracao), documento.Alteracoes));
    }
}

internal sealed record DocumentoAplicado(OrigemNoDocumento Origem, AlteracoesDoDocumento Alteracoes);
