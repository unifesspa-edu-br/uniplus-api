namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using System.Globalization;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O instante da conferência e as duas antecedências do aviso em relação ao fim do prazo.</summary>
internal sealed record MomentosDoAviso(DateTimeOffset Agora, TimeSpan Primeira, TimeSpan Segunda)
{
    /// <summary>Do instante da conferência até o fim de prazo mais distante que já pede aviso.</summary>
    internal JanelaDeTempo Periodo => new(Agora, Agora + Primeira);

    /// <summary>A antecedência que vale agora para o fim do prazo: uma só, nunca as duas.</summary>
    internal TimeSpan AntecedenciaDe(DateTimeOffset fim) => fim - Agora <= Segunda ? Segunda : Primeira;
}

/// <summary>Os e-mails que uma banca numa chamada pede agora, um por pessoa e por fim de prazo.</summary>
public sealed class AvisosDaPreAnaliseDaBanca(
    ChamadasDoProcesso chamadas, PreAnalisesSemConclusao preAnalises, QuemAvisarDaPreAnalise quemAvisar,
    IProcessoSeletivoRepository processos)
{
    internal async Task<IReadOnlyList<EnviarEmail>> MontarAsync(
        BancaNaChamada banca, MomentosDoAviso momentos, CancellationToken cancellationToken)
    {
        ChamadasLidas lidas = await chamadas
            .LerAsync(banca.ProcessoSeletivoId, momentos.Agora, cancellationToken).ConfigureAwait(false);
        List<EnviarEmail> emails = [];
        foreach (PreAnaliseSemConclusao semConclusao in await preAnalises
            .ListarAsync(lidas, banca, momentos.Periodo, cancellationToken).ConfigureAwait(false))
        {
            emails.AddRange(await DoFimDoPrazoAsync(banca, semConclusao, momentos, cancellationToken).ConfigureAwait(false));
        }

        return emails;
    }

    private async Task<IEnumerable<EnviarEmail>> DoFimDoPrazoAsync(BancaNaChamada banca,
        PreAnaliseSemConclusao semConclusao, MomentosDoAviso momentos, CancellationToken cancellationToken)
    {
        DadosDoAvisoDaPreAnalise dados = await DadosAsync(banca, semConclusao, cancellationToken).ConfigureAwait(false);
        TimeSpan antecedencia = momentos.AntecedenciaDe(semConclusao.Fim);
        IReadOnlyList<DestinatarioDaPreAnalise> destinatarios = await quemAvisar
            .ListarAsync(banca, semConclusao, momentos.Agora, cancellationToken).ConfigureAwait(false);
        return destinatarios.Select(destinatario => EnviarEmail.Para(
            Identificador(banca, dados.Fim, antecedencia, destinatario.DesignacaoId), destinatario.Endereco,
            RedacaoDoAvisoDaPreAnalise.Assunto(dados), RedacaoDoAvisoDaPreAnalise.CorpoEmTexto(dados),
            RedacaoDoAvisoDaPreAnalise.CorpoEmHtml(dados), FinalidadesDeEmailDaSelecao.PreAnaliseSemConclusao));
    }

    private async Task<DadosDoAvisoDaPreAnalise> DadosAsync(
        BancaNaChamada banca, PreAnaliseSemConclusao semConclusao, CancellationToken cancellationToken)
    {
        string processo = await processos.ObterNomeAsync(banca.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("O processo da banca não foi encontrado.");
        return new(semConclusao.CitacaoDaBanca, processo, semConclusao.Quantidade, semConclusao.Fim);
    }

    // A quantidade fica fora: a mudança dela não gera outro aviso. A prorrogação muda o fim e gera.
    private static Guid Identificador(BancaNaChamada banca, DateTimeOffset fim, TimeSpan antecedencia, Guid designacaoId) =>
        IdentificadorDoPedidoDeEmail.De(FinalidadesDeEmailDaSelecao.PreAnaliseSemConclusao, banca.BancaId.ToString("D"),
            banca.ChamadaId.ToString("D"), fim.ToString("O", CultureInfo.InvariantCulture),
            antecedencia.TotalHours.ToString(CultureInfo.InvariantCulture), designacaoId.ToString("D"));
}
