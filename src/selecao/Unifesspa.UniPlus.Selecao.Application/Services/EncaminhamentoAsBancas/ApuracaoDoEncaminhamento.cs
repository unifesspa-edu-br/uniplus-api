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

/// <summary>Por que não há como dizer a que bancas a pessoa falta ir.</summary>
internal enum CausaDaIndeterminacao
{
    DadosDaInscricaoNaoDizemSePassaPelaEtapa = 1,
    EditalSemBancaParaAModalidade = 2,
}

/// <summary>
/// O encaminhamento de uma convocação. As causas, ligadas a uma pessoa, podem revelar a modalidade ou a deficiência dela: fora do servidor
/// só vão contagens.
/// </summary>
/// <param name="ConvocacaoId">A convocação.</param>
/// <param name="Situacao">O ponto em que está.</param>
/// <param name="Causas">Só na situação não determinada; ao menos uma.</param>
internal sealed record ApuracaoDoEncaminhamento(Guid ConvocacaoId, SituacaoDoEncaminhamento Situacao, IReadOnlyList<CausaDaIndeterminacao> Causas)
{
    /// <param name="convocacaoId">A convocação.</param>
    /// <param name="pendentes">As análises a que ela ainda não foi, só dos lugares por que passa.</param>
    /// <param name="modalidade">A modalidade em que a pessoa foi convocada.</param>
    /// <param name="haEtapaIndeterminada">Se os dados não dizem se ela passa por um lugar com análise a que ainda não foi.</param>
    internal static ApuracaoDoEncaminhamento De(
        Guid convocacaoId, bool haAnaliseAQueIr, bool haAnaliseSemBanca, bool haEtapaIndeterminada)
    {
        List<CausaDaIndeterminacao> causas = [];
        if (haEtapaIndeterminada) causas.Add(CausaDaIndeterminacao.DadosDaInscricaoNaoDizemSePassaPelaEtapa);
        if (haAnaliseSemBanca) causas.Add(CausaDaIndeterminacao.EditalSemBancaParaAModalidade);
        SituacaoDoEncaminhamento semCausa = haAnaliseAQueIr ? SituacaoDoEncaminhamento.EsperandoBanca : SituacaoDoEncaminhamento.Encaminhada;
        return new(convocacaoId, causas.Count > 0 ? SituacaoDoEncaminhamento.NaoDeterminada : semCausa, causas);
    }
}
