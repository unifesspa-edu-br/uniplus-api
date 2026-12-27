namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Globalization;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a conferência contou das inscrições, para quem confirma o fim da importação.</summary>
internal sealed record InscricoesNaImportacao(int Total, int SemResultadoEmNenhumaEdicao);

/// <summary>Tudo o que se conferiu para calcular a classificação de um item do edital.</summary>
/// <param name="Recusas">O que a configuração, o período ou o formulário das inscrições impede, na ordem em que é informado.</param>
/// <param name="Inscricoes">
/// Nula quando as recusas não deixaram conferir as inscrições. Com mais de uma opção de curso há recusa, e as inscrições vêm conferidas.
/// </param>
/// <param name="MotivosDeNaoConferirAsInscricoes">O que deixou <paramref name="Inscricoes"/> nula; vazio quando elas foram conferidas.</param>
internal sealed record CalculoConferido(IReadOnlyList<DomainError> Recusas, InscricoesConferidasParaOCalculo? Inscricoes,
    IReadOnlyList<DomainError> MotivosDeNaoConferirAsInscricoes)
{
    /// <summary>De onde saiu a classificação; nulo quando falta alguma nota, e então não há classificação.</summary>
    internal EntradasDoCalculo? Entradas { get; init; }

    /// <summary>Nulo quando as inscrições não foram conferidas.</summary>
    internal InscricoesNaImportacao? Contagem { get; init; }

    /// <summary>A confirmação do fim da importação das notas que ainda vale; nula quando não há.</summary>
    internal ConfirmacaoDaImportacaoDasNotas? ConfirmacaoQueVale { get; init; }

    /// <summary>A recusa do cálculo por falta de confirmação que vale; nula quando há, ou quando o processo não a exige.</summary>
    internal DomainError? FaltaDeConfirmacao { get; init; }

    /// <summary>
    /// A recusa enquanto houver decisão de recurso sobre nota ainda não processada; nula quando não há. A desfavorável também conta.
    /// Quem confirma o fim da importação não trata de recurso, por isso esta recusa não entra na confirmação nem nos avisos dela.
    /// </summary>
    internal DomainError? CorrecaoDeRecursoPorAplicar { get; init; }

    /// <summary>Tudo o que impede o cálculo, na ordem em que é informado; vazio quando nada impede.</summary>
    internal IReadOnlyList<DomainError> Impedimentos(VagasDeclaradas vagas) =>
        [.. ImpedimentosAlemDaConfirmacao(vagas), .. new[] { FaltaDeConfirmacao, CorrecaoDeRecursoPorAplicar }.OfType<DomainError>()];

    /// <summary>O que impede o cálculo sem contar a confirmação, que é o ato de quem a está fazendo.</summary>
    internal IReadOnlyList<DomainError> ImpedimentosAlemDaConfirmacao(VagasDeclaradas vagas) =>
        [.. Recusas, .. RecusasDasPendenciasDoCalculo.Agrupar(Inscricoes?.Pendencias ?? [], vagas)];

    /// <summary>
    /// O que impede confirmar o fim da importação: inscrições em andamento, consulta ao INEP incompleta e conflito sem decisão. O resto
    /// não depende de quem importa e não impede. Sem as inscrições conferidas não se sabe se a importação terminou, e o que impediu
    /// conferi-las é devolvido. Quem confirma não tem a consulta de pendências, e a mensagem não a indica.
    /// </summary>
    internal IReadOnlyList<DomainError> ImpedimentosDaConfirmacao(VagasDeclaradas vagas) => Inscricoes is null
        ? MotivosDeNaoConferirAsInscricoes
        : RecusasDasPendenciasDoCalculo.Agrupar([.. Inscricoes.Pendencias.Where(ImpedeConfirmar)], vagas, indicaAConsulta: false);

    /// <summary>
    /// O que impede o cálculo e não impede confirmar, sem a falta da própria confirmação; nulo quando as inscrições não foram conferidas,
    /// porque então não se sabe o que falta. Como nos impedimentos, a mensagem não indica a consulta de pendências.
    /// </summary>
    internal IReadOnlyList<DomainError>? AvisosDaConfirmacao(VagasDeclaradas vagas) => Inscricoes is null
        ? null
        : [.. Recusas, .. RecusasDasPendenciasDoCalculo.Agrupar(
            [.. Inscricoes.Pendencias.Where(static pendencia => !ImpedeConfirmar(pendencia))], vagas, indicaAConsulta: false)];

    private static bool ImpedeConfirmar(PendenciaDoCalculo pendencia) =>
        pendencia.Causa is CausaDaPendenciaDoCalculo.ConflitoDoInep or CausaDaPendenciaDoCalculo.ConsultaAoInepIncompleta;
}

/// <summary>O que quem registra o cálculo precisa além do resultado. É dado pessoal: a representação em texto só diz quantas pessoas são.</summary>
/// <param name="CalculadosAGravar">Os dados calculados que o cálculo usou e que as inscrições ainda não tinham (ADR-0181).</param>
internal sealed record EntradasDoCalculo(IReadOnlyList<PessoaNoCalculo> Pessoas, IReadOnlyList<DadoCalculadoAGravar> CalculadosAGravar)
{
    public override string ToString() => $"{nameof(EntradasDoCalculo)}: {Pessoas.Count} pessoas";
}

/// <summary>
/// Confere se a classificação de um item do edital pode ser calculada e, podendo, já a calcula. O pedido de cálculo, a consulta de
/// pendências e a confirmação do fim da importação usam esta mesma conferência: o que um aponta o outro também aponta. Não grava.
/// </summary>
/// <remarks>
/// Não autoriza e não trava: quem grava chama sob a trava do processo e a do cálculo da classificação, e quem só consulta, no mesmo
/// instante do banco.
/// </remarks>
public sealed class ConferenciaDoCalculoDaClassificacao(LeituraDasEntradasDaClassificacao entradas, LeituraDasNotasDaClassificacao notas,
    LeituraDaConfirmacaoDaImportacaoDasNotas confirmacoes, IResolvedorFusoInstitucional fusos, ILeitorDasCorrecoesDoRecurso correcoes)
{
    private static readonly DomainError ImportacaoNaoConfirmada = new(CalculoDaClassificacaoErrorCodes.ImportacaoDasNotasNaoConfirmada,
        "A presidência da banca de importação precisa confirmar o fim da importação das notas do ENEM antes do cálculo.");

    /// <param name="produtoId">Nulo quando o edital não prevê publicar o resultado; é uma das recusas.</param>
    /// <returns>O que foi conferido, ou a falha de não haver o fuso da instituição.</returns>
    internal async Task<Result<CalculoConferido>> ConferirAsync(
        Guid processoSeletivoId, Guid? produtoId, ConfiguracaoVigente vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        if (fuso.IsFailure) return Result<CalculoConferido>.Failure(fuso.Error!);
        ConfiguracaoConferidaParaOCalculo configuracao = ConferenciaDaConfiguracaoDoCalculo.Conferir(vigente.Configuracao, produtoId);
        Result<JanelaDaInscricao> periodo = PeriodoEncerrado(vigente, instante, fuso.Value!);
        IReadOnlyList<DomainError> recusas = ComAFaltaDoPeriodo(configuracao.Recusas, periodo);
        CalculoConferido conferido = configuracao.PermiteConferirAsInscricoes && periodo.IsSuccess
            ? await ConferirInscricoesAsync(processoSeletivoId, vigente, periodo.Value!, instante, recusas, cancellationToken).ConfigureAwait(false)
            : new(recusas, null, ComAFaltaDoPeriodo(configuracao.RecusasQueImpedemConferirAsInscricoes, periodo));
        conferido = await ComAConfirmacaoAsync(processoSeletivoId, vigente, conferido, cancellationToken).ConfigureAwait(false);
        conferido = await ComAsCorrecoesPorAplicarAsync(processoSeletivoId, conferido, cancellationToken).ConfigureAwait(false);
        return Result<CalculoConferido>.Success(conferido);
    }

    private async Task<CalculoConferido> ComAsCorrecoesPorAplicarAsync(
        Guid processoSeletivoId, CalculoConferido conferido, CancellationToken cancellationToken)
    {
        int quantidade = await correcoes.ContarPorAplicarAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        DomainError? correcao = quantidade > 0 ? new(CalculoDaClassificacaoErrorCodes.CorrecaoDeRecursoPorAplicar,
            $"Há decisões de recurso sobre nota que ainda não foram processadas: {quantidade.ToString(CultureInfo.InvariantCulture)}. A classificação só é calculada depois que todas forem processadas.") : null;
        return conferido with { CorrecaoDeRecursoPorAplicar = correcao };
    }

    private async Task<CalculoConferido> ComAConfirmacaoAsync(
        Guid processoSeletivoId, ConfiguracaoVigente vigente, CalculoConferido conferido, CancellationToken cancellationToken)
    {
        if (LeituraDaConfirmacaoDaImportacaoDasNotas.ExigidaEm(vigente) is not { } exigencia)
            return conferido;
        ConfirmacaoDaImportacaoDasNotas? confirmacao = await confirmacoes.ObterAQueValeAsync(
            processoSeletivoId, exigencia.EtapaProcessoId, exigencia.FimDasInscricoes, cancellationToken).ConfigureAwait(false);
        return conferido with { ConfirmacaoQueVale = confirmacao, FaltaDeConfirmacao = confirmacao is null ? ImportacaoNaoConfirmada : null };
    }

    private static IReadOnlyList<DomainError> ComAFaltaDoPeriodo(IReadOnlyList<DomainError> recusas, Result<JanelaDaInscricao> periodo) =>
        periodo.IsFailure ? [.. recusas, periodo.Error!] : recusas;

    private static Result<JanelaDaInscricao> PeriodoEncerrado(ConfiguracaoVigente vigente, DateTimeOffset instante, TimeZoneInfo fuso)
    {
        Result<JanelaDaInscricao> periodo = JanelaDaInscricao.Da(vigente.Configuracao, vigente.Dados);
        return periodo.IsSuccess && periodo.Value!.ConferirEncerrada(instante, fuso, NotasDoEnemErrorCodes.InscricoesEmAndamento,
            "A classificação só é calculada depois do encerramento.") is { } aberto
            ? Result<JanelaDaInscricao>.Failure(aberto)
            : periodo;
    }

    private async Task<CalculoConferido> ConferirInscricoesAsync(Guid processoSeletivoId, ConfiguracaoVigente vigente, JanelaDaInscricao periodo,
        DateTimeOffset instante, IReadOnlyList<DomainError> recusas, CancellationToken cancellationToken)
    {
        Result<EntradasDaClassificacao> lidas = await entradas.LerAsync(processoSeletivoId, vigente, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return new([.. recusas, lidas.Error!], null, [lidas.Error!]);
        ResultadoDaConferenciaDasNotas comNotas = await notas.LerAsync(
            processoSeletivoId, vigente.Configuracao, periodo, instante, lidas.Value!.Inscricoes, cancellationToken).ConfigureAwait(false);
        return new(recusas, ConferenciaDasInscricoesDoCalculo.Conferir(vigente.Configuracao, lidas.Value.Inscricoes, comNotas), [])
        {
            Entradas = comNotas is NotasCompletas completas ? new(completas.Pessoas, lidas.Value.CalculadosAGravar) : null,
            Contagem = new(lidas.Value.Inscricoes.Count, comNotas.SemResultadoEmNenhumaEdicao),
        };
    }
}
