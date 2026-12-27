namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>A inscrição enviada do candidato, os prazos do processo e tudo o que ele já confirmou.</summary>
/// <param name="Inscricao">A inscrição enviada de quem chama.</param>
/// <param name="Prazos">O prazo em vigor de cada chamada, em ordem crescente do número.</param>
/// <param name="Confirmacoes">As confirmações da inscrição, no máximo uma por chamada.</param>
/// <param name="DeclaracoesPorPrazo">A declaração da versão guardada em cada prazo, pelo identificador dele.</param>
/// <param name="PrazosImpedidosPelaConvocacao">Os prazos em que a convocação da inscrição impede a confirmação.</param>
/// <param name="Declaracao">O que a configuração publicada vigente prevê. Só é lida quando não há prazo; com prazo, vem nula.</param>
internal sealed record ManifestacaoDoCandidato(
    Inscricao Inscricao,
    IReadOnlyList<PrazoDaManifestacaoDeInteresse> Prazos,
    IReadOnlyList<ManifestacaoDeInteresseRecebida> Confirmacoes,
    IReadOnlyDictionary<Guid, ManifestacaoDeInteresse> DeclaracoesPorPrazo,
    IReadOnlySet<Guid> PrazosImpedidosPelaConvocacao,
    ManifestacaoDeInteresse? Declaracao)
{
    /// <summary>Por que não há chamada com prazo; nulo quando há alguma.</summary>
    internal SituacaoSemChamadaComPrazo? SituacaoSemChamada => (Prazos.Count, Declaracao) switch
    {
        ( > 0, _) => null,
        (_, null) => SituacaoSemChamadaComPrazo.NaoPrevista,
        _ => SituacaoSemChamadaComPrazo.SemPrazoDefinido,
    };
}
