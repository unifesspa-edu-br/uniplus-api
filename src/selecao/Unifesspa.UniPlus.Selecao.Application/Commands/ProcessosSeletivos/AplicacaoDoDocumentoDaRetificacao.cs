namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê e aplica ao processo as partes do documento usadas pela retificação.</summary>
public sealed class AplicacaoDoDocumentoDaRetificacao(LeituraDasExigenciasDaRetificacao leitura, LeituraDasInclusoesDaRetificacao leituraDasInclusoes)
{
    internal async Task<Result<DocumentoAplicado>> AplicarAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        PeriodosRetificados periodos = documento.Periodos.SomenteDasPartesDe(configuracao);
        if (!documento.Alteracoes.IncluemPartes && !documento.Alteracoes.IncluemMotivos)
            return await AplicarSemInclusoesAsync(documento, versaoBase, processo, configuracao, periodos, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MotivoNoDocumento> publicados = DeclaracoesDoDocumentoLidas.De(leitura.Comparacao.Projetar(versaoBase)).MotivosDeDecisao;
        Result<InclusoesDaRetificacaoLidas> lidas = await leituraDasInclusoes.LerAsync(documento.Declaracoes, configuracao, instante, cancellationToken, VersaoConfiguracao.NumeroDaSucessora(versaoBase.NumeroVersao), documento.Alteracoes.MudamAsExigencias, publicados).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<DocumentoAplicado>.Failure(lidas.Error!);
        return await AplicarComInclusoesAsync(documento, versaoBase, processo, periodos, lidas.Value!, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DocumentoAplicado>> AplicarSemInclusoesAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, PeriodosRetificados periodos, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        if (!documento.Alteracoes.MudamAsExigencias) return AplicarPeriodos(processo, configuracao, periodos, documento, versaoBase);
        Result<ExigenciasDaRetificacaoLidas> lidas = await leitura.LerAsync(documento, versaoBase, processo, configuracao, instante, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<DocumentoAplicado>.Failure(lidas.Error!);
        return AplicarPlano(processo, new(periodos, lidas.Value!.Exigencias.Exigencias), lidas.Value.Exigencias.Origem, lidas.Value.Alteracoes, documento, versaoBase);
    }

    private async Task<Result<DocumentoAplicado>> AplicarComInclusoesAsync(DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase,
        ProcessoSeletivo processo, PeriodosRetificados periodos, InclusoesDaRetificacaoLidas lidas,
        InstanteDoComando instante, CancellationToken cancellationToken)
    {
        InclusoesLidas inclusoes = lidas.Inclusoes;
        ConfiguracaoDeclarada ampliada = processo.Declaracao().ComPartesIncluidas(inclusoes.Fases, inclusoes.Etapas, inclusoes);
        if (!documento.Alteracoes.MudamAsExigencias)
            return AplicarPlano(processo, new(periodos, null, inclusoes), OrigemNoDocumento.Reunir([inclusoes.Origem, ExigenciasDaRetificacao.OrigemDasPosicoes(documento.Declaracoes, ampliada)]), documento.Alteracoes, documento, versaoBase);
        Result<ExigenciasDaRetificacaoLidas> exigencias = await leitura.LerAsync(documento, versaoBase, processo, ampliada, instante, cancellationToken, lidas.Cadastros).ConfigureAwait(false);
        if (exigencias.IsFailure) return Result<DocumentoAplicado>.Failure(exigencias.Error!);
        return AplicarPlano(processo, new(periodos, exigencias.Value!.Exigencias.Exigencias, inclusoes),
            OrigemNoDocumento.Reunir([inclusoes.Origem, exigencias.Value.Exigencias.Origem]), exigencias.Value.Alteracoes, documento, versaoBase);
    }

    private Result<DocumentoAplicado> AplicarPlano(ProcessoSeletivo processo, PlanoDaRetificacao plano, OrigemNoDocumento origem, AlteracoesDoDocumento alteracoes, DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase)
    {
        ManifestacaoLida manifestacao = LerManifestacao(documento);
        IReadOnlyList<MotivoNoDocumento> publicados = DeclaracoesDoDocumentoLidas.De(leitura.Comparacao.Projetar(versaoBase)).MotivosDeDecisao;
        Result aplicada = processo.AplicarDocumentoDaRetificacao(plano with { Manifestacao = manifestacao.Valor });
        if (aplicada.IsFailure) return Result<DocumentoAplicado>.ValidationFailure(aplicada.Errors);
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        OrigemNoDocumento origemDasBancas = OrigemDasBancasIncluidas(documento, configuracao, plano);
        OrigemNoDocumento origemDosMotivos = OrigemDosMotivosDaRetificacao.Das(documento.Declaracoes, configuracao,
            publicados, (plano.Inclusoes?.PosicoesDosMotivosAdotados ?? []).ToHashSet());
        OrigemNoDocumento reunida = OrigemNoDocumento.Reunir([origem, manifestacao.Origem, origemDasBancas, origemDosMotivos]);
        return Result<DocumentoAplicado>.Success(new(reunida, alteracoes, plano.Inclusoes?.Motivos ?? []));
    }

    private static OrigemNoDocumento OrigemDasBancasIncluidas(DocumentoDaRetificacao documento, ConfiguracaoDeclarada configuracao, PlanoDaRetificacao plano) =>
        plano.Inclusoes?.BancasIncluidas is { } bancas
            ? BancasIncluidasNaRetificacao.OrigemDasBancas(documento.Declaracoes, configuracao, bancas)
            : OrigemNoDocumento.Identidade;

    private Result<DocumentoAplicado> AplicarPeriodos(ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, PeriodosRetificados periodos, DocumentoDaRetificacao documento, VersaoConfiguracao versaoBase)
    {
        return AplicarPlano(processo, PlanoDaRetificacao.DosPeriodos(periodos),
            ExigenciasDaRetificacao.OrigemDasPosicoes(documento.Declaracoes, configuracao), documento.Alteracoes, documento, versaoBase);
    }
    private static ManifestacaoLida LerManifestacao(DocumentoDaRetificacao documento) => documento.Alteracoes.MudaAManifestacao
        ? ManifestacaoDaRetificacao.Ler(documento.Declaracoes)
        : new(null, OrigemNoDocumento.Identidade);
}

internal sealed record DocumentoAplicado(OrigemNoDocumento Origem, AlteracoesDoDocumento Alteracoes, IReadOnlyList<MotivoEscolhidoComOrigem> MotivosNovos);
