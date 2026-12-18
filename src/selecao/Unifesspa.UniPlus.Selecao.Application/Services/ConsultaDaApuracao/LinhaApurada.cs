namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class LinhaApurada
{
    private LinhaApurada(Guid id, string numero, PropostaDaInscricao? proposta, CausaDaRecusaDaApuracao? causa)
    {
        InscricaoId = id;
        NumeroDaInscricao = numero;
        Proposta = proposta;
        Causa = causa;
    }

    public Guid InscricaoId { get; }
    public string NumeroDaInscricao { get; }
    public PropostaDaInscricao? Proposta { get; }
    public CausaDaRecusaDaApuracao? Causa { get; }

    public static LinhaApurada De(string numero, PropostaDaInscricao proposta)
    {
        ArgumentNullException.ThrowIfNull(numero);
        ArgumentNullException.ThrowIfNull(proposta);
        IReadOnlyList<IReadOnlyList<AvaliacaoDaCondicao>> alternativas = Array.AsReadOnly(proposta.Alternativas
            .Select(static alternativa => (IReadOnlyList<AvaliacaoDaCondicao>)Array.AsReadOnly(alternativa.ToArray())).ToArray());
        return new(proposta.InscricaoId, numero, proposta with { Alternativas = alternativas }, null);
    }

    public static LinhaApurada De(string numero, InscricaoNaoApurada recusada)
    {
        ArgumentNullException.ThrowIfNull(numero);
        ArgumentNullException.ThrowIfNull(recusada);
        CausaDaRecusaDaApuracao causa = recusada.Causa.Code switch
        {
            HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida => CausaDaRecusaDaApuracao.EvidenciaDaInscricaoNaoLida,
            HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida => CausaDaRecusaDaApuracao.EvidenciaDaEdicaoNaoLida,
            _ => CausaDaRecusaDaApuracao.EnquadramentoIndisponivel,
        };
        return new(recusada.InscricaoId, numero, null, causa);
    }
}
