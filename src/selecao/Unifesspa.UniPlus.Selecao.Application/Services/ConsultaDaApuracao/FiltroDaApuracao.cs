namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record FiltroDaApuracao(SugestaoNaApuracao? Sugestao, SituacaoDoParecerNaApuracao? SituacaoDoParecer, string? NumeroDaInscricao)
{
    public bool Admite(LinhaApurada linha)
    {
        ArgumentNullException.ThrowIfNull(linha);
        return AdmiteNumero(linha) && AdmiteSugestao(linha) && AdmiteParecer(linha);
    }

    private bool AdmiteNumero(LinhaApurada linha) => NumeroDaInscricao is null
        || string.Equals(NumeroDaInscricao, linha.NumeroDaInscricao, StringComparison.Ordinal);

    private bool AdmiteSugestao(LinhaApurada linha) => Sugestao switch
    {
        null => true,
        SugestaoNaApuracao.SemSugestao => linha.Proposta is null,
        SugestaoNaApuracao.Deferir => linha.Proposta?.Sugestao == SugestaoDaHomologacao.Deferir,
        SugestaoNaApuracao.NaoDeferir => linha.Proposta?.Sugestao == SugestaoDaHomologacao.NaoDeferir,
        _ => false,
    };

    private bool AdmiteParecer(LinhaApurada linha) => SituacaoDoParecer switch
    {
        null => true,
        SituacaoDoParecerNaApuracao.SemParecer => linha.Parecer is null,
        SituacaoDoParecerNaApuracao.ComParecer => linha.Parecer is not null,
        _ => false,
    };
}
