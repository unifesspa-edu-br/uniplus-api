namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O resultado preliminar de uma chamada, com o que é preciso para montá-lo.</summary>
/// <param name="Versao">A versão do edital que a chamada fixou, de onde saem as regras do resultado.</param>
/// <param name="Produto">O resultado preliminar, como a versão fixada o declara.</param>
/// <param name="Convocados">Todas as convocações da chamada, sem ordem.</param>
public sealed record ChamadaLocalizada(
    ChamadaPublicadaView Chamada, VersaoDaChamada Versao, PreliminarConsolidado Produto, IReadOnlyList<ConvocacaoView> Convocados);
