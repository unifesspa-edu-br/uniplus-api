namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>O que a comparação de um cálculo com os dados atuais concluiu.</summary>
/// <param name="Motivo">Por que o cálculo está desatualizado; nulo quando está atualizado.</param>
/// <param name="Causas">O que faria um novo pedido de cálculo ser recusado; nula quando as inscrições não foram conferidas.</param>
internal sealed record CalculoComparado(MotivoDaDesatualizacaoDoCalculo? Motivo, IReadOnlyList<DomainError>? Causas);

/// <summary>Diz se um cálculo registrado ainda corresponde ao que se calcularia agora, com a mesma conferência do pedido de cálculo.</summary>
/// <remarks>
/// Não autoriza, não trava e não abre transação: quem só consulta chama no mesmo instante do banco, e quem grava, sob a trava do processo.
/// </remarks>
public sealed class ComparacaoDoCalculoComOsDadosAtuais(ConferenciaDoCalculoDaClassificacao conferencia)
{
    internal async Task<Result<CalculoComparado>> CompararAsync(Guid processoSeletivoId, Guid produtoId, ConfiguracaoVigente vigente,
        UltimoCalculoDaClassificacao ultimo, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (DaVersao(ultimo, vigente) is { } motivo) return Result<CalculoComparado>.Success(new(motivo, null));
        Result<CalculoConferido> conferido = await conferencia.ConferirAsync(processoSeletivoId, produtoId, vigente, instante, cancellationToken).ConfigureAwait(false);
        return conferido.IsSuccess
            ? Result<CalculoComparado>.Success(Comparar(ultimo, vigente, conferido.Value!))
            : Result<CalculoComparado>.Failure(conferido.Error!);
    }

    /// <summary>Compara com inscrições já conferidas.</summary>
    internal static CalculoComparado Comparar(UltimoCalculoDaClassificacao ultimo, ConfiguracaoVigente vigente, CalculoConferido conferido)
    {
        IReadOnlyList<DomainError> causas = conferido.Impedimentos(vigente.Configuracao.Vagas);
        if (causas.Count > 0) return new(MotivoDaDesatualizacaoDoCalculo.DadosComPendencia, causas);
        return new(DaVersao(ultimo, vigente) ?? DosDados(ultimo, vigente, conferido), causas);
    }

    /// <summary>Bastam a versão do edital e a da forma de calcular, sem reler dezenas de milhares de inscrições. Nulo não diz que os dados são os mesmos.</summary>
    internal static MotivoDaDesatualizacaoDoCalculo? DaVersao(UltimoCalculoDaClassificacao ultimo, ConfiguracaoVigente vigente)
    {
        if (ultimo.VersaoConfiguracaoId != vigente.VersaoConfiguracaoId) return MotivoDaDesatualizacaoDoCalculo.EditalRetificado;
        return ultimo.VersaoDoCalculo == VersaoDoCalculoDaClassificacao.Atual ? null : MotivoDaDesatualizacaoDoCalculo.FormaDeCalcularAlterada;
    }

    private static MotivoDaDesatualizacaoDoCalculo? DosDados(
        UltimoCalculoDaClassificacao ultimo, ConfiguracaoVigente vigente, CalculoConferido conferido)
    {
        string resumo = ResumoDasEntradas.De(vigente.VersaoConfiguracaoId, conferido.Entradas!.Pessoas);
        return string.Equals(ultimo.ResumoDasEntradas, resumo, StringComparison.Ordinal) ? null : MotivoDaDesatualizacaoDoCalculo.DadosAlterados;
    }
}
