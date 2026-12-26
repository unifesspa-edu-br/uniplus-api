namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

/// <summary>Em que ponto está o encaminhamento às bancas de quem concluiu o envio.</summary>
internal enum SituacaoDoEncaminhamento
{
    /// <summary>Foi a uma banca de cada análise por que passa.</summary>
    Encaminhada = 1,

    /// <summary>Falta ir a alguma análise que o edital prevê, e a banca ainda vai recebê-lo ou ser indicada.</summary>
    EsperandoBanca = 2,

    /// <summary>Não há como dizer a que bancas falta ir; esperar não resolve.</summary>
    NaoDeterminada = 3,
}

/// <summary>
/// O encaminhamento de uma convocação. Fora do servidor só vão contagens.
/// </summary>
/// <param name="ConvocacaoId">A convocação.</param>
/// <param name="Situacao">O ponto em que está.</param>
internal sealed record ApuracaoDoEncaminhamento(Guid ConvocacaoId, SituacaoDoEncaminhamento Situacao)
{
    /// <param name="convocacaoId">A convocação.</param>
    /// <param name="haAnaliseAQueIr">Se falta a ela alguma análise, dos lugares por que passa, que alguma banca pode fazer.</param>
    /// <param name="haAnaliseSemBanca">Se falta a ela alguma análise para a qual o edital não deu banca à modalidade dela.</param>
    /// <param name="haEtapaIndeterminada">Se os dados não dizem se ela passa por um lugar com análise a que ainda não foi.</param>
    internal static ApuracaoDoEncaminhamento De(
        Guid convocacaoId, bool haAnaliseAQueIr, bool haAnaliseSemBanca, bool haEtapaIndeterminada)
    {
        SituacaoDoEncaminhamento determinada = haAnaliseAQueIr ? SituacaoDoEncaminhamento.EsperandoBanca : SituacaoDoEncaminhamento.Encaminhada;
        return new(convocacaoId, haEtapaIndeterminada || haAnaliseSemBanca ? SituacaoDoEncaminhamento.NaoDeterminada : determinada);
    }
}
