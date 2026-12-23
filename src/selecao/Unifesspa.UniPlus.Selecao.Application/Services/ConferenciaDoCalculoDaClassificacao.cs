namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Tudo o que se conferiu para calcular a classificação de um item do edital.</summary>
/// <param name="Recusas">O que a configuração, o período ou o formulário das inscrições impede, na ordem em que é informado.</param>
/// <param name="Inscricoes">
/// Nula quando as recusas não deixaram conferir as inscrições. Com mais de uma opção de curso há recusa, e as inscrições vêm conferidas.
/// </param>
internal sealed record CalculoConferido(IReadOnlyList<DomainError> Recusas, InscricoesConferidasParaOCalculo? Inscricoes)
{
    /// <summary>De onde saiu a classificação; nulo quando falta alguma nota, e então não há classificação.</summary>
    internal EntradasDoCalculo? Entradas { get; init; }

    /// <summary>Tudo o que impede o cálculo, na ordem em que é informado; vazio quando nada impede.</summary>
    internal IReadOnlyList<DomainError> Impedimentos(VagasDeclaradas vagas) => [.. Recusas, .. RecusasDasPendenciasDoCalculo.Agrupar(Inscricoes?.Pendencias ?? [], vagas)];
}

/// <summary>O que quem registra o cálculo precisa além do resultado. É dado pessoal: a representação em texto só diz quantas pessoas são.</summary>
/// <param name="CalculadosAGravar">Os dados calculados que o cálculo usou e que as inscrições ainda não tinham (ADR-0181).</param>
internal sealed record EntradasDoCalculo(IReadOnlyList<PessoaNoCalculo> Pessoas, IReadOnlyList<DadoCalculadoAGravar> CalculadosAGravar)
{
    public override string ToString() => $"{nameof(EntradasDoCalculo)}: {Pessoas.Count} pessoas";
}

/// <summary>
/// Confere se a classificação de um item do edital pode ser calculada e, podendo, já a calcula. O pedido de cálculo e a consulta de
/// pendências usam esta mesma conferência: o que um aponta o outro também aponta. Não grava.
/// </summary>
/// <remarks>
/// Não autoriza e não trava: quem grava chama sob a trava do processo e a do cálculo da classificação, e quem só consulta, no mesmo
/// instante do banco.
/// </remarks>
public sealed class ConferenciaDoCalculoDaClassificacao(
    LeituraDasEntradasDaClassificacao entradas, LeituraDasNotasDaClassificacao notas, IResolvedorFusoInstitucional fusos)
{
    /// <returns>O que foi conferido, ou a falha de não haver o fuso da instituição.</returns>
    internal async Task<Result<CalculoConferido>> ConferirAsync(
        Guid processoSeletivoId, Guid produtoId, ConfiguracaoVigente vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        if (fuso.IsFailure) return Result<CalculoConferido>.Failure(fuso.Error!);
        ConfiguracaoConferidaParaOCalculo configuracao = ConferenciaDaConfiguracaoDoCalculo.Conferir(vigente.Configuracao, produtoId);
        Result<JanelaDaInscricao> periodo = PeriodoEncerrado(vigente, instante, fuso.Value!);
        IReadOnlyList<DomainError> recusas = periodo.IsFailure ? [.. configuracao.Recusas, periodo.Error!] : configuracao.Recusas;
        return Result<CalculoConferido>.Success(configuracao.PermiteConferirAsInscricoes && periodo.IsSuccess
            ? await ConferirInscricoesAsync(processoSeletivoId, vigente, periodo.Value!, instante, recusas, cancellationToken).ConfigureAwait(false)
            : new(recusas, null));
    }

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
        if (lidas.IsFailure) return new([.. recusas, lidas.Error!], null);
        ResultadoDaConferenciaDasNotas comNotas = await notas.LerAsync(
            processoSeletivoId, vigente.Configuracao, periodo, instante, lidas.Value!.Inscricoes, cancellationToken).ConfigureAwait(false);
        return new(recusas, ConferenciaDasInscricoesDoCalculo.Conferir(vigente.Configuracao, lidas.Value.Inscricoes, comNotas))
        {
            Entradas = comNotas is NotasCompletas completas ? new(completas.Pessoas, lidas.Value.CalculadosAGravar) : null,
        };
    }
}
