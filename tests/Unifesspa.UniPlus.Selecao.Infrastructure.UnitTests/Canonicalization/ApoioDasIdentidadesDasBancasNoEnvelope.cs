namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ApoioDasIdentidadesDasBancasNoEnvelope
{
    internal static JsonObject SerializarFase(FaseCronograma fase)
    {
        ProcessoSeletivo modelo = ProcessoComEtapaBuilder.Criar();
        OrigemDoTipoDeFase origem = OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "FASE", OrigemDataFase.NoEdital, false, false, false, false);
        FaseCronograma copia = FaseCronograma.Reidratar(fase.Chave, fase.Id, origem,
            new DecisoesDeCronogramaDaFase(1, null, null, null), new PublicacoesDaFase([], null), [.. fase.BancasRequeridas]);
        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(
            modelo.Id, modelo.UnidadeAdministradoraOrigemId, modelo.Declaracao().ComPartesIncluidas([copia], []));
        return SerializacaoDoCronograma.SerializarFase(fase, processo.Declaracao().Cronograma.ConferenciasDasBancas);
    }

    internal static JsonArray SerializarEtapas(ProcessoSeletivo processo)
    {
        ProcessoSeletivo modelo = ProcessoComEtapaBuilder.Criar();
        modelo.Etapas.Single().DefinirBancas([.. processo.Etapas.SelectMany(etapa => etapa.Bancas)]);
        ProcessoSeletivo identidades = ProcessoSeletivo.NascerDoDocumentoDoRascunho(
            modelo.Id, modelo.UnidadeAdministradoraOrigemId, modelo.Declaracao());
        return SerializacaoDasEtapas.SerializarEtapas(processo, identidades.Declaracao().Avaliacao.ConferenciasDasBancas);
    }
}
