namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que toda consulta do resultado preliminar diz do item do edital, na versão que a chamada fixou.</summary>
internal sealed record ItemDoResultado(EnvelopeReidratado Versao, PreliminarConsolidado Item)
{
    public FaseCronograma Fase => Versao.Configuracao.Cronograma.CronogramaFases.Single(fase => fase.Id == Item.FaseId);

    public ProdutoDoResultadoPreliminarDto Produto => new(Item.ItemId, Versao.DadosDeCatalogo.TiposDeAtoCongelados![Item.AtoCodigo].Nome);

    /// <summary>Os lugares e as análises que decidem este resultado.</summary>
    // A análise que não julga o mérito, como a que só confere e pede reenvio, e a de outra etapa ficam fora do resultado.
    public LugarQueRecebeConvocados[] LugaresDoResultado()
    {
        HashSet<Guid> deMerito = [.. Item.BancasDeMeritoIds];

        return [.. LugarQueRecebeConvocados.Da(Fase, Versao.Configuracao)
            .Select(lugar => lugar with { Analises = [.. lugar.Analises.Where(analise => analise.Bancas.Any(banca => deMerito.Contains(banca.Id)))] })
            .Where(static lugar => lugar.Analises.Count > 0)];
    }

    /// <summary>O ciclo do item na chamada informada: cada chamada tem o próprio.</summary>
    public CicloVigenteDoItem Ciclo(CiclosDosItensDoEdital ciclos, Guid chamadaId)
    {
        ConfiguracaoPublicada fixada = Versao.Configuracao;
        IdentidadeDoItemDoEdital identidade = IdentidadeDoItemDoEdital.Dos(fixada.Cronograma.CronogramaFases, fixada.Avaliacao.Etapas)[Item.ItemId];
        return ciclos.CicloVigenteDe(new OcorrenciaDaPublicacao(identidade.Chave, chamadaId, BancaId: null));
    }
}
