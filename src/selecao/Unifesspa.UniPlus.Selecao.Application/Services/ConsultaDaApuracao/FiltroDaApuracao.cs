namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Selecao.Domain.Services;

public enum SugestaoPedida { Todas, Deferir, NaoDeferir, SemSugestao }

public sealed record FiltroDaApuracao(SugestaoPedida Sugestao, string? NumeroDaInscricao)
{
    public bool Admite(LinhaApurada linha)
    {
        ArgumentNullException.ThrowIfNull(linha);
        return (NumeroDaInscricao is null || string.Equals(NumeroDaInscricao, linha.NumeroDaInscricao, StringComparison.Ordinal))
            && Sugestao switch
            {
                SugestaoPedida.Todas => true,
                SugestaoPedida.SemSugestao => linha.Proposta is null,
                SugestaoPedida.Deferir => linha.Proposta?.Sugestao == SugestaoDaHomologacao.Deferir,
                SugestaoPedida.NaoDeferir => linha.Proposta?.Sugestao == SugestaoDaHomologacao.NaoDeferir,
                _ => false,
            };
    }
}
