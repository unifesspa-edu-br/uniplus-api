namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public enum SugestaoPedida
{
    [CodigoDeContrato("DEFERIR", "Sugere deferir")]
    Deferir,
    [CodigoDeContrato("NAO_DEFERIR", "Não sugere deferir")]
    NaoDeferir,
    [CodigoDeContrato("SEM_SUGESTAO", "Sem sugestão")]
    SemSugestao,
}
public enum SituacaoDoParecerPedida
{
    [CodigoDeContrato("SEM_PARECER", "Sem parecer")]
    SemParecer,
    [CodigoDeContrato("COM_PARECER", "Com parecer")]
    ComParecer,
}

public sealed record FiltroDaApuracao(SugestaoPedida? Sugestao, SituacaoDoParecerPedida? SituacaoDoParecer, string? NumeroDaInscricao)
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
        SugestaoPedida.SemSugestao => linha.Proposta is null,
        SugestaoPedida.Deferir => linha.Proposta?.Sugestao == SugestaoDaHomologacao.Deferir,
        SugestaoPedida.NaoDeferir => linha.Proposta?.Sugestao == SugestaoDaHomologacao.NaoDeferir,
        _ => false,
    };

    private bool AdmiteParecer(LinhaApurada linha) => SituacaoDoParecer switch
    {
        null => true,
        SituacaoDoParecerPedida.SemParecer => linha.Parecer is null,
        SituacaoDoParecerPedida.ComParecer => linha.Parecer is not null,
        _ => false,
    };
}
