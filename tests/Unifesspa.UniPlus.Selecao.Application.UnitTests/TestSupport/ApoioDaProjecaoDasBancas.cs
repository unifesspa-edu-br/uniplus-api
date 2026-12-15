namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ApoioDaProjecaoDasBancas
{
    internal static void DeclararBancasSemRegra(EtapaProcesso etapa) => etapa.DefinirBancas(
    [
        BancaDaEtapa.Criar(ChaveLocal.Criar("heteroidentificacao").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Heteroidentificacao, Guid.CreateVersion7())),
        BancaDaEtapa.Criar(ChaveLocal.Criar("analise_documental").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental, Guid.CreateVersion7())),
    ]);

    internal static EtapaProcessoDto ProjetarEtapa(EtapaProcesso etapa) =>
        ProjecaoDaEtapaDoProcesso.ProjetarEtapa(etapa,
            new IdentidadesDasBancasDoProcesso(etapa.Bancas.Select(IdentidadesDasBancasDeTeste.Da)));

    internal static FaseCronogramaDto ProjetarFase(FaseCronograma fase, QuantidadesDosDadosCitados quantidades) =>
        ProjecaoDaFaseDoCronograma.ProjetarFase(fase, quantidades,
            new IdentidadesDasBancasDoProcesso(fase.BancasRequeridas.Select(IdentidadesDasBancasDeTeste.Da)));
}
