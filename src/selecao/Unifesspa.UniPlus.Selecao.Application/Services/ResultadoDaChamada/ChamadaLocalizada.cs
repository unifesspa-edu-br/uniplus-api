namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>De onde a consulta partiu: o processo, a fase da versão vigente, onde o acesso se decide, e o instante dela.</summary>
/// <param name="SiglaDaUnidade">A sigla da unidade que conduz a fase na versão vigente, em nome de quem o ato sai.</param>
/// <param name="Versoes">As versões do edital já lidas, para o prazo de formulário que uma retificação tenha mudado.</param>
internal sealed record OrigemDaConsulta(
    Guid ProcessoId, UnidadeDaFase Fase, string SiglaDaUnidade, int NumeroDaVersaoVigente, VersoesDoProcessoLidas Versoes,
    DateTimeOffset Instante, DateTimeOffset? InicioDaFase);

/// <summary>O resultado definitivo de uma chamada e os dados necessários para montá-lo.</summary>
internal sealed record ChamadaDoDefinitivoLocalizada(
    ChamadaPublicadaView Chamada, VersaoDaChamada Versao, DefinitivoConsolidado Produto, IReadOnlyList<ConvocacaoView> Convocados,
    OrigemDaConsulta Origem)
{
    /// <summary>As pessoas convocadas, cada uma uma vez.</summary>
    public IReadOnlyCollection<Guid> InscricoesConvocadas { get; } = [.. Convocados.Select(static convocado => convocado.InscricaoId).Distinct()];

    public ChamadaAvaliada Avaliada => new(Origem.ProcessoId, Versao.Congelada.Id, Chamada.ChamadaId);
}

/// <summary>O resultado preliminar de uma chamada, com o que é preciso para montá-lo.</summary>
/// <param name="Versao">A versão do edital que a chamada fixou, de onde saem as regras do resultado.</param>
/// <param name="Produto">O resultado preliminar, como a versão fixada o declara.</param>
/// <param name="Convocados">Todas as convocações da chamada, sem ordem.</param>
internal sealed record ChamadaLocalizada(
    ChamadaPublicadaView Chamada, VersaoDaChamada Versao, PreliminarConsolidado Produto, IReadOnlyList<ConvocacaoView> Convocados,
    OrigemDaConsulta Origem)
{
    public ItemDoResultado Item => new(Versao.Lida, Produto);

    /// <summary>As pessoas convocadas, cada uma uma vez.</summary>
    public IReadOnlyCollection<Guid> InscricoesConvocadas { get; } = [.. Convocados.Select(static convocado => convocado.InscricaoId).Distinct()];

    public ChamadaAvaliada Avaliada => new(Origem.ProcessoId, Versao.Congelada.Id, Chamada.ChamadaId);
}
