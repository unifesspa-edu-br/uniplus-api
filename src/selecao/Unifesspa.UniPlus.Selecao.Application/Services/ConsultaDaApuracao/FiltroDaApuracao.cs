namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Selecao.Domain.Services;

public enum SugestaoPedida { Todas, Deferir, NaoDeferir, SemSugestao }
public enum SituacaoDoParecerPedida { Todas, SemParecer, ComParecer }

public sealed record FiltroDaApuracao(SugestaoPedida Sugestao, SituacaoDoParecerPedida SituacaoDoParecer, string? NumeroDaInscricao)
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
        SugestaoPedida.Todas => true,
        SugestaoPedida.SemSugestao => linha.Proposta is null,
        SugestaoPedida.Deferir => linha.Proposta?.Sugestao == SugestaoDaHomologacao.Deferir,
        SugestaoPedida.NaoDeferir => linha.Proposta?.Sugestao == SugestaoDaHomologacao.NaoDeferir,
        _ => false,
    };

    private bool AdmiteParecer(LinhaApurada linha) => SituacaoDoParecer switch
    {
        SituacaoDoParecerPedida.Todas => true,
        SituacaoDoParecerPedida.SemParecer => linha.Parecer is null,
        SituacaoDoParecerPedida.ComParecer => linha.Parecer is not null,
        _ => false,
    };
}
