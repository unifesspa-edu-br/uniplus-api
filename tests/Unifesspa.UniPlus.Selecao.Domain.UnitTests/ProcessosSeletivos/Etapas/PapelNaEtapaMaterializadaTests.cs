namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PapelNaEtapaMaterializadaTests
{
    [Fact]
    public void Declarar_ConferenciaComBancaIncompativelEOrdemInvalida_AcumulaEmOrdem()
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(Guid.NewGuid(), "CONF", "Conferência", new(false, false, false, false, true)).Value!;
        IdentificacaoDaEtapa identificacao = new("Conferência", CaraterEtapa.Conferencia, tipo, 0, null);
        AvaliacaoDeclaradaDaEtapa avaliacao = new(new(null, null, null, null, null, null, null), [], null);
        BancaDaEtapa banca = BancasDeTeste.DaEtapa(TipoDeBanca.CorrecaoDeRedacoes);
        EtapaDeclarada etapa = EtapaDeclarada.Declarar(Guid.NewGuid(), identificacao, avaliacao, new(null, null), new([], []), [banca]);

        etapa.Recusas.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("ordem", "EtapaProcesso.OrdemInvalida"), ("bancas[0].tipoBancaId", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia));
    }
}
