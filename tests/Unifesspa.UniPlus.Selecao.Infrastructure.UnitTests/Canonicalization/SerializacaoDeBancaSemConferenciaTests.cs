namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class SerializacaoDeBancaSemConferenciaTests
{
    [Fact]
    public void BancaDaEtapa_SemConferencia_SerializaComoNaoDeclarada()
    {
        ProcessoSeletivo processo = ProcessoComEtapaBuilder.Criar();
        processo.Etapas.Single().DefinirBancas([BancaDaEtapa.Criar(Chave(), Tipo())]);
        JsonArray etapas = SerializacaoDasEtapas.SerializarEtapas(processo, new([]));
        ConferirBancaVazia(etapas[0]!["bancas"]![0]!.AsObject());
    }

    [Fact]
    public void BancaDaFase_SemConferencia_SerializaComoNaoDeclarada()
    {
        OrigemDoTipoDeFase origem = OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "SELECAO", OrigemDataFase.NoEdital, false, false, false, false);
        FaseCronograma fase = FaseCronograma.Reidratar(ChaveLocal.Criar("fase").Value, Guid.NewGuid(), origem,
            new DecisoesDeCronogramaDaFase(1, null, null, null), new PublicacoesDaFase([], null), [BancaRequerida.Criar(Chave(), Tipo(), [])]);
        JsonObject serializada = SerializacaoDoCronograma.SerializarFase(fase, new([]));
        ConferirBancaVazia(serializada["bancasRequeridas"]![0]!.AsObject());
    }

    private static ChaveLocal Chave() => ChaveLocal.Criar("banca").Value;

    private static TipoDeBancaCopiado Tipo() => new(Guid.NewGuid(), TipoDeBanca.AnaliseDocumental, "Banca", PapelDaBanca.AvaliaOMerito, false, false, []);

    private static void ConferirBancaVazia(JsonObject banca)
    {
        banca["filtroDeModalidadesDeclarado"]!.GetValue<bool>().Should().BeFalse();
        banca.ContainsKey("modalidadesDaConvocacao").Should().BeTrue();
        banca["modalidadesDaConvocacao"].Should().BeNull();
        banca["itensDeConferencia"]!.AsArray().Should().BeEmpty();
    }
}
