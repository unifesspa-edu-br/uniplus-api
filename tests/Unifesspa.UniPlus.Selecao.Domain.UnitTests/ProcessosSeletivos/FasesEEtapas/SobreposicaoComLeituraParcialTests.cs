namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.ApoioDasCompetenciasDasBancas;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;

public sealed class SobreposicaoComLeituraParcialTests
{
    private static BancaRequerida Banca(string chave) =>
        BancasDeTeste.DaFase(TipoDeBanca.Heteroidentificacao, ChaveLocal.Criar(chave).Value, true, []);

    [Fact(DisplayName = "A banca descartada na leitura não suspende a recusa das modalidades sobrepostas das outras")]
    public void BancaDescartada_SobreposicaoContinuaRecusada()
    {
        BancaRequerida primeira = Banca("primeira");
        BancaRequerida segunda = Banca("segunda");
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(
            [new ModeloDeFase("AVALIACAO", 1) { Bancas = [primeira, segunda] }.Adotada()], ComPartesRecusadas("fases[0].bancasRequeridas"));
        ConferenciasDasBancasPorChave filtros = new([Filtro(primeira.Chave, "AC", "PCD"), Filtro(segunda.Chave, "PCD")]);

        ConferenciaDasCompetenciasDasBancas.Conferir(cronograma, Etapas(), filtros, new([]), ["AC", "PCD", "OUTRA"])
            .Select(static erro => (erro.Field, erro.Error.Code))
            .Should().Equal(("fases[0].bancasRequeridas[1].modalidadesDaConvocacao", BancaErrorCodes.CompetenciasSobrepostas));
    }
}
